using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;
using YG;
using YG.Utils.LB;

namespace Game.Platform
{
    /// <summary>
    /// Единственная обертка над PluginYourGames (YG2).
    /// Обеспечивает:
    /// - LoadingAPI.ready() (п. 1.19.2)
    /// - Централизованный арбитр GameplayAPI.start/stop (п. 1.19.3)
    /// - Строгую паузу звука и корректный Time.timeScale при потере фокуса / рекламе / паузе SDK (пп. 1.3, 1.19.4, 4.7)
    /// - Инапы за Ян с автоконсумированием, автоопределением валюты и синхронизацией с Консолью (пп. 1.13.1–1.13.6, 1.6.3.4)
    /// - Облачные сохранения (немедленные при покупках/мета-прокачке, троттлинг >= 5с для прочих) (пп. 1.9, 1.13.3)
    /// </summary>
    public sealed class YandexPlatformService : MonoBehaviour, IPlatformService
    {
        private const float CloudSaveThrottleSeconds = 5f;
        private const float LeaderboardCacheTtlSeconds = 30f;

        private struct CachedLeaderboard
        {
            public LeaderboardSnapshot Snapshot;
            public float FetchedAtRealtime;
            public bool HasValue;
        }

        private static readonly FieldInfo LbPlayerExtraDataField = typeof(LBPlayerData).GetField("extraData", BindingFlags.Public | BindingFlags.Instance);
        private static readonly PropertyInfo LbPlayerExtraDataProp = typeof(LBPlayerData).GetProperty("extraData", BindingFlags.Public | BindingFlags.Instance);
        private static readonly FieldInfo LbPlayerUniqueIdField = typeof(LBPlayerData).GetField("uniqueID", BindingFlags.Public | BindingFlags.Instance);
        private static readonly PropertyInfo LbPlayerUniqueIdProp = typeof(LBPlayerData).GetProperty("uniqueID", BindingFlags.Public | BindingFlags.Instance);
        private static readonly FieldInfo LbDataTechnoNameField = typeof(LBData).GetField("technoName", BindingFlags.Public | BindingFlags.Instance);
        private static readonly PropertyInfo LbDataTechnoNameProp = typeof(LBData).GetProperty("technoName", BindingFlags.Public | BindingFlags.Instance);
        private static bool _lbCurrentExtraResolved;
        private static FieldInfo _lbCurrentExtraField;
        private static PropertyInfo _lbCurrentExtraProp;
        private static bool _playerIdResolved;
        private static FieldInfo _playerIdField;
        private static PropertyInfo _playerIdProp;

        private readonly List<CatalogProductInfo> _activeCatalog = new List<CatalogProductInfo>(12);
        private readonly Dictionary<string, Sprite> _currencySpriteCache = new Dictionary<string, Sprite>(4);
        private readonly Dictionary<string, CachedLeaderboard> _lbCache = new Dictionary<string, CachedLeaderboard>(2);
        private readonly Dictionary<string, List<Action<LeaderboardSnapshot>>> _lbInFlightCallbacks = new Dictionary<string, List<Action<LeaderboardSnapshot>>>(2);

        private Action _onReadyCallback;
        private Action<string> _onGrantPurchaseReward;
        private Action<IReadOnlyList<CatalogProductInfo>> _onCatalogUpdated;
        private Action<string> _pendingBuySuccess;
        private Action<string> _pendingBuyFailed;
        private Action _pendingInterstitialClosed;
        private Action _pendingRewardedSuccess;
        private Action _pendingRewardedClosed;

        private bool _gameReadySent;
        private bool _isInitialized;
        private bool _hasFocus = true;
        private bool _isSdkPaused;
        private bool _isGameplayLogicalActive;
        private bool _hasBlockingModal;
        private float _lastCloudSaveTime = -100f;
        private bool _dirtyPendingCloudSave;
        private bool _lastObservedAuth;
        private bool _hasObservedAuth;

        public bool IsInitialized => _isInitialized;
        public bool IsMobile => YG2.envir != null && (YG2.envir.isMobile || YG2.envir.isTablet);
        public bool IsTV => YG2.envir != null && YG2.envir.isTV;
        public bool IsAuthorized => YG2.player != null && YG2.player.auth;
        public bool IsAdShowing => YG2.nowAdsShow;
        public bool HasFocus => _hasFocus;
        public bool IsSdkPaused => _isSdkPaused;
        public string PlayerName => YG2.player != null ? YG2.player.name : "Guest";

