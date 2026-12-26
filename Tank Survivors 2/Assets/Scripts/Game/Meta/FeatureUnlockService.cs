using System;
using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Platform;
using YG;

namespace Game.Meta
{
    /// <summary>
    /// Единый реестр возможностей игры с поэтапной разблокировкой.
    /// Новые значения добавлять только в конец enum, чтобы не ломать битовые маски в YG2.saves.
    /// </summary>
    public enum GameFeatureId
    {
        Skins = 0,
        DailyRewards = 1,
        EndlessMode = 2,
        SpecialChallenges = 3,
        Achievements = 4,
        Drones = 5,
        SkillTree = 6,
        TestDrive = 7,
        DailyContracts = 8,
        CommanderPass = 9
    }

    public enum FeatureUnlockRuleType
    {
        AlwaysUnlocked = 0,
        EndlessLegacyOrMission1 = 1,
        CompletedStoryMission = 2,
        BossOrMiniBossAndFirstShard = 3,
        CompletedRunsCount = 4,
        DailyContractsLegacyOrMission1 = 5,
        CommanderPassLegacyOrMission1 = 6
    }

    public readonly struct FeatureDefinition
    {
        public readonly GameFeatureId Id;
        public readonly FeatureUnlockRuleType RuleType;
        /// <summary>1-based номер сюжетной миссии (1 = первая сюжетная миссия).</summary>
        public readonly int RequiredStoryMissionNumber;
        /// <summary>Требуемое число завершённых забегов (для CompletedRunsCount).</summary>
        public readonly int RequiredRunsCount;
        /// <summary>Показывать ли уведомление о разблокировке (false для AlwaysUnlocked и ещё не реализованных экранов).</summary>
        public readonly bool IsImplementedInUi;
        public readonly bool ShowUnlockNotification;
        public readonly string NameKey;
        public readonly string DescriptionKey;
        public readonly string LockReasonKey;

        public FeatureDefinition(
            GameFeatureId id,
            FeatureUnlockRuleType ruleType,
            int requiredStoryMissionNumber,
            bool isImplementedInUi,
            bool showUnlockNotification,
            string nameKey,
            string descriptionKey,
            string lockReasonKey,
            int requiredRunsCount = 0)
        {
            Id = id;
            RuleType = ruleType;
            RequiredStoryMissionNumber = requiredStoryMissionNumber;
            RequiredRunsCount = requiredRunsCount;
            IsImplementedInUi = isImplementedInUi;
            ShowUnlockNotification = showUnlockNotification;
            NameKey = nameKey;
            DescriptionKey = descriptionKey;
            LockReasonKey = lockReasonKey;
        }
    }

    /// <summary>
    /// Единый расширяемый сервис поэтапной разблокировки возможностей.
    /// - Zero-allocation проверки в рантайме (битовая маска _unlockedMask).
    /// - Мгновенное сохранение в YG2.saves при любом новом анлоке или триггере.
    /// - Готовые хуки под Испытания (Чат 6), Достижения, Дронов и Дерево навыков (Этап 5).
    /// </summary>
    public sealed class FeatureUnlockService
    {
        public const string CommanderPassProductId = "commander_pass";

