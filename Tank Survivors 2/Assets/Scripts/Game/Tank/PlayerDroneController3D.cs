using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Data;
using Game.Enemies;
using UnityEngine;

namespace Game.Tank
{
    /// <summary>
    /// Боевой контроллер активного дрона-помощника игрока (Мира, Кира, Айрис, Нова, Вольта).
    /// - Уровни 1..5 масштабируют характеристики самого дрона.
    /// - При уровне >= 5 открывается уникальная способность танка, масштабируемая от masteryLevel 0..5.
    /// - Строго Zero-Allocation в Update/TickDrone.
    /// </summary>
    public sealed class PlayerDroneController3D : MonoBehaviour
    {
        public static PlayerDroneController3D ActiveInstance { get; private set; }

        [Header("Materials & Motion")]
        [SerializeField] private Material masterPaletteMaterial;
        [SerializeField] private float droneScale = 1.0f;
        [SerializeField] private float orbitRadius = 2.6f;
        [SerializeField] private float hoverHeight = 1.6f;
        [SerializeField] private float bobAmplitude = 0.14f;
        [SerializeField] private float orbitDegPerSec = 68f;
        [SerializeField] private float followSharpness = 7.5f;
        [SerializeField] private float approachSpeed = 13.5f;
        [SerializeField] private float turnSpeedDegPerSec = 540f;

        // Таблицы масштабирования по уровню дрона (1..5 -> индекс 0..4)
        private static readonly float[] MiraVampPct = { 0.03f, 0.045f, 0.06f, 0.08f, 0.10f, 0.12f };
        private static readonly float[] MiraVampCapPerSec = { 8f, 12f, 16f, 22f, 28f, 36f };

        private static readonly float[] KiraDetectRange = { 6.3f, 6.8f, 7.3f, 7.9f, 8.5f };
        private static readonly float[] KiraCooldown = { 1.35f, 1.22f, 1.10f, 0.98f, 0.85f };
        private static readonly float[] KiraSplashRadius = { 2.4f, 2.75f, 3.1f, 3.5f, 4.0f };
        private static readonly float[] KiraBurnDps = { 5f, 8f, 12f, 17f, 24f };
        private static readonly float[] KiraBurnDur = { 2.5f, 2.8f, 3.2f, 3.6f, 4.0f };
        private static readonly float[] KiraTankBurnDps = { 8f, 12f, 17f, 23f, 30f, 38f };
        private static readonly float[] KiraTankBurnDur = { 2.5f, 2.9f, 3.3f, 3.7f, 4.2f, 4.8f };

        private static readonly float[] IrisDetectRange = { 12.5f, 13.5f, 14.5f, 15.8f, 17.0f };
        private static readonly float[] IrisCooldown = { 1.2f, 1.05f, 0.9f, 0.775f, 0.65f };
        private static readonly float[] IrisDamage = { 10f, 16f, 24f, 34f, 48f };
        private static readonly float[] IrisFreezeDur = { 1.3f, 1.65f, 2.0f, 2.4f, 2.9f };
        private static readonly float[] IrisSplashRadius = { 2.1f, 2.6f, 3.1f, 3.7f, 4.4f };
        private static readonly float[] IrisTankSlowMult = { 0.78f, 0.73f, 0.68f, 0.63f, 0.58f, 0.52f };
        private static readonly float[] IrisTankSlowDur = { 1.8f, 2.2f, 2.6f, 3.0f, 3.5f, 4.0f };

        private static readonly float[] NovaRechargeSec = { 5.6f, 4.6f, 3.68f, 2.88f, 2.2f };
        private static readonly float[] NovaFrontalArcDeg = { 60f, 71f, 82f, 93f, 104f, 115f };

        private static readonly float[] VoltaDetectRange = { 10.5f, 11.3f, 12.2f, 13.0f, 14.0f };
        private static readonly float[] VoltaCooldown = { 1.65f, 1.48f, 1.32f, 1.15f, 0.98f };
        private static readonly int[] VoltaChainTargets = { 2, 3, 3, 4, 5 };
        private static readonly float[] VoltaHopRadius = { 5.8f, 6.2f, 6.6f, 7.0f, 7.5f };
        private static readonly float[] VoltaStunDur = { 0.35f, 0.40f, 0.45f, 0.52f, 0.60f };
        private static readonly int[] VoltaTankChainTargets = { 2, 3, 3, 4, 4, 5 };

