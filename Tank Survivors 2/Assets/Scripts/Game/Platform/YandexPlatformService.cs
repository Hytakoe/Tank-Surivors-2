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
        public const string MainLeaderboardName = LeaderboardExtraDataHelper.MainLeaderboardName;

        private const float CloudSaveThrottleSeconds = 5f;
        private const float LeaderboardCacheTtlSeconds = 30f;
        private const float LeaderboardRequestTimeoutSeconds = 15f;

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
        private readonly Dictionary<string, float> _lbInFlightStartedAt = new Dictionary<string, float>(2);
        private readonly HashSet<string> _inFlightConsumeTokens = new HashSet<string>(StringComparer.Ordinal);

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
        // Оверлеи платформы держим отдельно от боевых модалок, чтобы их закрытие не затирало/не залипало _hasBlockingModal.
        private bool _isPurchaseOverlayOpen;
        private bool _isRewardedOverlayOpen;
        private float _lastCloudSaveTime = -100f;
        private bool _dirtyPendingCloudSave;
        private bool _lastObservedAuth;
        private bool _hasObservedAuth;
        private string _lastSubmittedLeaderboardName = string.Empty;
        private string _lastSubmittedExtraData = string.Empty;
        private int _lastSubmittedScore;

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
            YG2.onGetPayments -= HandleSdkPaymentsUpdated;
            YG2.onGetPayments += HandleSdkPaymentsUpdated;

            YG2.onPurchaseSuccess -= HandlePurchaseSuccess;
            YG2.onPurchaseSuccess += HandlePurchaseSuccess;

            YG2.onPurchaseFailed -= HandlePurchaseFailed;
            YG2.onPurchaseFailed += HandlePurchaseFailed;

            YG2.onPurchaseReceived -= HandlePurchaseReceived;
            YG2.onPurchaseReceived += HandlePurchaseReceived;

            YG2.onGetPendingPurchases -= HandleGetPendingPurchases;
            YG2.onGetPendingPurchases += HandleGetPendingPurchases;

            YG2.onGetPendingPurchasesFailed -= HandleGetPendingPurchasesFailed;
            YG2.onGetPendingPurchasesFailed += HandleGetPendingPurchasesFailed;

            YG2.onPurchaseConsumed -= HandlePurchaseConsumed;
            YG2.onPurchaseConsumed += HandlePurchaseConsumed;

            YG2.onPurchaseConsumeFailed -= HandlePurchaseConsumeFailed;
            YG2.onPurchaseConsumeFailed += HandlePurchaseConsumeFailed;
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
            YG2.onGetPayments -= HandleSdkPaymentsUpdated;
            YG2.onPurchaseSuccess -= HandlePurchaseSuccess;
            YG2.onPurchaseFailed -= HandlePurchaseFailed;
            YG2.onPurchaseReceived -= HandlePurchaseReceived;
            YG2.onGetPendingPurchases -= HandleGetPendingPurchases;
            YG2.onGetPendingPurchasesFailed -= HandleGetPendingPurchasesFailed;
            YG2.onPurchaseConsumed -= HandlePurchaseConsumed;
            YG2.onPurchaseConsumeFailed -= HandlePurchaseConsumeFailed;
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
            if (YG2.saves.selectedLeaderboardFrameId == null) YG2.saves.selectedLeaderboardFrameId = string.Empty;
            if (YG2.saves.lastTestDriveAdUtcDate == null) YG2.saves.lastTestDriveAdUtcDate = string.Empty;
            if (YG2.saves.testDriveAdClaimsToday < 0) YG2.saves.testDriveAdClaimsToday = 0;
            if (YG2.saves.runsCompleted < 0) YG2.saves.runsCompleted = 0;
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
            bool shouldPlay = _isGameplayLogicalActive && !_hasBlockingModal && !_isPurchaseOverlayOpen && !_isRewardedOverlayOpen
                && !YG2.nowAdsShow && _hasFocus && !_isSdkPaused;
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
            if (_isGameplayLogicalActive && !_hasBlockingModal && !_isPurchaseOverlayOpen && !_isRewardedOverlayOpen && !YG2.nowAdsShow)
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
            _isRewardedOverlayOpen = false;
            StartCoroutine(RestoreStateNextFrameAfterAd());
        }

        private void HandleErrorAnyAd()
        {
            _isRewardedOverlayOpen = false;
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

            bool shouldPauseTime = _hasBlockingModal || _isPurchaseOverlayOpen || _isRewardedOverlayOpen
                || _isSdkPaused || YG2.nowAdsShow || !_hasFocus;
            Time.timeScale = shouldPauseTime ? 0f : 1f;

            OnAudioOrPauseStateChanged?.Invoke();
        }

        public void RefreshAudioSettings()
        {
            ApplyAudioAndTimeScale();
        }

        public void ShowInterstitialAtLogicalPause(Action onClosed = null)
        {
            if (YG2.saves != null && YG2.saves.hasNoAds)
            {
                onClosed?.Invoke();
                return;
            }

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
            _isRewardedOverlayOpen = true;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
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
            _isRewardedOverlayOpen = false;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
            cb?.Invoke();
        }

        public void RefreshCatalogAndConsumePending(Action<IReadOnlyList<CatalogProductInfo>> onUpdated, Action<string> onGrantPurchaseReward)
        {
            _onCatalogUpdated = onUpdated;
            _onGrantPurchaseReward = onGrantPurchaseReward;

            if (IsTV)
            {
                _activeCatalog.Clear();
                // п. 1.6.3.4: на ТВ инап-покупки запрещены и полностью скрываются
                _onCatalogUpdated?.Invoke(_activeCatalog);
                return;
            }

            RebuildActiveCatalogFromSdk();

#if Payments_yg
            // Безопасное авто-потребление незавершённых покупок (если AutoConsume включён — придут в onPurchaseSuccess,
            // если выключен — через GetPendingPurchases / onPurchaseReceived с проверкой токена).
            // Не вызываем _onGrantPurchaseReward вручную перед ConsumePurchases(true), чтобы исключить двойную выдачу.
            // Ровно один путь восстановления, иначе расходуемые паки могли выдаваться дважды.
            if (YG2.infoYG != null && YG2.infoYG.Payments != null && YG2.infoYG.Payments.AutoConsume)
            {
                YG2.ConsumePurchases(true);
            }
            else
            {
                YG2.GetPendingPurchases();
            }
#else
#if UNITY_EDITOR
            Debug.Log("[YandexPlatformService] Payments module (Payments_yg) not imported yet. Editor preview catalog active.");
#endif
#endif
            _onCatalogUpdated?.Invoke(_activeCatalog);
        }

        private void RebuildActiveCatalogFromSdk()
        {
            _activeCatalog.Clear();
            if (IsTV) return;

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
                        FullPriceText = p.price,
                        CurrencyCode = p.priceCurrencyCode,
                        CurrencyImageUrl = p.currencyImageURL,
                        IsConsumable = true,
                        IsAvailableInConsole = true,
                        IsPurchased = !p.consumed
                    });
                }
            }
