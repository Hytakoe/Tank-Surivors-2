using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core;
using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Meta
{
    /// <summary>
    /// Управляет постоянными мета-улучшениями танка в Ангаре за техно-лом,
    /// а также ежедневными UTC-лимитами синтеза Осколков и RV-снабжения.
    /// Немедленно сохраняет прогресс (п. 1.9).
    /// </summary>
    public sealed class HangarUpgradeService
    {
        public const int MaxShardSynthesisPerDay = 5;
        public const int ShardSynthesisRewardAmount = 5;
        private static readonly int[] ShardSynthesisCosts = { 1000, 1500, 2500, 4000, 6000 };

        public const int MaxFreeSupplyAdsPerDay = 5;
        private static readonly int[] FreeSupplyScrapByMaxLevel = { 150, 250, 350, 450, 600 };

        public const int MaxFreeShardsAdsPerDay = 2;
        public const int FreeShardsAdRewardAmount = 3;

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

        // ------------------------------------------------------------------
        // Синтезатор Осколков за Лом (дневной лимит по UTC: 5 обменов в сутки)
        // ------------------------------------------------------------------

        public int GetShardSynthesisClaimsToday()
        {
            if (YG2.saves == null) return MaxShardSynthesisPerDay;
            return GetDailyClaimCountUtc(
                YG2.saves.lastShardSynthesisUtcDate,
                YG2.saves.shardSynthesisClaimsToday,
                MaxShardSynthesisPerDay);
        }

        public int GetShardSynthesisRemainingToday()
        {
            int used = GetShardSynthesisClaimsToday();
            return Mathf.Max(0, MaxShardSynthesisPerDay - used);
        }

        public int GetCurrentShardSynthesisCost()
        {
            int used = GetShardSynthesisClaimsToday();
            int idx = Mathf.Clamp(used, 0, ShardSynthesisCosts.Length - 1);
            return ShardSynthesisCosts[idx];
        }

        public bool CanSynthesizeShards()
        {
            if (YG2.saves == null) return false;
            if (GetShardSynthesisRemainingToday() <= 0) return false;
            return YG2.saves.scrapBalance >= GetCurrentShardSynthesisCost();
        }

        public bool TrySynthesizeShards()
        {
            if (YG2.saves == null) return false;
            int used = GetShardSynthesisClaimsToday();
            if (used >= MaxShardSynthesisPerDay) return false;

            int cost = ShardSynthesisCosts[Mathf.Clamp(used, 0, ShardSynthesisCosts.Length - 1)];
            if (YG2.saves.scrapBalance < cost) return false;

            YG2.saves.scrapBalance -= cost;
            if (YG2.saves.droneShards < 0) YG2.saves.droneShards = 0;
            YG2.saves.droneShards += ShardSynthesisRewardAmount;
            YG2.saves.lastShardSynthesisUtcDate = GetTodayUtcDateString();
            YG2.saves.shardSynthesisClaimsToday = used + 1;

            EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
            EventBus.Publish(new DroneShardsChangedEvent { TotalShards = YG2.saves.droneShards });
            _platform?.SaveProgress(true);
            return true;
        }

        // ------------------------------------------------------------------
        // Бесплатный ящик снабжения за RV (скейлинг от макс. уровня, лимит 5/UTC)
        // ------------------------------------------------------------------

        public int GetFreeSupplyAdClaimsToday()
        {
            if (YG2.saves == null) return MaxFreeSupplyAdsPerDay;
            return GetDailyClaimCountUtc(
                YG2.saves.lastFreeSupplyAdUtcDate,
                YG2.saves.freeSupplyAdClaimsToday,
                MaxFreeSupplyAdsPerDay);
        }

        public int GetFreeSupplyAdRemainingToday()
        {
            int used = GetFreeSupplyAdClaimsToday();
            return Mathf.Max(0, MaxFreeSupplyAdsPerDay - used);
        }

        public int GetCurrentFreeSupplyScrapReward()
        {
            int maxUnlockedIndex = YG2.saves != null
                ? Mathf.Clamp(YG2.saves.highestUnlockedLevelIndex, 0, FreeSupplyScrapByMaxLevel.Length - 1)
                : 0;
            return FreeSupplyScrapByMaxLevel[maxUnlockedIndex];
        }

        public bool CanClaimFreeSupplyAd()
        {
            return YG2.saves != null && GetFreeSupplyAdRemainingToday() > 0;
        }

        public int ClaimFreeSupplyAdReward()
        {
            if (YG2.saves == null) return 0;
            int used = GetFreeSupplyAdClaimsToday();
            if (used >= MaxFreeSupplyAdsPerDay) return 0;

            int reward = GetCurrentFreeSupplyScrapReward();
            YG2.saves.scrapBalance += reward;
            YG2.saves.lastFreeSupplyAdUtcDate = GetTodayUtcDateString();
            YG2.saves.freeSupplyAdClaimsToday = used + 1;

            EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
            _platform?.SaveProgress(true);
            return reward;
        }

        // ------------------------------------------------------------------
        // Бесплатные Осколки за RV (общий дневной лимит по UTC: 2/сутки)
        // ------------------------------------------------------------------

        public int GetFreeShardsAdClaimsToday()
        {
            if (YG2.saves == null) return MaxFreeShardsAdsPerDay;
            return GetDailyClaimCountUtc(
                YG2.saves.lastFreeShardsAdUtcDate,
                YG2.saves.freeShardsAdClaimsToday,
                MaxFreeShardsAdsPerDay);
        }

        public int GetFreeShardsAdRemainingToday()
        {
            int used = GetFreeShardsAdClaimsToday();
            return Mathf.Max(0, MaxFreeShardsAdsPerDay - used);
        }

        public bool CanClaimFreeShardsAd()
        {
            return YG2.saves != null && GetFreeShardsAdRemainingToday() > 0;
        }

        public int ClaimFreeShardsAdReward()
        {
            if (YG2.saves == null) return 0;
            int used = GetFreeShardsAdClaimsToday();
            if (used >= MaxFreeShardsAdsPerDay) return 0;

            if (YG2.saves.droneShards < 0) YG2.saves.droneShards = 0;
            YG2.saves.droneShards += FreeShardsAdRewardAmount;
            YG2.saves.lastFreeShardsAdUtcDate = GetTodayUtcDateString();
            YG2.saves.freeShardsAdClaimsToday = used + 1;

            EventBus.Publish(new DroneShardsChangedEvent { TotalShards = YG2.saves.droneShards });
            _platform?.SaveProgress(true);
            return FreeShardsAdRewardAmount;
        }

        private static string GetTodayUtcDateString()
        {
            return DateTime.UtcNow.Date.ToString(DailyRewardService.UtcDateFormat, CultureInfo.InvariantCulture);
        }

        private static int GetDailyClaimCountUtc(string lastDateStr, int savedCount, int maxPerDay)
        {
            if (string.IsNullOrEmpty(lastDateStr))
            {
                return 0;
            }

            if (!DateTime.TryParseExact(
                lastDateStr,
                DailyRewardService.UtcDateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTime lastDate))
            {
                return 0;
            }

            DateTime todayUtc = DateTime.UtcNow.Date;
            if (todayUtc > lastDate.Date)
            {
                return 0;
            }

            // Защита от отката системных часов: считаем лимит исчерпанным до возврата даты.
            if (todayUtc < lastDate.Date)
            {
                return maxPerDay;
            }

            return Mathf.Clamp(savedCount, 0, maxPerDay);
        }
    }
}