        /// <summary>
        /// Единая таблица правил разблокировки.
        /// Чтобы изменить условие открытия фичи (например, Achievements или SkillTree) —
        /// достаточно поправить соответствующую строку здесь.
        /// </summary>
        private static readonly FeatureDefinition[] Definitions =
        {
            new FeatureDefinition(
                GameFeatureId.Skins,
                FeatureUnlockRuleType.AlwaysUnlocked,
                requiredStoryMissionNumber: 0,
                isImplementedInUi: true,
                showUnlockNotification: false,
                nameKey: "feature_skins_name",
                descriptionKey: "feature_skins_desc",
                lockReasonKey: "feature_lock_default"),

            new FeatureDefinition(
                GameFeatureId.DailyRewards,
                FeatureUnlockRuleType.AlwaysUnlocked,
                requiredStoryMissionNumber: 0,
                isImplementedInUi: true,
                showUnlockNotification: false,
                nameKey: "feature_daily_rewards_name",
                descriptionKey: "feature_daily_rewards_desc",
                lockReasonKey: "feature_lock_default"),

            new FeatureDefinition(
                GameFeatureId.EndlessMode,
                FeatureUnlockRuleType.EndlessLegacyOrMission1,
                requiredStoryMissionNumber: 1,
                isImplementedInUi: true,
                showUnlockNotification: true,
                nameKey: "feature_endless_name",
                descriptionKey: "feature_endless_desc",
                lockReasonKey: "feature_lock_complete_mission_1"),

            new FeatureDefinition(
                GameFeatureId.SpecialChallenges,
                FeatureUnlockRuleType.CompletedStoryMission,
                requiredStoryMissionNumber: 1,
                isImplementedInUi: true,
                showUnlockNotification: true,
                nameKey: "feature_challenges_name",
                descriptionKey: "feature_challenges_desc",
                lockReasonKey: "feature_lock_complete_mission_1"),

            new FeatureDefinition(
                GameFeatureId.Achievements,
                FeatureUnlockRuleType.AlwaysUnlocked, // Легко сменить на CompletedStoryMission (1)
                requiredStoryMissionNumber: 0,
                isImplementedInUi: true,
                showUnlockNotification: false,
                nameKey: "feature_achievements_name",
                descriptionKey: "feature_achievements_desc",
                lockReasonKey: "feature_lock_default"),

            new FeatureDefinition(
                GameFeatureId.Drones,
                FeatureUnlockRuleType.BossOrMiniBossAndFirstShard,
                requiredStoryMissionNumber: 0,
                isImplementedInUi: true,
                showUnlockNotification: true,
                nameKey: "feature_drones_name",
                descriptionKey: "feature_drones_desc",
                lockReasonKey: "feature_lock_drones"),

            new FeatureDefinition(
                GameFeatureId.SkillTree,
                FeatureUnlockRuleType.CompletedStoryMission,
                requiredStoryMissionNumber: 2,
                isImplementedInUi: true,
                showUnlockNotification: true,
                nameKey: "feature_skill_tree_name",
                descriptionKey: "feature_skill_tree_desc",
                lockReasonKey: "feature_lock_complete_mission_n"),

            new FeatureDefinition(
                GameFeatureId.TestDrive,
                FeatureUnlockRuleType.CompletedRunsCount,
                requiredStoryMissionNumber: 0,
                isImplementedInUi: true,
                showUnlockNotification: true,
                nameKey: "feature_test_drive_name",
                descriptionKey: "feature_test_drive_desc",
                lockReasonKey: "feature_lock_complete_run_1",
                requiredRunsCount: 1),

            new FeatureDefinition(
                GameFeatureId.DailyContracts,
                FeatureUnlockRuleType.DailyContractsLegacyOrMission1,
                requiredStoryMissionNumber: 1,
                isImplementedInUi: true,
                showUnlockNotification: true,
                nameKey: "feature_daily_contracts_name",
                descriptionKey: "feature_daily_contracts_desc",
                lockReasonKey: "feature_lock_complete_mission_1"),

            new FeatureDefinition(
                GameFeatureId.CommanderPass,
                FeatureUnlockRuleType.CommanderPassLegacyOrMission1,
                requiredStoryMissionNumber: 1,
                isImplementedInUi: true,
                showUnlockNotification: true,
                nameKey: "feature_commander_pass_name",
                descriptionKey: "feature_commander_pass_desc",
                lockReasonKey: "feature_lock_complete_mission_1")
        };

        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;

        private int _unlockedMask;
        private bool _hasBaseline;

        public event Action<GameFeatureId> OnFeatureUnlocked;

        public bool HasDefeatedFirstBossOrMiniBoss =>
            YG2.saves != null &&
            (YG2.saves.hasDefeatedFirstBossOrMiniBoss ||
             YG2.saves.dronesUnlocked ||
             (YG2.saves.completedLevelIds != null && YG2.saves.completedLevelIds.Count > 0));

