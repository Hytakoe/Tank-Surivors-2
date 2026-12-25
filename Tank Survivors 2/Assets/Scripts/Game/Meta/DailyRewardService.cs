using System;
using System.Globalization;
using Game.Core;
using Game.Cosmetics;
using Game.Data;
using Game.Platform;
using YG;

namespace Game.Meta
{
    public enum DailyRewardType
    {
        Scrap = 0,
        Skin = 1,
        DroneShards = 2,
        UniqueDrone = 3
    }

    public enum DailyRewardCardState
    {
        Claimed = 0,
        AvailableToday = 1,
        Future = 2
    }

    public readonly struct DailyRewardEntry
    {
        public readonly int DayNumber;
        public readonly bool IsWeekOne;
        public readonly DailyRewardType RewardType;
        public readonly int ScrapAmount;
        public readonly int ShardsAmount;
        public readonly string SkinId;
        public readonly string UniqueDroneNameKey;

        public DailyRewardEntry(
            int dayNumber,
            bool isWeekOne,
            DailyRewardType rewardType,
            int scrapAmount,
            int shardsAmount,
            string skinId,
            string uniqueDroneNameKey)
        {
            DayNumber = dayNumber;
            IsWeekOne = isWeekOne;
            RewardType = rewardType;
            ScrapAmount = scrapAmount;
            ShardsAmount = shardsAmount;
            SkinId = skinId;
            UniqueDroneNameKey = uniqueDroneNameKey;
        }
    }

    public struct DailyClaimResult
    {
        public bool Success;
        public bool WasSkinCompensation;
        public int GrantedScrap;
        public int GrantedShards;
        public string UnlockedSkinId;
        public bool UnlockedUniqueDrone;
        public DailyRewardEntry Entry;
    }

    /// <summary>
    /// Управляет 7-дневным накопительным циклом ежедневных наград (UTC).
    /// Пропуск дня не сбрасывает прогресс. Откат системных часов блокирует выдачу.
    /// </summary>
    public sealed class DailyRewardService
    {
        public const int CycleLength = 7;
        public const string ShogunSkinId = "Skin_3D_Shogun";
        public const string UtcDateFormat = "yyyy-MM-dd";

        private static readonly DailyRewardEntry[] WeekOneRewards =
        {
            new DailyRewardEntry(1, true, DailyRewardType.Scrap, 150, 0, null, null),
            new DailyRewardEntry(2, true, DailyRewardType.Skin, 1000, 0, ShogunSkinId, null),
            new DailyRewardEntry(3, true, DailyRewardType.Scrap, 250, 0, null, null),
            new DailyRewardEntry(4, true, DailyRewardType.Scrap, 350, 0, null, null),
            new DailyRewardEntry(5, true, DailyRewardType.Scrap, 500, 0, null, null),
            new DailyRewardEntry(6, true, DailyRewardType.DroneShards, 0, 15, null, null),
            new DailyRewardEntry(7, true, DailyRewardType.UniqueDrone, 0, 25, null, "daily_reward_unique_drone_name")
        };

        private static readonly DailyRewardEntry[] RepeatWeekRewards =
        {
            new DailyRewardEntry(1, false, DailyRewardType.Scrap, 200, 0, null, null),
            new DailyRewardEntry(2, false, DailyRewardType.Scrap, 300, 0, null, null),
            new DailyRewardEntry(3, false, DailyRewardType.Scrap, 400, 0, null, null),
            new DailyRewardEntry(4, false, DailyRewardType.Scrap, 550, 0, null, null),
            new DailyRewardEntry(5, false, DailyRewardType.Scrap, 700, 0, null, null),
            new DailyRewardEntry(6, false, DailyRewardType.DroneShards, 0, 15, null, null),
            new DailyRewardEntry(7, false, DailyRewardType.DroneShards, 0, 25, null, null)
        };

        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private readonly HangarUpgradeService _upgrades;
        private readonly SkinLoadoutService _skins;

        public DailyRewardService(
            GameCatalogDatabase catalog,
            IPlatformService platform,
            HangarUpgradeService upgrades,
            SkinLoadoutService skins)
        {
            _catalog = catalog;
            _platform = platform;
            _upgrades = upgrades;
            _skins = skins;
        }

        public int TotalClaims => YG2.saves != null && YG2.saves.dailyRewardTotalClaims > 0
            ? YG2.saves.dailyRewardTotalClaims
            : 0;