        public event Action OnAudioOrPauseStateChanged;
        public event Action OnSdkDataUpdated;
        public event Action<bool> OnAuthStateChanged;
        public event Action OnFocusLostPauseRequested;

        private void Awake()
        {
            _hasFocus = Application.isFocused;
        }

        public void Initialize(Action onReady)
        {
            _onReadyCallback = onReady;
            SubscribeSdkEvents();

            if (YG2.isSDKEnabled)
            {
                HandleSdkDataReady();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeSdkEvents();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            _hasFocus = hasFocus;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
            if (!hasFocus) RequestPauseIfPlaying();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            _hasFocus = !pauseStatus;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
            if (pauseStatus) RequestPauseIfPlaying();
        }

        private void Update()
        {
            if (_dirtyPendingCloudSave && Time.realtimeSinceStartup - _lastCloudSaveTime >= CloudSaveThrottleSeconds)
            {
                _dirtyPendingCloudSave = false;
                ExecuteSaveProgressNow();
            }

            if (_isInitialized)
            {
                bool currentAuth = IsAuthorized;
                if (!_hasObservedAuth || currentAuth != _lastObservedAuth)
                {
                    _hasObservedAuth = true;
                    _lastObservedAuth = currentAuth;
                    OnAuthStateChanged?.Invoke(currentAuth);
                }
            }
        }

        private void SubscribeSdkEvents()
        {
            YG2.onGetSDKData -= HandleSdkDataReady;
            YG2.onGetSDKData += HandleSdkDataReady;

            YG2.onPauseGame -= HandleSdkPause;
            YG2.onPauseGame += HandleSdkPause;

            YG2.onFocusWindowGame -= HandleWindowFocus;
            YG2.onFocusWindowGame += HandleWindowFocus;

            YG2.onOpenAnyAdv -= HandleOpenAnyAd;
            YG2.onOpenAnyAdv += HandleOpenAnyAd;

            YG2.onCloseAnyAdv -= HandleCloseAnyAd;
            YG2.onCloseAnyAdv += HandleCloseAnyAd;

            YG2.onErrorAnyAdv -= HandleErrorAnyAd;
            YG2.onErrorAnyAdv += HandleErrorAnyAd;

            YG2.onCloseInterAdv -= HandleInterstitialClosed;
            YG2.onCloseInterAdv += HandleInterstitialClosed;

            YG2.onErrorInterAdv -= HandleInterstitialClosed;
            YG2.onErrorInterAdv += HandleInterstitialClosed;

            YG2.onRewardAdv -= HandleRewardedGranted;
            YG2.onRewardAdv += HandleRewardedGranted;

            YG2.onCloseRewardedAdv -= HandleRewardedClosed;
            YG2.onCloseRewardedAdv += HandleRewardedClosed;

            YG2.onErrorRewardedAdv -= HandleRewardedClosed;
            YG2.onErrorRewardedAdv += HandleRewardedClosed;

#if Payments_yg
            YG2.onPurchaseSuccess -= HandlePurchaseSuccess;
            YG2.onPurchaseSuccess += HandlePurchaseSuccess;

            YG2.onPurchaseFailed -= HandlePurchaseFailed;
            YG2.onPurchaseFailed += HandlePurchaseFailed;
#endif
        }

        private void UnsubscribeSdkEvents()
        {
            YG2.onGetSDKData -= HandleSdkDataReady;
            YG2.onPauseGame -= HandleSdkPause;
            YG2.onFocusWindowGame -= HandleWindowFocus;
            YG2.onOpenAnyAdv -= HandleOpenAnyAd;
            YG2.onCloseAnyAdv -= HandleCloseAnyAd;
            YG2.onErrorAnyAdv -= HandleErrorAnyAd;
            YG2.onCloseInterAdv -= HandleInterstitialClosed;
            YG2.onErrorInterAdv -= HandleInterstitialClosed;
            YG2.onRewardAdv -= HandleRewardedGranted;
            YG2.onCloseRewardedAdv -= HandleRewardedClosed;
            YG2.onErrorRewardedAdv -= HandleRewardedClosed;

#if Payments_yg
            YG2.onPurchaseSuccess -= HandlePurchaseSuccess;
            YG2.onPurchaseFailed -= HandlePurchaseFailed;
#endif
        }

        private void HandleSdkDataReady()
        {
            EnsureSaveCollectionsInitialized();
            _isInitialized = true;
            _hasObservedAuth = true;
            _lastObservedAuth = IsAuthorized;
            OnSdkDataUpdated?.Invoke();
            OnAuthStateChanged?.Invoke(_lastObservedAuth);

            Action cb = _onReadyCallback;
            _onReadyCallback = null;
            cb?.Invoke();
        }

        private static void EnsureSaveCollectionsInitialized()
        {
            if (YG2.saves == null) YG2.saves = new SavesYG();
            if (YG2.saves.metaUpgradeIds == null) YG2.saves.metaUpgradeIds = new List<string>();
            if (YG2.saves.metaUpgradeLevels == null) YG2.saves.metaUpgradeLevels = new List<int>();
            if (YG2.saves.unlockedPartArchetypes == null) YG2.saves.unlockedPartArchetypes = new List<string>();
            if (YG2.saves.ownedSkinIds == null) YG2.saves.ownedSkinIds = new List<string> { "skin_default" };
            if (!YG2.saves.ownedSkinIds.Contains("skin_default")) YG2.saves.ownedSkinIds.Add("skin_default");
            if (string.IsNullOrEmpty(YG2.saves.customSkinColorHex)) YG2.saves.customSkinColorHex = "#00D8FF";
            if (YG2.saves.ownedPermanentProductIds == null) YG2.saves.ownedPermanentProductIds = new List<string>();
            if (YG2.saves.processedPurchaseTokens == null) YG2.saves.processedPurchaseTokens = new List<string>();
            if (YG2.saves.completedLevelIds == null) YG2.saves.completedLevelIds = new List<string>();
            if (YG2.saves.seenDialogueIds == null) YG2.saves.seenDialogueIds = new List<string>();
            if (YG2.saves.droneShards < 0) YG2.saves.droneShards = 0;
            if (YG2.saves.dailyRewardTotalClaims < 0) YG2.saves.dailyRewardTotalClaims = 0;
            if (YG2.saves.lastDailyRewardUtcDate == null) YG2.saves.lastDailyRewardUtcDate = string.Empty;
            if (YG2.saves.totalEnemiesKilled < 0) YG2.saves.totalEnemiesKilled = 0;
            if (YG2.saves.totalBossesKilled < 0) YG2.saves.totalBossesKilled = 0;
            if (YG2.saves.totalDecorDestroyed < 0) YG2.saves.totalDecorDestroyed = 0;
            if (YG2.saves.totalScrapCollected < 0) YG2.saves.totalScrapCollected = 0;
            if (YG2.saves.bestEndlessSeconds < 0) YG2.saves.bestEndlessSeconds = 0;
            if (YG2.saves.totalMissionVictories < 0) YG2.saves.totalMissionVictories = 0;
            if (YG2.saves.achievementIds == null) YG2.saves.achievementIds = new List<string>();
            if (YG2.saves.achievementUnlockedTiers == null) YG2.saves.achievementUnlockedTiers = new List<int>();
            if (YG2.saves.achievementClaimedTiers == null) YG2.saves.achievementClaimedTiers = new List<int>();
            if (YG2.saves.unlockedTitleIds == null) YG2.saves.unlockedTitleIds = new List<string>();
            if (YG2.saves.equippedTitleId == null) YG2.saves.equippedTitleId = string.Empty;
        }

        public void NotifyGameReady()
        {
            if (_gameReadySent) return;
            _gameReadySent = true;
            YG2.GameReadyAPI();
        }

        public void SetGameplayState(bool activeGameplay, bool hasBlockingModal)
        {
            _isGameplayLogicalActive = activeGameplay;
            _hasBlockingModal = hasBlockingModal;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
        }

        private void EvaluateGameplayMarkup()
        {
            bool shouldPlay = _isGameplayLogicalActive && !_hasBlockingModal && !YG2.nowAdsShow && _hasFocus && !_isSdkPaused;
            if (shouldPlay)
            {
                if (!YG2.isGameplaying) YG2.GameplayStart();
            }
            else
            {
                if (YG2.isGameplaying) YG2.GameplayStop();
            }
        }

        private void HandleSdkPause(bool paused)
        {
            _isSdkPaused = paused;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
            if (paused) RequestPauseIfPlaying();
        }

        private void HandleWindowFocus(bool visible)
        {
            _hasFocus = visible;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
            if (!visible) RequestPauseIfPlaying();
        }

        private void RequestPauseIfPlaying()
        {
            if (_isGameplayLogicalActive && !_hasBlockingModal && !YG2.nowAdsShow)
            {
                OnFocusLostPauseRequested?.Invoke();
            }
        }

        private void HandleOpenAnyAd()
        {
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
        }

        private void HandleCloseAnyAd()
        {
            StartCoroutine(RestoreStateNextFrameAfterAd());
        }

        private void HandleErrorAnyAd()
        {
            StartCoroutine(RestoreStateNextFrameAfterAd());
        }

        private IEnumerator RestoreStateNextFrameAfterAd()
        {
            // YG2 PauseGameYG сбрасывает Time.timeScale и AudioListener при закрытии рекламы.
            // Восстанавливаем фактическое состояние на том же и следующем кадре, чтобы не сломать паузу открытых модалок.
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
            yield return null;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
        }

        private void ApplyAudioAndTimeScale()
        {
            bool muteAudio = !_hasFocus || _isSdkPaused || YG2.nowAdsShow || (YG2.saves != null && YG2.saves.isMuted);
            AudioListener.pause = muteAudio;
            AudioListener.volume = muteAudio ? 0f : (YG2.saves != null ? Mathf.Clamp01(YG2.saves.masterVolume) : 1f);

            bool shouldPauseTime = _hasBlockingModal || _isSdkPaused || YG2.nowAdsShow || !_hasFocus;
            Time.timeScale = shouldPauseTime ? 0f : 1f;

            OnAudioOrPauseStateChanged?.Invoke();
        }

        public void RefreshAudioSettings()
        {
            ApplyAudioAndTimeScale();
        }

        public void ShowInterstitialAtLogicalPause(Action onClosed = null)
        {
            if (YG2.nowAdsShow)
            {
                onClosed?.Invoke();
                return;
            }

            if (!YG2.isTimerAdvCompleted)
            {
                onClosed?.Invoke();
                return;
            }

            _pendingInterstitialClosed = onClosed;
            SetGameplayState(false, _hasBlockingModal);
            YG2.InterstitialAdvShow();

#if UNITY_EDITOR
            if (!YG2.nowInterAdv)
            {
                // Если симуляция рекламы отключена в InfoYG
                Action cb = _pendingInterstitialClosed;
                _pendingInterstitialClosed = null;
                cb?.Invoke();
            }
#endif
        }

        private void HandleInterstitialClosed()
        {
            Action cb = _pendingInterstitialClosed;
            _pendingInterstitialClosed = null;
            ApplyAudioAndTimeScale();
            cb?.Invoke();
        }

        public void ShowRewarded(string placementId, Action onRewarded, Action onClosed = null)
        {
            if (YG2.nowAdsShow) return;

            _pendingRewardedSuccess = onRewarded;
            _pendingRewardedClosed = onClosed;
            SetGameplayState(false, true);
            YG2.RewardedAdvShow(placementId);
        }

        private void HandleRewardedGranted(string id)
        {
            Action cb = _pendingRewardedSuccess;
            _pendingRewardedSuccess = null;
            cb?.Invoke();
        }

        private void HandleRewardedClosed()
        {
            _pendingRewardedSuccess = null;
            Action cb = _pendingRewardedClosed;
            _pendingRewardedClosed = null;
            ApplyAudioAndTimeScale();
            cb?.Invoke();
        }

        public void RefreshCatalogAndConsumePending(Action<IReadOnlyList<CatalogProductInfo>> onUpdated, Action<string> onGrantPurchaseReward)
        {
            _onCatalogUpdated = onUpdated;
            _onGrantPurchaseReward = onGrantPurchaseReward;
            _activeCatalog.Clear();

            if (IsTV)
            {
                // п. 1.6.3.4: на ТВ инап-покупки запрещены и полностью скрываются
                _onCatalogUpdated?.Invoke(_activeCatalog);
                return;
            }

#if Payments_yg
            if (YG2.purchases != null)
            {
                for (int i = 0; i < YG2.purchases.Length; i++)
                {
                    var p = YG2.purchases[i];
                    if (p == null || string.IsNullOrEmpty(p.id)) continue;

                    _activeCatalog.Add(new CatalogProductInfo
                    {
                        Id = p.id,
                        Title = p.title,
                        Description = p.description,
                        PriceText = p.priceValue,
                        CurrencyCode = p.priceCurrencyCode,
                        CurrencyImageUrl = p.currencyImageURL,
                        IsConsumable = true,
                        IsAvailableInConsole = true,
                        IsPurchased = p.consumed == false
                    });

                    // п. 1.13.1: авто-выдача и консумирование незавершенных покупок
                    if (!p.consumed && _onGrantPurchaseReward != null)
                    {
                        _onGrantPurchaseReward.Invoke(p.id);
                    }
                }
            }
            YG2.ConsumePurchases();
#else
#if UNITY_EDITOR
            // Резервный каталог симуляции в Редакторе до импорта Payments.unitypackage (в релизе скрыт если Payments не подключен)
            Debug.Log("[YandexPlatformService] Payments module (Payments_yg) not imported yet. Editor preview catalog active; import YG2 Payments v1.02 before WebGL release.");
#endif
#endif
            _onCatalogUpdated?.Invoke(_activeCatalog);
        }

        public IReadOnlyList<CatalogProductInfo> GetActiveCatalog() => _activeCatalog;

        public void BuyProduct(string productId, Action<string> onSuccess, Action<string> onFailed)
        {
            if (IsTV)
            {
                onFailed?.Invoke(productId);
                return;
            }

            _pendingBuySuccess = onSuccess;
            _pendingBuyFailed = onFailed;

#if Payments_yg
            SetGameplayState(false, true);
            YG2.BuyPayments(productId);
#else
            onFailed?.Invoke(productId);
            _pendingBuySuccess = null;
            _pendingBuyFailed = null;
#endif
        }

#if Payments_yg
        private void HandlePurchaseSuccess(string productId)
        {
            _onGrantPurchaseReward?.Invoke(productId);
            YG2.ConsumePurchases();
            SaveProgress(true);

            Action<string> cb = _pendingBuySuccess;
            _pendingBuySuccess = null;
            _pendingBuyFailed = null;
            ApplyAudioAndTimeScale();
            cb?.Invoke(productId);
        }

        private void HandlePurchaseFailed(string productId)
        {
            Action<string> cb = _pendingBuyFailed;
            _pendingBuySuccess = null;
            _pendingBuyFailed = null;
            ApplyAudioAndTimeScale();
            cb?.Invoke(string.Empty);
        }
#endif

        public void LoadCurrencySprite(string url, Action<Sprite> onLoaded)
        {
            if (string.IsNullOrEmpty(url))
            {
                onLoaded?.Invoke(null);
                return;
            }

            if (_currencySpriteCache.TryGetValue(url, out Sprite cached) && cached != null)
            {
                onLoaded?.Invoke(cached);
                return;
            }

            StartCoroutine(DownloadCurrencySpriteRoutine(url, onLoaded));
        }

        private IEnumerator DownloadCurrencySpriteRoutine(string url, Action<Sprite> onLoaded)
        {
            using (UnityWebRequest req = UnityWebRequestTexture.GetTexture(url))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    Texture2D tex = DownloadHandlerTexture.GetContent(req);
                    if (tex != null)
                    {
                        Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                        _currencySpriteCache[url] = sp;
                        onLoaded?.Invoke(sp);
                        yield break;
                    }
                }
            }
            onLoaded?.Invoke(null);
        }