        private const int MaxCandidates = 16;
        private const int MaxChainVisited = 8;
        private const float VoltaCritChainMicroCd = 0.15f;

        private readonly int[] _candidateIds = new int[MaxCandidates];
        private readonly float[] _candidateDistSq = new float[MaxCandidates];
        private readonly int[] _aoeBuffer = new int[48];
        private readonly int[] _chainVisited = new int[MaxChainVisited];
        private readonly List<Renderer> _rendererScratch = new List<Renderer>(8);
        private readonly List<Collider> _colliderScratch = new List<Collider>(4);

        private readonly DroneCombatVfxRig _vfx = new DroneCombatVfxRig();

        private static Material _cachedMasterPalette;

        private ModularTankAssembler _assembler;
        private PlayerTankController3D _player;
        private TankAimAndWeapon3D _tankAim;
        private PoolService _pools;
        private SpatialHashGridXZ _enemyGrid;
        private GameObject _explosionPrefab;
        private GameObject _shockwaveRingPrefab;
        private HitSparkPool3D _sparks;

        private Transform _worldContainer;
        private Transform _dronePivot;
        private GameObject _modelInstance;

        private DroneData _droneData;
        private DroneType _droneType;
        private int _level = 1;
        private int _masteryLevel;
        private bool _isActive;
        private bool _hasLevel5Ability;

        private float _orbitAngleDeg;
        private float _bobPhase;
        private float _attackCooldown;
        private float _vampBudget;
        private float _miraHealAccum;
        private float _miraHealTimer;

        private bool _sphereShieldReady;
        private float _sphereShieldCooldown;
        private float _frontalBlockVfxCooldown;
        private float _frontalCosHalfAngle = 1f;
        private float _frontalArcDeg = 60f;

        private float _voltaCritChainTimer;
        private int _currentTargetId = -1;

        public bool IsDroneActive => _isActive && _droneData != null;
        public DroneData ActiveDroneData => _droneData;
        public DroneType ActiveDroneType => _droneType;
        public int ActiveLevel => _level;
        public int ActiveMasteryLevel => _masteryLevel;
        public bool IsSphereShieldReady => _isActive && _droneType == DroneType.Shield && _sphereShieldReady;
        public bool IsFrontalShieldActive => _isActive && _droneType == DroneType.Shield && _hasLevel5Ability;

        /// <summary>
        /// Единый Zero-Allocation хук уведомления дронов и механических карточек о попаданиях оружия игрока.
        /// </summary>
        public static void NotifyWeaponDamageDealt(ICombatTarget target, float damage, bool isCrit)
        {
            if (ActiveInstance != null && ActiveInstance._isActive)
            {
                ActiveInstance.HandlePlayerDealtDamage(target, damage, isCrit);
            }
            RunMechanicsController3D.NotifyWeaponDamageDealt(target, damage, isCrit);
        }

        public void InitReferences(ModularTankAssembler assembler, PlayerTankController3D player, TankAimAndWeapon3D tankAim)
        {
            _assembler = assembler;
            _player = player;
            _tankAim = tankAim;
        }