        public bool HasPickedUpFirstDroneShard =>
            YG2.saves != null && YG2.saves.hasPickedUpFirstDroneShard;

        public bool HasSeenDroneShardDialogue =>
            YG2.saves != null && YG2.saves.hasSeenDroneShardDialogue;

        public bool HasCompletedDroneHangarTutorial =>
            YG2.saves != null && YG2.saves.hasCompletedDroneHangarTutorial;

        public bool HasSeenSkillTreeTutorial =>
            YG2.saves != null && YG2.saves.hasSeenSkillTreeTutorial;

        public bool AreDronesUnlocked => IsUnlocked(GameFeatureId.Drones);
        public bool IsSkillTreeUnlocked => IsUnlocked(GameFeatureId.SkillTree);
        public bool IsTestDriveUnlocked => IsUnlocked(GameFeatureId.TestDrive);
        public bool AreDailyContractsUnlocked => IsUnlocked(GameFeatureId.DailyContracts);
        public bool IsCommanderPassUnlocked => IsUnlocked(GameFeatureId.CommanderPass);

        public FeatureUnlockService(GameCatalogDatabase catalog, IPlatformService platform)
        {
            _catalog = catalog;
            _platform = platform;
            RefreshFromSaves(allowMigration: false);
        }

        /// <summary>
        /// Перечитывает состояние сохранений и пересчитывает битовую маску анлоков
        /// (с однократной безопасной миграцией старых JSON-сохранений без спама баннерами).
        /// </summary>
        public void RefreshFromSaves(bool allowMigration = true)
        {
            _hasBaseline = false;
            bool migrationDirty = allowMigration && (_platform == null || _platform.IsInitialized) && MigrateLegacySavesIfNeeded();
            EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: false, out bool persistedFlagChanged);
            _hasBaseline = true;
            if (migrationDirty || persistedFlagChanged)
            {
                _platform?.SaveProgress(true);
            }
        }

        public bool IsUnlocked(GameFeatureId feature)
        {
            int idx = (int)feature;
            if (idx < 0 || idx >= Definitions.Length) return false;
            if (!_hasBaseline)
            {
                return EvaluateRule(in Definitions[idx]);
            }
            return (_unlockedMask & (1 << idx)) != 0;
        }

        public bool IsImplementedInUi(GameFeatureId feature)
        {
            int idx = (int)feature;
            if (idx < 0 || idx >= Definitions.Length) return false;
            return Definitions[idx].IsImplementedInUi;
        }

        public string GetFeatureNameLocalized(GameFeatureId feature)
        {
            int idx = (int)feature;
            if (idx < 0 || idx >= Definitions.Length) return string.Empty;
            return LocalizationService.T(Definitions[idx].NameKey);
        }

        public string GetFeatureDescriptionLocalized(GameFeatureId feature)
        {
            int idx = (int)feature;
            if (idx < 0 || idx >= Definitions.Length) return string.Empty;
            return LocalizationService.T(Definitions[idx].DescriptionKey);
        }

        public string GetLockReasonLocalized(GameFeatureId feature)
        {
            int idx = (int)feature;
            if (idx < 0 || idx >= Definitions.Length) return LocalizationService.T("feature_lock_default");

            ref readonly FeatureDefinition def = ref Definitions[idx];
            if (def.RuleType == FeatureUnlockRuleType.CompletedStoryMission && def.RequiredStoryMissionNumber > 1)
            {
                return LocalizationService.Format(def.LockReasonKey, def.RequiredStoryMissionNumber);
            }
            return LocalizationService.T(def.LockReasonKey);
        }

        /// <summary>
        /// Перепроверяет все условия анлока.
        /// Если какая-то фича открылась впервые — обновляет маску, сохраняет YG2.saves (если запрошено)
        /// и генерирует OnFeatureUnlocked + EventBus.Publish(FeatureUnlockedEvent).
        /// </summary>
        public void EvaluateUnlocks(bool saveIfPersistedFlagsChanged = true, bool emitEventsOnNewUnlocks = true)
        {
            EvaluateUnlocks(saveIfPersistedFlagsChanged, emitEventsOnNewUnlocks, out _);
        }

