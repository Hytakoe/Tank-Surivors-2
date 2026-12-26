using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core;
using Game.Cosmetics;
using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Meta
{
    public enum TestDriveOfferKind
    {
        None = 0,
        MythicWeapon = 1,
        Level5Drone = 2,
        Skin3DAndEpicHull = 3
    }

    public struct TestDriveOffer
    {
        public TestDriveOfferKind Kind;
        public TankWeaponData MythicWeapon;
        public DroneData Drone;
        public TankSkinData Skin3D;
        public TankHullData EpicHull;

        public bool IsValid =>
            (Kind == TestDriveOfferKind.MythicWeapon && MythicWeapon != null) ||
            (Kind == TestDriveOfferKind.Level5Drone && Drone != null) ||
            (Kind == TestDriveOfferKind.Skin3DAndEpicHull && Skin3D != null);
    }

    /// <summary>
    /// Сервис «Тест-драйв» перед боем за Rewarded Video (placementId: "test_drive_rv").
    /// - Лимит: 2 раза в сутки по UTC (хранится в YG2.saves и мгновенно сохраняется).
    /// - Активный временный предмет хранится СТРОГО в оперативной памяти (RAM)
    ///   и НИКОГДА не записывается в постоянные анлоки сейва.
    /// - Применяется ровно на 1 обычный сюжетный или Endless-забег (НЕ в SpecialChallenge)
    ///   и гарантированно очищается при любом завершении боя.
    /// </summary>
    public sealed class TestDriveService
    {
        public const string RewardedPlacementId = "test_drive_rv";
        public const int MaxClaimsPerDay = 2;

        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;
        private readonly SkinLoadoutService _skins;
        private readonly DroneService _drones;
        private readonly SkillTreeService _skillTree;
        private readonly FeatureUnlockService _featureUnlocks;

        private readonly List<TankWeaponData> _weaponLockedBuf = new List<TankWeaponData>(16);
        private readonly List<TankWeaponData> _weaponNewBranchBuf = new List<TankWeaponData>(16);
        private readonly List<TankWeaponData> _weaponAnyBuf = new List<TankWeaponData>(24);
        private readonly List<DroneData> _droneUnownedBuf = new List<DroneData>(8);
        private readonly List<DroneData> _droneBelowMaxBuf = new List<DroneData>(8);
        private readonly List<TankSkinData> _skin3DBuf = new List<TankSkinData>(8);
        private readonly List<TankHullData> _epicHullBuf = new List<TankHullData>(12);
        private readonly List<TestDriveOfferKind> _availableKindsBuf = new List<TestDriveOfferKind>(3);

        private TestDriveOffer _currentOffer;
        private TestDriveOffer _activeRunOffer;
        private TestDriveOfferKind _lastRolledKind = TestDriveOfferKind.None;

        public TestDriveOffer CurrentOffer => _currentOffer;
        public TestDriveOffer ActiveRunOffer => _activeRunOffer;
        public bool IsUnlocked => _featureUnlocks != null && _featureUnlocks.IsUnlocked(GameFeatureId.TestDrive);
        public bool HasCurrentOffer => _currentOffer.IsValid;
        public bool IsActiveForNextRun { get; private set; }

        public TestDriveService(
            GameCatalogDatabase catalog,
            IPlatformService platform,
            SkinLoadoutService skins,
            DroneService drones,
            SkillTreeService skillTree,
            FeatureUnlockService featureUnlocks)
        {
            _catalog = catalog;
            _platform = platform;
            _skins = skins;
            _drones = drones;
            _skillTree = skillTree;
            _featureUnlocks = featureUnlocks;
            RollNewOfferForHangarVisit();
        }

        public int GetClaimsToday()
        {
            if (YG2.saves == null) return MaxClaimsPerDay;
            return GetDailyClaimCountUtc(
                YG2.saves.lastTestDriveAdUtcDate,
                YG2.saves.testDriveAdClaimsToday,
                MaxClaimsPerDay);
        }

        public int GetRemainingToday()
        {
            return Mathf.Max(0, MaxClaimsPerDay - GetClaimsToday());
        }

        public bool CanActivateOffer()
        {
            return IsUnlocked && !IsActiveForNextRun && HasCurrentOffer && GetRemainingToday() > 0;
        }

        public void EnsureOfferReady()
        {
            if (!IsUnlocked) return;
            if (!IsActiveForNextRun && !_currentOffer.IsValid)
            {
                RollNewOfferForHangarVisit();
            }
        }

        public void RollNewOfferForHangarVisit()
        {
            if (!IsUnlocked || IsActiveForNextRun) return;
            if (_catalog == null)
            {
                _currentOffer = default;
                return;
            }

            GatherWeaponCandidates();
            GatherDroneCandidates();
            GatherSkinAndHullCandidates();

            _availableKindsBuf.Clear();
            if (_weaponLockedBuf.Count > 0 || _weaponNewBranchBuf.Count > 0 || _weaponAnyBuf.Count > 0)
            {
                _availableKindsBuf.Add(TestDriveOfferKind.MythicWeapon);
            }
            if (_droneUnownedBuf.Count > 0 || _droneBelowMaxBuf.Count > 0)
            {
                _availableKindsBuf.Add(TestDriveOfferKind.Level5Drone);
            }
            if (_skin3DBuf.Count > 0)
            {
                _availableKindsBuf.Add(TestDriveOfferKind.Skin3DAndEpicHull);
            }

            if (_availableKindsBuf.Count == 0)
            {
                _currentOffer = default;
                return;
            }

            TestDriveOfferKind chosenKind;
            if (_availableKindsBuf.Count > 1 && _lastRolledKind != TestDriveOfferKind.None)
            {
                // Не повторяем одну и ту же категорию дважды подряд, если доступны альтернативы
                int tries = 0;
                do
                {
                    chosenKind = _availableKindsBuf[UnityEngine.Random.Range(0, _availableKindsBuf.Count)];
                    tries++;
                } while (chosenKind == _lastRolledKind && tries < 6);
            }
            else
            {
                chosenKind = _availableKindsBuf[UnityEngine.Random.Range(0, _availableKindsBuf.Count)];
            }

            _lastRolledKind = chosenKind;
            _currentOffer = BuildOfferForKind(chosenKind);
            EventBus.Publish(new TestDriveStateChangedEvent());
        }

        public bool ActivateCurrentOfferFromAd()
        {
            if (!IsUnlocked || YG2.saves == null || IsActiveForNextRun || !_currentOffer.IsValid) return false;
            int used = GetClaimsToday();
            if (used >= MaxClaimsPerDay) return false;

            YG2.saves.lastTestDriveAdUtcDate = DateTime.UtcNow.Date.ToString(DailyRewardService.UtcDateFormat, CultureInfo.InvariantCulture);
            YG2.saves.testDriveAdClaimsToday = used + 1;
            _platform?.SaveProgress(true);

            // Храним активный предмет СТРОГО в RAM (не записываем в ownedSkinIds / droneProgress / skillTreeNodes)
            _activeRunOffer = _currentOffer;
            IsActiveForNextRun = true;

            EventBus.Publish(new TestDriveStateChangedEvent());
            return true;
        }

        /// <summary>
        /// Немедленно очищает активный временный Тест-драйв в оперативной памяти.
        /// Вызывается при любом завершении или прерывании забега.
        /// </summary>
        public void ClearActiveTestDrive()
        {
            if (!IsActiveForNextRun && !_activeRunOffer.IsValid) return;
            IsActiveForNextRun = false;
            _activeRunOffer = default;
            EventBus.Publish(new TestDriveStateChangedEvent());
        }

        public static string GetOfferDisplayName(in TestDriveOffer offer)
        {
            switch (offer.Kind)
            {
                case TestDriveOfferKind.MythicWeapon:
                    if (offer.MythicWeapon == null) return string.Empty;
                    return LocalizationService.Format("test_drive_item_mythic", offer.MythicWeapon.title.Get());

                case TestDriveOfferKind.Level5Drone:
                    if (offer.Drone == null) return string.Empty;
                    return LocalizationService.Format("test_drive_item_drone", offer.Drone.displayName.Get(), Mathf.Max(5, offer.Drone.maxLevel));

                case TestDriveOfferKind.Skin3DAndEpicHull:
                    if (offer.Skin3D == null) return string.Empty;
                    return offer.EpicHull != null
                        ? LocalizationService.Format("test_drive_item_skin_hull", offer.Skin3D.title.Get())
                        : offer.Skin3D.title.Get();

                default:
                    return string.Empty;
            }
        }

        private TestDriveOffer BuildOfferForKind(TestDriveOfferKind kind)
        {
            switch (kind)
            {
                case TestDriveOfferKind.MythicWeapon:
                {
                    List<TankWeaponData> pool = _weaponLockedBuf.Count > 0
                        ? _weaponLockedBuf
                        : (_weaponNewBranchBuf.Count > 0 ? _weaponNewBranchBuf : _weaponAnyBuf);
                    TankWeaponData chosen = pool[UnityEngine.Random.Range(0, pool.Count)];
                    return new TestDriveOffer
                    {
                        Kind = TestDriveOfferKind.MythicWeapon,
                        MythicWeapon = chosen
                    };
                }

                case TestDriveOfferKind.Level5Drone:
                {
                    List<DroneData> pool = _droneUnownedBuf.Count > 0 ? _droneUnownedBuf : _droneBelowMaxBuf;
                    DroneData chosen = pool[UnityEngine.Random.Range(0, pool.Count)];
                    return new TestDriveOffer
                    {
                        Kind = TestDriveOfferKind.Level5Drone,
                        Drone = chosen
                    };
                }

                case TestDriveOfferKind.Skin3DAndEpicHull:
                {
                    TankSkinData skin = _skin3DBuf[UnityEngine.Random.Range(0, _skin3DBuf.Count)];
                    TankHullData hull = _epicHullBuf.Count > 0
                        ? _epicHullBuf[UnityEngine.Random.Range(0, _epicHullBuf.Count)]
                        : null;
                    return new TestDriveOffer
                    {
                        Kind = TestDriveOfferKind.Skin3DAndEpicHull,
                        Skin3D = skin,
                        EpicHull = hull
                    };
                }

                default:
                    return default;
            }
        }

        private void GatherWeaponCandidates()
        {
            _weaponLockedBuf.Clear();
            _weaponNewBranchBuf.Clear();
            _weaponAnyBuf.Clear();
            if (_catalog == null || _catalog.weapons == null) return;

            for (int i = 0; i < _catalog.weapons.Count; i++)
            {
                TankWeaponData w = _catalog.weapons[i];
                if (w == null || w.rarity != Rarity.Mythic) continue;

                _weaponAnyBuf.Add(w);

                bool isNewBranch = w.branch == PartBranch.Plasma ||
                                   w.branch == PartBranch.Rocket ||
                                   w.branch == PartBranch.Laser;
                if (isNewBranch)
                {
                    _weaponNewBranchBuf.Add(w);
                }

                bool lockedInTree = _skillTree != null && !_skillTree.IsPartUnlocked(w.partId);
                if (lockedInTree)
                {
                    _weaponLockedBuf.Add(w);
                }
            }
        }

        private void GatherDroneCandidates()
        {
            _droneUnownedBuf.Clear();
            _droneBelowMaxBuf.Clear();

            bool dronesUnlocked = _featureUnlocks != null
                ? _featureUnlocks.AreDronesUnlocked
                : (YG2.saves != null && YG2.saves.dronesUnlocked);
            if (!dronesUnlocked || _drones == null || _catalog == null || _catalog.drones == null) return;

            for (int i = 0; i < _catalog.drones.Count; i++)
            {
                DroneData d = _catalog.drones[i];
                if (d == null) continue;
                if (!_drones.IsDroneUnlocked(d.id))
                {
                    _droneUnownedBuf.Add(d);
                }
                else
                {
                    DroneProgressEntry prog = _drones.GetProgress(d.id);
                    if (prog == null || prog.level < d.maxLevel)
                    {
                        _droneBelowMaxBuf.Add(d);
                    }
                }
            }
        }

        private void GatherSkinAndHullCandidates()
        {
            _skin3DBuf.Clear();
            _epicHullBuf.Clear();
            if (_catalog == null) return;

            if (_catalog.skins != null && _skins != null)
            {
                for (int i = 0; i < _catalog.skins.Count; i++)
                {
                    TankSkinData s = _catalog.skins[i];
                    if (s == null || s.hideUntilUnlocked || !s.Has3DAttachments) continue;
                    if (_skins.IsSkinOwned(s)) continue;
                    _skin3DBuf.Add(s);
                }
            }

            if (_catalog.hulls != null)
            {
                for (int i = 0; i < _catalog.hulls.Count; i++)
                {
                    TankHullData h = _catalog.hulls[i];
                    if (h != null && h.rarity == Rarity.Epic)
                    {
                        _epicHullBuf.Add(h);
                    }
                }
            }
        }

        private static int GetDailyClaimCountUtc(string lastDateStr, int savedCount, int maxPerDay)
        {
            if (string.IsNullOrEmpty(lastDateStr)) return 0;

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
            if (todayUtc > lastDate.Date) return 0;
            if (todayUtc < lastDate.Date) return maxPerDay;

            return Mathf.Clamp(savedCount, 0, maxPerDay);
        }
    }
}