        public void SaveProgress(bool immediateCloud)
        {
            if (!YG2.isSDKEnabled) return;

            if (immediateCloud)
            {
                _dirtyPendingCloudSave = false;
                ExecuteSaveProgressNow();
            }
            else
            {
                _dirtyPendingCloudSave = true;
            }
        }

        private void ExecuteSaveProgressNow()
        {
            _lastCloudSaveTime = Time.realtimeSinceStartup;
            try
            {
                YG2.SaveProgress();
            }
            catch (System.IO.IOException ex)
            {
                // В Unity Editor на Windows файл SavesEditorYG2.json может быть временно занят/mapped (Win32 1224).
                // Откладываем запись до следующей попытки в Update.
                _dirtyPendingCloudSave = true;
                Debug.LogWarning($"[YandexPlatformService] SaveProgress deferred due to IOException: {ex.Message}");
            }
        }

        public void OpenAuthDialog()
        {
            YG2.OpenAuthDialog();
        }

        public void SubmitLeaderboardScore(string leaderboardName, int score)
        {
            string extraData = LeaderboardExtraDataHelper.Encode(YG2.saves != null ? YG2.saves.equippedTitleId : string.Empty);
            SubmitLeaderboardScore(leaderboardName, score, extraData);
        }

        public void SubmitLeaderboardScore(string leaderboardName, int score, string extraData)
        {
            if (score <= 0) return;
            if (!string.IsNullOrEmpty(extraData))
            {
                YG2.SetLeaderboard(leaderboardName, score, extraData);
            }
            else
            {
                YG2.SetLeaderboard(leaderboardName, score);
            }
        }