        private void EvaluateUnlocks(bool saveIfPersistedFlagsChanged, bool emitEventsOnNewUnlocks, out bool persistedFlagChanged)
        {
            int previousMask = _unlockedMask;
            int newMask = 0;
            persistedFlagChanged = false;

            for (int i = 0; i < Definitions.Length; i++)
            {
                ref readonly FeatureDefinition def = ref Definitions[i];
                bool unlocked = EvaluateRule(in def);
                if (!unlocked) continue;

                int bit = 1 << (int)def.Id;
                newMask |= bit;

                if (YG2.saves != null)
                {
                    if (def.Id == GameFeatureId.EndlessMode && !YG2.saves.endlessModeUnlocked)
                    {
                        YG2.saves.endlessModeUnlocked = true;
                        persistedFlagChanged = true;
                    }
                    else if (def.Id == GameFeatureId.Drones && !YG2.saves.dronesUnlocked)
                    {
                        YG2.saves.dronesUnlocked = true;
                        persistedFlagChanged = true;
                    }
                    else if (def.Id == GameFeatureId.TestDrive && !YG2.saves.testDriveUnlocked)
                    {
                        YG2.saves.testDriveUnlocked = true;
                        persistedFlagChanged = true;
                    }
                    else if (def.Id == GameFeatureId.DailyContracts && !YG2.saves.dailyContractsUnlocked)
                    {
                        YG2.saves.dailyContractsUnlocked = true;
                        persistedFlagChanged = true;
                    }
                    else if (def.Id == GameFeatureId.CommanderPass && !YG2.saves.commanderPassUnlocked)
                    {
                        YG2.saves.commanderPassUnlocked = true;
                        persistedFlagChanged = true;
                    }
                }
            }

            _unlockedMask = newMask;

            if (persistedFlagChanged && saveIfPersistedFlagsChanged)
            {
                _platform?.SaveProgress(true);
            }

            if (_hasBaseline && emitEventsOnNewUnlocks)
            {
                int newlyUnlockedMask = newMask & ~previousMask;
                if (newlyUnlockedMask != 0)
                {
                    for (int i = 0; i < Definitions.Length; i++)
                    {
                        GameFeatureId id = Definitions[i].Id;
                        if ((newlyUnlockedMask & (1 << (int)id)) != 0)
                        {
                            OnFeatureUnlocked?.Invoke(id);
                            EventBus.Publish(new FeatureUnlockedEvent { Feature = id });
                        }
                    }
                }
            }
        }

        public bool IsNotificationShown(GameFeatureId feature)
        {
            if (YG2.saves == null) return true;
            return (YG2.saves.shownFeatureUnlockMask & (1 << (int)feature)) != 0;
        }

        public void MarkNotificationShown(GameFeatureId feature, bool saveImmediately = true)
        {
            if (YG2.saves == null) return;
            int bit = 1 << (int)feature;
            if ((YG2.saves.shownFeatureUnlockMask & bit) != 0) return;

            YG2.saves.shownFeatureUnlockMask |= bit;
            if (saveImmediately)
            {
                _platform?.SaveProgress(true);
            }
        }

        /// <summary>
        /// Возвращает следующую открытую и реализованную в UI фичу, для которой ещё не показано уведомление.
        /// Без аллокаций.
        /// </summary>
        public bool TryGetPendingNotificationFeature(out GameFeatureId feature)
        {
            feature = default;
            if (YG2.saves == null) return false;

            int shownMask = YG2.saves.shownFeatureUnlockMask;
            for (int i = 0; i < Definitions.Length; i++)
            {
                ref readonly FeatureDefinition def = ref Definitions[i];
                if (!def.IsImplementedInUi || !def.ShowUnlockNotification) continue;

                int bit = 1 << (int)def.Id;
                if ((_unlockedMask & bit) != 0 && (shownMask & bit) == 0)
                {
                    feature = def.Id;
                    return true;
                }
            }
            return false;
        }

