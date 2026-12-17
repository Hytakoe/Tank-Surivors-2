using Game.Core;
using Game.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Tank
{
    /// <summary>
    /// Все 17 мифических пассивных и активных способностей модулей в 3D:
    /// - Вспомогательная турель на Socket_AuxTurret (Hull_Scout_H)
    /// - Постановка 3D-мин из Socket_MineDrop (Hull_Heavy)
    /// - Аура шипов (Hull_Fortress)
    /// - Активки орудий на клавишу Q / HUD-кнопку (Луч рельсотрона, Орбитальный удар, Круговой залп, Овердрайвы).
    /// </summary>
    public sealed class MythicAbilityController3D : MonoBehaviour
    {
        private ModularTankAssembler _assembler;
        private float _mineTimer;
        private float _auxFireTimer;
        private float _fortressAuraTimer;

        private float _cooldownEndTime;
        private float _buffEndTime;
        private float _cooldownTotal = 10f;
        private MythicAbilityId _activeWeaponMythic = MythicAbilityId.None;

        public bool HasActiveWeaponMythic => _activeWeaponMythic != MythicAbilityId.None;
        public float CooldownRemaining => IsBuffActive ? _cooldownTotal : Mathf.Max(0f, _cooldownEndTime - Time.time);
        public float CooldownTotal => _cooldownTotal;
        public float BuffRemaining => Mathf.Max(0f, _buffEndTime - Time.time);
        public bool IsBuffActive => BuffRemaining > 0f && HasActiveWeaponMythic;
        public bool CanActivate => HasActiveWeaponMythic && !IsBuffActive && Time.time >= _cooldownEndTime;

        public bool ShouldFireBackward =>
            _assembler != null && _assembler.TurretData != null && _assembler.TurretData.mythicAbility == MythicAbilityId.TurretStandardBackfire;

        public bool IsStandardBarrelBuffActive =>
            IsBuffActive && _activeWeaponMythic == MythicAbilityId.WeaponStandardGiant;

        public MythicAbilityId ActiveWeaponMythic => _activeWeaponMythic;

        public void Init(ModularTankAssembler assembler)
        {
            _assembler = assembler;
            RefreshEquippedMythics();
        }

        public void ResetCooldowns()
        {
            _cooldownEndTime = 0f;
            _buffEndTime = 0f;
            _mineTimer = 1f;
            _auxFireTimer = 0.2f;
            _fortressAuraTimer = 0.4f;
        }

        public void RefreshEquippedMythics()
        {
            if (_assembler == null) return;
            var w = _assembler.WeaponData;
            MythicAbilityId nextWeapon = (w != null && w.rarity == Rarity.Mythic) ? w.mythicAbility : MythicAbilityId.None;
            if (nextWeapon != _activeWeaponMythic)
            {
                _activeWeaponMythic = nextWeapon;
                _cooldownEndTime = 0f;
                _buffEndTime = 0f;
                _cooldownTotal = w != null && w.activeCooldown > 0f ? w.activeCooldown : 10f;
            }
        }

        public void TickMythics(
            RunStatsCalculator stats,
            SpatialHashGridXZ enemyGrid,
            System.Action<Vector3, float> onSpawnMine,
            System.Action<Vector3, Vector3, float> onAuxTurretFire,
            System.Action<Vector3, float, float> onThornsPulse,
            System.Action<Vector3, Vector3, float> onRailBeamAbility,
            System.Action<Vector3, float> onOrbitalStrikeAbility,
            System.Action<float> onCircularNovaAbility,
            System.Action onRequestStatRebuild,
            float dt)
        {
            if (_assembler == null) return;

            // Временный бафф активной пушки истек -> пересчитать статы
            if (_buffEndTime > 0f && Time.time >= _buffEndTime)
            {
                _buffEndTime = 0f;
                onRequestStatRebuild?.Invoke();
            }

            // Ввод с физической клавиши Q (раскладко-независимый, п. 1.6.2.4)
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.qKey.wasPressedThisFrame && CanActivate)
            {
                ActivateWeaponMythic(stats, enemyGrid, onRailBeamAbility, onOrbitalStrikeAbility, onCircularNovaAbility, onRequestStatRebuild);
            }

            // Пассив корпуса: Мины (Hull_Heavy Mythic)
            if (_assembler.HullData != null && _assembler.HullData.mythicAbility == MythicAbilityId.HullHeavyMineDropper)
            {
                _mineTimer -= dt;
                if (_mineTimer <= 0f)
                {
                    _mineTimer = 4f;
                    Vector3 dropPos = _assembler.SocketMineDrop != null ? _assembler.SocketMineDrop.position : transform.position;
                    onSpawnMine?.Invoke(dropPos, stats.Get(StatType.Damage) * 5f);
                }
            }

            // Пассив корпуса: Вспомогательная турель (Hull_Scout_H Mythic)
            if (_assembler.HullData != null && _assembler.HullData.mythicAbility == MythicAbilityId.HullScoutAuxTurret && _assembler.AuxTurretInstanceTransform != null)
            {
                Transform aux = _assembler.AuxTurretInstanceTransform;
                if (enemyGrid != null && enemyGrid.TryFindNearest(aux.position.x, aux.position.z, 24f, out _, out Vector3 enemyPos))
                {
                    Vector3 dir = enemyPos - aux.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        aux.rotation = Quaternion.RotateTowards(aux.rotation, Quaternion.LookRotation(dir, Vector3.up), 450f * dt);
                    }

                    _auxFireTimer -= dt;
                    if (_auxFireTimer <= 0f)
                    {
                        _auxFireTimer = 1f / Mathf.Max(0.5f, stats.Get(StatType.FireRate) * 0.7f);
                        onAuxTurretFire?.Invoke(aux.position + dir.normalized * 0.6f, dir.normalized * stats.Get(StatType.ProjectileSpeed), stats.Get(StatType.Damage));
                    }
                }
            }

            // Пассив корпуса: Шипы/Аура (Hull_Fortress Mythic)
            if (_assembler.HullData != null && _assembler.HullData.mythicAbility == MythicAbilityId.HullFortressThorns)
            {
                _fortressAuraTimer -= dt;
                if (_fortressAuraTimer <= 0f)
                {
                    _fortressAuraTimer = 0.45f;
                    onThornsPulse?.Invoke(transform.position, 4.2f, stats.Get(StatType.Damage) * 1.4f);
                }
            }
        }

        public void ActivateWeaponMythic(
            RunStatsCalculator stats,
            SpatialHashGridXZ enemyGrid,
            System.Action<Vector3, Vector3, float> onRailBeamAbility,
            System.Action<Vector3, float> onOrbitalStrikeAbility,
            System.Action<float> onCircularNovaAbility,
            System.Action onRequestStatRebuild)
        {
            if (!CanActivate) return;

            switch (_activeWeaponMythic)
            {
                case MythicAbilityId.WeaponRailLaserBeam:
                {
                    _buffEndTime = 0f;
                    _cooldownEndTime = Time.time + _cooldownTotal;
                    Vector3 start = _assembler.FirePoint != null ? _assembler.FirePoint.position : (transform.position + Vector3.up * 0.85f);
                    Vector3 dir = _assembler.SocketTurret != null ? _assembler.SocketTurret.forward : transform.forward;
                    onRailBeamAbility?.Invoke(start, dir, stats.Get(StatType.Damage) * 10f);
                    break;
                }
                case MythicAbilityId.WeaponCannonOrbitalStrike:
                {
                    _buffEndTime = 0f;
                    _cooldownEndTime = Time.time + _cooldownTotal;
                    Vector3 target = transform.position + transform.forward * 6f;
                    if (enemyGrid != null && enemyGrid.TryFindNearest(transform.position.x, transform.position.z, 26f, out _, out Vector3 nearest))
                    {
                        target = nearest;
                    }
                    onOrbitalStrikeAbility?.Invoke(target, stats.Get(StatType.Damage) * 50f);
                    break;
                }
                case MythicAbilityId.WeaponShotgunNova:
                {
                    _buffEndTime = 0f;
                    _cooldownEndTime = Time.time + _cooldownTotal;
                    onCircularNovaAbility?.Invoke(stats.Get(StatType.Damage));
                    break;
                }
                default:
                {
                    float dur = _assembler.WeaponData != null && _assembler.WeaponData.activeDuration > 0f ? _assembler.WeaponData.activeDuration : 10f;
                    _buffEndTime = Time.time + dur;
                    // Откат длительных баффов начинается строго после завершения активной фазы
                    _cooldownEndTime = _buffEndTime + _cooldownTotal;
                    onRequestStatRebuild?.Invoke();
                    break;
                }
            }
        }
    }
}
