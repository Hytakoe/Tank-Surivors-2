using System;
using System.Collections.Generic;
using Game.Core;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Meta
{
    public readonly struct PassRewardDef
    {
        public readonly int Level; // 1..20
        public readonly int Scrap;
        public readonly int Shards;
        public readonly string TitleId;
        public readonly bool GrantsFrame;

        public PassRewardDef(int level, int scrap, int shards, string titleId = null, bool grantsFrame = false)
        {
            Level = level;
            Scrap = scrap;
            Shards = shards;
            TitleId = titleId;
            GrantsFrame = grantsFrame;
        }
    }

    public struct PassClaimResult
    {
        public bool Success;
        public int ClaimedCellsCount;
        public int GrantedScrap;
        public int GrantedShards;
        public bool GrantedFrame;
        public string UnlockedTitleId;
    }

    /// <summary>
    /// Локальный Пропуск Командира (20 уровней, Бесплатная + Премиум дорожки, без сезонного таймера).
    /// - Уровни 1..10: по 100 XP за уровень; 11..20: по 150 XP (итого 2 500 XP до 20-го уровня).
    /// - Битовые маски получения наград (zero-alloc, защита от дублей при перезапуске).
    /// - Подписка на DailyContractService.OnContractRewardClaimed (+45 / +90 XP).
    /// - Мгновенное сохранение YG2.SaveProgress() на любые изменения прогресса и выдачу наград.
    /// </summary>
    public sealed class CommanderPassService : IDisposable
    {
        public const int MaxLevel = 20;
        public const int Tier1MaxLevel = 10;
        public const int Tier1XpPerLevel = 100;
        public const int Tier2XpPerLevel = 150;
        public const int TotalXpForMaxLevel = Tier1MaxLevel * Tier1XpPerLevel + (MaxLevel - Tier1MaxLevel) * Tier2XpPerLevel; // 2500

        public const int XpPerDailyContract = 45;
        public const int XpPerDailyBonusChest = 90;
        public const int XpStoryThreat1Victory = 35;
        public const int XpStoryThreat2Victory = 50;
        public const int XpStoryThreat3Victory = 65;
        public const int XpStoryDefeatMinSeconds = 120;
        public const int XpStoryDefeatConsolation = 15;
        public const int XpEndlessPerBoss = 15;
        public const int XpEndlessMaxPerRun = 75;
        public const int XpChallengeVictory = 50;

        public const string CommanderPassFrameId = "pass_commander";

        public static readonly Color FrameAccentColor = new Color(0.24f, 0.92f, 0.86f, 1f);
        public static readonly Color FrameGoldAccent = new Color(0.98f, 0.80f, 0.28f, 1f);

        // Free track: 6 000 Scrap, 65 Shards + Vanguard Commander title (Lv. 20)
        private static readonly PassRewardDef[] FreeRewards =
        {
            new PassRewardDef(1,  200, 0),
            new PassRewardDef(2,    0, 3),
            new PassRewardDef(3,  300, 0),
            new PassRewardDef(4,    0, 4),
            new PassRewardDef(5,  400, 0),
            new PassRewardDef(6,    0, 4),
            new PassRewardDef(7,  450, 0),
            new PassRewardDef(8,    0, 5),
            new PassRewardDef(9,  500, 0),
            new PassRewardDef(10, 600, 6),
            new PassRewardDef(11, 550, 0),
            new PassRewardDef(12,   0, 6),
            new PassRewardDef(13, 600, 0),
            new PassRewardDef(14,   0, 7),
            new PassRewardDef(15, 600, 0),
            new PassRewardDef(16,   0, 7),
            new PassRewardDef(17, 600, 0),
            new PassRewardDef(18,   0, 8),
            new PassRewardDef(19, 600, 0),
            new PassRewardDef(20, 600, 15, AchievementCatalog.TitleVanguardCommander)
        };

        // Premium track: 12 000 Scrap, 320 Shards, exclusive Leaderboard Frame (Lv. 1), Grand Commander title (Lv. 20)
        private static readonly PassRewardDef[] PremiumRewards =
        {
            new PassRewardDef(1,     0, 15, null, grantsFrame: true),
            new PassRewardDef(2,   800, 10),
            new PassRewardDef(3,     0, 15),
            new PassRewardDef(4,   900,  0),
            new PassRewardDef(5,     0, 20),
            new PassRewardDef(6,  1000,  0),
            new PassRewardDef(7,     0, 20),
            new PassRewardDef(8,  1100,  0),
            new PassRewardDef(9,     0, 25),
            new PassRewardDef(10, 1200, 25),
            new PassRewardDef(11, 1300,  0),
            new PassRewardDef(12,    0, 25),
            new PassRewardDef(13, 1400,  0),
            new PassRewardDef(14,    0, 25),
            new PassRewardDef(15, 1400, 25),
            new PassRewardDef(16, 1400, 15),
            new PassRewardDef(17,    0, 25),
            new PassRewardDef(18, 1500,  0),
            new PassRewardDef(19,    0, 25),
            new PassRewardDef(20,    0, 50, AchievementCatalog.TitleGrandCommander)
        };

        private readonly IPlatformService _platform;
        private readonly HangarUpgradeService _upgrades;
        private readonly AchievementService _achievements;
        private readonly FeatureUnlockService _featureUnlocks;
        private DailyContractService _contracts;
        private bool _disposed;

        public bool IsUnlocked => _featureUnlocks != null && _featureUnlocks.IsUnlocked(GameFeatureId.CommanderPass);
        public int TotalXp => YG2.saves != null ? Mathf.Max(0, YG2.saves.commanderPassXp) : 0;
        public int CurrentLevel => GetLevelFromXp(TotalXp);
        public bool HasPremium => YG2.saves != null && YG2.saves.hasCommanderPassPremium;
        public bool HasUnlockedFrame => HasUnlockedPassFrameInSaves();

        public int LastRunXpEarned { get; private set; }
        public bool LastRunLeveledUp { get; private set; }
        public int LastRunNewLevel { get; private set; }

        public CommanderPassService(
            IPlatformService platform,
            HangarUpgradeService upgrades,
            AchievementService achievements,
            DailyContractService contracts,
            FeatureUnlockService featureUnlocks)
        {
            _platform = platform;
            _upgrades = upgrades;
            _achievements = achievements;
            _featureUnlocks = featureUnlocks;
            AttachContracts(contracts);
            SyncUnlockedTitlesFromClaims(saveIfChanged: false);
        }

        public void AttachContracts(DailyContractService contracts)
        {
            if (ReferenceEquals(_contracts, contracts)) return;
            if (_contracts != null)
            {
                _contracts.OnContractRewardClaimed -= HandleContractRewardClaimed;
            }
            _contracts = contracts;
            if (_contracts != null)
            {
                _contracts.OnContractRewardClaimed += HandleContractRewardClaimed;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_contracts != null)
            {
                _contracts.OnContractRewardClaimed -= HandleContractRewardClaimed;
                _contracts = null;
            }
        }

        public static bool IsPassFrameId(string frameId)
        {
            return !string.IsNullOrEmpty(frameId) &&
                   string.Equals(frameId, CommanderPassFrameId, StringComparison.Ordinal);
        }

        public static bool HasUnlockedPassFrameInSaves()
        {
            SavesYG s = YG2.saves;
            return s != null && s.hasCommanderPassPremium && (s.commanderPassPremiumClaimedMask & 1) != 0;
        }

        public static ref readonly PassRewardDef GetFreeReward(int levelOneBased)
        {
            int idx = Mathf.Clamp(levelOneBased - 1, 0, MaxLevel - 1);
            return ref FreeRewards[idx];
        }

        public static ref readonly PassRewardDef GetPremiumReward(int levelOneBased)
        {
            int idx = Mathf.Clamp(levelOneBased - 1, 0, MaxLevel - 1);
            return ref PremiumRewards[idx];
        }

        public static int GetXpForLevelSpan(int targetLevel)
        {
            if (targetLevel <= 0) return 0;
            return targetLevel <= Tier1MaxLevel ? Tier1XpPerLevel : Tier2XpPerLevel;
        }

        public static int GetCumulativeXpForLevel(int level)
        {
            int clamped = Mathf.Clamp(level, 0, MaxLevel);
            if (clamped <= Tier1MaxLevel) return clamped * Tier1XpPerLevel;
            return Tier1MaxLevel * Tier1XpPerLevel + (clamped - Tier1MaxLevel) * Tier2XpPerLevel;
        }

        public static int GetLevelFromXp(int totalXp)
        {
            if (totalXp <= 0) return 0;
            int tier1Total = Tier1MaxLevel * Tier1XpPerLevel;
            if (totalXp < tier1Total) return totalXp / Tier1XpPerLevel;
            if (totalXp >= TotalXpForMaxLevel) return MaxLevel;
            int afterTier1 = totalXp - tier1Total;
            return Mathf.Min(MaxLevel, Tier1MaxLevel + afterTier1 / Tier2XpPerLevel);
        }

        public void GetLevelProgress(out int level, out int currentInLevel, out int requiredForNext)
        {
            int xp = TotalXp;
            level = GetLevelFromXp(xp);
            if (level >= MaxLevel)
            {
                currentInLevel = Tier2XpPerLevel;
                requiredForNext = Tier2XpPerLevel;
                return;
            }
            int floorXp = GetCumulativeXpForLevel(level);
            requiredForNext = GetXpForLevelSpan(level + 1);
            currentInLevel = Mathf.Clamp(xp - floorXp, 0, requiredForNext);
        }

        public bool IsFreeClaimed(int levelOneBased)
        {
            if (YG2.saves == null || levelOneBased < 1 || levelOneBased > MaxLevel) return false;
            return (YG2.saves.commanderPassFreeClaimedMask & (1 << (levelOneBased - 1))) != 0;
        }

        public bool IsPremiumClaimed(int levelOneBased)
        {
            if (YG2.saves == null || levelOneBased < 1 || levelOneBased > MaxLevel) return false;
            return (YG2.saves.commanderPassPremiumClaimedMask & (1 << (levelOneBased - 1))) != 0;
        }

        public bool CanClaimFree(int levelOneBased)
        {
            if (YG2.saves == null || levelOneBased < 1 || levelOneBased > MaxLevel) return false;
            if (IsFreeClaimed(levelOneBased)) return false;
            return CurrentLevel >= levelOneBased;
        }

        public bool CanClaimPremium(int levelOneBased)
        {
            if (YG2.saves == null || !HasPremium || levelOneBased < 1 || levelOneBased > MaxLevel) return false;
            if (IsPremiumClaimed(levelOneBased)) return false;
            // Уровень 1 Премиум доступен сразу при покупке (мгновенная ценность: Рамка + 15 Осколков)
            if (levelOneBased == 1) return true;
            return CurrentLevel >= levelOneBased;
        }

        public int GetClaimableCount()
        {
            if (!IsUnlocked || YG2.saves == null) return 0;
            int count = 0;
            for (int lvl = 1; lvl <= MaxLevel; lvl++)
            {
                if (CanClaimFree(lvl)) count++;
                if (CanClaimPremium(lvl)) count++;
            }
            return count;
        }

        public bool HasClaimableRewards() => GetClaimableCount() > 0;

        public int GetFirstClaimableLevel()
        {
            for (int lvl = 1; lvl <= MaxLevel; lvl++)
            {
                if (CanClaimFree(lvl) || CanClaimPremium(lvl)) return lvl;
            }
            return Mathf.Clamp(CurrentLevel, 1, MaxLevel);
        }

        public void ResetLastRunStats()
        {
            LastRunXpEarned = 0;
            LastRunLeveledUp = false;
            LastRunNewLevel = CurrentLevel;
        }

        public int AddPassXp(int amount, bool saveImmediately = true)
        {
            if (!IsUnlocked || amount <= 0 || YG2.saves == null) return 0;

            int beforeXp = Mathf.Max(0, YG2.saves.commanderPassXp);
            int beforeLvl = GetLevelFromXp(beforeXp);
            int afterXp = Mathf.Min(TotalXpForMaxLevel, beforeXp + amount);
            int added = afterXp - beforeXp;

            if (added <= 0) return 0;

            YG2.saves.commanderPassXp = afterXp;
            int afterLvl = GetLevelFromXp(afterXp);

            if (saveImmediately) SaveNow();

            EventBus.Publish(new CommanderPassStateChangedEvent());
            if (afterLvl > beforeLvl)
            {
                EventBus.Publish(new ToastEvent
                {
                    Message = LocalizationService.Format("pass_toast_level_up", afterLvl),
                    AccentColor = FrameAccentColor
                });
            }
            return added;
        }

        public int AwardXpForRunEnd(
            bool isVictory,
            bool isEndless,
            bool isChallenge,
            int threatLevel,
            float survivalSeconds,
            int endlessBossKills,
            bool saveImmediately = false)
        {
            if (!IsUnlocked)
            {
                LastRunXpEarned = 0;
                LastRunLeveledUp = false;
                LastRunNewLevel = CurrentLevel;
                return 0;
            }

            int rawXp = 0;
            if (isChallenge)
            {
                if (isVictory) rawXp = XpChallengeVictory;
            }
            else if (isEndless)
            {
                rawXp = Mathf.Clamp(endlessBossKills * XpEndlessPerBoss, 0, XpEndlessMaxPerRun);
            }
            else if (isVictory)
            {
                rawXp = threatLevel >= 3
                    ? XpStoryThreat3Victory
                    : (threatLevel == 2 ? XpStoryThreat2Victory : XpStoryThreat1Victory);
            }
            else if (survivalSeconds >= XpStoryDefeatMinSeconds)
            {
                rawXp = XpStoryDefeatConsolation;
            }

            int beforeLvl = CurrentLevel;
            int actualAdded = rawXp > 0 ? AddPassXp(rawXp, saveImmediately: saveImmediately) : 0;
            int afterLvl = CurrentLevel;

            LastRunXpEarned = actualAdded;
            LastRunLeveledUp = afterLvl > beforeLvl;
            LastRunNewLevel = afterLvl;
            return actualAdded;
        }

        public void GrantPremiumAccess(bool saveImmediately = true)
        {
            if (YG2.saves == null) return;
            bool changed = !YG2.saves.hasCommanderPassPremium;
            YG2.saves.hasCommanderPassPremium = true;
            _featureUnlocks?.EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: true);
            if (changed && saveImmediately) SaveNow();
            EventBus.Publish(new CommanderPassStateChangedEvent());
        }

        public bool TryClaimFree(int levelOneBased, out PassClaimResult result)
        {
            result = default;
            if (!IsUnlocked || !CanClaimFree(levelOneBased)) return false;

            ApplyRewardCell(isPremium: false, levelOneBased, ref result);
            SaveNow();
            EventBus.Publish(new CommanderPassStateChangedEvent());
            return true;
        }

        public bool TryClaimPremium(int levelOneBased, out PassClaimResult result)
        {
            result = default;
            if (!IsUnlocked || !CanClaimPremium(levelOneBased)) return false;

            ApplyRewardCell(isPremium: true, levelOneBased, ref result);
            SaveNow();
            EventBus.Publish(new CommanderPassStateChangedEvent());
            if (result.GrantedFrame)
            {
                EventBus.Publish(new LeaderboardFrameChangedEvent
                {
                    FrameId = YG2.saves != null ? YG2.saves.selectedLeaderboardFrameId : CommanderPassFrameId
                });
            }
            return true;
        }

        public bool ClaimAllAvailable(out PassClaimResult totalResult)
        {
            totalResult = default;
            if (!IsUnlocked || YG2.saves == null) return false;

            bool any = false;
            for (int lvl = 1; lvl <= MaxLevel; lvl++)
            {
                if (CanClaimFree(lvl))
                {
                    ApplyRewardCell(isPremium: false, lvl, ref totalResult);
                    any = true;
                }
                if (CanClaimPremium(lvl))
                {
                    ApplyRewardCell(isPremium: true, lvl, ref totalResult);
                    any = true;
                }
            }

            if (!any) return false;

            SaveNow();
            EventBus.Publish(new CommanderPassStateChangedEvent());
            if (totalResult.GrantedFrame)
            {
                EventBus.Publish(new LeaderboardFrameChangedEvent
                {
                    FrameId = YG2.saves != null ? YG2.saves.selectedLeaderboardFrameId : CommanderPassFrameId
                });
            }
            return true;
        }

        private void ApplyRewardCell(bool isPremium, int levelOneBased, ref PassClaimResult agg)
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return;

            int bit = 1 << (levelOneBased - 1);
            if (isPremium) saves.commanderPassPremiumClaimedMask |= bit;
            else saves.commanderPassFreeClaimedMask |= bit;

            ref readonly PassRewardDef def = ref (isPremium ? ref GetPremiumReward(levelOneBased) : ref GetFreeReward(levelOneBased));

            if (def.Scrap > 0)
            {
                if (_upgrades != null) _upgrades.AddScrap(def.Scrap, saveImmediately: false);
                else
                {
                    saves.scrapBalance += def.Scrap;
                    EventBus.Publish(new ScrapChangedEvent { TotalScrap = saves.scrapBalance });
                }
            }

            if (def.Shards > 0)
            {
                // AddDroneShards НЕ триггерит боевой сценарий/диалог первого Осколка (BossOrMiniBossAndFirstShard).
                if (_upgrades != null) _upgrades.AddDroneShards(def.Shards, saveImmediately: false);
                else
                {
                    if (saves.droneShards < 0) saves.droneShards = 0;
                    saves.droneShards += def.Shards;
                    EventBus.Publish(new DroneShardsChangedEvent { TotalShards = saves.droneShards });
                }
            }

            if (!string.IsNullOrEmpty(def.TitleId))
            {
                GrantTitle(saves, def.TitleId);
                agg.UnlockedTitleId = def.TitleId;
            }

            if (def.GrantsFrame)
            {
                agg.GrantedFrame = true;
            }

            agg.Success = true;
            agg.ClaimedCellsCount++;
            agg.GrantedScrap += def.Scrap;
            agg.GrantedShards += def.Shards;
        }

        private void GrantTitle(SavesYG saves, string titleId)
        {
            if (saves == null || string.IsNullOrEmpty(titleId)) return;
            if (saves.unlockedTitleIds == null) saves.unlockedTitleIds = new List<string>();
            if (!saves.unlockedTitleIds.Contains(titleId))
            {
                saves.unlockedTitleIds.Add(titleId);
            }
            _achievements?.RefreshFromSaves();
            EventBus.Publish(new AchievementStateChangedEvent());
        }

        public void SyncUnlockedTitlesFromClaims(bool saveIfChanged = false)
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return;
            if (saves.unlockedTitleIds == null) saves.unlockedTitleIds = new List<string>();

            bool changed = false;
            if (IsFreeClaimed(MaxLevel) && !saves.unlockedTitleIds.Contains(AchievementCatalog.TitleVanguardCommander))
            {
                saves.unlockedTitleIds.Add(AchievementCatalog.TitleVanguardCommander);
                changed = true;
            }
            if (IsPremiumClaimed(MaxLevel) && !saves.unlockedTitleIds.Contains(AchievementCatalog.TitleGrandCommander))
            {
                saves.unlockedTitleIds.Add(AchievementCatalog.TitleGrandCommander);
                changed = true;
            }

            if (changed)
            {
                _achievements?.RefreshFromSaves();
                if (saveIfChanged) SaveNow();
            }
        }

        private void HandleContractRewardClaimed(bool isDailyBonusChest)
        {
            int xp = isDailyBonusChest ? XpPerDailyBonusChest : XpPerDailyContract;
            AddPassXp(xp, saveImmediately: true);
        }

        private void SaveNow()
        {
            if (_platform != null)
            {
                _platform.SaveProgress(true);
            }
            else if (YG2.isSDKEnabled)
            {
                YG2.SaveProgress();
            }
        }

#if UNITY_EDITOR
        public void DebugAddPassXp(int amount)
        {
            AddPassXp(amount, saveImmediately: true);
        }

        public void DebugResetPass()
        {
            if (YG2.saves == null) return;
            YG2.saves.commanderPassXp = 0;
            YG2.saves.hasCommanderPassPremium = false;
            YG2.saves.commanderPassFreeClaimedMask = 0;
            YG2.saves.commanderPassPremiumClaimedMask = 0;
            SaveNow();
            EventBus.Publish(new CommanderPassStateChangedEvent());
        }
#endif
    }
}
