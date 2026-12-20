using Game.Core;
using Game.Data;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Координатор пулированных боевых модулей для 9 новых орудий (Плазма / Ракеты / Лазеры).
    /// Zero-Allocation в Update, единая очистка всех пулов при смене оружия, завершении или рестарте забега.
    /// </summary>
    public sealed class NewWeaponsCombatRig
    {
        private readonly NewWeaponsPlasmaRig _plasma = new NewWeaponsPlasmaRig();
        private readonly NewWeaponsRocketRig _rockets = new NewWeaponsRocketRig();
        private readonly NewWeaponsLaserRig _lasers = new NewWeaponsLaserRig();

        private Transform _container;
        private bool _initialized;

        public void Initialize(
            PoolService pools,
            SpatialHashGridXZ grid,
            GameCatalogDatabase catalog,
            GameObject projectilePlayerPrefab,
            GameObject explosionPrefab,
            GameObject shockwavePrefab,
            GameObject telegraphPrefab,
            HitSparkPool3D hitSparks,
            int obstacleMask)
        {
            if (!_initialized)
            {
                _initialized = true;
                var go = new GameObject("NewWeaponsCombatRuntime");
                if (pools != null) go.transform.SetParent(pools.transform, false);
                _container = go.transform;
            }

            GameObject swarmPrefab = FindRocketPrefab(catalog, WeaponFireArchetype.RocketSwarm);
            GameObject hunterPrefab = FindRocketPrefab(catalog, WeaponFireArchetype.RocketHunter);
            GameObject salvoPrefab = FindRocketPrefab(catalog, WeaponFireArchetype.RocketSalvo);

            _plasma.Initialize(_container, pools, grid, projectilePlayerPrefab, explosionPrefab, shockwavePrefab, telegraphPrefab, hitSparks, obstacleMask);
            _rockets.Initialize(_container, pools, grid, projectilePlayerPrefab, explosionPrefab, shockwavePrefab, hitSparks, obstacleMask, swarmPrefab, hunterPrefab, salvoPrefab);
            _lasers.Initialize(_container, pools, grid, projectilePlayerPrefab, explosionPrefab, shockwavePrefab, hitSparks);
        }

        private static GameObject FindRocketPrefab(GameCatalogDatabase catalog, WeaponFireArchetype arch)
        {
            if (catalog == null || catalog.weapons == null) return null;
            for (int i = 0; i < catalog.weapons.Count; i++)
            {
                TankWeaponData w = catalog.weapons[i];
                if (w != null && w.fireArchetype == arch && w.projectilePrefabOverride != null)
                {
                    return w.projectilePrefabOverride;
                }
            }
            return null;
        }

        public void ResetWeaponState()
        {
            _plasma.ResetShotCounters();
            _lasers.HideAllBeamsAndReset();
        }

        public void ReleaseAllActive()
        {
            _plasma.ReleaseAll();
            _rockets.ReleaseAll();
            _lasers.HideAllBeamsAndReset();
        }

        public void FireArchetypeShot(
            WeaponFireArchetype arch,
            Vector3 muzzlePos,
            Vector3 baseDir,
            int count,
            float projSpeed,
            float damage,
            bool isCrit,
            float critChance,
            float critDmgBonus,
            bool forceCrit,
            float blastBonus,
            bool hasMythic,
            bool isEcho)
        {
            switch (arch)
            {
                case WeaponFireArchetype.PlasmaPulse:
                    _plasma.FirePlasmaPulse(muzzlePos, baseDir, projSpeed, damage, isCrit, blastBonus, hasMythic, isEcho);
                    break;
                case WeaponFireArchetype.PlasmaMortar:
                    _plasma.FirePlasmaMortar(muzzlePos, baseDir, projSpeed, damage, isCrit, blastBonus, hasMythic);
                    break;
                case WeaponFireArchetype.PlasmaArc:
                    _plasma.FirePlasmaArc(muzzlePos, baseDir, projSpeed, damage, isCrit, blastBonus, hasMythic);
                    break;
                case WeaponFireArchetype.RocketSwarm:
                    _rockets.FireRocketSwarm(muzzlePos, baseDir, count, projSpeed, damage, isCrit, blastBonus, hasMythic, 0);
                    break;
                case WeaponFireArchetype.RocketHunter:
                    _rockets.FireRocketHunter(muzzlePos, baseDir, count, projSpeed, damage, isCrit, blastBonus, hasMythic);
                    break;
                case WeaponFireArchetype.RocketSalvo:
                    _rockets.FireRocketSalvo(muzzlePos, baseDir, count, projSpeed, damage, isCrit, blastBonus, hasMythic);
                    break;
                case WeaponFireArchetype.LaserBurst:
                    _lasers.QueueLaserBurst(damage, critChance, critDmgBonus, forceCrit, hasMythic);
                    break;
            }
        }

        public void Tick(
            WeaponFireArchetype activeArch,
            bool isContinuousFiring,
            Vector3 muzzlePos,
            Vector3 aimDir,
            float baseDmg,
            float critChance,
            float critDmgBonus,
            bool hasMythic,
            TankTurretData turretData,
            float dt)
        {
            if (!_initialized || dt <= 0f) return;
            _plasma.Tick(dt);
            _rockets.Tick(dt);
            _lasers.Tick(activeArch, isContinuousFiring, muzzlePos, aimDir, baseDmg, critChance, critDmgBonus, hasMythic, turretData, dt);
        }

        public void Dispose()
        {
            _plasma.Dispose();
            _rockets.Dispose();
            _lasers.Dispose();
            if (_container != null) Object.Destroy(_container.gameObject);
            _initialized = false;
        }
    }
}