        public bool HasUniqueDroneReward => YG2.saves != null && YG2.saves.hasDailyUniqueDroneReward;

        public bool IsClockRollbackDetected
        {
            get
            {
                if (!TryGetLastClaimDateUtc(out DateTime lastDate)) return false;
                return DateTime.UtcNow.Date < lastDate.Date;
            }
        }

        public bool CanClaimToday
        {
            get
            {
                if (YG2.saves == null) return false;
                if (!TryGetLastClaimDateUtc(out DateTime lastDate)) return true;
                DateTime todayUtc = DateTime.UtcNow.Date;
                return todayUtc > lastDate.Date;
            }
        }

        public int DisplayedWeekNumber
        {
            get
            {
                int refClaims = GetDisplayedBaseClaimCount();
                return (refClaims / CycleLength) + 1;
            }
        }

        public bool IsDisplayedWeekOne => DisplayedWeekNumber == 1;

        public TimeSpan GetTimeUntilNextUtcReset()
        {
            DateTime nowUtc = DateTime.UtcNow;
            DateTime nextMidnightUtc = nowUtc.Date.AddDays(1);
            TimeSpan diff = nextMidnightUtc - nowUtc;
            return diff > TimeSpan.Zero ? diff : TimeSpan.Zero;
        }

        public DailyRewardEntry GetEntryForDisplayedDay(int dayIndexZeroBased)
        {
            int idx = dayIndexZeroBased;
            if (idx < 0) idx = 0;
            if (idx >= CycleLength) idx = CycleLength - 1;
            return IsDisplayedWeekOne ? WeekOneRewards[idx] : RepeatWeekRewards[idx];
        }

        public DailyRewardCardState GetCardStateForDisplayedDay(int dayIndexZeroBased)
        {
            if (CanClaimToday)
            {
                int activeIdx = TotalClaims % CycleLength;
                if (dayIndexZeroBased < activeIdx) return DailyRewardCardState.Claimed;
                if (dayIndexZeroBased == activeIdx) return DailyRewardCardState.AvailableToday;
                return DailyRewardCardState.Future;
            }

            if (IsClockRollbackDetected)
            {
                int nextIdx = TotalClaims % CycleLength;
                if (dayIndexZeroBased < nextIdx) return DailyRewardCardState.Claimed;
                return DailyRewardCardState.Future;
            }

            int total = TotalClaims;
            if (total <= 0) return DailyRewardCardState.Future;

            int lastClaimedIdx = (total - 1) % CycleLength;
            return dayIndexZeroBased <= lastClaimedIdx ? DailyRewardCardState.Claimed : DailyRewardCardState.Future;
        }

        public bool IsSkinOwnedByPlayer(string skinId)
        {
            if (string.IsNullOrEmpty(skinId) || _skins == null) return false;
            TankSkinData skin = _catalog != null ? _catalog.FindSkinExact(skinId) : null;
            if (skin != null) return _skins.IsSkinOwned(skin);
            return YG2.saves != null && YG2.saves.ownedSkinIds != null && YG2.saves.ownedSkinIds.Contains(skinId);
        }

        public bool CanDoubleTodayReward()
        {
            return CanDoubleTodayReward(out _);
        }

        public bool CanDoubleTodayReward(out DailyRewardEntry todayEntry)
        {
            todayEntry = default;
            if (YG2.saves == null || !CanClaimToday) return false;

            int claimsBefore = TotalClaims;
            int weekNumber = (claimsBefore / CycleLength) + 1;
            int dayIndex = claimsBefore % CycleLength;
            bool isWeekOne = weekNumber == 1;
            todayEntry = isWeekOne ? WeekOneRewards[dayIndex] : RepeatWeekRewards[dayIndex];

            switch (todayEntry.RewardType)
            {
                case DailyRewardType.Scrap:
                    return todayEntry.ScrapAmount > 0;
                case DailyRewardType.DroneShards:
                    return todayEntry.ShardsAmount > 0;
                case DailyRewardType.UniqueDrone:
                    return todayEntry.ShardsAmount > 0;
                case DailyRewardType.Skin:
                    return IsSkinOwnedByPlayer(todayEntry.SkinId) && todayEntry.ScrapAmount > 0;
                default:
                    return false;
            }
        }

        public bool TryClaimToday(out DailyClaimResult result)
        {
            return TryClaimToday(out result, doubleCurrency: false);
        }