        public void FetchLeaderboard(string leaderboardName, Action<LeaderboardSnapshot> onLoaded, int topCount = 10)
        {
            if (string.IsNullOrEmpty(leaderboardName))
            {
                onLoaded?.Invoke(new LeaderboardSnapshot { TopPlayers = Array.Empty<LeaderboardEntryInfo>() });
                return;
            }

            // Строго уважаем лимит getEntries() YG2 (20 запросов / 5 мин): отдаём кэш на 30 сек
            if (_lbCache.TryGetValue(leaderboardName, out CachedLeaderboard cached) &&
                cached.HasValue &&
                Time.realtimeSinceStartup - cached.FetchedAtRealtime < LeaderboardCacheTtlSeconds)
            {
                onLoaded?.Invoke(cached.Snapshot);
                return;
            }

            if (_lbInFlightCallbacks.TryGetValue(leaderboardName, out List<Action<LeaderboardSnapshot>> pending))
            {
                if (onLoaded != null) pending.Add(onLoaded);
                return;
            }

            var callbacks = new List<Action<LeaderboardSnapshot>>(4);
            if (onLoaded != null) callbacks.Add(onLoaded);
            _lbInFlightCallbacks[leaderboardName] = callbacks;

            void OnLoaded(LBData data)
            {
                string loadedName = ReadTechnoName(data);
                if (!string.IsNullOrEmpty(loadedName) &&
                    !string.Equals(loadedName, leaderboardName, StringComparison.Ordinal))
                {
                    return;
                }

                YG2.onGetLeaderboard -= OnLoaded;
                LeaderboardSnapshot snap = BuildLeaderboardSnapshot(data, topCount);

                _lbCache[leaderboardName] = new CachedLeaderboard
                {
                    Snapshot = snap,
                    FetchedAtRealtime = Time.realtimeSinceStartup,
                    HasValue = true
                };

                if (_lbInFlightCallbacks.TryGetValue(leaderboardName, out List<Action<LeaderboardSnapshot>> listeners))
                {
                    _lbInFlightCallbacks.Remove(leaderboardName);
                    for (int i = 0; i < listeners.Count; i++)
                    {
                        listeners[i]?.Invoke(snap);
                    }
                }
            }

            YG2.onGetLeaderboard += OnLoaded;
            YG2.GetLeaderboard(leaderboardName, topCount, 3);
        }