        public void ActivateForRun(
            GameCatalogDatabase catalog,
            DroneData data,
            int level,
            int masteryLevel,
            PoolService pools,
            SpatialHashGridXZ enemyGrid,
            GameObject explosionPrefab,
            GameObject projectilePlayerPrefab,
            HitSparkPool3D sparks,
            GameObject shockwaveRingPrefab = null)
        {
            Deactivate();
            if (data == null) return;

            _droneData = data;
            _droneType = data.droneType;
            _level = Mathf.Clamp(level, 1, Mathf.Max(1, data.maxLevel));
            _hasLevel5Ability = _level >= 5;
            _masteryLevel = _hasLevel5Ability ? Mathf.Clamp(masteryLevel, 0, Mathf.Max(0, data.maxAbilityMasteryLevel)) : 0;

            _pools = pools;
            _enemyGrid = enemyGrid;
            _explosionPrefab = explosionPrefab;
            _shockwaveRingPrefab = shockwaveRingPrefab;
            _sparks = sparks;

            EnsureContainerAndVfx(projectilePlayerPrefab, explosionPrefab);
            SpawnDroneModel(catalog, data);

            _orbitAngleDeg = 135f;
            _bobPhase = 0f;
            _attackCooldown = 0.25f;
            _miraHealAccum = 0f;
            _miraHealTimer = 0f;
            _vampBudget = MiraVampCapPerSec[_masteryLevel];
            _voltaCritChainTimer = 0f;
            _currentTargetId = -1;

            _sphereShieldReady = _droneType == DroneType.Shield;
            _sphereShieldCooldown = 0f;
            _frontalBlockVfxCooldown = 0f;
            _frontalArcDeg = NovaFrontalArcDeg[_masteryLevel];
            _frontalCosHalfAngle = Mathf.Cos(_frontalArcDeg * 0.5f * Mathf.Deg2Rad);

            Vector3 spawnPos = ComputeOrbitPosition();
            if (_dronePivot != null)
            {
                _dronePivot.SetPositionAndRotation(spawnPos, transform.rotation);
                _dronePivot.gameObject.SetActive(true);
            }

            _isActive = true;
            ActiveInstance = this;
        }

        public void NotifyPlayerRevived()
        {
            if (!_isActive) return;
            if (_droneType == DroneType.Shield)
            {
                _sphereShieldReady = true;
                _sphereShieldCooldown = 0f;
            }
            if (_dronePivot != null) _dronePivot.gameObject.SetActive(true);
        }

        public void Deactivate()
        {
            _isActive = false;
            if (ActiveInstance == this) ActiveInstance = null;

            _droneData = null;
            _hasLevel5Ability = false;
            _sphereShieldReady = false;
            _sphereShieldCooldown = 0f;
            _currentTargetId = -1;
            _miraHealAccum = 0f;
            _miraHealTimer = 0f;

            _vfx.HideAll();

            if (_modelInstance != null)
            {
                Destroy(_modelInstance);
                _modelInstance = null;
            }
            if (_dronePivot != null)
            {
                _dronePivot.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            if (ActiveInstance == this) ActiveInstance = null;
            _vfx?.HideAll();
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this) ActiveInstance = null;
            _vfx?.Dispose();
            if (_worldContainer != null)
            {
                Destroy(_worldContainer.gameObject);
                _worldContainer = null;
            }
        }

        /// <summary>
        /// Проверяет поглощение входящего урона щитами Новы:
        /// 1) Фронтальный щит (ур. 5) по Vector3.Dot без траты сферы и без КД.
        /// 2) Круговая сфера (ур. 1..5) блокирует 1 удар и уходит на перезарядку.
        /// </summary>
        public bool TryBlockIncomingDamage(bool hasSourcePos, Vector3 sourceWorldPos, out bool grantPostHitInvuln)
        {
            grantPostHitInvuln = false;
            if (!_isActive || _droneType != DroneType.Shield || _player == null || _player.IsDead) return false;

            Vector3 tankPos = transform.position;

            if (_hasLevel5Ability && hasSourcePos)
            {
                Vector3 toSource = sourceWorldPos - tankPos;
                toSource.y = 0f;
                if (toSource.sqrMagnitude > 0.0001f)
                {
                    Vector3 aimFwd = _tankAim != null ? _tankAim.AimForward : transform.forward;
                    aimFwd.y = 0f;
                    if (aimFwd.sqrMagnitude > 0.0001f)
                    {
                        Vector3 dirToSource = toSource.normalized;
                        float dot = Vector3.Dot(aimFwd.normalized, dirToSource);
                        if (dot >= _frontalCosHalfAngle)
                        {
                            if (_frontalBlockVfxCooldown <= 0f)
                            {
                                _frontalBlockVfxCooldown = 0.06f;
                                _vfx.TriggerFrontalShieldBlock(tankPos, dirToSource, _sparks);
                                GameBootstrapper.Instance?.Audio?.PlayHitMarker();
                            }
                            grantPostHitInvuln = false;
                            return true;
                        }
                    }
                }
            }

            if (_sphereShieldReady)
            {
                _sphereShieldReady = false;
                _sphereShieldCooldown = NovaRechargeSec[_level - 1];
                _vfx.TriggerSphereShieldBreak(tankPos, _pools, _explosionPrefab, _sparks);
                GameBootstrapper.Instance?.Audio?.PlayHitMarker();
                grantPostHitInvuln = true;
                return true;
            }

            return false;
        }

