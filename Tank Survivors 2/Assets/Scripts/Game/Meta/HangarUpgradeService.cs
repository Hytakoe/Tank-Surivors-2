using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Platform;
using YG;

namespace Game.Meta
{
    /// <summary>
    /// Управляет постоянными мета-улучшениями танка в Ангаре за техно-лом.
    /// Немедленно сохраняет прогресс (п. 1.9).
    /// </summary>
    public sealed class HangarUpgradeService
    {
        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private readonly List<int> _cachedLevels = new List<int>(16);

        public HangarUpgradeService(GameCatalogDatabase catalog, IPlatformService platform)
        {
            _catalog = catalog;
            _platform = platform;
        }

        public long ScrapBalance => YG2.saves != null ? YG2.saves.scrapBalance : 0;
        public int DroneShardsBalance => YG2.saves != null ? YG2.saves.droneShards : 0;

        public int GetDroneShards() => DroneShardsBalance;

        public void AddScrap(long amount)
        {
            AddScrap(amount, true);
        }

        public void AddScrap(long amount, bool saveImmediately)
        {
            if (amount <= 0 || YG2.saves == null) return;
            YG2.saves.scrapBalance += amount;
            EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
            if (saveImmediately)
            {
                _platform?.SaveProgress(true);
            }
        }

        public void AddDroneShards(int amount)
        {
            AddDroneShards(amount, true);
        }

        public void AddDroneShards(int amount, bool saveImmediately)
        {
            if (amount <= 0 || YG2.saves == null) return;
            if (YG2.saves.droneShards < 0) YG2.saves.droneShards = 0;
            YG2.saves.droneShards += amount;
            EventBus.Publish(new DroneShardsChangedEvent { TotalShards = YG2.saves.droneShards });
            if (saveImmediately)
            {
                _platform?.SaveProgress(true);
            }
        }

        public bool TrySpendDroneShards(int amount)
        {
            if (amount <= 0 || YG2.saves == null || YG2.saves.droneShards < amount) return false;
            YG2.saves.droneShards -= amount;
            EventBus.Publish(new DroneShardsChangedEvent { TotalShards = YG2.saves.droneShards });
            _platform?.SaveProgress(true);
            return true;
        }

        public int GetUpgradeLevel(string upgradeId)
        {
            if (YG2.saves == null || YG2.saves.metaUpgradeIds == null || YG2.saves.metaUpgradeLevels == null) return 0;
            int idx = YG2.saves.metaUpgradeIds.IndexOf(upgradeId);
            if (idx >= 0 && idx < YG2.saves.metaUpgradeLevels.Count)
                return YG2.saves.metaUpgradeLevels[idx];
            return 0;
        }

        public bool CanPurchase(MetaUpgradeData meta)
        {
            if (meta == null || YG2.saves == null) return false;
            int lvl = GetUpgradeLevel(meta.upgradeId);
            if (lvl >= meta.maxLevel) return false;
            int cost = meta.GetCostForLevel(lvl);
            return YG2.saves.scrapBalance >= cost;
        }

        public bool TryPurchaseUpgrade(MetaUpgradeData meta)
        {
            if (!CanPurchase(meta)) return false;
            int lvl = GetUpgradeLevel(meta.upgradeId);
            int cost = meta.GetCostForLevel(lvl);

            YG2.saves.scrapBalance -= cost;
            int idx = YG2.saves.metaUpgradeIds.IndexOf(meta.upgradeId);
            if (idx >= 0 && idx < YG2.saves.metaUpgradeLevels.Count)
            {
                YG2.saves.metaUpgradeLevels[idx] = lvl + 1;
            }
            else
            {
                YG2.saves.metaUpgradeIds.Add(meta.upgradeId);
                YG2.saves.metaUpgradeLevels.Add(lvl + 1);
            }

            EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
            _platform?.SaveProgress(true);
            return true;
        }

        public IReadOnlyList<int> GetAlignedLevelsForCatalog()
        {
            _cachedLevels.Clear();
            if (_catalog != null && _catalog.metaUpgrades != null)
            {
                for (int i = 0; i < _catalog.metaUpgrades.Count; i++)
                {
                    MetaUpgradeData m = _catalog.metaUpgrades[i];
                    _cachedLevels.Add(m != null ? GetUpgradeLevel(m.upgradeId) : 0);
                }
            }
            return _cachedLevels;
        }
    }
}
