using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Platform
{
    public struct CatalogProductInfo
    {
        public string Id;
        public string Title;
        public string Description;
        public string PriceText;
        public string FullPriceText;
        public string CurrencyCode;
        public string CurrencyImageUrl;
        public bool IsConsumable;
        public bool IsAvailableInConsole;
        public bool IsPurchased;
    }

    public struct LeaderboardEntryInfo
    {
        public int Rank;
        public string PlayerName;
        public int Score;
        public string ExtraData;
        public string TitleId;
        public string FrameId;
        public LeaderboardBuildData Build;
        public string UniqueId;
        public bool IsCurrentPlayer;
    }

    public struct LeaderboardSnapshot
    {
        public LeaderboardEntryInfo[] TopPlayers;
        public LeaderboardEntryInfo CurrentPlayer;
        public bool HasCurrentPlayer;
    }

    /// <summary>
    /// Единый интерфейс платформенных сервисов (SDK Яндекс Игр / Редактор).
    /// Изолирует весь остальной код от прямых вызовов PluginYourGames (YG2).
    /// </summary>
    public interface IPlatformService
    {
        bool IsInitialized { get; }
        bool IsMobile { get; }
        bool IsTV { get; }
        bool IsAuthorized { get; }
        bool IsAdShowing { get; }
        bool HasFocus { get; }
        bool IsSdkPaused { get; }
        string PlayerName { get; }

        void Initialize(Action onReady);
        void NotifyGameReady();

        /// <summary>Централизованный контроль GameplayAPI (1.19.3).</summary>
        void SetGameplayState(bool activeGameplay, bool hasBlockingModal);

        /// <summary>Реклама Interstitial строго в логических паузах (п. 4.4).</summary>
        void ShowInterstitialAtLogicalPause(Action onClosed = null);

        /// <summary>Добровольное видео с вознаграждением (п. 4.5).</summary>
        void ShowRewarded(string placementId, Action onRewarded, Action onClosed = null);

        /// <summary>Магазин инапов за валюту Ян (пп. 1.13.1–1.13.6).</summary>
        void RefreshCatalogAndConsumePending(Action<IReadOnlyList<CatalogProductInfo>> onUpdated, Action<string> onGrantPurchaseReward);
        IReadOnlyList<CatalogProductInfo> GetActiveCatalog();
        void BuyProduct(string productId, Action<string> onSuccess, Action<string> onFailed);
        void LoadCurrencySprite(string url, Action<Sprite> onLoaded);

        /// <summary>Облачные и локальные сохранения (пп. 1.9, 1.11, 1.13.3).</summary>
        void SaveProgress(bool immediateCloud);

        /// <summary>Авторизация и Лидерборд (пп. 1.2.1, 1.2.2).</summary>
        void OpenAuthDialog();
        void SubmitLeaderboardScore(string leaderboardName, int score);
        void SubmitLeaderboardScore(string leaderboardName, int score, string extraData);
        void FetchLeaderboard(string leaderboardName, Action<LeaderboardSnapshot> onLoaded, int topCount = 10);

        /// <summary>Язык из SDK (п. 2.14).</summary>
        string GetSdkLanguageCode();
    }
}