#endif
        }

        public IReadOnlyList<CatalogProductInfo> GetActiveCatalog() => _activeCatalog;

        public void BuyProduct(string productId, Action<string> onSuccess, Action<string> onFailed)
        {
            if (IsTV || string.IsNullOrEmpty(productId))
            {
                onFailed?.Invoke(productId);
                return;
            }

            _pendingBuySuccess = onSuccess;
            _pendingBuyFailed = onFailed;

#if Payments_yg
            _isPurchaseOverlayOpen = true;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
            YG2.BuyPayments(productId);
#else
            _pendingBuySuccess = null;
            _pendingBuyFailed = null;
            onFailed?.Invoke(productId);
#endif
        }

#if Payments_yg
        private void HandleSdkPaymentsUpdated()
        {
            RebuildActiveCatalogFromSdk();
            _onCatalogUpdated?.Invoke(_activeCatalog);
        }

        private void HandlePurchaseSuccess(string productId)
        {
            _onGrantPurchaseReward?.Invoke(productId);
            // Передаём false, чтобы не вызывать повторно onPurchaseSuccess и не дублировать выдачу
            YG2.ConsumePurchases(false);
            SaveProgress(true);

            Action<string> cb = _pendingBuySuccess;
            _pendingBuySuccess = null;
            _pendingBuyFailed = null;
            _isPurchaseOverlayOpen = false;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
            cb?.Invoke(productId);
        }

        private void HandlePurchaseFailed(string productId)
        {
            Action<string> cb = _pendingBuyFailed;
            _pendingBuySuccess = null;
            _pendingBuyFailed = null;
            _isPurchaseOverlayOpen = false;
            ApplyAudioAndTimeScale();
            EvaluateGameplayMarkup();
            cb?.Invoke(productId ?? string.Empty);
        }

        private void HandlePurchaseReceived(YG.Utils.Pay.PaymentTransaction tx)
        {
            if (tx == null || string.IsNullOrEmpty(tx.productID)) return;
            ProcessPendingTransaction(tx, notifyPendingBuyCallback: true);
        }

        private void HandleGetPendingPurchases(YG.Utils.Pay.PaymentTransaction[] txs)
        {
            if (txs == null || txs.Length == 0) return;
            for (int i = 0; i < txs.Length; i++)
            {
                var tx = txs[i];
                if (tx == null || string.IsNullOrEmpty(tx.productID)) continue;
                ProcessPendingTransaction(tx, notifyPendingBuyCallback: false);
            }
        }

        private void HandleGetPendingPurchasesFailed(string error)
        {
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogWarning($"[YandexPlatformService] GetPendingPurchases failed: {error}");
            }
        }

        private void ProcessPendingTransaction(YG.Utils.Pay.PaymentTransaction tx, bool notifyPendingBuyCallback)
        {
            EnsureSaveCollectionsInitialized();
            bool hasToken = !string.IsNullOrEmpty(tx.purchaseToken);
            bool alreadyProcessed = hasToken && YG2.saves.processedPurchaseTokens.Contains(tx.purchaseToken);

            if (!alreadyProcessed)
            {
                _onGrantPurchaseReward?.Invoke(tx.productID);
                if (hasToken)
                {
                    YG2.saves.processedPurchaseTokens.Add(tx.purchaseToken);
                    if (YG2.saves.processedPurchaseTokens.Count > 200)
                    {
                        YG2.saves.processedPurchaseTokens.RemoveAt(0);
                    }
                }
                SaveProgress(true);
            }

            if (hasToken && _inFlightConsumeTokens.Add(tx.purchaseToken))
            {
                YG2.ConsumePurchaseByToken(tx.purchaseToken);
            }

            if (notifyPendingBuyCallback)
            {
                Action<string> cb = _pendingBuySuccess;
                _pendingBuySuccess = null;
                _pendingBuyFailed = null;
                _isPurchaseOverlayOpen = false;
                ApplyAudioAndTimeScale();
                EvaluateGameplayMarkup();
                cb?.Invoke(tx.productID);
            }
        }

        private void HandlePurchaseConsumed(string purchaseToken)
        {
            if (!string.IsNullOrEmpty(purchaseToken))
                _inFlightConsumeTokens.Remove(purchaseToken);
        }

        private void HandlePurchaseConsumeFailed(string purchaseToken)
        {
            if (!string.IsNullOrEmpty(purchaseToken))
                _inFlightConsumeTokens.Remove(purchaseToken);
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
            if (string.IsNullOrEmpty(leaderboardName) || score <= 0) return;

            _lastSubmittedLeaderboardName = leaderboardName;
            _lastSubmittedExtraData = extraData ?? string.Empty;
            _lastSubmittedScore = score;

            // Обновляем локальную запись в кэше без сброса кэша и без лишних запросов getEntries()
            if (_lbCache.TryGetValue(leaderboardName, out CachedLeaderboard cached) && cached.HasValue)
            {
                LeaderboardExtraDataHelper.TryParse(_lastSubmittedExtraData, out LeaderboardBuildData submittedBuild);
                string liveTitle = YG2.saves != null ? YG2.saves.equippedTitleId : submittedBuild.TitleId;
                string liveFrame = YG2.saves != null ? YG2.saves.selectedLeaderboardFrameId : submittedBuild.FrameId;
                submittedBuild.TitleId = liveTitle;
                submittedBuild.FrameId = liveFrame;

                if (cached.HasValue && cached.Snapshot.HasCurrentPlayer)
                {
                    var cur = cached.Snapshot.CurrentPlayer;
                    if (score >= cur.Score) cur.Score = score;
                    cur.ExtraData = _lastSubmittedExtraData;
                    cur.TitleId = liveTitle;
                    cur.FrameId = liveFrame;
                    cur.Build = submittedBuild;
                    cached.Snapshot.CurrentPlayer = cur;
                }

                if (cached.Snapshot.TopPlayers != null)
                {
                    for (int i = 0; i < cached.Snapshot.TopPlayers.Length; i++)
                    {
                        if (!cached.Snapshot.TopPlayers[i].IsCurrentPlayer) continue;
                        var entry = cached.Snapshot.TopPlayers[i];
                        if (score >= entry.Score) entry.Score = score;
                        entry.ExtraData = _lastSubmittedExtraData;
                        entry.TitleId = liveTitle;
                        entry.FrameId = liveFrame;
                        entry.Build = submittedBuild;
                        cached.Snapshot.TopPlayers[i] = entry;
                    }
                }

                _lbCache[leaderboardName] = cached;
            }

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
                bool timedOut = _lbInFlightStartedAt.TryGetValue(leaderboardName, out float startedAt) &&
                                Time.realtimeSinceStartup - startedAt > LeaderboardRequestTimeoutSeconds;
                if (!timedOut)
                {
                    if (onLoaded != null) pending.Add(onLoaded);
                    return;
                }
                _lbInFlightCallbacks.Remove(leaderboardName);
                _lbInFlightStartedAt.Remove(leaderboardName);
            }

            var callbacks = new List<Action<LeaderboardSnapshot>>(4);
            if (onLoaded != null) callbacks.Add(onLoaded);
            _lbInFlightCallbacks[leaderboardName] = callbacks;
            _lbInFlightStartedAt[leaderboardName] = Time.realtimeSinceStartup;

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

                _lbInFlightStartedAt.Remove(leaderboardName);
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
            string rawLocalFrame = YG2.saves != null ? YG2.saves.selectedLeaderboardFrameId : string.Empty;
            var skinsRef = Game.Core.RunSessionController.Instance != null ? Game.Core.RunSessionController.Instance.Skins : null;
            bool hasLocalPassFrame = Game.Meta.CommanderPassService.HasUnlockedPassFrameInSaves();
            string localSelectedFrame = skinsRef != null
                ? skinsRef.GetEffectiveLeaderboardFrameId(rawLocalFrame, hasLocalPassFrame)
                : (!string.IsNullOrEmpty(rawLocalFrame) ? rawLocalFrame : (hasLocalPassFrame ? Game.Meta.CommanderPassService.CommanderPassFrameId : string.Empty));

            if (data != null && data.players != null)
            {
                int currentRank = data.currentPlayer != null ? data.currentPlayer.rank : 0;
                int currentScore = data.currentPlayer != null ? data.currentPlayer.score : 0;
                int maxLen = Mathf.Min(topCount, data.players.Length);
                var filtered = new List<LeaderboardEntryInfo>(maxLen);
                for (int i = 0; i < maxLen; i++)
                {
                    LBPlayerData p = data.players[i];
                    if (p == null) continue;
                    // Пропускаем заглушку YGInsides.NoLBData для пустой таблицы
                    bool isDummyNoData = (string.IsNullOrEmpty(p.name) || p.name == "no data") && p.rank <= 0 && p.score <= 0;
                    if (isDummyNoData) continue;

                    string extra = ReadExtraData(p);
                    string uid = ReadUniqueId(p);
                    LeaderboardExtraDataHelper.TryParse(extra, out LeaderboardBuildData parsedBuild);
                    bool isLocal =
                        (!string.IsNullOrEmpty(localPlayerId) && !string.IsNullOrEmpty(uid) && string.Equals(uid, localPlayerId, StringComparison.Ordinal)) ||
                        (currentRank > 0 && p.rank == currentRank && p.score == currentScore);

                    filtered.Add(new LeaderboardEntryInfo
                    {
                        Rank = p.rank,
                        PlayerName = string.IsNullOrEmpty(p.name) || p.name == "no data" ? "-" : p.name,
                        Score = p.score,
                        ExtraData = extra,
                        TitleId = isLocal ? localEquippedTitle : parsedBuild.TitleId,
                        FrameId = isLocal ? localSelectedFrame : parsedBuild.FrameId,
                        Build = parsedBuild,
                        UniqueId = uid,
                        IsCurrentPlayer = isLocal
                    });
                }
                snap.TopPlayers = filtered.Count > 0 ? filtered.ToArray() : Array.Empty<LeaderboardEntryInfo>();

                if (data.currentPlayer != null && data.currentPlayer.rank > 0)
                {
                    string curExtra = ReadCurrentPlayerExtraData(data.currentPlayer);
                    LeaderboardExtraDataHelper.TryParse(curExtra, out LeaderboardBuildData curParsedBuild);
                    snap.HasCurrentPlayer = true;
                    snap.CurrentPlayer = new LeaderboardEntryInfo
                    {
                        Rank = data.currentPlayer.rank,
                        PlayerName = PlayerName,
                        Score = data.currentPlayer.score,
                        ExtraData = curExtra,
                        TitleId = localEquippedTitle,
                        FrameId = localSelectedFrame,
                        Build = curParsedBuild,
                        UniqueId = localPlayerId,
                        IsCurrentPlayer = true
                    };
                }
            }
            else
            {
                snap.TopPlayers = Array.Empty<LeaderboardEntryInfo>();
            }

