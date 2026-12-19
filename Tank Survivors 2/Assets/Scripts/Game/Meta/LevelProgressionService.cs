using System.Collections.Generic;
using Game.Data;
using Game.Platform;
using YG;

namespace Game.Meta
{
    /// <summary>
    /// Управляет разблокировкой и прогрессом прохождения 5 биомов/уровней.
    /// </summary>
    public sealed class LevelProgressionService
    {
        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private FeatureUnlockService _featureUnlocks;

        public LevelProgressionService(GameCatalogDatabase catalog, IPlatformService platform)
        {
            _catalog = catalog;
            _platform = platform;
        }

        public void SetFeatureUnlockService(FeatureUnlockService featureUnlocks)
        {
            _featureUnlocks = featureUnlocks;
        }

        public int SelectedLevelIndex { get; set; } = 0;
        public bool SelectedEndlessMode { get; set; } = false;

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

        public void MarkLevelCompleted(LevelConfigData level)
        {
            if (level == null || YG2.saves == null) return;
            if (YG2.saves.completedLevelIds == null) YG2.saves.completedLevelIds = new List<string>();
            if (!YG2.saves.completedLevelIds.Contains(level.levelId))
            {
                YG2.saves.completedLevelIds.Add(level.levelId);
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
            int idx = UnityEngine.Mathf.Clamp(SelectedLevelIndex, 0, _catalog.levels.Count - 1);
            return _catalog.levels[idx];
        }
    }
}
