using System;
using System.Globalization;
using Game.Core;
using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Meta
{
    public enum DailyContractMetric
    {
        Kills = 0,
        MiniBossKills = 1,
        FinalBossKills = 2,
        MaxKillStreak = 3,
        HullAbilityUses = 4,
        DynamicEventsCompleted = 5,
        SurvivalSeconds = 6,
        ExperimentalWeaponKills = 7,
        WalkerOrHoverKills = 8,
        SynergyActivated = 9,
        DroneDamage = 10
    }

    public readonly struct DailyContractDefinition
    {
        public readonly int Id;
        public readonly string TitleKey;
        public readonly string DescKey;
        public readonly DailyContractMetric Metric;
        public readonly int Target;
        public readonly int RewardScrap;
        public readonly int RewardShards;
        public readonly bool IsConditional;

        public DailyContractDefinition(
            int id,
            string titleKey,
            string descKey,
            DailyContractMetric metric,
            int target,
            int rewardScrap,
            int rewardShards,
            bool isConditional)
        {
            Id = id;
            TitleKey = titleKey;
            DescKey = descKey;
            Metric = metric;
            Target = target;
            RewardScrap = rewardScrap;
            RewardShards = rewardShards;
            IsConditional = isConditional;
        }
    }

    public struct DailyContractClaimResult
    {
        public bool Success;
        public bool IsBonusChest;
        public int ContractId;
        public int GrantedScrap;
        public int GrantedShards;
    }

    /// <summary>
    /// Сервис ежедневных боевых контрактов (3 квеста/день UTC + бонусный сундук 3/3).
    /// - Умная фильтрация пула: контракты на закрытые ветки SkillTree / Drones / Синергии не выпадают.
    /// - Zero-Allocation учёт прогресса в бою: простые int/float-поля с применением по завершении боя.
    /// - Если Дроны ещё не открыты, вместо Осколков начисляется эквивалент Лома (+150 за каждые 3 Осколка).
    /// - Хук OnContractRewardClaimed(bool isDailyBonusChest) для Пропуска Командира (Чат 10).
    /// </summary>
    public sealed class DailyContractService
    {
        public const int SlotsPerDay = 3;
        public const int BonusChestScrap = 1000;
        public const int BonusChestShards = 10;
        public const int ScrapPerShardFallback = 50; // +150 Лома за каждые 3 Осколка
        public const string UtcDateFormat = "yyyy-MM-dd";

        private static readonly DailyContractDefinition[] Templates =
        {
            // Универсальные (0..7)
            new DailyContractDefinition(0, "dc_kills_120_title", "dc_kills_120_desc", DailyContractMetric.Kills, 120, 300, 3, false),
            new DailyContractDefinition(1, "dc_kills_250_title", "dc_kills_250_desc", DailyContractMetric.Kills, 250, 450, 4, false),
            new DailyContractDefinition(2, "dc_miniboss_2_title", "dc_miniboss_2_desc", DailyContractMetric.MiniBossKills, 2, 350, 4, false),
            new DailyContractDefinition(3, "dc_finalboss_1_title", "dc_finalboss_1_desc", DailyContractMetric.FinalBossKills, 1, 500, 5, false),
            new DailyContractDefinition(4, "dc_streak_25_title", "dc_streak_25_desc", DailyContractMetric.MaxKillStreak, 25, 350, 3, false),
            new DailyContractDefinition(5, "dc_hull_ability_15_title", "dc_hull_ability_15_desc", DailyContractMetric.HullAbilityUses, 15, 300, 3, false),
            new DailyContractDefinition(6, "dc_events_2_title", "dc_events_2_desc", DailyContractMetric.DynamicEventsCompleted, 2, 400, 4, false),
            new DailyContractDefinition(7, "dc_survive_10m_title", "dc_survive_10m_desc", DailyContractMetric.SurvivalSeconds, 600, 350, 3, false),

            // Условные (8..11) — выпадают ТОЛЬКО если соответствующая система/ветка открыта
            new DailyContractDefinition(8, "dc_exp_weapon_80_title", "dc_exp_weapon_80_desc", DailyContractMetric.ExperimentalWeaponKills, 80, 400, 4, true),
            new DailyContractDefinition(9, "dc_walker_hover_100_title", "dc_walker_hover_100_desc", DailyContractMetric.WalkerOrHoverKills, 100, 450, 4, true),
            new DailyContractDefinition(10, "dc_synergy_1_title", "dc_synergy_1_desc", DailyContractMetric.SynergyActivated, 1, 350, 4, true),
            new DailyContractDefinition(11, "dc_drone_dmg_15k_title", "dc_drone_dmg_15k_desc", DailyContractMetric.DroneDamage, 15000, 400, 4, true)
        };

        private readonly IPlatformService _platform;
        private readonly HangarUpgradeService _upgrades;
        private readonly FeatureUnlockService _featureUnlocks;
        private readonly SkillTreeService _skillTree;
        private readonly DroneService _drones;

        private readonly int[] _eligiblePoolBuf = new int[Templates.Length];

        // Счётчики текущего забега (Zero-Allocation: только примитивные поля)
        private int _runKills;
        private int _runMiniBossKills;
        private int _runFinalBossKills;
        private int _runMaxStreak;
        private int _runHullAbilityUses;
        private int _runDynamicEvents;
        private float _flushedSurvivalSeconds;
        private float _flushedDroneDamage;
        private int _runExpWeaponKills;
        private int _runWalkerOrHoverKills;
        private int _runSynergyActivated;
        private bool _runHasPendingCounters;
        private bool _isTrackingActiveForRun;

        public bool IsUnlocked => _featureUnlocks != null && _featureUnlocks.IsUnlocked(GameFeatureId.DailyContracts);
        public int LastRunNewlyCompletedCount { get; private set; }

        /// <summary>
        /// Хук для Пропуска Командира (Чат 10).
        /// Аргумент isDailyBonusChest: false — за отдельный контракт, true — за бонусный сундук 3/3.
        /// </summary>
        public event Action<bool> OnContractRewardClaimed;

        public static int TemplateCount => Templates.Length;

        public bool AreDronesUnlocked =>
            (_featureUnlocks != null && _featureUnlocks.AreDronesUnlocked) ||
            (YG2.saves != null && YG2.saves.dronesUnlocked);

        public DailyContractService(
            IPlatformService platform,
            HangarUpgradeService upgrades,
            FeatureUnlockService featureUnlocks,
            SkillTreeService skillTree,
            DroneService drones)
        {
            _platform = platform;
            _upgrades = upgrades;
            _featureUnlocks = featureUnlocks;
            _skillTree = skillTree;
            _drones = drones;
            EnsureDailyContractsCurrent(saveIfChanged: false);
        }

        public static bool TryGetTemplateById(int id, out DailyContractDefinition def)
        {
            if (id >= 0 && id < Templates.Length)
            {
                def = Templates[id];
                return true;
            }
            def = default;
            return false;
        }

        public void EnsureDailyContractsCurrent(bool saveIfChanged = true)
        {
            if (!IsUnlocked) return;
            SavesYG saves = YG2.saves;
            if (saves == null) return;

            bool changed = EnsureSaveArraysValid(saves);

            DateTime todayUtc = DateTime.UtcNow.Date;
            string todayStr = todayUtc.ToString(UtcDateFormat, CultureInfo.InvariantCulture);

            bool needsRoll = false;
            if (string.IsNullOrEmpty(saves.dailyContractsUtcDate))
            {
                needsRoll = true;
            }
            else if (TryParseUtcDate(saves.dailyContractsUtcDate, out DateTime savedDate))
            {
                // При откате системных часов не перекручиваем контракты (защита от эксплоита)
                if (todayUtc > savedDate.Date)
                {
                    needsRoll = true;
                }
            }
            else
            {
                needsRoll = true;
            }

            if (!needsRoll && !HasThreeValidDistinctIds(saves.dailyContractIds))
            {
                needsRoll = true;
            }

            if (needsRoll)
            {
                RollContractsForDate(saves, todayUtc, todayStr);
                changed = true;
            }
            else
            {
                // На всякий случай приводим прогресс в безопасные границы
                for (int i = 0; i < SlotsPerDay; i++)
                {
                    if (saves.dailyContractProgress[i] < 0)
                    {
                        saves.dailyContractProgress[i] = 0;
                        changed = true;
                    }
                    if (TryGetTemplateById(saves.dailyContractIds[i], out DailyContractDefinition def))
                    {
                        if (saves.dailyContractProgress[i] > def.Target)
                        {
                            saves.dailyContractProgress[i] = def.Target;
                            changed = true;
                        }
                    }
                }
            }

            if (changed)
            {
                if (saveIfChanged) _platform?.SaveProgress(true);
                EventBus.Publish(new DailyContractStateChangedEvent());
            }
        }

        private void RollContractsForDate(SavesYG saves, DateTime dateUtc, string dateStr)
        {
            int eligibleCount = BuildEligibleTemplatePool();
            int seed = dateUtc.Year * 10000 + dateUtc.Month * 100 + dateUtc.Day;
            seed ^= 0x5A3C9E1B;
            uint rngState = (uint)seed;
            if (rngState == 0u) rngState = 0x13579BDFu;

            // Частичное тасование Фишера-Йейтса для выбора 3 разных контрактов без аллокаций
            int pickCount = Mathf.Min(SlotsPerDay, eligibleCount);
            for (int i = 0; i < pickCount; i++)
            {
                rngState = NextRng(rngState);
                int swapIdx = i + (int)(rngState % (uint)(eligibleCount - i));
                int tmp = _eligiblePoolBuf[i];
                _eligiblePoolBuf[i] = _eligiblePoolBuf[swapIdx];
                _eligiblePoolBuf[swapIdx] = tmp;
            }

            saves.dailyContractsUtcDate = dateStr;
            saves.dailyContractBonusChestClaimed = false;
            for (int i = 0; i < SlotsPerDay; i++)
            {
                saves.dailyContractIds[i] = i < pickCount ? _eligiblePoolBuf[i] : i;
                saves.dailyContractProgress[i] = 0;
                saves.dailyContractClaimed[i] = false;
            }
        }

        private static uint NextRng(uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }

        private int BuildEligibleTemplatePool()
        {
            int count = 0;
            for (int i = 0; i < Templates.Length; i++)
            {
                if (IsTemplateEligible(in Templates[i]))
                {
                    _eligiblePoolBuf[count++] = Templates[i].Id;
                }
            }
            return count;
        }

        private bool IsTemplateEligible(in DailyContractDefinition def)
        {
            if (!def.IsConditional) return true;

            switch (def.Metric)
            {
                case DailyContractMetric.ExperimentalWeaponKills:
                    return HasUnlockedAnyBranch(PartSlotType.Weapon, PartBranch.Laser, PartBranch.Plasma, PartBranch.Rocket);

                case DailyContractMetric.WalkerOrHoverKills:
                    return HasUnlockedAnyBranch(PartSlotType.Hull, PartBranch.Walker, PartBranch.Hover);

                case DailyContractMetric.SynergyActivated:
                    return IsAnySynergyAchievable();

                case DailyContractMetric.DroneDamage:
                    return AreDronesUnlocked;

                default:
                    return true;
            }
        }

        private bool HasUnlockedAnyBranch(PartSlotType slot, PartBranch b1, PartBranch b2, PartBranch b3 = (PartBranch)(-1))
        {
            if (_skillTree == null) return false;
            var nodes = _skillTree.GetNodesForSlot(slot);
            if (nodes == null) return false;
            for (int i = 0; i < nodes.Count; i++)
            {
                SkillTreeNodeInfo node = nodes[i];
                if (node == null) continue;
                if (node.Branch != b1 && node.Branch != b2 && node.Branch != b3) continue;
                if (_skillTree.IsPartUnlocked(node.ArchetypeId)) return true;
            }
            return false;
        }

        private bool IsAnySynergyAchievable()
        {
            bool dronesOpen = AreDronesUnlocked;
            bool hasWalker = HasUnlockedAnyBranch(PartSlotType.Hull, PartBranch.Walker, PartBranch.Walker);
            bool hasHover = HasUnlockedAnyBranch(PartSlotType.Hull, PartBranch.Hover, PartBranch.Hover);
            bool hasTacTurret = HasUnlockedAnyBranch(PartSlotType.Turret, PartBranch.TacticalTurret, PartBranch.TacticalTurret);
            bool hasPlasma = HasUnlockedAnyBranch(PartSlotType.Weapon, PartBranch.Plasma, PartBranch.Plasma);
            bool hasRocket = HasUnlockedAnyBranch(PartSlotType.Weapon, PartBranch.Rocket, PartBranch.Rocket);
            bool hasLaser = HasUnlockedAnyBranch(PartSlotType.Weapon, PartBranch.Laser, PartBranch.Laser);

            bool hasMira = dronesOpen && (_drones == null || _drones.IsDroneUnlocked(DroneService.StarterDroneId));
            bool hasKira = dronesOpen && _drones != null && _drones.IsDroneUnlocked("drone_kira");
            bool hasIris = dronesOpen && _drones != null && _drones.IsDroneUnlocked("drone_iris");
            bool hasNova = dronesOpen && _drones != null && _drones.IsDroneUnlocked("drone_nova");
            bool hasVolta = dronesOpen && _drones != null && _drones.IsDroneUnlocked(DroneService.DailyRewardDroneId);

            // Tracked и Kinetic — базовые ветки (всегда открыты).
            if ((hasHover ? 1 : 0) + (hasLaser ? 1 : 0) + (hasNova ? 1 : 0) >= 2) return true;      // EnergyCircuit
            if ((hasWalker ? 1 : 0) + (hasRocket ? 1 : 0) + (hasKira ? 1 : 0) >= 2) return true;    // SiegeBarrage
            if ((hasHover ? 1 : 0) + (hasPlasma ? 1 : 0) + (hasVolta ? 1 : 0) >= 2) return true;    // StormPulse
            if (1 + (hasLaser ? 1 : 0) + (hasIris ? 1 : 0) >= 2) return true;                       // CryoBastion
            if ((hasTacTurret ? 1 : 0) + 1 + (hasMira ? 1 : 0) >= 2) return true;                   // Fireline
            return false;
        }

        // ------------------------------------------------------------------
        // Запрос состояния и наград
        // ------------------------------------------------------------------

        public bool GetSlotData(
            int slotIndex,
            out DailyContractDefinition def,
            out int progress,
            out bool claimed,
            out bool completed)
        {
            def = default;
            progress = 0;
            claimed = false;
            completed = false;

            SavesYG saves = YG2.saves;
            if (saves == null || slotIndex < 0 || slotIndex >= SlotsPerDay) return false;
            EnsureSaveArraysValid(saves);

            if (!TryGetTemplateById(saves.dailyContractIds[slotIndex], out def)) return false;

            progress = Mathf.Clamp(saves.dailyContractProgress[slotIndex], 0, def.Target);
            claimed = saves.dailyContractClaimed[slotIndex];
            completed = progress >= def.Target;
            return true;
        }

        public int GetCompletedCount()
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return 0;
            EnsureSaveArraysValid(saves);
            int done = 0;
            for (int i = 0; i < SlotsPerDay; i++)
            {
                if (TryGetTemplateById(saves.dailyContractIds[i], out DailyContractDefinition def) &&
                    (saves.dailyContractClaimed[i] || saves.dailyContractProgress[i] >= def.Target))
                {
                    done++;
                }
            }
            return done;
        }

        public bool IsBonusChestClaimed => YG2.saves != null && YG2.saves.dailyContractBonusChestClaimed;

        public bool CanClaimBonusChest()
        {
            return IsUnlocked && YG2.saves != null && !YG2.saves.dailyContractBonusChestClaimed && GetCompletedCount() >= SlotsPerDay;
        }

        public int GetClaimableCount()
        {
            if (!IsUnlocked) return 0;
            SavesYG saves = YG2.saves;
            if (saves == null) return 0;
            EnsureSaveArraysValid(saves);

            int count = 0;
            int completed = 0;
            for (int i = 0; i < SlotsPerDay; i++)
            {
                if (!TryGetTemplateById(saves.dailyContractIds[i], out DailyContractDefinition def)) continue;
                bool isDone = saves.dailyContractClaimed[i] || saves.dailyContractProgress[i] >= def.Target;
                if (isDone) completed++;
                if (isDone && !saves.dailyContractClaimed[i]) count++;
            }
            if (completed >= SlotsPerDay && !saves.dailyContractBonusChestClaimed) count++;
            return count;
        }

        public bool HasClaimableRewards() => GetClaimableCount() > 0;

        public void GetEffectiveReward(int baseScrap, int baseShards, out int finalScrap, out int finalShards)
        {
            if (AreDronesUnlocked)
            {
                finalScrap = baseScrap;
                finalShards = baseShards;
            }
            else
            {
                // До разблокировки Дронов: эквивалент Лома (+150 за каждые 3 Осколка = 50 за 1 Осколок)
                finalScrap = baseScrap + baseShards * ScrapPerShardFallback;
                finalShards = 0;
            }
        }

        public bool TryClaimContract(int slotIndex, out DailyContractClaimResult result)
        {
            result = default;
            if (!IsUnlocked) return false;
            EnsureDailyContractsCurrent(saveIfChanged: false);

            SavesYG saves = YG2.saves;
            if (saves == null || slotIndex < 0 || slotIndex >= SlotsPerDay) return false;
            EnsureSaveArraysValid(saves);

            if (!TryGetTemplateById(saves.dailyContractIds[slotIndex], out DailyContractDefinition def)) return false;
            if (saves.dailyContractClaimed[slotIndex]) return false;
            if (saves.dailyContractProgress[slotIndex] < def.Target) return false;

            GetEffectiveReward(def.RewardScrap, def.RewardShards, out int grantScrap, out int grantShards);

            saves.dailyContractClaimed[slotIndex] = true;
            GrantCurrency(grantScrap, grantShards);
            _platform?.SaveProgress(true);

            result = new DailyContractClaimResult
            {
                Success = true,
                IsBonusChest = false,
                ContractId = def.Id,
                GrantedScrap = grantScrap,
                GrantedShards = grantShards
            };

            OnContractRewardClaimed?.Invoke(false);
            EventBus.Publish(new DailyContractStateChangedEvent());
            return true;
        }

        public bool TryClaimBonusChest(out DailyContractClaimResult result)
        {
            result = default;
            if (!IsUnlocked) return false;
            EnsureDailyContractsCurrent(saveIfChanged: false);

            SavesYG saves = YG2.saves;
            if (saves == null || !CanClaimBonusChest()) return false;

            GetEffectiveReward(BonusChestScrap, BonusChestShards, out int grantScrap, out int grantShards);

            saves.dailyContractBonusChestClaimed = true;
            GrantCurrency(grantScrap, grantShards);
            _platform?.SaveProgress(true);

            result = new DailyContractClaimResult
            {
                Success = true,
                IsBonusChest = true,
                ContractId = -1,
                GrantedScrap = grantScrap,
                GrantedShards = grantShards
            };

            OnContractRewardClaimed?.Invoke(true);
            EventBus.Publish(new DailyContractStateChangedEvent());
            return true;
        }

        private void GrantCurrency(int scrap, int shards)
        {
            if (_upgrades != null)
            {
                if (scrap > 0) _upgrades.AddScrap(scrap, saveImmediately: false);
                if (shards > 0) _upgrades.AddDroneShards(shards, saveImmediately: false);
                return;
            }

            if (YG2.saves == null) return;
            if (scrap > 0)
            {
                YG2.saves.scrapBalance += scrap;
                EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
            }
            if (shards > 0)
            {
                if (YG2.saves.droneShards < 0) YG2.saves.droneShards = 0;
                YG2.saves.droneShards += shards;
                EventBus.Publish(new DroneShardsChangedEvent { TotalShards = YG2.saves.droneShards });
            }
        }

        // ------------------------------------------------------------------
        // Zero-Allocation трекинг боевого забега (только int/float поля)
        // ------------------------------------------------------------------

        public void BeginRun()
        {
            _isTrackingActiveForRun = IsUnlocked;
            if (_isTrackingActiveForRun)
            {
                EnsureDailyContractsCurrent(saveIfChanged: false);
            }
            ResetRunCounters();
            _flushedSurvivalSeconds = 0f;
            _flushedDroneDamage = 0f;
            LastRunNewlyCompletedCount = 0;
        }

        public void ResetRunCounters()
        {
            _runKills = 0;
            _runMiniBossKills = 0;
            _runFinalBossKills = 0;
            _runMaxStreak = 0;
            _runHullAbilityUses = 0;
            _runDynamicEvents = 0;
            _runExpWeaponKills = 0;
            _runWalkerOrHoverKills = 0;
            _runSynergyActivated = 0;
            _runHasPendingCounters = false;
        }

        public void RecordEnemyKill(bool isMiniBoss, bool isExpWeapon, bool isWalkerOrHover)
        {
            if (!_isTrackingActiveForRun) return;
            _runKills++;
            if (isMiniBoss) _runMiniBossKills++;
            if (isExpWeapon) _runExpWeaponKills++;
            if (isWalkerOrHover) _runWalkerOrHoverKills++;
            _runHasPendingCounters = true;
        }

        public void RecordFinalBossKill()
        {
            if (!_isTrackingActiveForRun) return;
            _runFinalBossKills++;
            _runHasPendingCounters = true;
        }

        public void RecordKillStreak(int streak)
        {
            if (!_isTrackingActiveForRun) return;
            if (streak > _runMaxStreak)
            {
                _runMaxStreak = streak;
                _runHasPendingCounters = true;
            }
        }

        public void RecordHullAbilityUsed()
        {
            if (!_isTrackingActiveForRun) return;
            _runHullAbilityUses++;
            _runHasPendingCounters = true;
        }

        public void RecordDynamicEventCompleted()
        {
            if (!_isTrackingActiveForRun) return;
            _runDynamicEvents++;
            _runHasPendingCounters = true;
        }

        public void RecordSynergyActivated()
        {
            if (!_isTrackingActiveForRun) return;
            if (_runSynergyActivated == 0)
            {
                _runSynergyActivated = 1;
                _runHasPendingCounters = true;
            }
        }

        public void FlushRunProgress(float survivalSeconds, float droneDamage, bool isRunEnd, bool saveImmediately = true)
        {
            if (!_isTrackingActiveForRun || !IsUnlocked)
            {
                if (isRunEnd)
                {
                    ResetRunCounters();
                    _flushedSurvivalSeconds = 0f;
                    _flushedDroneDamage = 0f;
                    LastRunNewlyCompletedCount = 0;
                    _isTrackingActiveForRun = false;
                }
                return;
            }

            EnsureDailyContractsCurrent(saveIfChanged: false);

            SavesYG saves = YG2.saves;
            if (saves == null)
            {
                if (isRunEnd) ResetRunCounters();
                return;
            }
            EnsureSaveArraysValid(saves);

            int deltaSurvivalSec = Mathf.FloorToInt(Mathf.Max(0f, survivalSeconds - _flushedSurvivalSeconds));
            int deltaDroneDmg = Mathf.FloorToInt(Mathf.Max(0f, droneDamage - _flushedDroneDamage));
            if (deltaSurvivalSec > 0 || deltaDroneDmg > 0)
            {
                _runHasPendingCounters = true;
            }

            if (!_runHasPendingCounters && !isRunEnd) return;

            int newlyCompleted = 0;
            bool dirty = false;

            for (int i = 0; i < SlotsPerDay; i++)
            {
                if (!TryGetTemplateById(saves.dailyContractIds[i], out DailyContractDefinition def)) continue;
                int before = Mathf.Clamp(saves.dailyContractProgress[i], 0, def.Target);
                if (before >= def.Target || saves.dailyContractClaimed[i]) continue;

                int after = before;
                switch (def.Metric)
                {
                    case DailyContractMetric.Kills:
                        after = before + _runKills;
                        break;
                    case DailyContractMetric.MiniBossKills:
                        after = before + _runMiniBossKills;
                        break;
                    case DailyContractMetric.FinalBossKills:
                        after = before + _runFinalBossKills;
                        break;
                    case DailyContractMetric.MaxKillStreak:
                        if (_runMaxStreak > after) after = _runMaxStreak;
                        break;
                    case DailyContractMetric.HullAbilityUses:
                        after = before + _runHullAbilityUses;
                        break;
                    case DailyContractMetric.DynamicEventsCompleted:
                        after = before + _runDynamicEvents;
                        break;
                    case DailyContractMetric.SurvivalSeconds:
                        after = before + deltaSurvivalSec;
                        break;
                    case DailyContractMetric.ExperimentalWeaponKills:
                        after = before + _runExpWeaponKills;
                        break;
                    case DailyContractMetric.WalkerOrHoverKills:
                        after = before + _runWalkerOrHoverKills;
                        break;
                    case DailyContractMetric.SynergyActivated:
                        if (_runSynergyActivated > 0) after = def.Target;
                        break;
                    case DailyContractMetric.DroneDamage:
                        after = before + deltaDroneDmg;
                        break;
                }

                if (after > def.Target) after = def.Target;
                if (after != before)
                {
                    saves.dailyContractProgress[i] = after;
                    dirty = true;
                    if (after >= def.Target)
                    {
                        newlyCompleted++;
                    }
                }
            }

            if (deltaSurvivalSec > 0) _flushedSurvivalSeconds += deltaSurvivalSec;
            if (deltaDroneDmg > 0) _flushedDroneDamage += deltaDroneDmg;

            if (isRunEnd)
            {
                LastRunNewlyCompletedCount += newlyCompleted;
                ResetRunCounters();
                _flushedSurvivalSeconds = 0f;
                _flushedDroneDamage = 0f;
                _isTrackingActiveForRun = false;
            }
            else if (dirty)
            {
                LastRunNewlyCompletedCount += newlyCompleted;
                ResetRunCounters();
            }

            if (dirty)
            {
                if (saveImmediately) _platform?.SaveProgress(true);
                EventBus.Publish(new DailyContractStateChangedEvent());
            }
        }

        // ------------------------------------------------------------------
        // Утилиты безопасности сохранений
        // ------------------------------------------------------------------

        private static bool EnsureSaveArraysValid(SavesYG saves)
        {
            bool changed = false;
            if (saves.dailyContractIds == null || saves.dailyContractIds.Length != SlotsPerDay)
            {
                saves.dailyContractIds = new[] { -1, -1, -1 };
                changed = true;
            }
            if (saves.dailyContractProgress == null || saves.dailyContractProgress.Length != SlotsPerDay)
            {
                saves.dailyContractProgress = new int[SlotsPerDay];
                changed = true;
            }
            if (saves.dailyContractClaimed == null || saves.dailyContractClaimed.Length != SlotsPerDay)
            {
                saves.dailyContractClaimed = new bool[SlotsPerDay];
                changed = true;
            }
            return changed;
        }

        private static bool HasThreeValidDistinctIds(int[] ids)
        {
            if (ids == null || ids.Length != SlotsPerDay) return false;
            for (int i = 0; i < SlotsPerDay; i++)
            {
                if (ids[i] < 0 || ids[i] >= Templates.Length) return false;
                for (int j = i + 1; j < SlotsPerDay; j++)
                {
                    if (ids[i] == ids[j]) return false;
                }
            }
            return true;
        }

        private static bool TryParseUtcDate(string raw, out DateTime parsed)
        {
            return DateTime.TryParseExact(
                raw,
                UtcDateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out parsed);
        }

#if UNITY_EDITOR
        public void DebugForceRerollToday()
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return;
            EnsureSaveArraysValid(saves);
            DateTime todayUtc = DateTime.UtcNow.Date;
            RollContractsForDate(saves, todayUtc, todayUtc.ToString(UtcDateFormat, CultureInfo.InvariantCulture));
            _platform?.SaveProgress(true);
            EventBus.Publish(new DailyContractStateChangedEvent());
        }

        public void DebugCompleteAllContracts()
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return;
            EnsureDailyContractsCurrent(saveIfChanged: false);
            for (int i = 0; i < SlotsPerDay; i++)
            {
                if (TryGetTemplateById(saves.dailyContractIds[i], out DailyContractDefinition def))
                {
                    saves.dailyContractProgress[i] = def.Target;
                }
            }
            _platform?.SaveProgress(true);
            EventBus.Publish(new DailyContractStateChangedEvent());
        }
#endif
    }
}