        public void TickDrone(float dt)
        {
            if (!_isActive || _droneData == null || _player == null || dt <= 0f) return;

            if (_player.IsDead)
            {
                _vfx.HideAll();
                return;
            }

            if (_attackCooldown > 0f) _attackCooldown -= dt;
            if (_voltaCritChainTimer > 0f) _voltaCritChainTimer -= dt;
            if (_frontalBlockVfxCooldown > 0f) _frontalBlockVfxCooldown -= dt;

            if (_hasLevel5Ability && _droneType == DroneType.Healer)
            {
                float cap = MiraVampCapPerSec[_masteryLevel];
                _vampBudget = Mathf.Min(cap, _vampBudget + cap * dt);
            }

            _bobPhase += dt * 2.8f;
            if (_bobPhase > 62.83185f) _bobPhase -= 62.83185f;
            _orbitAngleDeg = (_orbitAngleDeg + orbitDegPerSec * dt) % 360f;

            switch (_droneType)
            {
                case DroneType.Healer:
                    TickMira(dt);
                    break;
                case DroneType.Flamer:
                    TickKira(dt);
                    break;
                case DroneType.Cryo:
                    TickIris(dt);
                    break;
                case DroneType.Shield:
                    TickNova(dt);
                    break;
                case DroneType.Storm:
                    TickVolta(dt);
                    break;
            }

            bool hasTurret = _assembler != null && _assembler.SocketTurret != null;
            Vector3 turretPos = hasTurret ? _assembler.SocketTurret.position : transform.position;
            Quaternion turretRot = hasTurret
                ? _assembler.SocketTurret.rotation
                : (_tankAim != null && _tankAim.AimForward.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(_tankAim.AimForward, Vector3.up)
                    : transform.rotation);
            bool showShields = _droneType == DroneType.Shield;
            _vfx.TickAll(
                dt,
                transform.position,
                turretPos,
                turretRot,
                showShields,
                _sphereShieldReady,
                showShields && _hasLevel5Ability,
                _frontalArcDeg,
                _enemyGrid,
                _sparks,
                _pools,
                _explosionPrefab,
                _shockwaveRingPrefab);
        }

        private void TickMira(float dt)
        {
            MoveDroneToOrbit(dt, Vector3.zero, faceTarget: false);

            bool needsHeal = !_player.IsHealingDisabled && _player.Hp < _player.MaxHp - 0.05f;
            if (needsHeal)
            {
                float healPerSec = _droneData.GetDroneEffectPower(_level);
                _miraHealAccum += healPerSec * dt;
                _miraHealTimer += dt;
                if (_miraHealAccum >= 0.25f || _miraHealTimer >= 0.12f)
                {
                    _player.Heal(_miraHealAccum);
                    _miraHealAccum = 0f;
                    _miraHealTimer = 0f;
                }
            }
            else
            {
                _miraHealAccum = 0f;
                _miraHealTimer = 0f;
            }

            Vector3 start = _dronePivot != null ? _dronePivot.position : transform.position + Vector3.up * hoverHeight;
            Vector3 end = transform.position + Vector3.up * 0.85f;
            _vfx.SetHealBeam(needsHeal, start, end, dt);
        }

        private void TickKira(float dt)
        {
            int idx = _level - 1;
            ICombatTarget target = FindOrKeepCombatTarget(KiraDetectRange[idx]);
            if (target == null)
            {
                MoveDroneToOrbit(dt, Vector3.zero, faceTarget: false);
                return;
            }

            Vector3 targetPos = target.TargetPosition;
            float attackDist = 1.93f + target.TargetHitRadius;
            MoveDroneTowardTarget(targetPos, attackDist, dt);

            Vector3 toTarget = targetPos - _dronePivot.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > attackDist * attackDist * 1.4f || _attackCooldown > 0f) return;