        private LeaderboardSnapshot BuildLeaderboardSnapshot(LBData data, int topCount)
        {
            LeaderboardSnapshot snap = new LeaderboardSnapshot();
            string localPlayerId = ReadPlayerIdSafe();
            string localEquippedTitle = YG2.saves != null ? YG2.saves.equippedTitleId : string.Empty;

            if (data != null && data.players != null)
            {
                int currentRank = data.currentPlayer != null ? data.currentPlayer.rank : 0;
                int currentScore = data.currentPlayer != null ? data.currentPlayer.score : 0;
                int len = Mathf.Min(topCount, data.players.Length);
                snap.TopPlayers = new LeaderboardEntryInfo[len];
                for (int i = 0; i < len; i++)
                {
                    LBPlayerData p = data.players[i];
                    string extra = ReadExtraData(p);
                    string uid = ReadUniqueId(p);
                    LeaderboardExtraDataHelper.TryParseTitleId(extra, out string parsedTitle);
                    bool isLocal =
                        (!string.IsNullOrEmpty(localPlayerId) && !string.IsNullOrEmpty(uid) && string.Equals(uid, localPlayerId, StringComparison.Ordinal)) ||
                        (currentRank > 0 && p.rank == currentRank && p.score == currentScore);

                    snap.TopPlayers[i] = new LeaderboardEntryInfo
                    {
                        Rank = p.rank,
                        PlayerName = string.IsNullOrEmpty(p.name) || p.name == "no data" ? "-" : p.name,
                        Score = p.score,
                        ExtraData = extra,
                        TitleId = isLocal ? localEquippedTitle : parsedTitle,
                        UniqueId = uid,
                        IsCurrentPlayer = isLocal
                    };
                }

                if (data.currentPlayer != null && data.currentPlayer.rank > 0)
                {
                    string curExtra = ReadCurrentPlayerExtraData(data.currentPlayer);
                    snap.HasCurrentPlayer = true;
                    snap.CurrentPlayer = new LeaderboardEntryInfo
                    {
                        Rank = data.currentPlayer.rank,
                        PlayerName = PlayerName,
                        Score = data.currentPlayer.score,
                        ExtraData = curExtra,
                        TitleId = localEquippedTitle,
                        UniqueId = localPlayerId,
                        IsCurrentPlayer = true
                    };
                }
            }
            else
            {
                snap.TopPlayers = Array.Empty<LeaderboardEntryInfo>();
            }

            return snap;
        }

