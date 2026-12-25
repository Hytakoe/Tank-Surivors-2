using System;
using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Meta
{
    public enum ChallengePassiveBonusType
    {
        DamagePct = 0,
        MaxHpPct = 1,
        MoveSpeedPct = 2,
        ScrapGainPct = 3,
        MagnetRadiusPct = 4
    }

    public readonly struct ChallengePassiveBonuses
    {
        public readonly float DamagePct;
        public readonly float MaxHpPct;
        public readonly float MoveSpeedPct;
        public readonly float ScrapGainPct;
        public readonly float MagnetRadiusPct;

        public ChallengePassiveBonuses(
            float damagePct,
            float maxHpPct,
            float moveSpeedPct,
            float scrapGainPct,
            float magnetRadiusPct)
        {
            DamagePct = damagePct;
            MaxHpPct = maxHpPct;
            MoveSpeedPct = moveSpeedPct;
            ScrapGainPct = scrapGainPct;
            MagnetRadiusPct = magnetRadiusPct;
        }

        public bool HasAny =>
            DamagePct > 0.0001f ||
            MaxHpPct > 0.0001f ||
            MoveSpeedPct > 0.0001f ||
            ScrapGainPct > 0.0001f ||
            MagnetRadiusPct > 0.0001f;
    }

    public readonly struct SpecialChallengeDefinition
    {
        public readonly string Id;
        public readonly string TitleKey;
        public readonly string ConditionKey;
        public readonly string HudLabelKey;
        public readonly string RewardDescKey;
        public readonly string TargetLevelLabelKey;

        // Целевая миссия
        public readonly bool IsEndlessTarget;
        public readonly int TargetStoryLevelIndex;
        public readonly string PreferredLevelId;

        // Боевые модификаторы
        public readonly float PlayerMaxHpMult;
        public readonly float PlayerDamageMult;
        public readonly bool DisableHealing;
        public readonly float EnemyHpMult;
        public readonly float EnemyDamageMult;
        public readonly float EnemySpeedMult;
        public readonly float EnemyAttackRateMult;
        public readonly float BossTimerMult;
        public readonly bool HasMaxPartRarityLimit;
        public readonly Rarity MaxPartRarity;
        public readonly int TargetBossKills;

        // Награда
        public readonly ChallengePassiveBonusType PassiveBonusType;
        public readonly float PassiveBonusValue;
        public readonly int RewardScrap;
        public readonly int RewardDroneShards;

        public SpecialChallengeDefinition(
            string id,
            string titleKey,
            string conditionKey,
            string hudLabelKey,
            string rewardDescKey,
            string targetLevelLabelKey,
            bool isEndlessTarget,
            int targetStoryLevelIndex,
            string preferredLevelId,
            float playerMaxHpMult,
            float playerDamageMult,
            bool disableHealing,
            float enemyHpMult,
            float enemyDamageMult,
            float enemySpeedMult,
            float enemyAttackRateMult,
            float bossTimerMult,
            bool hasMaxPartRarityLimit,
            Rarity maxPartRarity,
            int targetBossKills,
            ChallengePassiveBonusType passiveBonusType,
            float passiveBonusValue,
            int rewardScrap,
            int rewardDroneShards)
        {
            Id = id;
            TitleKey = titleKey;
            ConditionKey = conditionKey;
            HudLabelKey = hudLabelKey;
            RewardDescKey = rewardDescKey;
            TargetLevelLabelKey = targetLevelLabelKey;
            IsEndlessTarget = isEndlessTarget;
            TargetStoryLevelIndex = targetStoryLevelIndex;
            PreferredLevelId = preferredLevelId;
            PlayerMaxHpMult = playerMaxHpMult;
            PlayerDamageMult = playerDamageMult;
            DisableHealing = disableHealing;
            EnemyHpMult = enemyHpMult;
            EnemyDamageMult = enemyDamageMult;
            EnemySpeedMult = enemySpeedMult;
            EnemyAttackRateMult = enemyAttackRateMult;
            BossTimerMult = bossTimerMult;
            HasMaxPartRarityLimit = hasMaxPartRarityLimit;
            MaxPartRarity = maxPartRarity;
            TargetBossKills = targetBossKills;
            PassiveBonusType = passiveBonusType;
            PassiveBonusValue = passiveBonusValue;
            RewardScrap = rewardScrap;
            RewardDroneShards = rewardDroneShards;
        }
    }

    public struct ChallengeClaimResult
    {
        public bool Success;
        public string ChallengeId;
        public ChallengePassiveBonusType PassiveBonusType;
        public float PassiveBonusValue;
        public int GrantedScrap;
        public int GrantedShards;
    }

    public enum ChallengeCardStatus
    {
        Available = 0,
        Claimable = 1,
        Claimed = 2
    }

    /// <summary>
    /// Сервис уникальных испытаний (Special Challenges):
    /// - Каталог из 5 испытаний поверх существующих миссий и бесконечного режима.
    /// - Хранение прогресса и выданных наград в YG2.saves с мгновенным сохранением.
    /// - Кэшированный безмусорный расчёт постоянных пассивных бонусов GetPassiveBonuses().
    /// </summary>
    public sealed class SpecialChallengeService
    {
        public const string IdGlassCannon = "challenge_glass_cannon";
        public const string IdNoRepairs = "challenge_no_repairs";
        public const string IdOverdrive = "challenge_overdrive";
        public const string IdStockTank = "challenge_stock_tank";
        public const string IdTitanSlayer = "challenge_titan_slayer";

        private static readonly SpecialChallengeDefinition[] Catalog =
        {
            new SpecialChallengeDefinition(
                id: IdGlassCannon,
                titleKey: "ch_glass_cannon_title",
                conditionKey: "ch_glass_cannon_cond",
                hudLabelKey: "ch_glass_cannon_hud",
                rewardDescKey: "ch_glass_cannon_reward",
                targetLevelLabelKey: "ch_target_mission_1",
                isEndlessTarget: false,
                targetStoryLevelIndex: 0,
                preferredLevelId: "level_1_industrial_outpost",
                playerMaxHpMult: 0.50f,
                playerDamageMult: 1.40f,
                disableHealing: false,
                enemyHpMult: 1f,
                enemyDamageMult: 1f,
                enemySpeedMult: 1f,
                enemyAttackRateMult: 1f,
                bossTimerMult: 1f,
                hasMaxPartRarityLimit: false,
                maxPartRarity: Rarity.Mythic,
                targetBossKills: 0,
                passiveBonusType: ChallengePassiveBonusType.DamagePct,
                passiveBonusValue: 0.15f,
                rewardScrap: 250,
                rewardDroneShards: 10),

            new SpecialChallengeDefinition(
                id: IdOverdrive,
                titleKey: "ch_overdrive_title",
                conditionKey: "ch_overdrive_cond",
                hudLabelKey: "ch_overdrive_hud",
                rewardDescKey: "ch_overdrive_reward",
                targetLevelLabelKey: "ch_target_mission_2",
                isEndlessTarget: false,
                targetStoryLevelIndex: 1,
                preferredLevelId: "level_2_crimson_wasteland",
                playerMaxHpMult: 1f,
                playerDamageMult: 1f,
                disableHealing: false,
                enemyHpMult: 1f,
                enemyDamageMult: 1f,
                enemySpeedMult: 1.25f,
                enemyAttackRateMult: 1.25f,
                bossTimerMult: 0.80f,
                hasMaxPartRarityLimit: false,
                maxPartRarity: Rarity.Mythic,
                targetBossKills: 0,
                passiveBonusType: ChallengePassiveBonusType.MoveSpeedPct,
                passiveBonusValue: 0.12f,
                rewardScrap: 450,
                rewardDroneShards: 20),

            new SpecialChallengeDefinition(
                id: IdNoRepairs,
                titleKey: "ch_no_repairs_title",
                conditionKey: "ch_no_repairs_cond",
                hudLabelKey: "ch_no_repairs_hud",
                rewardDescKey: "ch_no_repairs_reward",
                targetLevelLabelKey: "ch_target_mission_3",
                isEndlessTarget: false,
                targetStoryLevelIndex: 2,
                preferredLevelId: "level_3_arctic_base",
                playerMaxHpMult: 1f,
                playerDamageMult: 1f,
                disableHealing: true,
                enemyHpMult: 1f,
                enemyDamageMult: 1f,
                enemySpeedMult: 1f,
                enemyAttackRateMult: 1f,
                bossTimerMult: 1f,
                hasMaxPartRarityLimit: false,
                maxPartRarity: Rarity.Mythic,
                targetBossKills: 0,
                passiveBonusType: ChallengePassiveBonusType.MaxHpPct,
                passiveBonusValue: 0.25f,
                rewardScrap: 350,
                rewardDroneShards: 15),

            new SpecialChallengeDefinition(
                id: IdStockTank,
                titleKey: "ch_stock_tank_title",
                conditionKey: "ch_stock_tank_cond",
                hudLabelKey: "ch_stock_tank_hud",
                rewardDescKey: "ch_stock_tank_reward",
                targetLevelLabelKey: "ch_target_mission_4",
                isEndlessTarget: false,
                targetStoryLevelIndex: 3,
                preferredLevelId: "level_4_alien_hivecore",
                playerMaxHpMult: 1f,
                playerDamageMult: 1f,
                disableHealing: false,
                enemyHpMult: 1f,
                enemyDamageMult: 1f,
                enemySpeedMult: 1f,
                enemyAttackRateMult: 1f,
                bossTimerMult: 1f,
                hasMaxPartRarityLimit: true,
                maxPartRarity: Rarity.Rare,
                targetBossKills: 0,
                passiveBonusType: ChallengePassiveBonusType.ScrapGainPct,
                passiveBonusValue: 0.20f,
                rewardScrap: 550,
                rewardDroneShards: 25),

            new SpecialChallengeDefinition(
                id: IdTitanSlayer,
                titleKey: "ch_titan_slayer_title",
                conditionKey: "ch_titan_slayer_cond",
                hudLabelKey: "ch_titan_slayer_hud",
                rewardDescKey: "ch_titan_slayer_reward",
                targetLevelLabelKey: "ch_target_mission_5",
                isEndlessTarget: false,
                targetStoryLevelIndex: 4,
                preferredLevelId: "level_5_toxic_swamp",
                playerMaxHpMult: 1f,
                playerDamageMult: 1f,
                disableHealing: false,
                enemyHpMult: 1.25f,
                enemyDamageMult: 1.25f,
                enemySpeedMult: 1f,
                enemyAttackRateMult: 1f,
                bossTimerMult: 1f,
                hasMaxPartRarityLimit: false,
                maxPartRarity: Rarity.Mythic,
                targetBossKills: 0,
                passiveBonusType: ChallengePassiveBonusType.MagnetRadiusPct,
                passiveBonusValue: 0.20f,
                rewardScrap: 1000,
                rewardDroneShards: 50)
        };

        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private readonly HangarUpgradeService _upgrades;

        private ChallengePassiveBonuses _cachedBonuses;
        private int _completedMask;
        private int _claimedMask;
        private int _completedCount;
        private int _unclaimedCount;

        public static int ChallengeCount => Catalog.Length;
        public int CompletedCount => _completedCount;
        public int UnclaimedRewardCount => _unclaimedCount;
        public bool HasUnclaimedRewards => _unclaimedCount > 0;
        public bool HasVisitedScreen => YG2.saves != null && YG2.saves.hasVisitedChallengesScreen;

        public SpecialChallengeService(
            GameCatalogDatabase catalog,
            IPlatformService platform,
            HangarUpgradeService upgrades)
        {
            _catalog = catalog;
            _platform = platform;
            _upgrades = upgrades;
            RefreshFromSaves();
        }

        public static ref readonly SpecialChallengeDefinition GetByIndex(int index) => ref Catalog[index];

        public static bool TryGetById(string challengeId, out SpecialChallengeDefinition definition)
        {
            if (!string.IsNullOrEmpty(challengeId))
            {
                for (int i = 0; i < Catalog.Length; i++)
                {
                    if (string.Equals(Catalog[i].Id, challengeId, StringComparison.Ordinal))
                    {
                        definition = Catalog[i];
                        return true;
                    }
                }
            }
            definition = default;
            return false;
        }

        /// <summary>
        /// Возвращает суммарные постоянные пассивные бонусы от всех испытаний с забранной наградой.
        /// Без аллокаций.
        /// </summary>
        public ChallengePassiveBonuses GetPassiveBonuses() => _cachedBonuses;

        public void RefreshFromSaves()
        {
            _completedMask = 0;
            _claimedMask = 0;
            _completedCount = 0;
            _unclaimedCount = 0;

            float dmg = 0f;
            float hp = 0f;
            float spd = 0f;
            float scrap = 0f;
            float magnet = 0f;

            var saves = YG2.saves;
            if (saves != null)
            {
                var completed = saves.completedChallengeIds;
                var claimed = saves.claimedChallengeRewardIds;

                for (int i = 0; i < Catalog.Length; i++)
                {
                    string id = Catalog[i].Id;
                    bool isCompleted = completed != null && ContainsOrdinal(completed, id);
                    bool isClaimed = claimed != null && ContainsOrdinal(claimed, id);
                    if (isClaimed) isCompleted = true;

                    int bit = 1 << i;
                    if (isCompleted)
                    {
                        _completedMask |= bit;
                        _completedCount++;
                        if (!isClaimed) _unclaimedCount++;
                    }
                    if (isClaimed)
                    {
                        _claimedMask |= bit;
                        switch (Catalog[i].PassiveBonusType)
                        {
                            case ChallengePassiveBonusType.DamagePct: dmg += Catalog[i].PassiveBonusValue; break;
                            case ChallengePassiveBonusType.MaxHpPct: hp += Catalog[i].PassiveBonusValue; break;
                            case ChallengePassiveBonusType.MoveSpeedPct: spd += Catalog[i].PassiveBonusValue; break;
                            case ChallengePassiveBonusType.ScrapGainPct: scrap += Catalog[i].PassiveBonusValue; break;
                            case ChallengePassiveBonusType.MagnetRadiusPct: magnet += Catalog[i].PassiveBonusValue; break;
                        }
                    }
                }
            }

            _cachedBonuses = new ChallengePassiveBonuses(dmg, hp, spd, scrap, magnet);
        }

        public bool IsCompleted(string challengeId)
        {
            int idx = FindIndex(challengeId);
            return idx >= 0 && (_completedMask & (1 << idx)) != 0;
        }

        public bool IsRewardClaimed(string challengeId)
        {
            int idx = FindIndex(challengeId);
            return idx >= 0 && (_claimedMask & (1 << idx)) != 0;
        }

        public ChallengeCardStatus GetStatus(int index)
        {
            if (index < 0 || index >= Catalog.Length) return ChallengeCardStatus.Available;
            int bit = 1 << index;
            if ((_claimedMask & bit) != 0) return ChallengeCardStatus.Claimed;
            if ((_completedMask & bit) != 0) return ChallengeCardStatus.Claimable;
            return ChallengeCardStatus.Available;
        }

        public ChallengeCardStatus GetStatus(string challengeId) => GetStatus(FindIndex(challengeId));

        /// <summary>
        /// Засчитывает прохождение испытания и немедленно сохраняет прогресс в YG2.saves.
        /// Возвращает true, если испытание пройдено впервые.
        /// </summary>
        public bool MarkCompleted(string challengeId, out bool isFirstCompletion)
        {
            isFirstCompletion = false;
            int idx = FindIndex(challengeId);
            if (idx < 0 || YG2.saves == null) return false;

            if (YG2.saves.completedChallengeIds == null)
                YG2.saves.completedChallengeIds = new List<string>();

            if (!ContainsOrdinal(YG2.saves.completedChallengeIds, challengeId))
            {
                YG2.saves.completedChallengeIds.Add(challengeId);
                isFirstCompletion = true;
                RefreshFromSaves();
                _platform?.SaveProgress(true);
                EventBus.Publish(new ChallengeStateChangedEvent());
                return true;
            }

            RefreshFromSaves();
            return true;
        }

        /// <summary>
        /// Выдаёт награду (постоянный пассивный бонус + Лом + Осколки) и немедленно сохраняет YG2.saves.
        /// </summary>
        public bool TryClaimReward(string challengeId, out ChallengeClaimResult result)
        {
            result = default;
            int idx = FindIndex(challengeId);
            if (idx < 0 || YG2.saves == null) return false;

            if (GetStatus(idx) != ChallengeCardStatus.Claimable) return false;

            ref readonly SpecialChallengeDefinition def = ref Catalog[idx];
            if (YG2.saves.claimedChallengeRewardIds == null)
                YG2.saves.claimedChallengeRewardIds = new List<string>();

            if (!ContainsOrdinal(YG2.saves.claimedChallengeRewardIds, def.Id))
            {
                YG2.saves.claimedChallengeRewardIds.Add(def.Id);
            }

            if (_upgrades != null)
            {
                if (def.RewardScrap > 0) _upgrades.AddScrap(def.RewardScrap, saveImmediately: false);
                if (def.RewardDroneShards > 0) _upgrades.AddDroneShards(def.RewardDroneShards, saveImmediately: false);
            }
            else
            {
                if (def.RewardScrap > 0)
                {
                    YG2.saves.scrapBalance += def.RewardScrap;
                    EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
                }
                if (def.RewardDroneShards > 0)
                {
                    if (YG2.saves.droneShards < 0) YG2.saves.droneShards = 0;
                    YG2.saves.droneShards += def.RewardDroneShards;
                    EventBus.Publish(new DroneShardsChangedEvent { TotalShards = YG2.saves.droneShards });
                }
            }

            RefreshFromSaves();
            _platform?.SaveProgress(true);
            EventBus.Publish(new ChallengeStateChangedEvent());

            result = new ChallengeClaimResult
            {
                Success = true,
                ChallengeId = def.Id,
                PassiveBonusType = def.PassiveBonusType,
                PassiveBonusValue = def.PassiveBonusValue,
                GrantedScrap = def.RewardScrap,
                GrantedShards = def.RewardDroneShards
            };
            return true;
        }

        public void MarkScreenVisited()
        {
            if (YG2.saves == null || YG2.saves.hasVisitedChallengesScreen) return;
            YG2.saves.hasVisitedChallengesScreen = true;
            _platform?.SaveProgress(true);
        }

        /// <summary>
        /// Находит подходящий LevelConfigData для испытания (по preferredLevelId или сюжетному индексу 0..4).
        /// </summary>
        public LevelConfigData FindTargetLevel(in SpecialChallengeDefinition def)
        {
            if (_catalog == null || _catalog.levels == null || _catalog.levels.Count == 0) return null;

            if (!string.IsNullOrEmpty(def.PreferredLevelId))
            {
                for (int i = 0; i < _catalog.levels.Count; i++)
                {
                    LevelConfigData lvl = _catalog.levels[i];
                    if (lvl != null && string.Equals(lvl.levelId, def.PreferredLevelId, StringComparison.OrdinalIgnoreCase))
                    {
                        return lvl;
                    }
                }
            }

            if (def.IsEndlessTarget)
            {
                for (int i = 0; i < _catalog.levels.Count; i++)
                {
                    LevelConfigData lvl = _catalog.levels[i];
                    if (lvl != null && lvl.isEndlessMode) return lvl;
                }
                return null;
            }

            int storyIndex = Mathf.Max(0, def.TargetStoryLevelIndex);
            for (int i = 0; i < _catalog.levels.Count; i++)
            {
                LevelConfigData lvl = _catalog.levels[i];
                if (lvl != null && !lvl.isEndlessMode && lvl.levelIndex == storyIndex)
                {
                    return lvl;
                }
            }

            // Запасной вариант по порядку среди сюжетных уровней
            int storyCounter = 0;
            for (int i = 0; i < _catalog.levels.Count; i++)
            {
                LevelConfigData lvl = _catalog.levels[i];
                if (lvl == null || lvl.isEndlessMode) continue;
                if (storyCounter == storyIndex) return lvl;
                storyCounter++;
            }

            return _catalog.levels[0];
        }

        public static string BuildPassiveSummaryText(in ChallengePassiveBonuses bonuses)
        {
            if (!bonuses.HasAny) return LocalizationService.T("ch_passive_summary_empty");

            var parts = new List<string>(5);
            if (bonuses.DamagePct > 0.0001f)
                parts.Add($"+{Mathf.RoundToInt(bonuses.DamagePct * 100f)}% {LocalizationService.T("stat_Damage")}");
            if (bonuses.MaxHpPct > 0.0001f)
                parts.Add($"+{Mathf.RoundToInt(bonuses.MaxHpPct * 100f)}% {LocalizationService.T("stat_MaxHp")}");
            if (bonuses.MoveSpeedPct > 0.0001f)
                parts.Add($"+{Mathf.RoundToInt(bonuses.MoveSpeedPct * 100f)}% {LocalizationService.T("stat_MoveSpeed")}");
            if (bonuses.ScrapGainPct > 0.0001f)
                parts.Add($"+{Mathf.RoundToInt(bonuses.ScrapGainPct * 100f)}% {LocalizationService.T("stat_ScrapGain")}");
            if (bonuses.MagnetRadiusPct > 0.0001f)
                parts.Add($"+{Mathf.RoundToInt(bonuses.MagnetRadiusPct * 100f)}% {LocalizationService.T("stat_MagnetRadius")}");

            return LocalizationService.Format("ch_passive_summary_prefix", string.Join("  /  ", parts));
        }

        public static string FormatPassiveBonusShort(ChallengePassiveBonusType type, float value)
        {
            int pct = Mathf.RoundToInt(value * 100f);
            string statName = type switch
            {
                ChallengePassiveBonusType.DamagePct => LocalizationService.T("stat_Damage"),
                ChallengePassiveBonusType.MaxHpPct => LocalizationService.T("stat_MaxHp"),
                ChallengePassiveBonusType.MoveSpeedPct => LocalizationService.T("stat_MoveSpeed"),
                ChallengePassiveBonusType.ScrapGainPct => LocalizationService.T("stat_ScrapGain"),
                ChallengePassiveBonusType.MagnetRadiusPct => LocalizationService.T("stat_MagnetRadius"),
                _ => string.Empty
            };
            return $"+{pct}% {statName}";
        }

        private static int FindIndex(string challengeId)
        {
            if (string.IsNullOrEmpty(challengeId)) return -1;
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (string.Equals(Catalog[i].Id, challengeId, StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }

        private static bool ContainsOrdinal(List<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

#if UNITY_EDITOR
        public string DebugCompleteNextChallenge()
        {
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (!IsCompleted(Catalog[i].Id))
                {
                    MarkCompleted(Catalog[i].Id, out _);
                    return Catalog[i].Id;
                }
            }
            return null;
        }

        public int DebugClaimAllCompletedRewards()
        {
            int claimed = 0;
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (TryClaimReward(Catalog[i].Id, out _))
                {
                    claimed++;
                }
            }
            return claimed;
        }

        public void DebugResetAllChallenges()
        {
            if (YG2.saves == null) return;
            YG2.saves.completedChallengeIds?.Clear();
            YG2.saves.claimedChallengeRewardIds?.Clear();
            YG2.saves.hasVisitedChallengesScreen = false;
            RefreshFromSaves();
            _platform?.SaveProgress(true);
            EventBus.Publish(new ChallengeStateChangedEvent());
        }
#endif
    }
}