#if UNITY_EDITOR
            InjectEditorMockLeaderboardIfEmpty(ref snap, localEquippedTitle, localSelectedFrame);
#endif

            return snap;
        }

#if UNITY_EDITOR
        private void InjectEditorMockLeaderboardIfEmpty(ref LeaderboardSnapshot snap, string localTitle, string localFrame)
        {
            // В редакторе без реальных extraData v2 добавляем 3 тестовые записи (2 v2 + 1 legacy v1)
            bool hasAnyV2 = false;
            if (snap.TopPlayers != null)
            {
                for (int i = 0; i < snap.TopPlayers.Length; i++)
                {
                    if (snap.TopPlayers[i].Build.HasBuild)
                    {
                        hasAnyV2 = true;
                        break;
                    }
                }
            }
            if (hasAnyV2) return;

            var catalog = Game.Core.RunSessionController.Instance != null ? Game.Core.RunSessionController.Instance.Catalog : null;
            if (catalog == null) return;

            var walkerHull = FindMockHull(catalog, Game.Data.HullLocomotionType.Walker, Game.Data.Rarity.Legendary);
            var hoverHull = FindMockHull(catalog, Game.Data.HullLocomotionType.Hover, Game.Data.Rarity.Mythic);
            var tacticalTurret = FindMockTurret(catalog, true, Game.Data.Rarity.Epic);
            var stdTurret = FindMockTurret(catalog, false, Game.Data.Rarity.Legendary);
            var laserWeapon = FindMockWeapon(catalog, Game.Data.PartBranch.Laser, Game.Data.Rarity.Mythic);
            var rocketWeapon = FindMockWeapon(catalog, Game.Data.PartBranch.Rocket, Game.Data.Rarity.Legendary);

            string voltaId = FindMockDroneId(catalog, Game.Data.DroneType.Storm, "volta");
            string kiraId = FindMockDroneId(catalog, Game.Data.DroneType.Flamer, "kira");
            string architectFrame = FindMockSecretSkinId(catalog, "architect", 0);
            string ruslanFrame = FindMockSecretSkinId(catalog, "ruslan", 1);
            string customSkinId = FindMockCustomSkinId(catalog);

            var mock1Build = new LeaderboardBuildData
            {
                Version = LeaderboardExtraDataHelper.CurrentVersion,
                HasBuild = true,
                TitleId = "title_titan_slayer",
                FrameId = architectFrame,
                SkinId = !string.IsNullOrEmpty(architectFrame) ? architectFrame : "skin_default",
                CustomColorHex = string.Empty,
                DroneId = voltaId,
                HullId = walkerHull != null ? walkerHull.partId : string.Empty,
                HullRarity = walkerHull != null ? (int)walkerHull.rarity : (int)Game.Data.Rarity.Legendary,
                TurretId = tacticalTurret != null ? tacticalTurret.partId : string.Empty,
                TurretRarity = tacticalTurret != null ? (int)tacticalTurret.rarity : (int)Game.Data.Rarity.Epic,
                WeaponId = laserWeapon != null ? laserWeapon.partId : string.Empty,
                WeaponRarity = laserWeapon != null ? (int)laserWeapon.rarity : (int)Game.Data.Rarity.Mythic
            };
            string mock1Extra = LeaderboardExtraDataHelper.Encode(in mock1Build);

            var mock2Build = new LeaderboardBuildData
            {
                Version = LeaderboardExtraDataHelper.CurrentVersion,
                HasBuild = true,
                TitleId = "title_veteran",
                FrameId = ruslanFrame,
                SkinId = !string.IsNullOrEmpty(customSkinId) ? customSkinId : (!string.IsNullOrEmpty(ruslanFrame) ? ruslanFrame : "skin_default"),
                CustomColorHex = !string.IsNullOrEmpty(customSkinId) ? "FF44AA" : string.Empty,
                DroneId = kiraId,
                HullId = hoverHull != null ? hoverHull.partId : string.Empty,
                HullRarity = hoverHull != null ? (int)hoverHull.rarity : (int)Game.Data.Rarity.Mythic,
                TurretId = stdTurret != null ? stdTurret.partId : string.Empty,
                TurretRarity = stdTurret != null ? (int)stdTurret.rarity : (int)Game.Data.Rarity.Legendary,
                WeaponId = rocketWeapon != null ? rocketWeapon.partId : string.Empty,
                WeaponRarity = rocketWeapon != null ? (int)rocketWeapon.rarity : (int)Game.Data.Rarity.Legendary
            };
            string mock2Extra = LeaderboardExtraDataHelper.Encode(in mock2Build);

            string mock3LegacyExtra = LeaderboardExtraDataHelper.Encode("title_recruit");
            LeaderboardExtraDataHelper.TryParse(mock3LegacyExtra, out LeaderboardBuildData mock3Parsed);

            var list = new List<LeaderboardEntryInfo>(6);
            list.Add(new LeaderboardEntryInfo
            {
                Rank = 1,
                PlayerName = "Architect_Mock",
                Score = 48520,
                ExtraData = mock1Extra,
                TitleId = mock1Build.TitleId,
                FrameId = mock1Build.FrameId,
                Build = mock1Build,
                UniqueId = "mock_v2_architect",
                IsCurrentPlayer = false
            });
            list.Add(new LeaderboardEntryInfo
            {
                Rank = 2,
                PlayerName = "HoverAce_Mock",
                Score = 36140,
                ExtraData = mock2Extra,
                TitleId = mock2Build.TitleId,
                FrameId = mock2Build.FrameId,
                Build = mock2Build,
                UniqueId = "mock_v2_hover",
                IsCurrentPlayer = false
            });
            list.Add(new LeaderboardEntryInfo
            {
                Rank = 3,
                PlayerName = "LegacyTank_v1",
                Score = 19400,
                ExtraData = mock3LegacyExtra,
                TitleId = mock3Parsed.TitleId,
                FrameId = string.Empty,
                Build = mock3Parsed,
                UniqueId = "mock_v1_legacy",
                IsCurrentPlayer = false
            });

            int localBest = YG2.saves != null ? YG2.saves.bestScore : 0;
            if (localBest > 0 || snap.HasCurrentPlayer)
            {
                int score = snap.HasCurrentPlayer ? Mathf.Max(localBest, snap.CurrentPlayer.Score) : localBest;
                bool hasSubmittedBuild = !string.IsNullOrEmpty(_lastSubmittedExtraData) &&
                                         LeaderboardExtraDataHelper.TryParse(_lastSubmittedExtraData, out LeaderboardBuildData submittedBuild) &&
                                         submittedBuild.HasBuild;
                LeaderboardBuildData localBuild;
                string localExtra;

                if (hasSubmittedBuild)
                {
                    LeaderboardExtraDataHelper.TryParse(_lastSubmittedExtraData, out localBuild);
                    localBuild.TitleId = localTitle;
                    localBuild.FrameId = localFrame;
                    localExtra = _lastSubmittedExtraData;
                    if (_lastSubmittedScore > score) score = _lastSubmittedScore;
                }
                else
                {
                    localBuild = new LeaderboardBuildData
                    {
                        Version = LeaderboardExtraDataHelper.CurrentVersion,
                        HasBuild = catalog.defaultHull != null || catalog.defaultTurret != null || catalog.defaultWeapon != null,
                        TitleId = localTitle,
                        FrameId = localFrame,
                        SkinId = YG2.saves != null ? YG2.saves.equippedSkinId : "skin_default",
                        CustomColorHex = YG2.saves != null ? LeaderboardExtraDataHelper.NormalizeHexColor(YG2.saves.customSkinColorHex) : string.Empty,
                        DroneId = YG2.saves != null ? YG2.saves.equippedDroneId : string.Empty,
                        HullId = YG2.saves != null && !string.IsNullOrEmpty(YG2.saves.equippedHullId)
                            ? YG2.saves.equippedHullId
                            : (catalog.defaultHull != null ? catalog.defaultHull.partId : string.Empty),
                        HullRarity = 0,
                        TurretId = catalog.defaultTurret != null ? catalog.defaultTurret.partId : string.Empty,
                        TurretRarity = 0,
                        WeaponId = catalog.defaultWeapon != null ? catalog.defaultWeapon.partId : string.Empty,
                        WeaponRarity = 0
                    };
                    localExtra = LeaderboardExtraDataHelper.Encode(in localBuild);
                }

                var localEntry = new LeaderboardEntryInfo
                {
                    Rank = 4,
                    PlayerName = string.IsNullOrEmpty(PlayerName) ? "You" : PlayerName,
                    Score = score,
                    ExtraData = localExtra,
                    TitleId = localTitle,
                    FrameId = localFrame,
                    Build = localBuild,
                    UniqueId = "mock_local_player",
                    IsCurrentPlayer = true
                };
                list.Add(localEntry);
                snap.HasCurrentPlayer = true;
                snap.CurrentPlayer = localEntry;
            }

            if (snap.TopPlayers != null)
            {
                for (int i = 0; i < snap.TopPlayers.Length; i++)
                {
                    if (snap.TopPlayers[i].IsCurrentPlayer && list.Count > 3) continue;
                    var existing = snap.TopPlayers[i];
                    existing.Rank = list.Count + 1;
                    list.Add(existing);
                }
            }

            list.Sort((a, b) => b.Score.CompareTo(a.Score));
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                item.Rank = i + 1;
                list[i] = item;
                if (item.IsCurrentPlayer)
                {
                    snap.HasCurrentPlayer = true;
                    snap.CurrentPlayer = item;
                }
            }
            snap.TopPlayers = list.ToArray();
        }

        private static Game.Data.TankHullData FindMockHull(Game.Data.GameCatalogDatabase catalog, Game.Data.HullLocomotionType loco, Game.Data.Rarity preferredRarity)
        {
            if (catalog.hulls == null) return catalog.defaultHull;
            Game.Data.TankHullData fallback = null;
            for (int i = 0; i < catalog.hulls.Count; i++)
            {
                var h = catalog.hulls[i];
                if (h == null || h.locomotionType != loco) continue;
                if (h.rarity == preferredRarity) return h;
                if (fallback == null || h.rarity > fallback.rarity) fallback = h;
            }
            return fallback != null ? fallback : catalog.defaultHull;
        }

        private static Game.Data.TankTurretData FindMockTurret(Game.Data.GameCatalogDatabase catalog, bool tactical, Game.Data.Rarity preferredRarity)
        {
            if (catalog.turrets == null) return catalog.defaultTurret;
            Game.Data.TankTurretData fallback = null;
            for (int i = 0; i < catalog.turrets.Count; i++)
            {
                var t = catalog.turrets[i];
                if (t == null) continue;
                bool isTactical = t.tacticalBehavior != Game.Data.TacticalTurretBehavior.None || t.branch == Game.Data.PartBranch.TacticalTurret;
                if (isTactical != tactical) continue;
                if (t.rarity == preferredRarity) return t;
                if (fallback == null || t.rarity > fallback.rarity) fallback = t;
            }
            return fallback != null ? fallback : catalog.defaultTurret;
        }

        private static Game.Data.TankWeaponData FindMockWeapon(Game.Data.GameCatalogDatabase catalog, Game.Data.PartBranch branch, Game.Data.Rarity preferredRarity)
        {
            if (catalog.weapons == null) return catalog.defaultWeapon;
            Game.Data.TankWeaponData fallback = null;
            for (int i = 0; i < catalog.weapons.Count; i++)
            {
                var w = catalog.weapons[i];
                if (w == null || w.branch != branch) continue;
                if (w.rarity == preferredRarity) return w;
                if (fallback == null || w.rarity > fallback.rarity) fallback = w;
            }
            return fallback != null ? fallback : catalog.defaultWeapon;
        }

        private static string FindMockDroneId(Game.Data.GameCatalogDatabase catalog, Game.Data.DroneType type, string nameHint)
        {
            if (catalog.drones == null) return string.Empty;
            for (int i = 0; i < catalog.drones.Count; i++)
            {
                var d = catalog.drones[i];
                if (d == null) continue;
                if (!string.IsNullOrEmpty(d.id) && d.id.IndexOf(nameHint, StringComparison.OrdinalIgnoreCase) >= 0)
                    return d.id;
            }
            for (int i = 0; i < catalog.drones.Count; i++)
            {
                var d = catalog.drones[i];
                if (d != null && d.droneType == type) return d.id;
            }
            return string.Empty;
        }

        private static string FindMockSecretSkinId(Game.Data.GameCatalogDatabase catalog, string nameHint, int fallbackIndex)
        {
            if (catalog.skins == null) return string.Empty;
            int secretCounter = 0;
            string indexedFallback = string.Empty;
            for (int i = 0; i < catalog.skins.Count; i++)
            {
                var s = catalog.skins[i];
                if (s == null || s.unlockType != Game.Data.SkinUnlockType.SecretCode) continue;
                if (!string.IsNullOrEmpty(s.skinId) && s.skinId.IndexOf(nameHint, StringComparison.OrdinalIgnoreCase) >= 0)
                    return s.skinId;
                if (secretCounter == fallbackIndex) indexedFallback = s.skinId;
                secretCounter++;
            }
            return indexedFallback;
        }

        private static string FindMockCustomSkinId(Game.Data.GameCatalogDatabase catalog)
        {
            if (catalog.skins == null) return string.Empty;
            for (int i = 0; i < catalog.skins.Count; i++)
            {
                var s = catalog.skins[i];
                if (s != null && s.isCustomColor) return s.skinId;
            }
            return string.Empty;
        }
#endif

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