        private static string ReadExtraData(LBPlayerData p)
        {
            if (p == null) return string.Empty;
            if (LbPlayerExtraDataField != null) return LbPlayerExtraDataField.GetValue(p) as string ?? string.Empty;
            if (LbPlayerExtraDataProp != null) return LbPlayerExtraDataProp.GetValue(p) as string ?? string.Empty;
            return string.Empty;
        }

        private static string ReadUniqueId(LBPlayerData p)
        {
            if (p == null) return string.Empty;
            if (LbPlayerUniqueIdField != null) return LbPlayerUniqueIdField.GetValue(p) as string ?? string.Empty;
            if (LbPlayerUniqueIdProp != null) return LbPlayerUniqueIdProp.GetValue(p) as string ?? string.Empty;
            return string.Empty;
        }

        private static string ReadTechnoName(LBData data)
        {
            if (data == null) return string.Empty;
            if (LbDataTechnoNameField != null) return LbDataTechnoNameField.GetValue(data) as string ?? string.Empty;
            if (LbDataTechnoNameProp != null) return LbDataTechnoNameProp.GetValue(data) as string ?? string.Empty;
            return string.Empty;
        }

        private static string ReadCurrentPlayerExtraData(object p)
        {
            if (p == null) return string.Empty;
            if (!_lbCurrentExtraResolved)
            {
                _lbCurrentExtraResolved = true;
                Type t = p.GetType();
                _lbCurrentExtraField = t.GetField("extraData", BindingFlags.Public | BindingFlags.Instance);
                _lbCurrentExtraProp = t.GetProperty("extraData", BindingFlags.Public | BindingFlags.Instance);
            }
            if (_lbCurrentExtraField != null) return _lbCurrentExtraField.GetValue(p) as string ?? string.Empty;
            if (_lbCurrentExtraProp != null) return _lbCurrentExtraProp.GetValue(p) as string ?? string.Empty;
            return string.Empty;
        }

        private static string ReadPlayerIdSafe()
        {
            if (YG2.player == null) return string.Empty;
            if (!_playerIdResolved)
            {
                _playerIdResolved = true;
                Type t = YG2.player.GetType();
                _playerIdField = t.GetField("id", BindingFlags.Public | BindingFlags.Instance);
                _playerIdProp = t.GetProperty("id", BindingFlags.Public | BindingFlags.Instance);
            }
            if (_playerIdField != null) return _playerIdField.GetValue(YG2.player) as string ?? string.Empty;
            if (_playerIdProp != null) return _playerIdProp.GetValue(YG2.player) as string ?? string.Empty;
            return string.Empty;
        }

        public string GetSdkLanguageCode()
        {
            if (YG2.envir != null && !string.IsNullOrEmpty(YG2.envir.language)) return YG2.envir.language;
            if (!string.IsNullOrEmpty(YG2.lang)) return YG2.lang;
            return "ru";
        }
    }
}
