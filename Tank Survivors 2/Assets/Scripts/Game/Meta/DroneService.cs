using System;
using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Meta
{
    /// <summary>
    /// Мета-сервис боевых дронов-помощников:
    /// - автоматическая синхронизация стартового дрона (Мира) при dronesUnlocked == true
    /// - автоматическая разблокировка наградного дрона (Вольта) при hasDailyUniqueDroneReward == true
    /// - разблокировка, переключение, прокачка уровней 1..5 и mastery 1..5 за Осколки
    /// - мгновенное сохранение и публикация событий в EventBus
    /// Zero-Allocation при запросах в рантайме.
    /// </summary>
    public sealed class DroneService : IDisposable
    {
        public const string StarterDroneId = "drone_mira";
        public const string DailyRewardDroneId = "drone_volta";

        private static readonly DroneData[] EmptyDroneList = Array.Empty<DroneData>();

        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private readonly DroneProgressEntry _fallbackEntry = new DroneProgressEntry();
        private bool _disposed;

        public string EquippedDroneId => YG2.saves != null ? YG2.saves.equippedDroneId : string.Empty;
        public int DroneShardsBalance => YG2.saves != null ? Mathf.Max(0, YG2.saves.droneShards) : 0;

        public DroneService(GameCatalogDatabase catalog, IPlatformService platform)
        {
            _catalog = catalog;
            _platform = platform;

            EventBus.Subscribe<DailyRewardClaimedEvent>(OnDailyRewardClaimed);
            EventBus.Subscribe<FeatureUnlockedEvent>(OnFeatureUnlocked);

            SyncFromSaves(saveIfChanged: true);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            EventBus.Unsubscribe<DailyRewardClaimedEvent>(OnDailyRewardClaimed);
            EventBus.Unsubscribe<FeatureUnlockedEvent>(OnFeatureUnlocked);
        }

        private void OnDailyRewardClaimed(DailyRewardClaimedEvent evt)
        {
            SyncFromSaves(saveIfChanged: true);
        }

        private void OnFeatureUnlocked(FeatureUnlockedEvent evt)
        {
            if (evt.Feature == GameFeatureId.Drones)
            {
                SyncFromSaves(saveIfChanged: true);
            }
        }

        /// <summary>
        /// Синхронизирует прогресс дронов с флагами YG2.saves:
        /// - если dronesUnlocked == true -> Мира разблокирована (ур. 1) и экипируется, если никто не выбран;
        /// - если hasDailyUniqueDroneReward == true -> Вольта разблокирована (ур. 1).
        /// </summary>
        public void SyncFromSaves(bool saveIfChanged = true)
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return;

            if (saves.droneProgress == null)
            {
                saves.droneProgress = new List<DroneProgressEntry>(5);
            }

            bool changed = false;
            bool newlyUnlockedMira = false;
            bool newlyUnlockedVolta = false;
            bool equippedChanged = false;

            // 1. Нормализация существующих записей
            for (int i = 0; i < saves.droneProgress.Count; i++)
            {
                DroneProgressEntry entry = saves.droneProgress[i];
                if (entry == null || string.IsNullOrEmpty(entry.id)) continue;

                DroneData data = FindDroneData(entry.id);
                int maxLvl = data != null ? Mathf.Max(1, data.maxLevel) : 5;
                int maxMastery = data != null ? Mathf.Max(0, data.maxAbilityMasteryLevel) : 5;

                int clampedLvl = Mathf.Clamp(entry.level, 1, maxLvl);
                if (clampedLvl != entry.level)
                {
                    entry.level = clampedLvl;
                    changed = true;
                }

                int clampedMastery = clampedLvl >= maxLvl
                    ? Mathf.Clamp(entry.masteryLevel, 0, maxMastery)
                    : 0;
                if (clampedMastery != entry.masteryLevel)
                {
                    entry.masteryLevel = clampedMastery;
                    changed = true;
                }
            }

            // 2. Стартовый дрон Мира при разблокировке системы дронов
            if (saves.dronesUnlocked)
            {
                DroneProgressEntry mira = GetOrCreateEntry(StarterDroneId);
                if (!mira.unlocked)
                {
                    mira.unlocked = true;
                    if (mira.level < 1) mira.level = 1;
                    newlyUnlockedMira = true;
                    changed = true;
                }
                else if (mira.level < 1)
                {
                    mira.level = 1;
                    changed = true;
                }

                // Авто-экипировка Миры, если никакой дрон не выбран
                if (string.IsNullOrEmpty(saves.equippedDroneId))
                {
                    saves.equippedDroneId = StarterDroneId;
                    equippedChanged = true;
                    changed = true;
                }
            }

            // 3. Грозовой дрон Вольта при получении награды 7-го дня (DailyRewardService)
            if (saves.hasDailyUniqueDroneReward)
            {
                DroneProgressEntry volta = GetOrCreateEntry(DailyRewardDroneId);
                if (!volta.unlocked)
                {
                    volta.unlocked = true;
                    if (volta.level < 1) volta.level = 1;
                    newlyUnlockedVolta = true;
                    changed = true;
                }
                else if (volta.level < 1)
                {
                    volta.level = 1;
                    changed = true;
                }
            }

            // 4. Защита от невалидного equippedDroneId
            if (!string.IsNullOrEmpty(saves.equippedDroneId))
            {
                DroneProgressEntry eq = FindEntry(saves.equippedDroneId);
                if (eq == null || !eq.unlocked)
                {
                    if (saves.dronesUnlocked && IsDroneUnlocked(StarterDroneId))
                    {
                        saves.equippedDroneId = StarterDroneId;
                    }
                    else
                    {
                        saves.equippedDroneId = string.Empty;
                    }
                    equippedChanged = true;
                    changed = true;
                }
            }

            if (changed && saveIfChanged)
            {
                _platform?.SaveProgress(true);
            }

            if (newlyUnlockedMira)
            {
                EventBus.Publish(new DroneUnlockedEvent { DroneId = StarterDroneId });
                EventBus.Publish(new DroneStateChangedEvent { DroneId = StarterDroneId });
            }
            if (newlyUnlockedVolta)
            {
                EventBus.Publish(new DroneUnlockedEvent { DroneId = DailyRewardDroneId });
                EventBus.Publish(new DroneStateChangedEvent { DroneId = DailyRewardDroneId });
            }
            if (equippedChanged)
            {
                EventBus.Publish(new DroneEquippedChangedEvent { DroneId = saves.equippedDroneId });
                EventBus.Publish(new DroneStateChangedEvent { DroneId = saves.equippedDroneId });
            }
        }

        public IReadOnlyList<DroneData> GetAllDrones()
        {
            if (_catalog == null || _catalog.drones == null) return EmptyDroneList;
            return _catalog.drones;
        }

        public DroneData GetDroneData(string id)
        {
            return FindDroneData(id);
        }

        public DroneData GetEquippedDrone()
        {
            SavesYG saves = YG2.saves;
            if (saves == null || string.IsNullOrEmpty(saves.equippedDroneId)) return null;
            if (!IsDroneUnlocked(saves.equippedDroneId)) return null;
            return FindDroneData(saves.equippedDroneId);
        }

        public DroneProgressEntry GetProgress(string id)
        {
            DroneProgressEntry existing = FindEntry(id);
            if (existing != null) return existing;

            _fallbackEntry.id = id ?? string.Empty;
            _fallbackEntry.unlocked = false;
            _fallbackEntry.level = 1;
            _fallbackEntry.masteryLevel = 0;
            return _fallbackEntry;
        }

        public bool IsDroneUnlocked(string id)
        {
            if (string.IsNullOrEmpty(id) || YG2.saves == null) return false;
            DroneProgressEntry entry = FindEntry(id);
            if (entry != null && entry.unlocked) return true;

            if (id == DailyRewardDroneId && YG2.saves.hasDailyUniqueDroneReward) return true;
            if (id == StarterDroneId && YG2.saves.dronesUnlocked) return true;
            return false;
        }

        public bool CanUnlockDrone(string id)
        {
            if (string.IsNullOrEmpty(id) || YG2.saves == null) return false;
            if (IsDroneUnlocked(id)) return false;

            DroneData data = FindDroneData(id);
            if (data == null) return false;

            switch (data.unlockType)
            {
                case DroneUnlockType.Starter:
                    return YG2.saves.dronesUnlocked;
                case DroneUnlockType.DailyReward:
                    return YG2.saves.hasDailyUniqueDroneReward;
                case DroneUnlockType.Shards:
                    return YG2.saves.droneShards >= Mathf.Max(0, data.unlockShardCost);
                default:
                    return false;
            }
        }

        public bool UnlockDrone(string id)
        {
            SavesYG saves = YG2.saves;
            if (saves == null || string.IsNullOrEmpty(id)) return false;

            DroneProgressEntry existing = FindEntry(id);
            if (existing != null && existing.unlocked) return false;

            DroneData data = FindDroneData(id);
            if (data == null) return false;

            int shardCost = 0;
            switch (data.unlockType)
            {
                case DroneUnlockType.Starter:
                    if (!saves.dronesUnlocked) return false;
                    break;

                case DroneUnlockType.DailyReward:
                    if (!saves.hasDailyUniqueDroneReward) return false;
                    break;

                case DroneUnlockType.Shards:
                    shardCost = Mathf.Max(0, data.unlockShardCost);
                    if (saves.droneShards < shardCost) return false;
                    break;

                default:
                    return false;
            }

            if (shardCost > 0)
            {
                saves.droneShards -= shardCost;
                EventBus.Publish(new DroneShardsChangedEvent { TotalShards = saves.droneShards });
            }

            DroneProgressEntry entry = GetOrCreateEntry(id);
            entry.unlocked = true;
            entry.level = Mathf.Max(1, entry.level);
            entry.masteryLevel = Mathf.Max(0, entry.masteryLevel);

            if (string.IsNullOrEmpty(saves.equippedDroneId))
            {
                saves.equippedDroneId = id;
                EventBus.Publish(new DroneEquippedChangedEvent { DroneId = id });
            }

            _platform?.SaveProgress(true);
            EventBus.Publish(new DroneUnlockedEvent { DroneId = id });
            EventBus.Publish(new DroneStateChangedEvent { DroneId = id });
            return true;
        }

        public bool EquipDrone(string id)
        {
            SavesYG saves = YG2.saves;
            if (saves == null || string.IsNullOrEmpty(id)) return false;

            // Если дрон ещё не синхронизирован, но положен по флагам — досинхронизируем
            SyncFromSaves(saveIfChanged: false);

            if (!IsDroneUnlocked(id)) return false;
            if (saves.equippedDroneId == id) return true;

            saves.equippedDroneId = id;
            _platform?.SaveProgress(true);
            EventBus.Publish(new DroneEquippedChangedEvent { DroneId = id });
            EventBus.Publish(new DroneStateChangedEvent { DroneId = id });
            return true;
        }

        public bool CanUpgradeDroneLevel(string id)
        {
            SavesYG saves = YG2.saves;
            if (saves == null || string.IsNullOrEmpty(id) || !IsDroneUnlocked(id)) return false;

            DroneData data = FindDroneData(id);
            if (data == null) return false;

            DroneProgressEntry entry = GetProgress(id);
            if (entry.level >= data.maxLevel) return false;

            int cost = data.GetUpgradeCostForNextLevel(entry.level);
            return cost >= 0 && saves.droneShards >= cost;
        }

        public bool UpgradeDroneLevel(string id)
        {
            SavesYG saves = YG2.saves;
            if (saves == null || string.IsNullOrEmpty(id)) return false;

            DroneData data = FindDroneData(id);
            if (data == null) return false;

            DroneProgressEntry entry = FindEntry(id);
            if (entry == null || !entry.unlocked) return false;
            if (entry.level >= data.maxLevel) return false;

            int cost = data.GetUpgradeCostForNextLevel(entry.level);
            if (cost < 0 || saves.droneShards < cost) return false;

            if (cost > 0)
            {
                saves.droneShards -= cost;
                EventBus.Publish(new DroneShardsChangedEvent { TotalShards = saves.droneShards });
            }

            entry.level = Mathf.Clamp(entry.level + 1, 1, data.maxLevel);
            _platform?.SaveProgress(true);

            EventBus.Publish(new DroneUpgradedEvent
            {
                DroneId = id,
                Level = entry.level,
                MasteryLevel = entry.masteryLevel
            });
            EventBus.Publish(new DroneStateChangedEvent { DroneId = id });
            return true;
        }

        public bool CanUpgradeDroneMastery(string id)
        {
            SavesYG saves = YG2.saves;
            if (saves == null || string.IsNullOrEmpty(id) || !IsDroneUnlocked(id)) return false;

            DroneData data = FindDroneData(id);
            if (data == null) return false;

            DroneProgressEntry entry = GetProgress(id);
            if (entry.level < data.maxLevel) return false;
            if (entry.masteryLevel >= data.maxAbilityMasteryLevel) return false;

            int cost = data.GetMasteryUpgradeCostForNextLevel(entry.masteryLevel);
            return cost >= 0 && saves.droneShards >= cost;
        }

        public bool UpgradeDroneMastery(string id)
        {
            SavesYG saves = YG2.saves;
            if (saves == null || string.IsNullOrEmpty(id)) return false;

            DroneData data = FindDroneData(id);
            if (data == null) return false;

            DroneProgressEntry entry = FindEntry(id);
            if (entry == null || !entry.unlocked) return false;
            if (entry.level < data.maxLevel) return false;
            if (entry.masteryLevel >= data.maxAbilityMasteryLevel) return false;

            int cost = data.GetMasteryUpgradeCostForNextLevel(entry.masteryLevel);
            if (cost < 0 || saves.droneShards < cost) return false;

            if (cost > 0)
            {
                saves.droneShards -= cost;
                EventBus.Publish(new DroneShardsChangedEvent { TotalShards = saves.droneShards });
            }

            entry.masteryLevel = Mathf.Clamp(entry.masteryLevel + 1, 0, data.maxAbilityMasteryLevel);
            _platform?.SaveProgress(true);

            EventBus.Publish(new DroneUpgradedEvent
            {
                DroneId = id,
                Level = entry.level,
                MasteryLevel = entry.masteryLevel
            });
            EventBus.Publish(new DroneStateChangedEvent { DroneId = id });
            return true;
        }

        private DroneData FindDroneData(string id)
        {
            if (_catalog == null || string.IsNullOrEmpty(id)) return null;
            return _catalog.FindDroneById(id);
        }

        private DroneProgressEntry FindEntry(string id)
        {
            SavesYG saves = YG2.saves;
            if (saves == null || saves.droneProgress == null || string.IsNullOrEmpty(id)) return null;

            for (int i = 0; i < saves.droneProgress.Count; i++)
            {
                DroneProgressEntry e = saves.droneProgress[i];
                if (e != null && string.Equals(e.id, id, StringComparison.Ordinal))
                {
                    return e;
                }
            }
            return null;
        }

        private DroneProgressEntry GetOrCreateEntry(string id)
        {
            SavesYG saves = YG2.saves;
            if (saves.droneProgress == null)
            {
                saves.droneProgress = new List<DroneProgressEntry>(5);
            }

            DroneProgressEntry existing = FindEntry(id);
            if (existing != null) return existing;

            var created = new DroneProgressEntry
            {
                id = id,
                unlocked = false,
                level = 1,
                masteryLevel = 0
            };
            saves.droneProgress.Add(created);
            return created;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Editor Debug: сбрасывает прогресс дронов и экипировку.
        /// </summary>
        public void DebugResetAllDrones()
        {
            if (YG2.saves == null) return;
            YG2.saves.equippedDroneId = string.Empty;
            if (YG2.saves.droneProgress != null) YG2.saves.droneProgress.Clear();
            _platform?.SaveProgress(true);
            EventBus.Publish(new DroneEquippedChangedEvent { DroneId = string.Empty });
            EventBus.Publish(new DroneStateChangedEvent { DroneId = string.Empty });
        }
#endif
    }
}
