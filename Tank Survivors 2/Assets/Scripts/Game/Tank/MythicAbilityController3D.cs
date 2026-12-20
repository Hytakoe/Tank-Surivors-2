using Game.Core;
using Game.Data;
using Game.Enemies;
using Game.Enemies.Bosses;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Tank
{
    /// <summary>
    /// Все мифические пассивные и активные способности модулей в 3D:
    /// - Гусеничные корпуса: турель (Hull_Scout_H), мины (Hull_Heavy), аура шипов (Hull_Fortress)
    /// - Шагоходы: Кинетический шаг (Strider), Сейсмоудар (Arachnid), Осадная опора (Colossus)
    /// - Ховеры: Ионный след (Dart), Репульсорный рывок (Manta), Кинетический контур (Aegis)
    /// - Активки орудий на клавишу Q / HUD-кнопку.
    /// Zero-Allocation в Update.
    /// </summary>
    public sealed class MythicAbilityController3D : MonoBehaviour
    {
        private const float StriderChargeTimeSec = 1.8f;
        private const float StriderDecayTimeSec = 1.1f;
        private const float ArachnidSeismicCooldownSec = 4.5f;
        private const float ArachnidSeismicRadius = 5.2f;
        private const float ColossusSiegeDelaySec = 0.8f;
        private const float ColossusSiegeCrouchY = -0.16f;
        private const float DartIonTrailIntervalSec = 0.45f;
        private const float DartIonMinSpeedRatio = 0.65f;
        private const float MantaRepulsorCooldownSec = 4.0f;
        private const float MantaTurnDotThreshold = 0.10f;
        private const float MantaDirMemorySec = 0.65f;
        private const float OrbitalSearchRadius = 28f;
        private const float OrbitalInitialDelaySec = 2.2f;
        private const float OrbitalRetryEmptySec = 0.5f;

        private readonly int[] _sensorBuffer = new int[12];
        private readonly int[] _orbitalSampleIds = new int[48];
        private readonly int[] _orbitalNeighborIds = new int[24];

        private ModularTankAssembler _assembler;
        private float _mineTimer;
        private float _auxFireTimer;
        private float _fortressAuraTimer;

        // Состояния 6 новых корпусов (шагоходы и ховеры)
        private MythicAbilityId _trackedHullMythic = MythicAbilityId.None;
        private float _striderCharge01;
        private int _lastStriderStep = -1;
        private float _seismicTimer;
        private float _stationaryTimer;
        private float _siegeCrouchOffsetY;
        private float _ionTrailTimer;
        private float _repulsorCooldownTimer;
        private float _moveDirMemoryTimer;
        private Vector3 _lastStableMoveDir;

        private float _cooldownEndTime;
        private float _buffEndTime;
        private float _cooldownTotal = 10f;
        private MythicAbilityId _activeWeaponMythic = MythicAbilityId.None;

        // Состояния 3 тактических башен (TwinSync / PulseCore / Orbital)
        private TacticalTurretBehavior _trackedTurretBehavior = TacticalTurretBehavior.None;
        private float _pulseCharge;
        private bool _pendingPulseDischarge;
        private float _pulseFireRateBuffTimer;
        private float _orbitalTimer;
        private bool _pendingOrbitalSecondStrike;
        private float _orbitalSecondStrikeTimer;
        private Vector3 _orbitalLastTargetPos;

        public bool HasActiveWeaponMythic => _activeWeaponMythic != MythicAbilityId.None;
        public float CooldownRemaining => IsBuffActive ? _cooldownTotal : Mathf.Max(0f, _cooldownEndTime - Time.time);
        public float CooldownTotal => _cooldownTotal;
        public float BuffRemaining => Mathf.Max(0f, _buffEndTime - Time.time);
        public bool IsBuffActive => BuffRemaining > 0f && HasActiveWeaponMythic;
        public bool CanActivate => HasActiveWeaponMythic && !IsBuffActive && Time.time >= _cooldownEndTime;

        public float StriderFireRateCharge01 => _striderCharge01;
        public bool IsSiegeAnchorActive { get; private set; }
        public float SiegeCrouchOffsetY => _siegeCrouchOffsetY;
        public float PulseCharge01 => Mathf.Clamp01(_pulseCharge / 100f);
        public float PulseDefuseFireRateBonus =>
            (_pulseFireRateBuffTimer > 0f && _assembler != null && _assembler.TurretData != null)
                ? Mathf.Max(0f, _assembler.TurretData.mythicDefuseFireRateBonus)
                : 0f;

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
            ResetHullPassiveState();
            ResetTacticalTurretState();
        }

        public void ResetTacticalTurretState()
        {
            _pulseCharge = 0f;
            _pendingPulseDischarge = false;
            _pulseFireRateBuffTimer = 0f;
            _orbitalTimer = OrbitalInitialDelaySec;
            _pendingOrbitalSecondStrike = false;
            _orbitalSecondStrikeTimer = 0f;
            _orbitalLastTargetPos = Vector3.zero;
        }

        public void ResetHullPassiveState()
        {
            _striderCharge01 = 0f;
            _lastStriderStep = 0;
            _seismicTimer = 1.5f;
            _stationaryTimer = 0f;
            IsSiegeAnchorActive = false;
            _siegeCrouchOffsetY = 0f;
            _ionTrailTimer = 0.15f;
            _repulsorCooldownTimer = 0f;
            _moveDirMemoryTimer = 0f;
            _lastStableMoveDir = Vector3.zero;
        }

        public void RefreshEquippedMythics()
        {
            if (_assembler == null) return;
            var w = _assembler.WeaponData;
            bool isPassiveArchetypeWeapon = w != null && w.fireArchetype != WeaponFireArchetype.Kinetic;
            MythicAbilityId nextWeapon = (w != null && w.rarity == Rarity.Mythic && !isPassiveArchetypeWeapon) ? w.mythicAbility : MythicAbilityId.None;
            if (nextWeapon != _activeWeaponMythic)
            {
                _activeWeaponMythic = nextWeapon;
                _cooldownEndTime = 0f;
                _buffEndTime = 0f;
                _cooldownTotal = w != null && w.activeCooldown > 0f ? w.activeCooldown : 10f;
            }

            MythicAbilityId nextHull = _assembler.HullData != null ? _assembler.HullData.mythicAbility : MythicAbilityId.None;
            if (nextHull != _trackedHullMythic)
            {
                _trackedHullMythic = nextHull;
                ResetHullPassiveState();
            }

            TacticalTurretBehavior nextTurretBehavior = _assembler.TurretData != null
                ? _assembler.TurretData.tacticalBehavior
                : TacticalTurretBehavior.None;
            if (nextTurretBehavior != _trackedTurretBehavior)
            {
                _trackedTurretBehavior = nextTurretBehavior;
                ResetTacticalTurretState();
            }
        }

        public void NotifyPrimaryShotFired()
        {
            if (_assembler == null || _assembler.TurretData == null) return;
            TankTurretData turret = _assembler.TurretData;
            if (turret.tacticalBehavior != TacticalTurretBehavior.PulseCore) return;
            AddPulseCharge(turret.pulseChargePerShot);
        }

        public void NotifyPlayerTookDamage()
        {
            if (_assembler == null || _assembler.TurretData == null) return;
            TankTurretData turret = _assembler.TurretData;
            if (turret.tacticalBehavior != TacticalTurretBehavior.PulseCore) return;
            AddPulseCharge(turret.pulseChargePerHit);
        }

        private void AddPulseCharge(float amount)
        {
            if (amount <= 0f) return;
            _pulseCharge = Mathf.Min(100f, _pulseCharge + amount);
            if (_pulseCharge >= 100f)
            {
                _pendingPulseDischarge = true;
            }
        }

        public void ActivatePulseDefuseBuff(float durationSeconds)
        {
            _pulseFireRateBuffTimer = Mathf.Max(_pulseFireRateBuffTimer, durationSeconds);
        }

        public void ScheduleOrbitalFollowUp(Vector3 fallbackPos, float delaySeconds)
        {
            _pendingOrbitalSecondStrike = true;
            _orbitalSecondStrikeTimer = Mathf.Max(0.1f, delaySeconds);
            _orbitalLastTargetPos = fallbackPos;
        }

        /// <summary>
        /// Zero-Allocation тик тактических башен PulseCore и Orbital.
        /// TwinSync обрабатывается в очереди выстрелов внутри TankAimAndWeapon3D.
        /// </summary>
        public void TickTacticalTurrets(
            SpatialHashGridXZ enemyGrid,
            BossController3D activeBoss,
            float dt,
            out bool requestStatRebuild,
            out bool triggerPulseDischarge,
            out bool triggerOrbitalStrike,
            out bool orbitalIsFollowUp,
            out Vector3 orbitalTargetPos)
        {
            requestStatRebuild = false;
            triggerPulseDischarge = false;
            triggerOrbitalStrike = false;
            orbitalIsFollowUp = false;
            orbitalTargetPos = Vector3.zero;

            if (_assembler == null || dt <= 0f) return;

            TankTurretData turret = _assembler.TurretData;
            TacticalTurretBehavior behavior = turret != null ? turret.tacticalBehavior : TacticalTurretBehavior.None;
            if (behavior != _trackedTurretBehavior)
            {
                bool hadBuff = _pulseFireRateBuffTimer > 0f;
                _trackedTurretBehavior = behavior;
                ResetTacticalTurretState();
                if (hadBuff) requestStatRebuild = true;
            }

            if (_pulseFireRateBuffTimer > 0f)
            {
                _pulseFireRateBuffTimer -= dt;
                if (_pulseFireRateBuffTimer <= 0f)
                {
                    _pulseFireRateBuffTimer = 0f;
                    requestStatRebuild = true;
                }
            }

            if (turret == null) return;

            if (behavior == TacticalTurretBehavior.PulseCore && _pendingPulseDischarge)
            {
                _pendingPulseDischarge = false;
                _pulseCharge = 0f;
                triggerPulseDischarge = true;
            }

            if (behavior == TacticalTurretBehavior.Orbital)
            {
                if (_pendingOrbitalSecondStrike)
                {
                    _orbitalSecondStrikeTimer -= dt;
                    if (_orbitalSecondStrikeTimer <= 0f)
                    {
                        _pendingOrbitalSecondStrike = false;
                        Vector3 followUpPos = _orbitalLastTargetPos;
                        if (enemyGrid != null && enemyGrid.TryFindNearest(
                                _orbitalLastTargetPos.x,
                                _orbitalLastTargetPos.z,
                                6.5f,
                                out int nearId,
                                out Vector3 nearPos))
                        {
                            ICombatTarget t = CombatTargetRegistry.Get(nearId);
                            if (t != null && t.IsTargetAlive && (t is HoverEnemyController3D || t is BossController3D))
                            {
                                followUpPos = nearPos;
                            }
                        }
                        triggerOrbitalStrike = true;
                        orbitalIsFollowUp = true;
                        orbitalTargetPos = followUpPos;
                        return;
                    }
                }

                _orbitalTimer -= dt;
                if (_orbitalTimer <= 0f)
                {
                    float clusterRadius = Mathf.Max(2.2f, turret.orbitalRadius);
                    if (TryFindBestOrbitalTarget(enemyGrid, activeBoss, transform.position, clusterRadius, out orbitalTargetPos))
                    {
                        _orbitalTimer = Mathf.Max(2.0f, turret.orbitalIntervalSeconds);
                        triggerOrbitalStrike = true;
                        orbitalIsFollowUp = false;
                    }
                    else
                    {
                        _orbitalTimer = OrbitalRetryEmptySec;
                    }
                }
            }
        }

        private bool TryFindBestOrbitalTarget(
            SpatialHashGridXZ enemyGrid,
            BossController3D activeBoss,
            Vector3 playerPos,
            float clusterRadius,
            out Vector3 targetPos)
        {
            targetPos = Vector3.zero;
            bool bossAlive = activeBoss != null && activeBoss.IsTargetAlive;
            if (enemyGrid == null || enemyGrid.Count == 0)
            {
                if (bossAlive)
                {
                    targetPos = activeBoss.TargetPosition;
                    return true;
                }
                return false;
            }

            int candCount = enemyGrid.QueryRadiusNonAlloc(playerPos.x, playerPos.z, OrbitalSearchRadius, _orbitalSampleIds);
            int aliveRegularCount = 0;
            int bestScore = -1;
            Vector3 bestPos = Vector3.zero;
            int evalLimit = candCount < 16 ? candCount : 16;

            for (int i = 0; i < candCount; i++)
            {
                ICombatTarget t = CombatTargetRegistry.Get(_orbitalSampleIds[i]);
                if (t != null && t.IsTargetAlive && t is HoverEnemyController3D)
                {
                    aliveRegularCount++;
                }
            }

            // Если обычных врагов мало и жив босс — бьём прямо в босса
            if (aliveRegularCount < 3 && bossAlive)
            {
                targetPos = activeBoss.TargetPosition;
                return true;
            }

            for (int i = 0; i < evalLimit; i++)
            {
                ICombatTarget centerTarget = CombatTargetRegistry.Get(_orbitalSampleIds[i]);
                if (centerTarget == null || !centerTarget.IsTargetAlive) continue;
                bool isRegular = centerTarget is HoverEnemyController3D;
                bool isBoss = centerTarget is BossController3D;
                if (!isRegular && !isBoss) continue;

                Vector3 cPos = centerTarget.TargetPosition;
                int neighborCount = enemyGrid.QueryRadiusNonAlloc(cPos.x, cPos.z, clusterRadius, _orbitalNeighborIds);
                int score = 0;
                for (int n = 0; n < neighborCount; n++)
                {
                    ICombatTarget nt = CombatTargetRegistry.Get(_orbitalNeighborIds[n]);
                    if (nt == null || !nt.IsTargetAlive) continue;
                    if (nt is BossController3D) score += 4;
                    else if (nt is HoverEnemyController3D) score += 1;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestPos = cPos;
                }
            }

            if (bestScore > 0)
            {
                targetPos = bestPos;
                return true;
            }

            if (bossAlive)
            {
                targetPos = activeBoss.TargetPosition;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Zero-Allocation тик мифических способностей 6 новых корпусов (шагоходы и ховеры).
        /// Возвращает флаги одноразовых боевых событий для исполнения в RunSessionController.
        /// </summary>
        public void TickHullPassives(
            bool isMoving,
            Vector3 moveDir,
            float speedRatio,
            SpatialHashGridXZ enemyGrid,
            float dt,
            out bool requestStatRebuild,
            out bool triggerArachnidSeismic,
            out bool triggerDartIonTrail,
            out bool triggerMantaRepulsor)
        {
            requestStatRebuild = false;
            triggerArachnidSeismic = false;
            triggerDartIonTrail = false;
            triggerMantaRepulsor = false;

            if (_assembler == null || dt <= 0f) return;

            MythicAbilityId hullMythic = _assembler.HullData != null ? _assembler.HullData.mythicAbility : MythicAbilityId.None;
            if (hullMythic != _trackedHullMythic)
            {
                _trackedHullMythic = hullMythic;
                ResetHullPassiveState();
                requestStatRebuild = true;
            }

            // 1. Strider («Кинетический шаг»): в движении скорострельность плавно растёт до +20%
            if (hullMythic == MythicAbilityId.HullWalkerStriderStride)
            {
                if (isMoving)
                {
                    _striderCharge01 = Mathf.MoveTowards(_striderCharge01, 1f, dt / StriderChargeTimeSec);
                }
                else
                {
                    _striderCharge01 = Mathf.MoveTowards(_striderCharge01, 0f, dt / StriderDecayTimeSec);
                }

                int step = Mathf.RoundToInt(_striderCharge01 * 20f);
                if (step != _lastStriderStep)
                {
                    _lastStriderStep = step;
                    requestStatRebuild = true;
                }
            }
            else if (_striderCharge01 > 0f)
            {
                _striderCharge01 = 0f;
                _lastStriderStep = 0;
                requestStatRebuild = true;
            }

            // 2. Arachnid («Сейсмоудар»): раз в 4.5с, если рядом есть враги -> удар по земле
            if (hullMythic == MythicAbilityId.HullWalkerArachnidSeismic)
            {
                if (_seismicTimer > 0f) _seismicTimer -= dt;
                if (_seismicTimer <= 0f && HasAliveEnemyInRadius(enemyGrid, transform.position, ArachnidSeismicRadius))
                {
                    _seismicTimer = ArachnidSeismicCooldownSec;
                    triggerArachnidSeismic = true;
                }
            }

            // 3. Colossus («Осадная опора»): стоя >0.8с -> -25% входящего урона, +25% урона оружия и приседание
            if (hullMythic == MythicAbilityId.HullWalkerColossusSiege)
            {
                if (!isMoving)
                {
                    _stationaryTimer += dt;
                    if (!IsSiegeAnchorActive && _stationaryTimer >= ColossusSiegeDelaySec)
                    {
                        IsSiegeAnchorActive = true;
                        requestStatRebuild = true;
                    }
                }
                else
                {
                    _stationaryTimer = 0f;
                    if (IsSiegeAnchorActive)
                    {
                        IsSiegeAnchorActive = false;
                        requestStatRebuild = true;
                    }
                }

                float targetCrouch = IsSiegeAnchorActive ? ColossusSiegeCrouchY : 0f;
                _siegeCrouchOffsetY = Mathf.Lerp(_siegeCrouchOffsetY, targetCrouch, 1f - Mathf.Exp(-8f * dt));
            }
            else
            {
                _stationaryTimer = 0f;
                if (IsSiegeAnchorActive)
                {
                    IsSiegeAnchorActive = false;
                    requestStatRebuild = true;
                }
                _siegeCrouchOffsetY = Mathf.Lerp(_siegeCrouchOffsetY, 0f, 1f - Mathf.Exp(-8f * dt));
            }

            // 4. Dart («Ионный след»): на высокой скорости периодически оставляет энергозоны позади
            if (hullMythic == MythicAbilityId.HullHoverDartIonTrail)
            {
                if (isMoving && speedRatio >= DartIonMinSpeedRatio)
                {
                    _ionTrailTimer -= dt;
                    if (_ionTrailTimer <= 0f)
                    {
                        _ionTrailTimer = DartIonTrailIntervalSec;
                        triggerDartIonTrail = true;
                    }
                }
                else if (_ionTrailTimer < 0.12f)
                {
                    _ionTrailTimer = 0.12f;
                }
            }

            // 5. Manta («Репульсорный рывок»): резкая смена направления движения (dot < 0.1, КД 4с)
            if (hullMythic == MythicAbilityId.HullHoverMantaRepulsor)
            {
                if (_repulsorCooldownTimer > 0f) _repulsorCooldownTimer -= dt;
                if (_moveDirMemoryTimer > 0f) _moveDirMemoryTimer -= dt;

                if (isMoving && moveDir.sqrMagnitude > 0.25f)
                {
                    Vector3 curDir = moveDir.normalized;
                    if (_repulsorCooldownTimer <= 0f && _moveDirMemoryTimer > 0f && _lastStableMoveDir.sqrMagnitude > 0.25f)
                    {
                        float dot = Vector3.Dot(_lastStableMoveDir, curDir);
                        if (dot < MantaTurnDotThreshold)
                        {
                            _repulsorCooldownTimer = MantaRepulsorCooldownSec;
                            _lastStableMoveDir = curDir;
                            _moveDirMemoryTimer = MantaDirMemorySec;
                            triggerMantaRepulsor = true;
                        }
                    }

                    if (!triggerMantaRepulsor)
                    {
                        if (_lastStableMoveDir.sqrMagnitude < 0.25f || _moveDirMemoryTimer <= 0f)
                        {
                            _lastStableMoveDir = curDir;
                        }
                        else
                        {
                            _lastStableMoveDir = Vector3.Slerp(_lastStableMoveDir, curDir, 1f - Mathf.Exp(-5.5f * dt)).normalized;
                        }
                        _moveDirMemoryTimer = MantaDirMemorySec;
                    }
                }
            }
        }

        private bool HasAliveEnemyInRadius(SpatialHashGridXZ enemyGrid, Vector3 center, float radius)
        {
            if (enemyGrid == null) return false;
            int count = enemyGrid.QueryRadiusNonAlloc(center.x, center.z, radius, _sensorBuffer);
            for (int i = 0; i < count; i++)
            {
                ICombatTarget target = CombatTargetRegistry.Get(_sensorBuffer[i]);
                if (target != null && target.IsTargetAlive && (target is HoverEnemyController3D || target is BossController3D))
                {
                    return true;
                }
            }
            return false;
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