            _attackCooldown = KiraCooldown[idx];
            float dmg = _droneData.GetDroneEffectPower(_level);
            float splashR = KiraSplashRadius[idx];
            float burnDps = KiraBurnDps[idx];
            float burnDur = KiraBurnDur[idx];

            _vfx.TriggerFlameBurst(_dronePivot, Mathf.Max(2.2f, toTarget.magnitude + 0.8f), 0.28f);
            Vector3 fxCenter = targetPos + Vector3.up * 0.6f;
            Vector3 flameDir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : _dronePivot.forward;
            _sparks?.SpawnColoredHit(fxCenter, -flameDir, new Color(1f, 0.42f, 0.08f, 1f), new Color(1f, 0.86f, 0.20f, 1f), 7, 1.15f);
            if (_explosionPrefab != null && _pools != null)
            {
                Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, fxCenter, Quaternion.identity);
                fx?.Play(_pools, splashR * 0.65f, new Color(1f, 0.38f, 0.08f, 1f), 0.22f);
            }

            if (_enemyGrid == null) return;
            int hits = _enemyGrid.QueryRadiusNonAlloc(targetPos.x, targetPos.z, splashR, _aoeBuffer);
            DamageSourceCategory prevSrc = RunSessionController.ActiveDamageSource;
            RunSessionController.ActiveDamageSource = DamageSourceCategory.Drone;
            for (int i = 0; i < hits; i++)
            {
                ICombatTarget t = CombatTargetRegistry.Get(_aoeBuffer[i]);
                if (t == null || !t.IsTargetAlive || !(t is IStatusEffectTarget st)) continue;
                t.ApplyDamage(dmg, false);
                if (t.IsTargetAlive) st.ApplyBurn(burnDps, burnDur);
            }
            RunSessionController.ActiveDamageSource = prevSrc;
        }

        private void TickIris(float dt)
        {
            int idx = _level - 1;
            ICombatTarget target = FindOrKeepCombatTarget(IrisDetectRange[idx], skipFrozen: true);
            if (target == null)
            {
                MoveDroneToOrbit(dt, Vector3.zero, faceTarget: false);
                return;
            }

            Vector3 targetPos = target.TargetPosition;
            MoveDroneToOrbit(dt, targetPos, faceTarget: true);
            if (_attackCooldown > 0f) return;

            _attackCooldown = IrisCooldown[idx];
            Vector3 origin = _dronePivot.position;
            Vector3 dir = targetPos - origin;
            dir.y = 0f;
            origin.y = 0.85f;
            _vfx.SpawnCryoShot(origin, dir, target.CombatTargetId, 28f, IrisDamage[idx], IrisFreezeDur[idx], IrisSplashRadius[idx]);
        }

        private void TickNova(float dt)
        {
            MoveDroneToOrbit(dt, Vector3.zero, faceTarget: false);
            if (_sphereShieldReady) return;

            _sphereShieldCooldown -= dt;
            if (_sphereShieldCooldown <= 0f)
            {
                _sphereShieldCooldown = 0f;
                _sphereShieldReady = true;
            }
        }

        private void TickVolta(float dt)
        {
            int idx = _level - 1;
            ICombatTarget target = FindOrKeepCombatTarget(VoltaDetectRange[idx]);
            if (target == null)
            {
                MoveDroneToOrbit(dt, Vector3.zero, faceTarget: false);
                return;
            }

            Vector3 targetPos = target.TargetPosition;
            float attackDist = 4.6f + target.TargetHitRadius;
            MoveDroneTowardTarget(targetPos, attackDist, dt);

            Vector3 toTarget = targetPos - _dronePivot.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > attackDist * attackDist * 1.45f || _attackCooldown > 0f) return;

            _attackCooldown = VoltaCooldown[idx];
            ExecuteChainLightning(
                _dronePivot.position,
                target,
                _droneData.GetDroneEffectPower(_level),
                VoltaChainTargets[idx],
                VoltaHopRadius[idx],
                VoltaStunDur[idx]);
        }

        private void HandlePlayerDealtDamage(ICombatTarget target, float damage, bool isCrit)
        {
            if (!_hasLevel5Ability || target == null || damage <= 0f || _player == null || _player.IsDead) return;
            if (!(target is IStatusEffectTarget statusTarget)) return;

            switch (_droneType)
            {
                case DroneType.Healer:
                    if (!_player.IsHealingDisabled && _vampBudget > 0.05f && _player.Hp < _player.MaxHp)
                    {
                        float heal = Mathf.Min(_vampBudget, damage * MiraVampPct[_masteryLevel]);
                        if (heal > 0.05f)
                        {
                            _vampBudget -= heal;
                            _player.Heal(heal);
                        }
                    }
                    break;

                case DroneType.Flamer:
                    if (target.IsTargetAlive)
                    {
                        statusTarget.ApplyBurn(KiraTankBurnDps[_masteryLevel], KiraTankBurnDur[_masteryLevel]);
                    }
                    break;

                case DroneType.Cryo:
                    if (target.IsTargetAlive)
                    {
                        statusTarget.ApplySlow(IrisTankSlowMult[_masteryLevel], IrisTankSlowDur[_masteryLevel]);
                    }
                    break;

                case DroneType.Storm:
                    if (isCrit && _voltaCritChainTimer <= 0f)
                    {
                        _voltaCritChainTimer = VoltaCritChainMicroCd;
                        float arcDmg = Mathf.Max(16f + _masteryLevel * 8f, damage * (0.35f + _masteryLevel * 0.08f));
                        Vector3 startOrigin = target.TargetPosition + Vector3.up * 0.85f;
                        ExecuteChainLightning(
                            startOrigin,
                            target,
                            arcDmg,
                            VoltaTankChainTargets[_masteryLevel],
                            6.5f,
                            0.38f,
                            applyArcToFirstFromOrigin: false);
                    }
                    break;
            }
        }

        private void ExecuteChainLightning(
            Vector3 originPos,
            ICombatTarget firstTarget,
            float baseDamage,
            int maxTargets,
            float hopRadius,
            float stunDuration,
            bool applyArcToFirstFromOrigin = true)
        {
            if (firstTarget == null) return;
            int visitedCount = 0;
            int limit = Mathf.Clamp(maxTargets, 1, MaxChainVisited);

            Vector3 prevPos = originPos;
            ICombatTarget current = firstTarget;

            for (int step = 0; step < limit && current != null; step++)
            {
                int cid = current.CombatTargetId;
                if (visitedCount < MaxChainVisited) _chainVisited[visitedCount++] = cid;

                Vector3 curPos = current.TargetPosition + Vector3.up * 0.8f;
                if (step > 0 || applyArcToFirstFromOrigin)
                {
                    _vfx.SpawnLightningArc(prevPos, curPos, step == 0 ? 0.19f : 0.14f, 0.18f);
                }

                float stepDmg = baseDamage * (step == 0 ? 1f : 0.82f);
                _sparks?.SpawnColoredHit(
                    curPos,
                    Vector3.up,
                    new Color(0.76f, 0.36f, 1.0f, 1.0f),
                    new Color(0.28f, 0.96f, 1.0f, 1.0f),
                    4,
                    0.95f);

                if (current.IsTargetAlive)
                {
                    if (step > 0 || applyArcToFirstFromOrigin)
                    {
                        DamageSourceCategory prevSrc = RunSessionController.ActiveDamageSource;
                        RunSessionController.ActiveDamageSource = DamageSourceCategory.Drone;
                        current.ApplyDamage(stepDmg, false);
                        RunSessionController.ActiveDamageSource = prevSrc;
                    }
                    if (current.IsTargetAlive && current is IStatusEffectTarget st)
                    {
                        st.ApplyShockStun(stunDuration);
                    }
                }

                prevPos = curPos;
                current = FindNextChainTarget(curPos, hopRadius, _chainVisited, visitedCount);
            }
        }

        private ICombatTarget FindNextChainTarget(Vector3 fromPos, float hopRadius, int[] visited, int visitedCount)
        {
            if (_enemyGrid == null) return null;
            int count = _enemyGrid.FindNearestCandidatesNonAlloc(fromPos.x, fromPos.z, hopRadius, _candidateIds, _candidateDistSq, MaxCandidates);
            for (int i = 0; i < count; i++)
            {
                int id = _candidateIds[i];
                bool seen = false;
                for (int v = 0; v < visitedCount; v++)
                {
                    if (visited[v] == id) { seen = true; break; }
                }
                if (seen) continue;
                ICombatTarget cand = CombatTargetRegistry.Get(id);
                if (cand != null && cand.IsTargetAlive && cand is IStatusEffectTarget) return cand;
            }
            return null;
        }

        private ICombatTarget FindOrKeepCombatTarget(float detectRange, bool skipFrozen = false)
        {
            Vector3 playerPos = transform.position;
            float maxSq = detectRange * detectRange;

            if (_currentTargetId >= 0)
            {
                ICombatTarget cur = CombatTargetRegistry.Get(_currentTargetId);
                if (cur != null && cur.IsTargetAlive && cur is IStatusEffectTarget curStatus)
                {
                    bool frozenBlocked = skipFrozen && curStatus.IsFrozen && !curStatus.IsBossTarget;
                    if (!frozenBlocked)
                    {
                        Vector3 d = cur.TargetPosition - playerPos;
                        d.y = 0f;
                        if (d.sqrMagnitude <= maxSq) return cur;
                    }
                }
                _currentTargetId = -1;
            }

            if (_enemyGrid == null) return null;
            int count = _enemyGrid.FindNearestCandidatesNonAlloc(playerPos.x, playerPos.z, detectRange, _candidateIds, _candidateDistSq, MaxCandidates);
            for (int i = 0; i < count; i++)
            {
                ICombatTarget cand = CombatTargetRegistry.Get(_candidateIds[i]);
                if (cand == null || !cand.IsTargetAlive || !(cand is IStatusEffectTarget candStatus)) continue;
                if (skipFrozen && candStatus.IsFrozen && !candStatus.IsBossTarget) continue;

                _currentTargetId = cand.CombatTargetId;
                return cand;
            }
            return null;
        }

        private Vector3 ComputeOrbitPosition()
        {
            float rad = _orbitAngleDeg * Mathf.Deg2Rad;
            Vector3 p = transform.position;
            float y = hoverHeight + Mathf.Sin(_bobPhase) * bobAmplitude;
            return new Vector3(p.x + Mathf.Cos(rad) * orbitRadius, y, p.z + Mathf.Sin(rad) * orbitRadius);
        }

        private void MoveDroneToOrbit(float dt, Vector3 lookTargetPos, bool faceTarget)
        {
            if (_dronePivot == null) return;
            Vector3 desired = ComputeOrbitPosition();
            Vector3 prev = _dronePivot.position;
            Vector3 next = Vector3.Lerp(prev, desired, 1f - Mathf.Exp(-followSharpness * dt));
            _dronePivot.position = next;

            Vector3 dir = faceTarget ? (lookTargetPos - next) : (next - prev);
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0005f)
            {
                Quaternion goal = Quaternion.LookRotation(dir.normalized, Vector3.up);
                _dronePivot.rotation = Quaternion.RotateTowards(_dronePivot.rotation, goal, turnSpeedDegPerSec * dt);
            }
        }

        private void MoveDroneTowardTarget(Vector3 targetPos, float standOffDist, float dt)
        {
            if (_dronePivot == null) return;
            Vector3 cur = _dronePivot.position;
            Vector3 fromTarget = cur - targetPos;
            fromTarget.y = 0f;
            float dist = fromTarget.magnitude;
            Vector3 standDir = dist > 0.01f ? fromTarget / dist : (transform.position - targetPos).normalized;
            if (standDir.sqrMagnitude < 0.01f) standDir = Vector3.back;

            Vector3 goal = new Vector3(
                targetPos.x + standDir.x * standOffDist,
                hoverHeight + Mathf.Sin(_bobPhase) * bobAmplitude,
                targetPos.z + standDir.z * standOffDist);
            _dronePivot.position = Vector3.MoveTowards(cur, goal, approachSpeed * dt);

            Vector3 look = targetPos - _dronePivot.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
            {
                Quaternion rot = Quaternion.LookRotation(look.normalized, Vector3.up);
                _dronePivot.rotation = Quaternion.RotateTowards(_dronePivot.rotation, rot, turnSpeedDegPerSec * dt);
            }
        }

        private void EnsureContainerAndVfx(GameObject projectilePlayerPrefab, GameObject explosionPrefab)
        {
            if (_worldContainer == null)
            {
                var containerGo = new GameObject("PlayerDroneRuntime");
                _worldContainer = containerGo.transform;
                var pivotGo = new GameObject("DronePivot");
                pivotGo.transform.SetParent(_worldContainer, false);
                _dronePivot = pivotGo.transform;
            }

            Material additiveMat = null;
            Material glowMat = null;
            Mesh cryoMesh = null;
            if (projectilePlayerPrefab != null)
            {
                var tr = projectilePlayerPrefab.GetComponentInChildren<TrailRenderer>(true);
                if (tr != null) additiveMat = tr.sharedMaterial;
                var mr = projectilePlayerPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (mr != null) glowMat = mr.sharedMaterial;
                var mf = projectilePlayerPrefab.GetComponentInChildren<MeshFilter>(true);
                if (mf != null) cryoMesh = mf.sharedMesh;
            }

            Material transparentMat = null;
            if (explosionPrefab != null)
            {
                var er = explosionPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (er != null) transparentMat = er.sharedMaterial;
            }

            _vfx.Initialize(_worldContainer, additiveMat, transparentMat, glowMat, cryoMesh);
        }

        private void SpawnDroneModel(GameCatalogDatabase catalog, DroneData data)
        {
            if (data.modelPrefab == null || _dronePivot == null) return;
            _modelInstance = Instantiate(data.modelPrefab, _dronePivot, false);
            _modelInstance.name = data.modelPrefab.name;
            _modelInstance.transform.localScale = data.modelPrefab.transform.localScale * droneScale;

            _colliderScratch.Clear();
            _modelInstance.GetComponentsInChildren(true, _colliderScratch);
            for (int i = 0; i < _colliderScratch.Count; i++)
            {
                if (_colliderScratch[i] != null) _colliderScratch[i].enabled = false;
            }
            _colliderScratch.Clear();

            Material mat = ResolveMasterPaletteMaterial(catalog);
            if (mat != null)
            {
                _rendererScratch.Clear();
                _modelInstance.GetComponentsInChildren(true, _rendererScratch);
                for (int i = 0; i < _rendererScratch.Count; i++)
                {
                    Renderer r = _rendererScratch[i];
                    if (r != null) r.sharedMaterial = mat;
                }
                _rendererScratch.Clear();
            }
        }

        private Material ResolveMasterPaletteMaterial(GameCatalogDatabase catalog)
        {
            if (masterPaletteMaterial != null) return masterPaletteMaterial;
            if (_cachedMasterPalette != null) return _cachedMasterPalette;

            if (catalog != null && catalog.enemies != null)
            {
                for (int i = 0; i < catalog.enemies.Count; i++)
                {
                    EnemyArchetypeData arch = catalog.enemies[i];
                    if (arch == null || arch.prefab3D == null) continue;
                    _rendererScratch.Clear();
                    arch.prefab3D.GetComponentsInChildren(true, _rendererScratch);
                    for (int r = 0; r < _rendererScratch.Count; r++)
                    {
                        Material m = _rendererScratch[r] != null ? _rendererScratch[r].sharedMaterial : null;
                        if (m != null && m.name.Contains("Mat_MasterPalette"))
                        {
                            _cachedMasterPalette = m;
                            _rendererScratch.Clear();
                            return _cachedMasterPalette;
                        }
                    }
                }
                _rendererScratch.Clear();
            }

#if UNITY_EDITOR
            _cachedMasterPalette = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_MasterPalette.mat");
#endif
            return _cachedMasterPalette;
        }
    }
}
