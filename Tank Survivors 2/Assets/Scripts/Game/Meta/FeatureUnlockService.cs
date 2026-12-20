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
        SkillTree = 6
    }

    public enum FeatureUnlockRuleType
    {
        AlwaysUnlocked = 0,
        EndlessLegacyOrMission1 = 1,
        CompletedStoryMission = 2,
        BossOrMiniBossAndFirstShard = 3
    }

    public readonly struct FeatureDefinition
    {
        public readonly GameFeatureId Id;
        public readonly FeatureUnlockRuleType RuleType;
        /// <summary>1-based номер сюжетной миссии (1 = первая сюжетная миссия).</summary>
        public readonly int RequiredStoryMissionNumber;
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
            string lockReasonKey)
        {
            Id = id;
            RuleType = ruleType;
            RequiredStoryMissionNumber = requiredStoryMissionNumber;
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
                lockReasonKey: "feature_lock_complete_mission_n")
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

        public FeatureUnlockService(GameCatalogDatabase catalog, IPlatformService platform)
        {
            _catalog = catalog;
            _platform = platform;
            RefreshFromSaves();
        }

        /// <summary>
        /// Перечитывает состояние сохранений и пересчитывает битовую маску анлоков
        /// (с обратной совместимостью для старых JSON-сохранений).
        /// </summary>
        public void RefreshFromSaves()
        {
            _hasBaseline = false;
            EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: false);
            _hasBaseline = true;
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
            int previousMask = _unlockedMask;
            int newMask = 0;
            bool persistedFlagChanged = false;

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
            _platform?.SaveProgress(true);
        }
#endif
    }
}