        public bool TryClaimToday(out DailyClaimResult result, bool doubleCurrency)
        {
            result = default;
            if (YG2.saves == null || !CanClaimToday) return false;

            int claimsBefore = TotalClaims;
            int weekNumber = (claimsBefore / CycleLength) + 1;
            int dayIndex = claimsBefore % CycleLength;
            bool isWeekOne = weekNumber == 1;
            DailyRewardEntry entry = isWeekOne ? WeekOneRewards[dayIndex] : RepeatWeekRewards[dayIndex];
            int mult = doubleCurrency ? 2 : 1;

            result.Success = true;
            result.Entry = entry;

            switch (entry.RewardType)
            {
                case DailyRewardType.Scrap:
                    int scrapAmt = entry.ScrapAmount * mult;
                    _upgrades?.AddScrap(scrapAmt, false);
                    result.GrantedScrap = scrapAmt;
                    break;

                case DailyRewardType.Skin:
                    bool alreadyOwned = IsSkinOwnedByPlayer(entry.SkinId);
                    if (alreadyOwned)
                    {
                        int compScrap = entry.ScrapAmount * mult;
                        _upgrades?.AddScrap(compScrap, false);
                        result.WasSkinCompensation = true;
                        result.GrantedScrap = compScrap;
                    }
                    else
                    {
                        _skins?.UnlockSkinFromReward(entry.SkinId, false, false);
                        result.UnlockedSkinId = entry.SkinId;
                    }
                    break;

                case DailyRewardType.DroneShards:
                    int shardsAmt = entry.ShardsAmount * mult;
                    _upgrades?.AddDroneShards(shardsAmt, false);
                    result.GrantedShards = shardsAmt;
                    break;

                case DailyRewardType.UniqueDrone:
                    YG2.saves.hasDailyUniqueDroneReward = true;
                    result.UnlockedUniqueDrone = true;
                    if (entry.ShardsAmount > 0)
                    {
                        int droneShardsAmt = entry.ShardsAmount * mult;
                        _upgrades?.AddDroneShards(droneShardsAmt, false);
                        result.GrantedShards = droneShardsAmt;
                    }
                    break;
            }

            YG2.saves.dailyRewardTotalClaims = claimsBefore + 1;
            YG2.saves.lastDailyRewardUtcDate = DateTime.UtcNow.Date.ToString(UtcDateFormat, CultureInfo.InvariantCulture);

            _platform?.SaveProgress(true);

            EventBus.Publish(new DailyRewardClaimedEvent
            {
                TotalClaims = YG2.saves.dailyRewardTotalClaims,
                WeekNumber = weekNumber,
                DayNumber = entry.DayNumber
            });
            EventBus.Publish(new DailyRewardStateChangedEvent());
            return true;
        }

        private int GetDisplayedBaseClaimCount()
        {
            int total = TotalClaims;
            if (!CanClaimToday && !IsClockRollbackDetected && total > 0)
            {
                return total - 1;
            }
            return total;
        }

        private static bool TryGetLastClaimDateUtc(out DateTime lastDate)
        {
            lastDate = default;
            if (YG2.saves == null || string.IsNullOrEmpty(YG2.saves.lastDailyRewardUtcDate))
            {
                return false;
            }

            return DateTime.TryParseExact(
                YG2.saves.lastDailyRewardUtcDate,
                UtcDateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out lastDate);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Только для тестирования в Unity Editor: сбрасывает дату последнего сбора,
        /// чтобы сразу забрать награду следующего дня в Play Mode.
        /// </summary>
        public void ResetDailyClaimTimerForTest()
        {
            if (YG2.saves == null) return;
            YG2.saves.lastDailyRewardUtcDate = string.Empty;
            _platform?.SaveProgress(true);
            EventBus.Publish(new DailyRewardStateChangedEvent());
        }

        /// <summary>
        /// Только для тестирования в Unity Editor: полностью сбрасывает счётчик дней и флаг дрона.
        /// </summary>
        public void ResetAllDailyProgressForTest()
        {
            if (YG2.saves == null) return;
            YG2.saves.dailyRewardTotalClaims = 0;
            YG2.saves.lastDailyRewardUtcDate = string.Empty;
            YG2.saves.hasDailyUniqueDroneReward = false;
            _platform?.SaveProgress(true);
            EventBus.Publish(new DailyRewardStateChangedEvent());
        }
#endif
    }
}
