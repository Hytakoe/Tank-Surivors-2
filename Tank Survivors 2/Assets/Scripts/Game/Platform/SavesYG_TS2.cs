using System;
using System.Collections.Generic;

namespace YG
{
    [Serializable]
    public class DroneProgressEntry
    {
        public string id = "";
        public bool unlocked = false;
        public int level = 1;
        public int masteryLevel = 0;
    }

    [Serializable]
    public class SkillTreeNodeProgress
    {
        public string partId = "";
        public bool unlocked = false;
        public int rarityBoostLevel = 0;
    }

    /// <summary>
    /// Расширение облачных и локальных сохранений YG2 для Tank Survivors 2.
    /// </summary>
    public partial class SavesYG
    {
        public int schemaVersion = 1;

        // Мета-прогрессия Ангара
        public long scrapBalance = 0;
        public int droneShards = 0;
        public List<string> metaUpgradeIds = new List<string>();
        public List<int> metaUpgradeLevels = new List<int>();
        public List<string> unlockedPartArchetypes = new List<string>();
        public string equippedHullId = "";

        // Ежедневные награды (7-дневный накопительный цикл, UTC)
        public int dailyRewardTotalClaims = 0;
        public string lastDailyRewardUtcDate = "";
        public bool hasDailyUniqueDroneReward = false;

        // Синтезатор Осколков за Лом (дневной лимит по UTC)
        public string lastShardSynthesisUtcDate = "";
        public int shardSynthesisClaimsToday = 0;

        // Бесплатный ящик снабжения за RV (дневной лимит по UTC)
        public string lastFreeSupplyAdUtcDate = "";
        public int freeSupplyAdClaimsToday = 0;

        // Бесплатные Осколки за RV (общий дневной лимит по UTC: 2/сутки)
        public string lastFreeShardsAdUtcDate = "";
        public int freeShardsAdClaimsToday = 0;

        // Тест-драйв перед боем за RV (дневной лимит по UTC: 2/сутки)
        public string lastTestDriveAdUtcDate = "";
        public int testDriveAdClaimsToday = 0;

        // Скины и покупки за Ян
        public string equippedSkinId = "skin_default";
        public List<string> ownedSkinIds = new List<string> { "skin_default" };
        public string customSkinColorHex = "#00D8FF";
        public string selectedLeaderboardFrameId = "";
        public List<string> ownedPermanentProductIds = new List<string>();
        public bool hasDoubleScrapMultiplier = false;
        public bool hasNoAds = false;
        public bool hasStarterPackPurchased = false;
        public bool hasSeenStarterOfferPopup = false;
        public int runsCompleted = 0;
        public List<string> processedPurchaseTokens = new List<string>();

        // Уровни (5 биомов), Уровни угрозы (I-III) и диалоги
        public int highestUnlockedLevelIndex = 0;
        public List<string> completedLevelIds = new List<string>();
        public int[] maxClearedThreatPerLevel = new int[5];
        public int[] selectedThreatPerLevel = new int[] { 1, 1, 1, 1, 1 };
        public List<string> seenDialogueIds = new List<string>();
        public bool endlessModeUnlocked = false;
        public bool tutorialCompleted = false;
        public bool hasCompletedIntroDialogue = false;
        public bool hasSeenCampaignEpilogue = false;

        // Ежедневные боевые контракты (3 квеста/день + бонусный сундук 3/3, UTC)
        public string dailyContractsUtcDate = "";
        public int[] dailyContractIds = new int[] { -1, -1, -1 };
        public int[] dailyContractProgress = new int[3];
        public bool[] dailyContractClaimed = new bool[3];
        public bool dailyContractBonusChestClaimed = false;

        // Пропуск Командира (20 уровней, локальный, без сезонного таймера)
        public int commanderPassXp = 0;
        public bool hasCommanderPassPremium = false;
        public int commanderPassFreeClaimedMask = 0;
        public int commanderPassPremiumClaimedMask = 0;

        // Система разблокировки возможностей (FeatureUnlockService)
        public int shownFeatureUnlockMask = 0;
        public bool testDriveUnlocked = false;
        public bool dailyContractsUnlocked = false;
        public bool commanderPassUnlocked = false;
        public bool featureUnlockMigrationV2Done = false;

        // Уникальные испытания (SpecialChallengeService)
        public List<string> completedChallengeIds = new List<string>();
        public List<string> claimedChallengeRewardIds = new List<string>();
        public bool hasVisitedChallengesScreen = false;

        // Система достижений и званий (AchievementService)
        public int totalEnemiesKilled = 0;
        public int totalBossesKilled = 0;
        public int totalDecorDestroyed = 0;
        public long totalScrapCollected = 0;
        public int bestEndlessSeconds = 0;
        public int totalMissionVictories = 0;
        public List<string> achievementIds = new List<string>();
        public List<int> achievementUnlockedTiers = new List<int>();
        public List<int> achievementClaimedTiers = new List<int>();
        public List<string> unlockedTitleIds = new List<string>();
        public string equippedTitleId = "";

        // Задел под Этап 5: цепочка открытия дронов и обучения
        public bool hasDefeatedFirstBossOrMiniBoss = false;
        public bool dronesUnlocked = false;
        public bool hasPickedUpFirstDroneShard = false;
        public bool hasSeenDroneShardDialogue = false;
        public bool hasCompletedDroneHangarTutorial = false;

        // Прогресс и экипировка боевых дронов (JsonUtility-совместимый формат)
        public string equippedDroneId = "";
        public List<DroneProgressEntry> droneProgress = new List<DroneProgressEntry>();

        // Дерево навыков / Технологий (JsonUtility-совместимый формат)
        public List<SkillTreeNodeProgress> skillTreeNodes = new List<SkillTreeNodeProgress>();
        public bool hasSeenSkillTreeTutorial = false;

        // Рекорды и статистика
        public int bestScore = 0;
        public float bestSurvivalTime = 0f;
        public int bestKills = 0;
        public int bestRunLevel = 0;

        // Пользовательские настройки (по умолчанию громкость 15%)
        public string manualLanguageCode = "";
        public float masterVolume = 1f;
        public float musicVolume = 0.15f;
        public float sfxVolume = 0.15f;
        public bool volumeDefault15Initialized = false;
        public bool isMuted = false;
        public bool pcAutoAim = false;
        public bool twinStickMode = false;
        public bool twinStickAutoFire = false;
        public bool showOnlyNewDialogues = true;
    }
}
