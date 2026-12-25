using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Meta
{
    public readonly struct ThreatLevelModifiers
    {
        public readonly int Level;
        public readonly float EnemyHpMult;
        public readonly float EnemyDamageMult;
        public readonly float EnemySpeedMult;
        public readonly float ScrapMult;
        public readonly float ShardsMult;
        public readonly float HighRarityCrateBonus;

        public ThreatLevelModifiers(
            int level,
            float enemyHpMult,
            float enemyDamageMult,
            float enemySpeedMult,
            float scrapMult,
            float shardsMult,
            float highRarityCrateBonus)
        {
            Level = level;
            EnemyHpMult = enemyHpMult;
            EnemyDamageMult = enemyDamageMult;
            EnemySpeedMult = enemySpeedMult;
            ScrapMult = scrapMult;
            ShardsMult = shardsMult;
            HighRarityCrateBonus = highRarityCrateBonus;
        }
    }

    /// <summary>
    /// Управляет разблокировкой и прогрессом прохождения 5 биомов/уровней и Уровнями угрозы I-III.
    /// </summary>
    public sealed class LevelProgressionService
    {
        public const int StoryLevelCount = 5;
        public const int MinThreatLevel = 1;
        public const int MaxThreatLevel = 3;

        private static readonly ThreatLevelModifiers Threat1 = new ThreatLevelModifiers(1, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 0.00f);
        private static readonly ThreatLevelModifiers Threat2 = new ThreatLevelModifiers(2, 1.45f, 1.30f, 1.08f, 1.40f, 1.40f, 0.15f);
        private static readonly ThreatLevelModifiers Threat3 = new ThreatLevelModifiers(3, 2.10f, 1.70f, 1.15f, 1.85f, 1.85f, 0.30f);

        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private FeatureUnlockService _featureUnlocks;

        public LevelProgressionService(GameCatalogDatabase catalog, IPlatformService platform)
        {
            _catalog = catalog;
            _platform = platform;
            EnsureThreatProgressMigrated(saveIfChanged: false);
        }

        public static ThreatLevelModifiers GetThreatModifiers(int threatLevel)
        {
            return threatLevel switch
            {
                2 => Threat2,
                3 => Threat3,
                _ => Threat1
            };
        }

        public void SetFeatureUnlockService(FeatureUnlockService featureUnlocks)
        {
            _featureUnlocks = featureUnlocks;
        }

        public int SelectedLevelIndex { get; set; } = 0;
        public bool SelectedEndlessMode { get; set; } = false;

        /// <summary>
        /// Обеспечивает корректность массивов Уровней угрозы и мигрирует старые сейвы:
        /// если сюжетный уровень i уже пройден в completedLevelIds / highestUnlockedLevelIndex,
        /// для него автоматически засчитывается прохождение Угрозы I (открывается Угроза II).
        /// </summary>
        public void EnsureThreatProgressMigrated(bool saveIfChanged = false)
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return;

            bool changed = false;
            if (saves.maxClearedThreatPerLevel == null || saves.maxClearedThreatPerLevel.Length != StoryLevelCount)
            {
                int[] next = new int[StoryLevelCount];
                if (saves.maxClearedThreatPerLevel != null)
                {
                    int copy = Mathf.Min(saves.maxClearedThreatPerLevel.Length, StoryLevelCount);
                    for (int i = 0; i < copy; i++) next[i] = Mathf.Clamp(saves.maxClearedThreatPerLevel[i], 0, MaxThreatLevel);
                }
                saves.maxClearedThreatPerLevel = next;
                changed = true;
            }

            if (saves.selectedThreatPerLevel == null || saves.selectedThreatPerLevel.Length != StoryLevelCount)
            {
                int[] nextSel = new int[StoryLevelCount];
                for (int i = 0; i < StoryLevelCount; i++)
                {
                    nextSel[i] = MinThreatLevel;
                }
                if (saves.selectedThreatPerLevel != null)
                {
                    int copy = Mathf.Min(saves.selectedThreatPerLevel.Length, StoryLevelCount);
                    for (int i = 0; i < copy; i++) nextSel[i] = Mathf.Clamp(saves.selectedThreatPerLevel[i], MinThreatLevel, MaxThreatLevel);
                }
                saves.selectedThreatPerLevel = nextSel;
                changed = true;
            }

            for (int i = 0; i < StoryLevelCount; i++)
            {
                if (saves.maxClearedThreatPerLevel[i] < 1 && IsStoryLevelAlreadyClearedLegacy(saves, i))
                {
                    saves.maxClearedThreatPerLevel[i] = 1;
                    changed = true;
                }

                int maxAllowed = Mathf.Clamp(saves.maxClearedThreatPerLevel[i] + 1, MinThreatLevel, MaxThreatLevel);
                if (saves.selectedThreatPerLevel[i] < MinThreatLevel || saves.selectedThreatPerLevel[i] > maxAllowed)
                {
                    saves.selectedThreatPerLevel[i] = Mathf.Clamp(saves.selectedThreatPerLevel[i], MinThreatLevel, maxAllowed);
                    changed = true;
                }
            }

            if (changed && saveIfChanged)
            {
                _platform?.SaveProgress(true);
            }
        }

        private bool IsStoryLevelAlreadyClearedLegacy(SavesYG saves, int storyIndex)
        {
            if (saves == null) return false;
            if (saves.highestUnlockedLevelIndex > storyIndex) return true;

            if (_catalog != null && _catalog.levels != null && saves.completedLevelIds != null && saves.completedLevelIds.Count > 0)
            {
                for (int i = 0; i < _catalog.levels.Count; i++)
                {
                    LevelConfigData lvl = _catalog.levels[i];
                    if (lvl == null || lvl.isEndlessMode) continue;
                    if (lvl.levelIndex == storyIndex)
                    {
                        return !string.IsNullOrEmpty(lvl.levelId) && saves.completedLevelIds.Contains(lvl.levelId);
                    }
                }
            }

            return false;
        }

        public int GetMaxClearedThreatForLevel(int storyLevelIndex)
        {
            if (storyLevelIndex < 0 || storyLevelIndex >= StoryLevelCount) return 0;
            SavesYG saves = YG2.saves;
            if (saves == null) return 0;
            EnsureThreatProgressMigrated(saveIfChanged: false);
            return Mathf.Clamp(saves.maxClearedThreatPerLevel[storyLevelIndex], 0, MaxThreatLevel);
        }

        public int GetMaxUnlockedThreatForLevel(int storyLevelIndex)
        {
            if (storyLevelIndex < 0 || storyLevelIndex >= StoryLevelCount) return MinThreatLevel;
            int cleared = GetMaxClearedThreatForLevel(storyLevelIndex);
            return Mathf.Clamp(cleared + 1, MinThreatLevel, MaxThreatLevel);
        }

        public bool IsThreatUnlocked(int storyLevelIndex, int threatLevel)
        {
            if (threatLevel <= MinThreatLevel) return true;
            if (threatLevel > MaxThreatLevel) return false;
            if (storyLevelIndex < 0 || storyLevelIndex >= StoryLevelCount) return false;
            return threatLevel <= GetMaxUnlockedThreatForLevel(storyLevelIndex);
        }

        public int GetSelectedThreatForLevel(int storyLevelIndex)
        {
            if (storyLevelIndex < 0 || storyLevelIndex >= StoryLevelCount) return MinThreatLevel;
            SavesYG saves = YG2.saves;
            if (saves == null) return MinThreatLevel;
            EnsureThreatProgressMigrated(saveIfChanged: false);
            int maxUnlocked = GetMaxUnlockedThreatForLevel(storyLevelIndex);
            return Mathf.Clamp(saves.selectedThreatPerLevel[storyLevelIndex], MinThreatLevel, maxUnlocked);
        }

        public void SetSelectedThreatForLevel(int storyLevelIndex, int threatLevel)
        {
            if (storyLevelIndex < 0 || storyLevelIndex >= StoryLevelCount) return;
            SavesYG saves = YG2.saves;
            if (saves == null) return;
            EnsureThreatProgressMigrated(saveIfChanged: false);
            if (!IsThreatUnlocked(storyLevelIndex, threatLevel)) return;

            int clamped = Mathf.Clamp(threatLevel, MinThreatLevel, MaxThreatLevel);
            if (saves.selectedThreatPerLevel[storyLevelIndex] == clamped) return;

            saves.selectedThreatPerLevel[storyLevelIndex] = clamped;
            _platform?.SaveProgress(true);
            EventBus.Publish(new ThreatLevelChangedEvent { LevelIndex = storyLevelIndex, ThreatLevel = clamped });
        }

        public bool IsLevelUnlocked(int levelIndex)
        {
            if (levelIndex <= 0) return true;
            if (_catalog != null && _catalog.levels != null && levelIndex < _catalog.levels.Count)
            {
                LevelConfigData lvl = _catalog.levels[levelIndex];
                if (lvl != null && lvl.isEndlessMode)
                {
                    return _featureUnlocks != null
                        ? _featureUnlocks.IsUnlocked(GameFeatureId.EndlessMode)
                        : (YG2.saves != null && YG2.saves.endlessModeUnlocked);
                }
            }
            if (YG2.saves == null) return levelIndex == 0;
            return levelIndex <= YG2.saves.highestUnlockedLevelIndex;
        }

        public bool IsLevelCompleted(string levelId)
        {
            if (YG2.saves == null || YG2.saves.completedLevelIds == null) return false;
            return YG2.saves.completedLevelIds.Contains(levelId);
        }

        public void MarkLevelCompleted(LevelConfigData level, int clearedThreatLevel = 1)
        {
            if (level == null || YG2.saves == null) return;
            EnsureThreatProgressMigrated(saveIfChanged: false);

            if (YG2.saves.completedLevelIds == null) YG2.saves.completedLevelIds = new List<string>();
            if (!YG2.saves.completedLevelIds.Contains(level.levelId))
            {
                YG2.saves.completedLevelIds.Add(level.levelId);
            }

            if (!level.isEndlessMode && level.levelIndex >= 0 && level.levelIndex < StoryLevelCount)
            {
                int clampedThreat = Mathf.Clamp(clearedThreatLevel, MinThreatLevel, MaxThreatLevel);
                if (clampedThreat > YG2.saves.maxClearedThreatPerLevel[level.levelIndex])
                {
                    YG2.saves.maxClearedThreatPerLevel[level.levelIndex] = clampedThreat;
                }
            }

            int nextIdx = level.levelIndex + 1;
            if (nextIdx > YG2.saves.highestUnlockedLevelIndex)
            {
                YG2.saves.highestUnlockedLevelIndex = nextIdx;
            }
            YG2.saves.endlessModeUnlocked = true;
            _featureUnlocks?.EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: true);
            _platform?.SaveProgress(true);
        }

        public LevelConfigData GetSelectedLevel()
        {
            if (_catalog == null || _catalog.levels == null || _catalog.levels.Count == 0) return null;
            int idx = Mathf.Clamp(SelectedLevelIndex, 0, _catalog.levels.Count - 1);
            return _catalog.levels[idx];
        }
    }
}