        public int GetPendingNotificationCount()
        {
            if (YG2.saves == null) return 0;

            int shownMask = YG2.saves.shownFeatureUnlockMask;
            int count = 0;
            for (int i = 0; i < Definitions.Length; i++)
            {
                ref readonly FeatureDefinition def = ref Definitions[i];
                if (!def.IsImplementedInUi || !def.ShowUnlockNotification) continue;

                int bit = 1 << (int)def.Id;
                if ((_unlockedMask & bit) != 0 && (shownMask & bit) == 0)
                {
                    count++;
                }
            }
            return count;
        }

        // ------------------------------------------------------------------
        // Хуки и триггеры для Этапа 5 (Дроны и обучение)
        // ------------------------------------------------------------------

        public void NotifyFirstBossOrMiniBossDefeated()
        {
            if (YG2.saves == null) return;
            if (YG2.saves.hasDefeatedFirstBossOrMiniBoss) return;

            YG2.saves.hasDefeatedFirstBossOrMiniBoss = true;
            EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: true);
            _platform?.SaveProgress(true);
        }

        public void NotifyFirstDroneShardPickedUp()
        {
            if (YG2.saves == null) return;
            if (YG2.saves.hasPickedUpFirstDroneShard) return;

            YG2.saves.hasPickedUpFirstDroneShard = true;
            EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: true);
            _platform?.SaveProgress(true);
        }

        public void MarkDroneShardDialogueSeen()
        {
            if (YG2.saves == null || YG2.saves.hasSeenDroneShardDialogue) return;
            YG2.saves.hasSeenDroneShardDialogue = true;
            _platform?.SaveProgress(true);
        }

        public void MarkDroneHangarTutorialCompleted()
        {
            if (YG2.saves == null || YG2.saves.hasCompletedDroneHangarTutorial) return;
            YG2.saves.hasCompletedDroneHangarTutorial = true;
            _platform?.SaveProgress(true);
        }

        public void MarkSkillTreeTutorialSeen()
        {
            if (YG2.saves == null || YG2.saves.hasSeenSkillTreeTutorial) return;
            YG2.saves.hasSeenSkillTreeTutorial = true;
            _platform?.SaveProgress(true);
        }

        // ------------------------------------------------------------------
        // Внутренняя логика оценки правил
        // ------------------------------------------------------------------

        private bool MigrateLegacySavesIfNeeded()
        {
            SavesYG saves = YG2.saves;
            if (saves == null || saves.featureUnlockMigrationV2Done) return false;

            bool dirty = false;
            bool mission1Done = IsStoryMissionCompleted(1);
            bool mission1OrLegacyEndless = mission1Done || saves.endlessModeUnlocked;
            bool hasLegacyPass = HasLegacyCommanderPassActivity(saves);
            bool hasLegacyContracts = HasCompletedOrClaimedDailyContracts(saves);
            bool hasLegacyTestDrive = HasLegacyTestDriveActivity(saves) || RunSessionController.GetEffectiveRunsCompleted() >= 1;

            // Если в старом сейве уже был куплен/прокачан Пропуск Командира — тихо разблокируем его
            if (hasLegacyPass || hasLegacyContracts || mission1OrLegacyEndless)
            {
                if (!saves.commanderPassUnlocked)
                {
                    saves.commanderPassUnlocked = true;
                    dirty = true;
                }
                int passBit = 1 << (int)GameFeatureId.CommanderPass;
                if ((saves.shownFeatureUnlockMask & passBit) == 0)
                {
                    saves.shownFeatureUnlockMask |= passBit;
                    dirty = true;
                }
            }

            // Если в старом сейве есть выполненные/забранные контракты или пройдена Миссия 1
            if (hasLegacyContracts || mission1OrLegacyEndless)
            {
                if (!saves.dailyContractsUnlocked)
                {
                    saves.dailyContractsUnlocked = true;
                    dirty = true;
                }
                int contractsBit = 1 << (int)GameFeatureId.DailyContracts;
                if ((saves.shownFeatureUnlockMask & contractsBit) == 0)
                {
                    saves.shownFeatureUnlockMask |= contractsBit;
                    dirty = true;
                }
            }

            if (hasLegacyTestDrive || hasLegacyContracts || mission1OrLegacyEndless)
            {
                if (!saves.testDriveUnlocked)
                {
                    saves.testDriveUnlocked = true;
                    dirty = true;
                }
                int tdBit = 1 << (int)GameFeatureId.TestDrive;
                if ((saves.shownFeatureUnlockMask & tdBit) == 0)
                {
                    saves.shownFeatureUnlockMask |= tdBit;
                    dirty = true;
                }
            }

            // Чтобы ветеран, уже прошедший Миссию 1, не получил серию старых баннеров при входе
            if (mission1OrLegacyEndless)
            {
                int endlessBit = 1 << (int)GameFeatureId.EndlessMode;
                int challengesBit = 1 << (int)GameFeatureId.SpecialChallenges;
                if ((saves.shownFeatureUnlockMask & endlessBit) == 0)
                {
                    saves.shownFeatureUnlockMask |= endlessBit;
                    dirty = true;
                }
                if ((saves.shownFeatureUnlockMask & challengesBit) == 0)
                {
                    saves.shownFeatureUnlockMask |= challengesBit;
                    dirty = true;
                }
            }

            saves.featureUnlockMigrationV2Done = true;
            return dirty;
        }

        private static bool HasLegacyTestDriveActivity(SavesYG saves)
        {
            if (saves == null) return false;
            return saves.testDriveAdClaimsToday > 0 || !string.IsNullOrEmpty(saves.lastTestDriveAdUtcDate);
        }

        private static bool HasLegacyCommanderPassActivity(SavesYG saves)
        {
            if (saves == null) return false;
            if (saves.hasCommanderPassPremium ||
                saves.commanderPassXp > 0 ||
                saves.commanderPassFreeClaimedMask != 0 ||
                saves.commanderPassPremiumClaimedMask != 0)
            {
                return true;
            }
            return saves.ownedPermanentProductIds != null &&
                   saves.ownedPermanentProductIds.Contains(CommanderPassProductId);
        }

        private static bool HasCompletedOrClaimedDailyContracts(SavesYG saves)
        {
            if (saves == null) return false;
            if (saves.dailyContractBonusChestClaimed) return true;

            if (saves.dailyContractClaimed != null)
            {
                for (int i = 0; i < saves.dailyContractClaimed.Length; i++)
                {
                    if (saves.dailyContractClaimed[i]) return true;
                }
            }

            if (saves.dailyContractIds != null && saves.dailyContractProgress != null)
            {
                int len = Math.Min(saves.dailyContractIds.Length, saves.dailyContractProgress.Length);
                for (int i = 0; i < len; i++)
                {
                    if (DailyContractService.TryGetTemplateById(saves.dailyContractIds[i], out DailyContractDefinition def) &&
                        saves.dailyContractProgress[i] >= def.Target)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool EvaluateRule(in FeatureDefinition def)
        {
            switch (def.RuleType)
            {
                case FeatureUnlockRuleType.AlwaysUnlocked:
                    return true;

                case FeatureUnlockRuleType.EndlessLegacyOrMission1:
                    if (YG2.saves == null) return false;
                    return YG2.saves.endlessModeUnlocked || IsStoryMissionCompleted(1);

                case FeatureUnlockRuleType.CompletedStoryMission:
                    return IsStoryMissionCompleted(def.RequiredStoryMissionNumber);

                case FeatureUnlockRuleType.BossOrMiniBossAndFirstShard:
                    if (YG2.saves == null) return false;
                    if (YG2.saves.dronesUnlocked) return true;
                    return HasDefeatedFirstBossOrMiniBoss && YG2.saves.hasPickedUpFirstDroneShard;

                case FeatureUnlockRuleType.CompletedRunsCount:
                    if (YG2.saves == null) return false;
                    if (YG2.saves.testDriveUnlocked || HasLegacyTestDriveActivity(YG2.saves)) return true;
                    return RunSessionController.GetEffectiveRunsCompleted() >= def.RequiredRunsCount || IsStoryMissionCompleted(1);

                case FeatureUnlockRuleType.DailyContractsLegacyOrMission1:
                    if (YG2.saves == null) return false;
                    if (YG2.saves.dailyContractsUnlocked || HasCompletedOrClaimedDailyContracts(YG2.saves)) return true;
                    return IsStoryMissionCompleted(def.RequiredStoryMissionNumber);

                case FeatureUnlockRuleType.CommanderPassLegacyOrMission1:
                    if (YG2.saves == null) return false;
                    if (YG2.saves.commanderPassUnlocked || HasLegacyCommanderPassActivity(YG2.saves)) return true;
                    return IsStoryMissionCompleted(def.RequiredStoryMissionNumber);

                default:
                    return false;
            }
        }

        public bool IsStoryMissionCompleted(int missionNumberOneBased)
        {
            if (missionNumberOneBased <= 0) return true;
            if (YG2.saves == null) return false;

            int targetLevelIndex = missionNumberOneBased - 1;
            List<string> completed = YG2.saves.completedLevelIds;

            // 1. Точная проверка по levelId из каталога (основной путь)
            if (_catalog != null && _catalog.levels != null && completed != null && completed.Count > 0)
            {
                for (int i = 0; i < _catalog.levels.Count; i++)
                {
                    LevelConfigData lvl = _catalog.levels[i];
                    if (lvl == null || lvl.isEndlessMode) continue;
                    if (lvl.levelIndex == targetLevelIndex)
                    {
                        if (!string.IsNullOrEmpty(lvl.levelId) && completed.Contains(lvl.levelId))
                        {
                            return true;
                        }
                        break;
                    }
                }
            }

            // 2. Обратная совместимость для старых сохранений без совпадения levelId
            if (YG2.saves.highestUnlockedLevelIndex >= missionNumberOneBased)
            {
                return true;
            }

            if (missionNumberOneBased == 1 && completed != null && completed.Count > 0)
            {
                return true;
            }

            return false;
        }

        public static bool IsSupportedFeature(GameFeatureId feature)
        {
            int idx = (int)feature;
            return idx >= 0 && idx < Definitions.Length;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Editor Debug: сбрасывает прогресс анлоков, уведомлений и флагов дронов.
        /// </summary>
        public void DebugResetAllUnlocks()
        {
            if (YG2.saves == null) return;
            YG2.saves.endlessModeUnlocked = false;
            YG2.saves.shownFeatureUnlockMask = 0;
            YG2.saves.testDriveUnlocked = false;
            YG2.saves.dailyContractsUnlocked = false;
            YG2.saves.commanderPassUnlocked = false;
            YG2.saves.featureUnlockMigrationV2Done = true;
            YG2.saves.runsCompleted = 0;
            YG2.saves.totalMissionVictories = 0;
            YG2.saves.tutorialCompleted = false;
            YG2.saves.bestScore = 0;
            YG2.saves.bestKills = 0;
            YG2.saves.bestSurvivalTime = 0f;
            YG2.saves.totalEnemiesKilled = 0;
            YG2.saves.lastTestDriveAdUtcDate = string.Empty;
            YG2.saves.testDriveAdClaimsToday = 0;
            YG2.saves.dailyContractBonusChestClaimed = false;
            if (YG2.saves.dailyContractProgress != null) Array.Clear(YG2.saves.dailyContractProgress, 0, YG2.saves.dailyContractProgress.Length);
            if (YG2.saves.dailyContractClaimed != null) Array.Clear(YG2.saves.dailyContractClaimed, 0, YG2.saves.dailyContractClaimed.Length);
            YG2.saves.commanderPassXp = 0;
            YG2.saves.hasCommanderPassPremium = false;
            YG2.saves.commanderPassFreeClaimedMask = 0;
            YG2.saves.commanderPassPremiumClaimedMask = 0;
            YG2.saves.hasDefeatedFirstBossOrMiniBoss = false;
            YG2.saves.dronesUnlocked = false;
            YG2.saves.hasPickedUpFirstDroneShard = false;
            YG2.saves.hasSeenDroneShardDialogue = false;
            YG2.saves.hasCompletedDroneHangarTutorial = false;
            YG2.saves.hasSeenSkillTreeTutorial = false;
            YG2.saves.highestUnlockedLevelIndex = 0;
            if (YG2.saves.completedLevelIds != null)
            {
                YG2.saves.completedLevelIds.Clear();
            }

            EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: false);
            _platform?.SaveProgress(true);
        }

        /// <summary>
        /// Editor Debug: принудительно открывает все фичи и выставляет соответствующие флаги.
        /// </summary>
        public void DebugUnlockAllFeatures()
        {
            if (YG2.saves == null) return;
            YG2.saves.endlessModeUnlocked = true;
            YG2.saves.testDriveUnlocked = true;
            YG2.saves.dailyContractsUnlocked = true;
            YG2.saves.commanderPassUnlocked = true;
            YG2.saves.featureUnlockMigrationV2Done = true;
            if (YG2.saves.runsCompleted < 1) YG2.saves.runsCompleted = 1;
            YG2.saves.hasDefeatedFirstBossOrMiniBoss = true;
            YG2.saves.hasPickedUpFirstDroneShard = true;
            YG2.saves.dronesUnlocked = true;

            int maxMission = 1;
            for (int i = 0; i < Definitions.Length; i++)
            {
                if (Definitions[i].RequiredStoryMissionNumber > maxMission)
                    maxMission = Definitions[i].RequiredStoryMissionNumber;
            }

            if (YG2.saves.highestUnlockedLevelIndex < maxMission)
                YG2.saves.highestUnlockedLevelIndex = maxMission;

            if (_catalog != null && _catalog.levels != null)
            {
                if (YG2.saves.completedLevelIds == null)
                    YG2.saves.completedLevelIds = new List<string>();

                for (int i = 0; i < _catalog.levels.Count; i++)
                {
                    LevelConfigData lvl = _catalog.levels[i];
                    if (lvl == null || lvl.isEndlessMode) continue;
                    if (lvl.levelIndex < maxMission && !string.IsNullOrEmpty(lvl.levelId) &&
                        !YG2.saves.completedLevelIds.Contains(lvl.levelId))
                    {
                        YG2.saves.completedLevelIds.Add(lvl.levelId);
                    }
                }
            }

            EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: true);
            _platform?.SaveProgress(true);
        }

        /// <summary>
        /// Editor Debug: симулирует прохождение 1-й сюжетной миссии и пересчитывает анлоки.
        /// </summary>
        public void DebugSimulateMission1Completed()
        {
            if (YG2.saves == null) return;
            if (YG2.saves.completedLevelIds == null)
                YG2.saves.completedLevelIds = new List<string>();

            string mission1Id = "level_01";
            if (_catalog != null && _catalog.levels != null)
            {
                for (int i = 0; i < _catalog.levels.Count; i++)
                {
                    LevelConfigData lvl = _catalog.levels[i];
                    if (lvl != null && !lvl.isEndlessMode && lvl.levelIndex == 0 && !string.IsNullOrEmpty(lvl.levelId))
                    {
                        mission1Id = lvl.levelId;
                        break;
                    }
                }
            }

            if (!YG2.saves.completedLevelIds.Contains(mission1Id))
                YG2.saves.completedLevelIds.Add(mission1Id);

            if (YG2.saves.highestUnlockedLevelIndex < 1)
                YG2.saves.highestUnlockedLevelIndex = 1;

            if (YG2.saves.runsCompleted < 1)
                YG2.saves.runsCompleted = 1;
            YG2.saves.featureUnlockMigrationV2Done = true;
            YG2.saves.endlessModeUnlocked = true;
            EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: true);
            _platform?.SaveProgress(true);
        }

        /// <summary>
        /// Editor Debug: сбрасывает только маску показанных уведомлений, чтобы повторно проверить баннер в ангаре.
        /// </summary>
        public void DebugResetUnlockNotifications()
        {
            if (YG2.saves == null) return;
            YG2.saves.shownFeatureUnlockMask = 0;
            YG2.saves.featureUnlockMigrationV2Done = true;
            _platform?.SaveProgress(true);
        }
#endif
    }
}
