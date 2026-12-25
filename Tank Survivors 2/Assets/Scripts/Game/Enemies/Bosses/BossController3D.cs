using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Data;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Enemies.Bosses
{
    public enum BossVariant
    {
        Dreadnought = 0,
        SkyCarrier = 1,
        ObeliskRavager = 2,
        PolarLeviathan = 3,
        SwarmMother = 4,
        ArchitectCore = 5
    }

    /// <summary>
    /// Финальный босс уровня:
    /// - Dreadnought: классический босс с 3 энергоядрами
    /// - SkyCarrier: 2 независимые двуствольные турели, перекрёстный огонь очередями, фаза 2 — авиаудары по кругу + призыв Enemy_Kamikaze
    /// - ObeliskRavager: 6 орбитальных лепестков, фаза 1 — веер из 3 телеграфируемых лучей, фаза 2 — расширение орбиты, вращающийся лазерный крест + залп снарядами
    /// - PolarLeviathan: 6 вращающихся разрушаемых сегментов щита (блокируют снаряды игрока), расширяющееся крио-кольцо с замедлением (чаще во 2-й фазе).
    /// - SwarmMother: 4 асимметричных щупальца с кислотными снарядами на упреждение (оставляют лужи), призыв роя Enemy_HoverSkiff, фаза 2 — круговая кислотная волна.
    /// - ArchitectCore: цикл из 3 паттернов (спиральный буллит-хелл, синхронный перекрёстный залп 4 RailBeam3D с телеграфом 1.1с, перегрузка кольца с окном уязвимости ×1.5).
    /// Zero-Allocation в игровом цикле.
    /// </summary>
    public sealed class BossController3D : MonoBehaviour, ICombatTarget, IStatusEffectTarget
    {
        private const int MaxBeamCount = 4;
        private const float ObeliskBeamLength = 28f;
        private const float ObeliskBeamHalfWidth = 0.65f;
        private const float ObeliskTelegraphDuration = 1.1f;
        private const float ObeliskCrossActiveDuration = 2.4f;
        private const float ObeliskBasePetalRadius = 3.05f;
        private const float ObeliskPhase2PetalRadius = 4.0f;
        private const float SkyCarrierTurretTurnSpeed = 165f;
        private const float SkyCarrierBurstShotInterval = 0.22f;
        private const int SkyCarrierBurstShotsPerTurret = 3;
        private const float LeviathanCryoRingMaxRadius = 11.5f;
        private const float LeviathanCryoRingDuration = 1.35f;
        private const float LeviathanCryoRingThickness = 1.15f;
        private const float LeviathanCryoSlowMultiplier = 0.55f;
        private const float LeviathanCryoSlowDuration = 2.6f;

        private const int MaxTrackedZones = 24;
        private const int MaxTrackedAcidShots = 16;
        private const float SwarmAcidWaveMaxRadius = 11.5f;
        private const float SwarmAcidWaveDuration = 1.25f;
        private const float SwarmAcidWaveThickness = 1.15f;
        private const float SwarmAcidPoolRadius = 2.5f;
        private const float SwarmAcidPoolDuration = 5.5f;
        private const float SwarmAcidTickInterval = 0.45f;

        private const float ArchitectTelegraphDuration = 1.1f;
        private const float ArchitectBeamActiveDuration = 0.45f;
        private const float ArchitectBeamLength = 28f;
        private const float ArchitectBeamHalfWidth = 0.65f;
        private const float ArchitectSpiralDuration = 5.2f;
        private const float ArchitectSpiralDurationPhase2 = 4.6f;
        private const float ArchitectOverloadVulnerabilityMult = 1.5f;

        [Header("Boss Archetype & Modular Rig")]
        [SerializeField] private BossVariant variant = BossVariant.Dreadnought;
        [SerializeField] private Transform turretLeftPivot;
        [SerializeField] private Transform turretRightPivot;
        [SerializeField] private Transform turretLeftFirePointA;
        [SerializeField] private Transform turretLeftFirePointB;
        [SerializeField] private Transform turretRightFirePointA;
        [SerializeField] private Transform turretRightFirePointB;
        [SerializeField] private Transform orbitPivot;
        [SerializeField] private Transform[] orbitPetals;
        [SerializeField] private Transform shieldOrbitPivot;
        [SerializeField] private BossCoreWeakpoint3D[] presetShieldSegments;
        [SerializeField] private float shieldSegmentHpFraction = 0.08f;

        [Header("SwarmMother Modular Rig")]
        [SerializeField] private Transform[] tentaclePivots;
        [SerializeField] private Transform[] tentacleFirePoints;

        [Header("ArchitectCore Modular Rig")]
        [SerializeField] private Transform architectRingPivot;
        [SerializeField] private Transform cannonOrbitPivot;
        [SerializeField] private Transform[] orbitalCannonPivots;
        [SerializeField] private Transform[] orbitalCannonFirePoints;

        private readonly List<BossCoreWeakpoint3D> _cores = new List<BossCoreWeakpoint3D>(6);
        private readonly RailBeam3D[] _activeBeams = new RailBeam3D[MaxBeamCount];
        private readonly int[] _activeBeamGenIds = new int[MaxBeamCount];
        private readonly Vector3[] _beamBaseDirs = new Vector3[MaxBeamCount];
        private readonly Vector3[] _architectBeamOrigins = new Vector3[MaxBeamCount];
        private readonly TelegraphZone3D[] _trackedZones = new TelegraphZone3D[MaxTrackedZones];
        private readonly int[] _trackedZoneGenIds = new int[MaxTrackedZones];
        private int _trackedZoneWriteIdx;
        private readonly EnemyProjectile3D[] _trackedAcidShots = new EnemyProjectile3D[MaxTrackedAcidShots];
        private readonly int[] _trackedAcidShotGenIds = new int[MaxTrackedAcidShots];
        private int _trackedAcidShotWriteIdx;
        private ShockwaveRingVfx3D _activeShockwaveRing;
        private int _activeShockwaveRingGenId;
        private Vector3[] _petalBaseDirs;
        private Quaternion[] _initialTentacleLocalRots;
        private Quaternion _initialArchitectRingLocalRot = Quaternion.identity;
        private Quaternion _initialCannonOrbitLocalRot = Quaternion.identity;

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private PlayerTankController3D _player;
        private TankMovement3D _playerMovement;
        private BossEncounterData _data;

        private GameObject _enemyShotPrefab;
        private GameObject _explosionPrefab;
        private GameObject _telegraphPrefab;
        private GameObject _railBeamPrefab;
        private GameObject _shockwaveRingPrefab;

        private Transform _visualRoot;
        private Transform _turret;
        private Transform _firePoint;
        private Transform _firePointL;
        private Transform _firePointR;
        private EnemyHitFlash _hitFlash;
        private EnemyDamageStateVfx _damageVfx;
        private Collider[] _colliders;
        private Quaternion _initialTurretLocalRot = Quaternion.identity;
        private Quaternion _initialTurretLeftLocalRot = Quaternion.identity;
        private Quaternion _initialTurretRightLocalRot = Quaternion.identity;
        private Quaternion _initialOrbitPivotLocalRot = Quaternion.identity;
        private Quaternion _initialShieldPivotLocalRot = Quaternion.identity;

        private int _combatTargetId = -1;
        private int _activationGeneration;
        private float _hp;
        private float _maxHp;
        private int _currentPhaseIndex;
        private float _attackTimer = 2.5f;
        private float _secondaryTimer = 4.5f;
        private float _summonTimer = 9.0f;
        private float _contactTimer;
        private float _hoverPhase;
        private float _currentPitchDeg;
        private float _currentBankDeg;
        private float _coreCooldownBonusMult = 1f;
        private float _baseScale = 1.65f;
        private int _obstacleMask;
        private float _slideSign;
        private float _slideMemoryTimer;
        private bool _isAlive;
        private bool _isDead;
        private bool _isDying;
        private EnemyStatusState _status;
        private float _deathElapsed;
        private const float BossDeathDuration = 0.40f;
        private float _deathStartY;
        private Quaternion _deathStartRot;
        private Quaternion _deathTargetRot;

        // SkyCarrier burst state
        private int _burstShotsRemaining;
        private float _burstShotTimer;
        private bool _burstBarrelToggle;

        // ObeliskRavager beam state
        private int _beamState; // 0 = idle, 1 = telegraphing, 2 = active
        private int _beamCount;
        private float _beamTimer;
        private float _beamSpinDegPerSec;
        private float _beamSpinAngleDeg;
        private float _beamHitCooldown;
        private bool _beamIsCross;
        private float _currentPetalRadius = ObeliskBasePetalRadius;

        // PolarLeviathan cryo ring state
        private bool _cryoRingActive;
        private float _cryoRingElapsed;
        private Vector3 _cryoRingOrigin;
        private bool _cryoRingHitPlayer;
        private float _cryoShotTimer = 2.6f;

        // SwarmMother state
        private int _nextTentacleIndex;
        private float _swarmSwayTime;
        private bool _acidWaveActive;
        private float _acidWaveElapsed;
        private Vector3 _acidWaveOrigin;
        private bool _acidWaveHitPlayer;
        private Vector3 _prevPlayerPos;
        private Vector3 _playerVelocity;
        private bool _hasPrevPlayerPos;

        // ArchitectCore state
        private int _architectPattern; // 0 = spiral, 1 = cross beam volley, 2 = ring overload vulnerability
        private float _architectPatternTimer;
        private float _architectPauseTimer;
        private float _architectShotTimer;
        private float _architectCurrentRingSpeed;
        private float _architectCurrentOrbitSpeed;
        private bool _isVulnerableOverload;
        private float _overloadPulseTime;

        private System.Action<BossEncounterData, Vector3> _onBossDefeated;
        private System.Action<int> _onSpawnMinionsRequested;
        private System.Action<int> _onSpawnKamikazeRequested;
        private System.Action<int> _onSpawnHoverSkiffsRequested;
        private System.Action<Vector3, float, int, bool> _onSpawnDeathBurst;
        private System.Action<BossEncounterData> _onBossTimedOut;
        private System.Action<BossCoreWeakpoint3D> _cachedOnCoreDestroyed;
        private System.Action<BossCoreWeakpoint3D> _cachedOnShieldDestroyed;
        private System.Action<TelegraphZone3D> _cachedOnAcidPoolSpawned;

        private float _remainingTime;
        private float _totalTime;
        private float _farFromPlayerTimer;
        private float _enrageProgress;
        private bool _isDeadlyEnraged;
        private bool _timeoutTriggered;
        private float _externalDamageMultiplier = 1f;
        private float _externalSpeedMultiplier = 1f;
        private float _externalAttackRateMultiplier = 1f;
        private bool _disableTimeoutDefeat;

        public BossVariant Variant => variant;
        public int BossTrackerId { get; set; } = -1;
        public float RemainingTime => _remainingTime;
        public float TotalTime => _totalTime;
        public bool IsEnraged => _enrageProgress > 0.01f || _isDeadlyEnraged;
        public bool IsDeadlyEnraged => _isDeadlyEnraged;

        public void ExtendTimer(float extraSeconds, System.Action<BossEncounterData> onTimedOut)
        {
            if (extraSeconds <= 0f || _isDead) return;
            _remainingTime += extraSeconds;
            _totalTime = Mathf.Max(_totalTime, _remainingTime);
            _timeoutTriggered = false;
            _isDeadlyEnraged = false;
            _enrageProgress = 0f;
            _onBossTimedOut = onTimedOut;
            _hitFlash?.ResetFlash();
            PublishBossHud();
        }

        public int CombatTargetId => _combatTargetId;
        public bool IsTargetAlive => _isAlive && !_isDead && gameObject.activeInHierarchy;
        public bool IsDying => _isDying;
        public Vector3 TargetPosition => transform.position;
        public float TargetHitRadius => _data != null ? _data.hitRadius : 2.4f;
        public float Hp => _hp;
        public float MaxHp => _maxHp;
        public bool IsBossTarget => true;
        public bool IsFrozen => _status.IsFrozen;

        public void ApplyBurn(float dps, float duration)
        {
            if (!_isAlive || _isDead) return;
            _status.ApplyBurn(dps, duration);
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) SyncStatusVisualTint();
        }

        public void ApplySlow(float speedMultiplier, float duration)
        {
            if (!_isAlive || _isDead) return;
            _status.ApplySlow(speedMultiplier, duration);
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) SyncStatusVisualTint();
        }

        public void ApplyFreeze(float duration)
        {
            if (!_isAlive || _isDead) return;
            _status.ApplyFreeze(duration, isBoss: true, isMiniBoss: false);
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) SyncStatusVisualTint();
        }

        public void ApplyShockStun(float duration)
        {
            if (!_isAlive || _isDead) return;
            _status.ApplyShockStun(duration, isBoss: true);
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) SyncStatusVisualTint();
        }

        public void ApplyVulnerability(float bonusPercent, float duration)
        {
            if (!_isAlive || _isDead) return;
            bool wasVuln = _status.IsVulnerable;
            _status.ApplyVulnerability(bonusPercent, duration);
            if (!wasVuln && _status.IsVulnerable && !_isVulnerableOverload)
            {
                _hitFlash?.SetVulnerabilityTint(new Color(0.82f, 0.36f, 1f, 1f), 1.3f);
            }
        }

        private void SyncStatusVisualTint()
        {
            if (_status.TryGetVisualTint(out Color col, out float intensity))
            {
                _hitFlash?.SetStatusTint(col, intensity, overrideVulnerability: false);
            }
            else
            {
                _hitFlash?.ClearStatusTint();
            }
        }
        public int AliveCoreCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _cores.Count; i++) if (_cores[i] != null && _cores[i].IsTargetAlive) c++;
                return c;
            }
        }

        private void Awake()
        {
            _hitFlash = GetComponent<EnemyHitFlash>();
            if (_hitFlash == null)
            {
                _hitFlash = gameObject.AddComponent<EnemyHitFlash>();
            }
            _damageVfx = GetComponent<EnemyDamageStateVfx>();
            _colliders = GetComponentsInChildren<Collider>(true);

            var rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            _visualRoot = transform.Find("VisualRoot");
            _turret = FindChildRecursive(transform, "Alien_Turret");
            if (_turret != null) _initialTurretLocalRot = _turret.localRotation;
            _firePoint = FindChildRecursive(transform, "FirePoint");
            _firePointL = FindChildRecursive(transform, "FirePoint_L");
            _firePointR = FindChildRecursive(transform, "FirePoint_R");

            if (turretLeftPivot != null) _initialTurretLeftLocalRot = turretLeftPivot.localRotation;
            if (turretRightPivot != null) _initialTurretRightLocalRot = turretRightPivot.localRotation;
            if (orbitPivot != null) _initialOrbitPivotLocalRot = orbitPivot.localRotation;
            if (shieldOrbitPivot != null) _initialShieldPivotLocalRot = shieldOrbitPivot.localRotation;
            if (architectRingPivot != null) _initialArchitectRingLocalRot = architectRingPivot.localRotation;
            if (cannonOrbitPivot != null) _initialCannonOrbitLocalRot = cannonOrbitPivot.localRotation;

            if (tentaclePivots != null && tentaclePivots.Length > 0)
            {
                _initialTentacleLocalRots = new Quaternion[tentaclePivots.Length];
                for (int i = 0; i < tentaclePivots.Length; i++)
                {
                    _initialTentacleLocalRots[i] = tentaclePivots[i] != null ? tentaclePivots[i].localRotation : Quaternion.identity;
                }
            }

            if (orbitPetals != null && orbitPetals.Length > 0)
            {
                _petalBaseDirs = new Vector3[orbitPetals.Length];
                for (int i = 0; i < orbitPetals.Length; i++)
                {
                    if (orbitPetals[i] == null) continue;
                    Vector3 lp = orbitPetals[i].localPosition;
                    Vector3 dir = new Vector3(lp.x, 0f, lp.z);
                    _petalBaseDirs[i] = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
                }
            }

            _cachedOnCoreDestroyed = OnCoreDestroyed;
            _cachedOnShieldDestroyed = OnShieldSegmentDestroyed;
            _cachedOnAcidPoolSpawned = TrackTelegraphZone;
        }

        public void Activate(
            PoolService pools,
            SpatialHashGridXZ grid,
            PlayerTankController3D player,
            TankMovement3D playerMovement,
            BossEncounterData data,
            GameObject enemyShotPrefab,
            GameObject explosionPrefab,
            GameObject telegraphPrefab,
            GameObject railBeamPrefab,
            System.Action<BossEncounterData, Vector3> onDefeated,
            System.Action<int> onSpawnMinions,
            System.Action<Vector3, float, int, bool> onSpawnDeathBurst = null,
            int obstacleMask = 0,
            System.Action<BossEncounterData> onTimedOut = null,
            GameObject shockwaveRingPrefab = null,
            System.Action<int> onSpawnKamikaze = null,
            System.Action<int> onSpawnHoverSkiffs = null,
            float hpMultiplier = 1f,
            float damageMultiplier = 1f,
            bool disableTimeoutDefeat = false,
            float speedMultiplier = 1f,
            float attackRateMultiplier = 1f,
            float timerDurationMultiplier = 1f)
        {
            _activationGeneration++;
            CancelAllActiveHazards();
            _status.Reset();

            _pools = pools;
            _grid = grid;
            _player = player;
            _playerMovement = playerMovement;
            _data = data;
            _enemyShotPrefab = enemyShotPrefab;
            _explosionPrefab = explosionPrefab;
            _telegraphPrefab = telegraphPrefab;
            _railBeamPrefab = railBeamPrefab;
            _shockwaveRingPrefab = shockwaveRingPrefab;
            _onBossDefeated = onDefeated;
            _onSpawnMinionsRequested = onSpawnMinions;
            _onSpawnKamikazeRequested = onSpawnKamikaze;
            _onSpawnHoverSkiffsRequested = onSpawnHoverSkiffs;
            _onSpawnDeathBurst = onSpawnDeathBurst;
            _onBossTimedOut = onTimedOut;
            _obstacleMask = obstacleMask;
            _slideSign = 0f;
            _slideMemoryTimer = 0f;

            _totalTime = (data.encounterDurationSeconds > 0f ? data.encounterDurationSeconds : 105f) * Mathf.Clamp(timerDurationMultiplier, 0.25f, 3f);
            _remainingTime = _totalTime;
            _farFromPlayerTimer = 0f;
            _enrageProgress = 0f;
            _isDeadlyEnraged = false;
            _timeoutTriggered = false;
            _externalDamageMultiplier = Mathf.Max(0.1f, damageMultiplier);
            _externalSpeedMultiplier = Mathf.Max(0.1f, speedMultiplier);
            _externalAttackRateMultiplier = Mathf.Max(0.1f, attackRateMultiplier);
            _disableTimeoutDefeat = disableTimeoutDefeat;
            BossTrackerId = -1;

            _maxHp = Mathf.Max(500f, data.maxHp * Mathf.Max(0.1f, hpMultiplier));
            _hp = _maxHp;
            _currentPhaseIndex = 0;
            _attackTimer = variant == BossVariant.Dreadnought ? 2.2f : 1.6f;
            _secondaryTimer = 5.0f;
            _summonTimer = 8.5f;
            _coreCooldownBonusMult = 1f;
            _baseScale = Mathf.Max(0.5f, data.scale);
            _isAlive = true;
            _isDead = false;
            _isDying = false;
            _deathElapsed = 0f;
            _hoverPhase = Random.Range(0f, Mathf.PI * 2f);
            _currentPitchDeg = 0f;
            _currentBankDeg = 0f;

            _burstShotsRemaining = 0;
            _burstShotTimer = 0f;
            _burstBarrelToggle = false;
            _beamState = 0;
            _beamCount = 0;
            _beamTimer = 0f;
            _beamSpinAngleDeg = 0f;
            _beamHitCooldown = 0f;
            _beamIsCross = false;
            _currentPetalRadius = ObeliskBasePetalRadius;
            ApplyPetalRadius(_currentPetalRadius);

            _cryoRingActive = false;
            _cryoRingElapsed = 0f;
            _cryoRingHitPlayer = false;
            _cryoShotTimer = 2.4f;

            _nextTentacleIndex = 0;
            _swarmSwayTime = 0f;
            _acidWaveActive = false;
            _acidWaveElapsed = 0f;
            _acidWaveHitPlayer = false;
            _hasPrevPlayerPos = false;
            _prevPlayerPos = player != null ? player.transform.position : Vector3.zero;
            _playerVelocity = Vector3.zero;

            _architectPattern = 0;
            _architectPatternTimer = ArchitectSpiralDuration;
            _architectPauseTimer = 0f;
            _architectShotTimer = 0.25f;
            _architectCurrentRingSpeed = -46f;
            _architectCurrentOrbitSpeed = 68f;
            _isVulnerableOverload = false;
            _overloadPulseTime = 0f;

            SetCollidersEnabled(true);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * _baseScale;
            if (_visualRoot != null)
            {
                _visualRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            Vector3 p = transform.position;
            p.y = data.hoverMinY;
            transform.position = p;
            if (_turret != null) _turret.localRotation = _initialTurretLocalRot;
            if (turretLeftPivot != null) turretLeftPivot.localRotation = _initialTurretLeftLocalRot;
            if (turretRightPivot != null) turretRightPivot.localRotation = _initialTurretRightLocalRot;
            if (orbitPivot != null) orbitPivot.localRotation = _initialOrbitPivotLocalRot;
            if (shieldOrbitPivot != null) shieldOrbitPivot.localRotation = _initialShieldPivotLocalRot;
            if (architectRingPivot != null) architectRingPivot.localRotation = _initialArchitectRingLocalRot;
            if (cannonOrbitPivot != null) cannonOrbitPivot.localRotation = _initialCannonOrbitLocalRot;
            ResetTentacleRotations();

            _hitFlash?.ResetFlash();
            _damageVfx?.ResetState();

            if (_combatTargetId < 0)
            {
                _combatTargetId = CombatTargetRegistry.Register(this);
            }

            SetupWeakpointsOrShields();
            PublishBossHud();
        }

        public void RegisterInGrid()
        {
            if (!_isAlive) return;
            if (_combatTargetId >= 0 && _grid != null)
            {
                Vector3 p = transform.position;
                _grid.Insert(_combatTargetId, p.x, p.z, TargetHitRadius);
            }
            for (int i = 0; i < _cores.Count; i++)
            {
                if (_cores[i] != null && _cores[i].IsTargetAlive)
                {
                    _cores[i].RegisterInGrid();
                }
            }
        }

        public void TickBoss(float dt)
        {
            if (_isDying)
            {
                TickBossDeathAnimation(dt);
                return;
            }

            if (!_isAlive || _player == null || _player.IsDead || _data == null) return;

            _hitFlash?.TickFlash(dt);

            _status.Tick(dt, out float burnDmg, out bool statusVisualChanged);
            if (!_status.IsVulnerable && !_isVulnerableOverload)
            {
                _hitFlash?.ClearVulnerabilityTint();
            }
            if (statusVisualChanged)
            {
                SyncStatusVisualTint();
            }
            if (burnDmg > 0f)
            {
                HitSparkPool3D sparks = RunSessionController.Instance != null ? RunSessionController.Instance.HitSparkPool : null;
                sparks?.SpawnColoredHit(
                    transform.position + Vector3.up * 1.15f,
                    Vector3.down,
                    new Color(1f, 0.46f, 0.08f, 1f),
                    new Color(1f, 0.82f, 0.22f, 1f),
                    3,
                    0.95f);
                ApplyDamage(burnDmg, false);
                if (!_isAlive || _isDead) return;
            }

            BossPhaseConfig phase = GetCurrentPhaseConfig();
            Vector3 myPos = transform.position;
            Vector3 playerPos = _player.transform.position;
            Vector3 toPlayer = playerPos - myPos;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dir = dist > 0.01f ? toPlayer / dist : Vector3.forward;

            // Таймер обратного отсчёта и прогрессивный анти-кайт enrage
            if (_remainingTime > 0f)
            {
                _remainingTime = Mathf.Max(0f, _remainingTime - dt);
            }

            if (_remainingTime <= 0f)
            {
                if (_disableTimeoutDefeat || _data.timeoutBehavior == FinalBossTimeoutBehavior.DeadlyEnrage)
                {
                    if (!_isDeadlyEnraged)
                    {
                        _isDeadlyEnraged = true;
                        _enrageProgress = 1f;
                        _hitFlash?.SetOverheatGlow(new Color(1f, 0.18f, 0.08f, 1f), 1.8f);
                    }
                }
                else if (!_timeoutTriggered)
                {
                    _timeoutTriggered = true;
                    var timeoutCb = _onBossTimedOut;
                    _onBossTimedOut = null;
                    timeoutCb?.Invoke(_data);
                    return;
                }
            }
            else
            {
                float kiteDist = _data.kiteDistanceThreshold > 0f ? _data.kiteDistanceThreshold : 18f;
                float kiteGrace = _data.kiteGraceSeconds > 0f ? _data.kiteGraceSeconds : 5f;
                float lowTimerThreshold = _data.lowTimerEnrageThresholdSeconds > 0f ? _data.lowTimerEnrageThresholdSeconds : 20f;
                float rampRate = _data.enrageRampRate > 0f ? _data.enrageRampRate : 0.2f;

                if (dist > kiteDist)
                {
                    _farFromPlayerTimer += dt;
                }
                else
                {
                    _farFromPlayerTimer = Mathf.Max(0f, _farFromPlayerTimer - dt * 1.5f);
                }

                bool isKiting = _farFromPlayerTimer >= kiteGrace;
                bool isLowTimer = _remainingTime <= lowTimerThreshold;
                if (isKiting || isLowTimer)
                {
                    _enrageProgress = Mathf.Min(1f, _enrageProgress + rampRate * dt);
                }
                else
                {
                    _enrageProgress = Mathf.Max(0f, _enrageProgress - rampRate * 0.5f * dt);
                }
            }

            // Медленное грозное сближение и левитация (+ прогрессивное ускорение при кайте/конце таймера)
            float maxEnrageSpd = _data.maxEnrageSpeedMultiplier > 1f ? _data.maxEnrageSpeedMultiplier : 2.6f;
            float deadlySpd = _data.deadlyEnrageSpeedMultiplier > 1f ? _data.deadlyEnrageSpeedMultiplier : 3.2f;
            float enrageSpeedMult = _isDeadlyEnraged ? deadlySpd : Mathf.Lerp(1f, maxEnrageSpd, _enrageProgress);
            float speed = _data.moveSpeed * Mathf.Max(0.8f, phase.speedMultiplier) * enrageSpeedMult * _externalSpeedMultiplier * _status.EffectiveSpeedMultiplier;
            float minPlayerDist = _player.HullRadius + TargetHitRadius;
            float stopDist = _isDeadlyEnraged ? minPlayerDist : 7.5f;
            bool isAdvancing = dist > stopDist;
            Vector3 desiredVel = isAdvancing ? dir * speed : Vector3.zero;
            float bossObstacleRadius = TargetHitRadius * 0.85f;
            myPos = ObstacleCollisionHelper.MoveAndSlideXZ(
                myPos,
                desiredVel,
                speed,
                bossObstacleRadius,
                _obstacleMask,
                dt,
                ref _slideSign,
                ref _slideMemoryTimer,
                _combatTargetId);
            Vector3 bossFromPlayer = myPos - playerPos;
            bossFromPlayer.y = 0f;
            float bossNextDist = bossFromPlayer.magnitude;
            if (bossNextDist < minPlayerDist)
            {
                Vector3 pushDir = bossNextDist > 0.001f ? bossFromPlayer / bossNextDist : -dir;
                float targetDist = Mathf.Lerp(bossNextDist, minPlayerDist, 1f - Mathf.Exp(-14f * dt));
                myPos = new Vector3(playerPos.x + pushDir.x * targetDist, myPos.y, playerPos.z + pushDir.z * targetDist);
                ObstacleCollisionHelper.PushOutOfObstacles(ref myPos, bossObstacleRadius, _obstacleMask);
            }
            myPos.y = _data.hoverMinY;
            transform.position = myPos;

            Vector3 prevForward = transform.forward;
            if (variant != BossVariant.ArchitectCore || _beamState == 0)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 75f * dt);
            }
            float yawDelta = Vector3.SignedAngle(prevForward, transform.forward, Vector3.up);
            float yawRateDeg = dt > 0.0001f ? yawDelta / dt : 0f;

            _hoverPhase += dt * 2.2f;
            if (_hoverPhase > 62.83185f) _hoverPhase -= 62.83185f;
            float bobY = Mathf.Sin(_hoverPhase) * 0.14f;
            if (_visualRoot != null)
            {
                float targetPitch = isAdvancing ? 4.5f : 0f;
                float targetBank = Mathf.Clamp(-yawRateDeg * 0.12f, -10f, 10f);
                float smooth = 1f - Mathf.Exp(-5f * dt);
                _currentPitchDeg = Mathf.Lerp(_currentPitchDeg, targetPitch, smooth);
                _currentBankDeg = Mathf.Lerp(_currentBankDeg, targetBank, smooth);
                Vector3 dmgOffset = Vector3.zero;
                float dmgRollDeg = 0f;
                if (_damageVfx != null)
                {
                    _damageVfx.GetCriticalHullOffsets(dt, out dmgOffset, out dmgRollDeg);
                }
                _visualRoot.localPosition = new Vector3(dmgOffset.x, bobY + dmgOffset.y, dmgOffset.z);
                _visualRoot.localRotation = Quaternion.Euler(_currentPitchDeg, 0f, _currentBankDeg + dmgRollDeg);
            }
            else
            {
                myPos.y = _data.hoverMinY + bobY;
                transform.position = myPos;
            }
            if (variant == BossVariant.Dreadnought && _turret != null)
            {
                _turret.rotation = Quaternion.RotateTowards(_turret.rotation, Quaternion.LookRotation(dir, Vector3.up), 140f * dt);
            }

            float attackDt = dt * _externalAttackRateMultiplier;
            if (_contactTimer > 0f) _contactTimer -= attackDt;
            if (dist <= TargetHitRadius + 1.2f && _contactTimer <= 0f)
            {
                _contactTimer = 0.7f;
                _player.TakeDamage(_data.contactDamage * GetDamageMultiplier(), transform.position);
            }

            // Обновление визуальной вспышки щитов/ядер без аллокаций
            for (int i = 0; i < _cores.Count; i++)
            {
                BossCoreWeakpoint3D c = _cores[i];
                if (c != null && c.IsTargetAlive) c.TickVisual(dt);
            }

            switch (variant)
            {
                case BossVariant.SkyCarrier:
                    TickSkyCarrier(dt, playerPos, dir);
                    break;
                case BossVariant.ObeliskRavager:
                    TickObeliskRavager(dt, playerPos, dir);
                    break;
                case BossVariant.PolarLeviathan:
                    TickPolarLeviathan(dt, playerPos, dir);
                    break;
                case BossVariant.SwarmMother:
                    TickSwarmMother(dt, playerPos, dir);
                    break;
                case BossVariant.ArchitectCore:
                    TickArchitectCore(dt, playerPos, dir);
                    break;
                default:
                    _attackTimer -= dt * _externalAttackRateMultiplier;
                    if (_attackTimer <= 0f)
                    {
                        float baseCd = phase.attackCooldown > 0.5f ? phase.attackCooldown : 3f;
                        _attackTimer = baseCd * _coreCooldownBonusMult * (_isDeadlyEnraged ? 0.6f : 1f);
                        ExecuteAttackPattern(phase.primaryPattern, dir);
                        if (_currentPhaseIndex >= 1)
                        {
                            ExecuteAttackPattern(phase.secondaryPattern, dir);
                        }
                    }
                    break;
            }
        }

        private bool IsPhase2 => _maxHp > 0f && _hp <= _maxHp * 0.5f;

        private void TickSkyCarrier(float dt, Vector3 playerPos, Vector3 dirToPlayer)
        {
            AimTurretYaw(turretLeftPivot, playerPos, SkyCarrierTurretTurnSpeed, dt);
            AimTurretYaw(turretRightPivot, playerPos, SkyCarrierTurretTurnSpeed, dt);

            float enrageRate = _isDeadlyEnraged ? 0.65f : 1f;

            // Перекрёстные очереди из двух двуствольных турелей
            if (_burstShotsRemaining > 0)
            {
                _burstShotTimer -= dt;
                if (_burstShotTimer <= 0f)
                {
                    _burstShotTimer = SkyCarrierBurstShotInterval;
                    _burstShotsRemaining--;
                    _burstBarrelToggle = !_burstBarrelToggle;
                    FireCarrierTurretShot(turretLeftPivot, _burstBarrelToggle ? turretLeftFirePointA : turretLeftFirePointB, playerPos);
                    FireCarrierTurretShot(turretRightPivot, _burstBarrelToggle ? turretRightFirePointB : turretRightFirePointA, playerPos);
                }
            }
            else
            {
                _attackTimer -= dt * _externalAttackRateMultiplier;
                if (_attackTimer <= 0f)
                {
                    _attackTimer = (IsPhase2 ? 2.4f : 3.0f) * _coreCooldownBonusMult * enrageRate;
                    _burstShotsRemaining = SkyCarrierBurstShotsPerTurret;
                    _burstShotTimer = 0f;
                }
            }

            if (!IsPhase2) return;

            // Фаза 2: серия телеграфируемых авиаударов по кругу вокруг игрока
            _secondaryTimer -= dt * _externalAttackRateMultiplier;
            if (_secondaryTimer <= 0f)
            {
                _secondaryTimer = 5.4f * enrageRate;
                LaunchAirstrikeRing(playerPos);
            }

            // Фаза 2: призыв пары Enemy_Kamikaze через WaveDirector (с учётом лимита WebGL)
            _summonTimer -= dt * _externalAttackRateMultiplier;
            if (_summonTimer <= 0f)
            {
                _summonTimer = 10.5f * enrageRate;
                if (_onSpawnKamikazeRequested != null)
                {
                    _onSpawnKamikazeRequested.Invoke(2);
                }
                else
                {
                    _onSpawnMinionsRequested?.Invoke(2);
                }
            }
        }

        private void AimTurretYaw(Transform turret, Vector3 targetPos, float turnSpeedDeg, float dt)
        {
            if (turret == null) return;
            Vector3 to = targetPos - turret.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            Quaternion goal = Quaternion.LookRotation(to.normalized, Vector3.up);
            turret.rotation = Quaternion.RotateTowards(turret.rotation, goal, turnSpeedDeg * dt);
        }

        private void FireCarrierTurretShot(Transform turret, Transform firePoint, Vector3 fallbackTargetPos)
        {
            if (turret == null) return;
            Vector3 muzzle = firePoint != null ? firePoint.position : (turret.position + turret.forward * 1.6f);
            Vector3 dir = turret.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = fallbackTargetPos - muzzle;
                dir.y = 0f;
            }
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            else dir.Normalize();
            SpawnEnemyShot(muzzle, dir);
        }

        private void LaunchAirstrikeRing(Vector3 centerPos)
        {
            if (_telegraphPrefab == null || _pools == null) return;
            const int ringCount = 5;
            const float ringRadius = 5.2f;
            float baseAngle = Random.Range(0f, Mathf.PI * 2f);
            int gen = _activationGeneration;

            for (int i = 0; i <= ringCount; i++)
            {
                Vector3 strikePos;
                if (i == 0)
                {
                    strikePos = new Vector3(centerPos.x, 0f, centerPos.z);
                }
                else
                {
                    float ang = baseAngle + ((i - 1) * (Mathf.PI * 2f / ringCount));
                    strikePos = new Vector3(centerPos.x + Mathf.Cos(ang) * ringRadius, 0f, centerPos.z + Mathf.Sin(ang) * ringRadius);
                }

                TelegraphZone3D tz = _pools.Get<TelegraphZone3D>(_telegraphPrefab, strikePos, Quaternion.identity);
                if (tz != null)
                {
                    tz.Show(_pools, strikePos, 2.7f, 1.15f, new Color(1f, 0.28f, 0.14f), pos =>
                    {
                        if (gen != _activationGeneration || !_isAlive || _player == null || _player.IsDead) return;
                        if (_explosionPrefab != null && _pools != null)
                        {
                            Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, pos + Vector3.up * 0.45f, Quaternion.identity);
                            if (fx != null) fx.Play(_pools, 2.7f, new Color(1f, 0.36f, 0.12f));
                        }
                        GameBootstrapper.Instance?.Audio?.PlayExplosion();
                        Vector3 d = _player.transform.position - pos;
                        d.y = 0f;
                        if (d.sqrMagnitude <= 2.85f * 2.85f)
                        {
                            _player.TakeDamage(_data.projectileDamage * 1.25f * GetDamageMultiplier(), pos);
                        }
                    });
                    TrackTelegraphZone(tz);
                }
            }
        }

        private void TickObeliskRavager(float dt, Vector3 playerPos, Vector3 dirToPlayer)
        {
            bool phase2 = IsPhase2;
            float enrageRate = _isDeadlyEnraged ? 0.65f : 1f;

            // Плавное вращение орбитального контейнера с лепестками
            if (orbitPivot != null)
            {
                float spinSpeed = phase2 ? 68f : 38f;
                orbitPivot.Rotate(0f, spinSpeed * dt, 0f, Space.Self);
            }

            // Плавное расширение радиуса орбиты лепестков во 2-й фазе (~3.05 -> 4.0 м)
            float targetRadius = phase2 ? ObeliskPhase2PetalRadius : ObeliskBasePetalRadius;
            if (Mathf.Abs(_currentPetalRadius - targetRadius) > 0.005f)
            {
                _currentPetalRadius = Mathf.MoveTowards(_currentPetalRadius, targetRadius, 1.2f * dt);
                ApplyPetalRadius(_currentPetalRadius);
            }

            // Активный/телеграфируемый цикл лучей
            if (_beamState != 0)
            {
                TickObeliskBeams(dt);
            }
            else
            {
                _attackTimer -= dt * _externalAttackRateMultiplier;
                if (_attackTimer <= 0f)
                {
                    if (phase2)
                    {
                        _attackTimer = 4.6f * _coreCooldownBonusMult * enrageRate;
                        StartObeliskLaserCross(dirToPlayer);
                    }
                    else
                    {
                        _attackTimer = 3.6f * _coreCooldownBonusMult * enrageRate;
                        StartObeliskBeamFan(dirToPlayer);
                    }
                }
            }

            // Фаза 2: дополнительный прицельный залп снарядами в позицию игрока
            if (phase2)
            {
                _secondaryTimer -= dt * _externalAttackRateMultiplier;
                if (_secondaryTimer <= 0f)
                {
                    _secondaryTimer = 2.8f * enrageRate;
                    Vector3 muzzle = transform.position + Vector3.up * 2.4f;
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector3 d = Quaternion.AngleAxis(i * 11f, Vector3.up) * dirToPlayer;
                        SpawnEnemyShot(muzzle, d);
                    }
                }
            }
        }

        private void ApplyPetalRadius(float radius)
        {
            if (orbitPetals == null || _petalBaseDirs == null) return;
            for (int i = 0; i < orbitPetals.Length; i++)
            {
                Transform petal = orbitPetals[i];
                if (petal == null || i >= _petalBaseDirs.Length) continue;
                Vector3 d = _petalBaseDirs[i];
                petal.localPosition = new Vector3(d.x * radius, petal.localPosition.y, d.z * radius);
            }
        }

        private void StartObeliskBeamFan(Vector3 dirToPlayer)
        {
            if (_railBeamPrefab == null || _pools == null) return;
            CancelActiveBeams();
            _beamState = 1;
            _beamIsCross = false;
            _beamCount = 3;
            _beamTimer = ObeliskTelegraphDuration;
            _beamSpinDegPerSec = 0f;
            _beamSpinAngleDeg = 0f;
            _beamHitCooldown = 0f;

            Vector3 origin = transform.position + Vector3.up * 2.2f;
            for (int i = 0; i < 3; i++)
            {
                float offsetDeg = (i - 1) * 20f;
                Vector3 dir = Quaternion.AngleAxis(offsetDeg, Vector3.up) * dirToPlayer;
                dir.y = 0f;
                dir.Normalize();
                _beamBaseDirs[i] = dir;
                RailBeam3D beam = _pools.Get<RailBeam3D>(_railBeamPrefab, origin, Quaternion.identity);
                if (beam != null)
                {
                    beam.ShowTelegraph(_pools, origin, origin + dir * ObeliskBeamLength, new Color(1f, 0.32f, 0.45f), 0.22f, ObeliskTelegraphDuration + 0.08f);
                    _activeBeams[i] = beam;
                    _activeBeamGenIds[i] = beam.GenerationId;
                }
            }
        }

        private void StartObeliskLaserCross(Vector3 dirToPlayer)
        {
            if (_railBeamPrefab == null || _pools == null) return;
            CancelActiveBeams();
            _beamState = 1;
            _beamIsCross = true;
            _beamCount = 4;
            _beamTimer = ObeliskTelegraphDuration;
            _beamSpinDegPerSec = 32f;
            _beamSpinAngleDeg = 0f;
            _beamHitCooldown = 0f;

            Vector3 origin = transform.position + Vector3.up * 2.2f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(i * 90f + 45f, Vector3.up) * dirToPlayer;
                dir.y = 0f;
                dir.Normalize();
                _beamBaseDirs[i] = dir;
                RailBeam3D beam = _pools.Get<RailBeam3D>(_railBeamPrefab, origin, Quaternion.identity);
                if (beam != null)
                {
                    beam.ShowTelegraph(_pools, origin, origin + dir * ObeliskBeamLength, new Color(1f, 0.22f, 0.65f), 0.22f, ObeliskTelegraphDuration + 0.08f);
                    _activeBeams[i] = beam;
                    _activeBeamGenIds[i] = beam.GenerationId;
                }
            }
        }

        private void TickObeliskBeams(float dt)
        {
            Vector3 origin = transform.position + Vector3.up * 2.2f;
            _beamTimer -= dt;

            if (_beamState == 1)
            {
                for (int i = 0; i < _beamCount; i++)
                {
                    RailBeam3D b = _activeBeams[i];
                    if (b != null && b.GenerationId == _activeBeamGenIds[i] && b.gameObject.activeInHierarchy)
                    {
                        b.UpdateEndpoints(origin, origin + _beamBaseDirs[i] * ObeliskBeamLength);
                    }
                }

                if (_beamTimer <= 0f)
                {
                    CancelActiveBeams();
                    _beamState = 2;
                    _beamTimer = _beamIsCross ? ObeliskCrossActiveDuration : 0.35f;
                    _beamHitCooldown = 0f;
                    Color beamColor = _beamIsCross ? new Color(1f, 0.16f, 0.55f) : new Color(1f, 0.26f, 0.2f);
                    for (int i = 0; i < _beamCount; i++)
                    {
                        RailBeam3D beam = _pools.Get<RailBeam3D>(_railBeamPrefab, origin, Quaternion.identity);
                        if (beam != null)
                        {
                            beam.Fire(_pools, origin, origin + _beamBaseDirs[i] * ObeliskBeamLength, beamColor, 0.6f, _beamTimer + 0.05f);
                            _activeBeams[i] = beam;
                            _activeBeamGenIds[i] = beam.GenerationId;
                        }
                    }
                    CheckBeamDamageXZ(origin, _beamSpinAngleDeg, _data.projectileDamage * 1.35f * GetDamageMultiplier());
                    _beamHitCooldown = 0.28f;
                }
                return;
            }

            if (_beamState == 2)
            {
                if (_beamIsCross)
                {
                    _beamSpinAngleDeg += _beamSpinDegPerSec * dt;
                }
                Quaternion spin = _beamIsCross ? Quaternion.AngleAxis(_beamSpinAngleDeg, Vector3.up) : Quaternion.identity;
                for (int i = 0; i < _beamCount; i++)
                {
                    RailBeam3D b = _activeBeams[i];
                    if (b != null && b.GenerationId == _activeBeamGenIds[i] && b.gameObject.activeInHierarchy)
                    {
                        Vector3 d = spin * _beamBaseDirs[i];
                        b.UpdateEndpoints(origin, origin + d * ObeliskBeamLength);
                    }
                }

                if (_beamHitCooldown > 0f) _beamHitCooldown -= dt;
                if (_beamHitCooldown <= 0f)
                {
                    _beamHitCooldown = 0.22f;
                    CheckBeamDamageXZ(origin, _beamSpinAngleDeg, _data.projectileDamage * (_beamIsCross ? 0.9f : 1.3f) * GetDamageMultiplier());
                }

                if (_beamTimer <= 0f)
                {
                    CancelActiveBeams();
                    _beamState = 0;
                    _beamCount = 0;
                }
            }
        }

        private void CheckBeamDamageXZ(Vector3 origin, float spinAngleDeg, float dmg)
        {
            if (_player == null || _player.IsDead) return;
            Vector3 pPos = _player.transform.position;
            float px = pPos.x - origin.x;
            float pz = pPos.z - origin.z;
            float hitRadius = ObeliskBeamHalfWidth + _player.HullRadius * 0.65f;
            float hitRadiusSq = hitRadius * hitRadius;
            Quaternion spin = _beamIsCross ? Quaternion.AngleAxis(spinAngleDeg, Vector3.up) : Quaternion.identity;

            for (int i = 0; i < _beamCount; i++)
            {
                Vector3 dir = spin * _beamBaseDirs[i];
                float proj = px * dir.x + pz * dir.z;
                if (proj < 0f || proj > ObeliskBeamLength) continue;
                float perpX = px - dir.x * proj;
                float perpZ = pz - dir.z * proj;
                if (perpX * perpX + perpZ * perpZ <= hitRadiusSq)
                {
                    _player.TakeDamage(dmg, origin);
                    return;
                }
            }
        }

        private void CancelActiveBeams()
        {
            for (int i = 0; i < MaxBeamCount; i++)
            {
                RailBeam3D b = _activeBeams[i];
                if (b != null && b.GenerationId == _activeBeamGenIds[i])
                {
                    b.CancelImmediate();
                }
                _activeBeams[i] = null;
                _activeBeamGenIds[i] = 0;
            }
            _beamState = 0;
            _beamCount = 0;
        }

        private void TickPolarLeviathan(float dt, Vector3 playerPos, Vector3 dirToPlayer)
        {
            bool phase2 = IsPhase2;
            float enrageRate = _isDeadlyEnraged ? 0.65f : 1f;

            // Медленное вращение купольного щита
            if (shieldOrbitPivot != null)
            {
                float spinSpeed = phase2 ? 36f : 22f;
                shieldOrbitPivot.Rotate(0f, spinSpeed * dt, 0f, Space.Self);
            }

            // Расширяющееся крио-кольцо (проверка радиуса по XZ без аллокаций)
            if (_cryoRingActive)
            {
                _cryoRingElapsed += dt;
                float t = Mathf.Clamp01(_cryoRingElapsed / LeviathanCryoRingDuration);
                float eased = 1f - (1f - t) * (1f - t);
                float currentRadius = Mathf.Lerp(1.2f, LeviathanCryoRingMaxRadius, eased);

                if (!_cryoRingHitPlayer && _player != null && !_player.IsDead)
                {
                    Vector3 pp = _player.transform.position;
                    float dx = pp.x - _cryoRingOrigin.x;
                    float dz = pp.z - _cryoRingOrigin.z;
                    float playerDist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (Mathf.Abs(playerDist - currentRadius) <= LeviathanCryoRingThickness + _player.HullRadius * 0.4f)
                    {
                        _cryoRingHitPlayer = true;
                        bool dealt = _player.TakeDamage(_data.projectileDamage * 0.9f * GetDamageMultiplier(), _cryoRingOrigin);
                        if (dealt)
                        {
                            _player.ApplySlow(LeviathanCryoSlowMultiplier, LeviathanCryoSlowDuration);
                        }
                    }
                }

                if (t >= 1f)
                {
                    _cryoRingActive = false;
                }
            }

            // Периодический запуск крио-волны (чаще во 2-й фазе <50% HP)
            _attackTimer -= dt * _externalAttackRateMultiplier;
            if (_attackTimer <= 0f)
            {
                _attackTimer = (phase2 ? 3.8f : 6.0f) * _coreCooldownBonusMult * enrageRate;
                LaunchCryoWave();
            }

            // Лёгкие крио-залпы между волнами
            _cryoShotTimer -= dt * _externalAttackRateMultiplier;
            if (_cryoShotTimer <= 0f)
            {
                _cryoShotTimer = (phase2 ? 2.2f : 3.2f) * enrageRate;
                Vector3 muzzle = transform.position + Vector3.up * 1.85f + dirToPlayer * 2.2f;
                int count = phase2 ? 3 : 1;
                for (int i = 0; i < count; i++)
                {
                    float offset = (i - (count - 1) * 0.5f) * 14f;
                    Vector3 d = Quaternion.AngleAxis(offset, Vector3.up) * dirToPlayer;
                    if (_enemyShotPrefab != null && _pools != null)
                    {
                        EnemyProjectile3D shot = _pools.Get<EnemyProjectile3D>(_enemyShotPrefab, muzzle, Quaternion.identity);
                        if (shot != null)
                        {
                            shot.Launch(_pools, _player, d, _data.projectileSpeed, _data.projectileDamage * 0.85f * GetDamageMultiplier(), _obstacleMask, _explosionPrefab);
                            shot.ConfigureCryoSlow(0.70f, 1.5f, new Color(0.28f, 0.90f, 1f));
                        }
                    }
                }
            }
        }

        private void LaunchCryoWave()
        {
            Vector3 origin = transform.position;
            origin.y = 0.08f;
            if (_telegraphPrefab != null && _pools != null)
            {
                int gen = _activationGeneration;
                TelegraphZone3D tz = _pools.Get<TelegraphZone3D>(_telegraphPrefab, origin, Quaternion.identity);
                if (tz != null)
                {
                    tz.Show(_pools, origin, 4.2f, 0.70f, new Color(0.22f, 0.88f, 1f), pos =>
                    {
                        if (gen != _activationGeneration || !_isAlive) return;
                        BeginExpandingCryoRing(pos);
                    });
                    TrackTelegraphZone(tz);
                    return;
                }
            }
            BeginExpandingCryoRing(origin);
        }

        private void BeginExpandingCryoRing(Vector3 origin)
        {
            _cryoRingOrigin = new Vector3(origin.x, 0.08f, origin.z);
            _cryoRingElapsed = 0f;
            _cryoRingHitPlayer = false;
            _cryoRingActive = true;

            if (_shockwaveRingPrefab != null && _pools != null)
            {
                ShockwaveRingVfx3D ring = _pools.Get<ShockwaveRingVfx3D>(_shockwaveRingPrefab, _cryoRingOrigin, Quaternion.Euler(90f, 0f, 0f));
                if (ring != null)
                {
                    ring.Play(_pools, 2.4f, LeviathanCryoRingMaxRadius * 2f, new Color(0.22f, 0.92f, 1f, 1f), LeviathanCryoRingDuration);
                    TrackShockwaveRing(ring);
                }
            }
        }

        private void TickSwarmMother(float dt, Vector3 playerPos, Vector3 dirToPlayer)
        {
            bool phase2 = IsPhase2;
            float enrageRate = _isDeadlyEnraged ? 0.65f : 1f;

            // Оценка скорости игрока по XZ для упреждения (0 аллокаций)
            if (_hasPrevPlayerPos && dt > 0.0001f)
            {
                Vector3 instVel = (playerPos - _prevPlayerPos) / dt;
                instVel.y = 0f;
                float speedSq = instVel.sqrMagnitude;
                if (speedSq > 625f) instVel = instVel.normalized * 25f;
                _playerVelocity = Vector3.Lerp(_playerVelocity, instVel, 1f - Mathf.Exp(-8f * dt));
            }
            else
            {
                _hasPrevPlayerPos = true;
                _playerVelocity = Vector3.zero;
            }
            _prevPlayerPos = playerPos;

            // Плавное покачивание 4 асимметричных щупалец (ускоряется во 2-й фазе <50% HP)
            float swayFreq = phase2 ? 2.8f : 1.55f;
            float swayAmpYaw = phase2 ? 21f : 13f;
            float swayAmpPitch = phase2 ? 7.5f : 4.5f;
            _swarmSwayTime += dt * swayFreq;
            if (_swarmSwayTime > 62.83185f) _swarmSwayTime -= 62.83185f;

            if (tentaclePivots != null && _initialTentacleLocalRots != null)
            {
                int count = tentaclePivots.Length;
                for (int i = 0; i < count; i++)
                {
                    Transform t = tentaclePivots[i];
                    if (t == null || i >= _initialTentacleLocalRots.Length) continue;
                    float ph = _swarmSwayTime + i * 1.570796f;
                    float yawOffset = Mathf.Sin(ph) * swayAmpYaw;
                    float pitchOffset = Mathf.Cos(ph * 0.85f) * swayAmpPitch;
                    t.localRotation = _initialTentacleLocalRots[i] * Quaternion.Euler(pitchOffset, yawOffset, 0f);
                }
            }

            // Поочерёдные кислотные плевки с упреждением и лужами (AcidSprayer / TelegraphZone3D)
            _attackTimer -= dt * _externalAttackRateMultiplier;
            if (_attackTimer <= 0f)
            {
                _attackTimer = (phase2 ? 0.62f : 1.08f) * _coreCooldownBonusMult * enrageRate;
                FireSwarmTentacleAcidShot(playerPos, phase2);
            }

            // Периодический призыв мелкого роя Enemy_HoverSkiff (с учётом WebGL-лимита врагов)
            _summonTimer -= dt * _externalAttackRateMultiplier;
            if (_summonTimer <= 0f)
            {
                _summonTimer = (phase2 ? 7.8f : 10.5f) * enrageRate;
                int spawnCount = phase2 ? 3 : 2;
                if (_onSpawnHoverSkiffsRequested != null)
                {
                    _onSpawnHoverSkiffsRequested.Invoke(spawnCount);
                }
                else
                {
                    _onSpawnMinionsRequested?.Invoke(spawnCount);
                }
            }

            // Расширяющаяся кислотная волна во 2-й фазе
            if (_acidWaveActive)
            {
                _acidWaveElapsed += dt;
                float t = Mathf.Clamp01(_acidWaveElapsed / SwarmAcidWaveDuration);
                float eased = 1f - (1f - t) * (1f - t);
                float currentRadius = Mathf.Lerp(1.2f, SwarmAcidWaveMaxRadius, eased);

                if (!_acidWaveHitPlayer && _player != null && !_player.IsDead)
                {
                    Vector3 pp = _player.transform.position;
                    float dx = pp.x - _acidWaveOrigin.x;
                    float dz = pp.z - _acidWaveOrigin.z;
                    float playerDist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (Mathf.Abs(playerDist - currentRadius) <= SwarmAcidWaveThickness + _player.HullRadius * 0.4f)
                    {
                        _acidWaveHitPlayer = true;
                        _player.TakeDamage(_data.projectileDamage * 1.15f * GetDamageMultiplier(), _acidWaveOrigin);
                    }
                }

                if (t >= 1f)
                {
                    _acidWaveActive = false;
                }
            }

            if (!phase2) return;

            _secondaryTimer -= dt * _externalAttackRateMultiplier;
            if (_secondaryTimer <= 0f)
            {
                _secondaryTimer = 4.4f * enrageRate;
                LaunchAcidWave();
            }
        }

        private void FireSwarmTentacleAcidShot(Vector3 playerPos, bool phase2)
        {
            if (_enemyShotPrefab == null || _pools == null) return;

            Transform muzzleTr = null;
            Transform pivotTr = null;
            if (tentaclePivots != null && tentaclePivots.Length > 0)
            {
                int idx = _nextTentacleIndex % tentaclePivots.Length;
                _nextTentacleIndex = (idx + 1) % tentaclePivots.Length;
                pivotTr = tentaclePivots[idx];
                if (tentacleFirePoints != null && idx < tentacleFirePoints.Length)
                {
                    muzzleTr = tentacleFirePoints[idx];
                }
            }

            Vector3 muzzle = muzzleTr != null
                ? muzzleTr.position
                : (pivotTr != null ? pivotTr.position + pivotTr.forward * 2.7f : transform.position + Vector3.up * 1.6f + transform.forward * 2.5f);

            float projSpeed = _data.projectileSpeed * (phase2 ? 1.15f : 1.0f);
            Vector3 toNow = playerPos - muzzle;
            toNow.y = 0f;
            float distNow = toNow.magnitude;
            float leadTime = Mathf.Clamp(distNow / Mathf.Max(2f, projSpeed), 0.12f, 1.35f);
            Vector3 predictedPos = playerPos + _playerVelocity * leadTime;

            Vector3 aim = predictedPos - muzzle;
            aim.y = 0f;
            float flightDist = aim.magnitude;
            Vector3 dir = flightDist > 0.01f ? aim / flightDist : transform.forward;
            flightDist = Mathf.Clamp(flightDist + 0.5f, 4.5f, 24f);

            EnemyProjectile3D shot = _pools.Get<EnemyProjectile3D>(_enemyShotPrefab, muzzle, Quaternion.identity);
            if (shot != null)
            {
                Color acidTint = new Color(0.36f, 1f, 0.20f, 1f);
                float dmgMult = GetDamageMultiplier();
                shot.Launch(_pools, _player, dir, projSpeed, _data.projectileDamage * 0.9f * dmgMult, _obstacleMask, _explosionPrefab);
                shot.ConfigureAcidPayload(
                    _telegraphPrefab,
                    flightDist,
                    SwarmAcidPoolRadius,
                    SwarmAcidPoolDuration,
                    _data.projectileDamage * 0.28f * dmgMult,
                    SwarmAcidTickInterval,
                    acidTint,
                    _cachedOnAcidPoolSpawned);
                TrackAcidShot(shot);
            }
        }

        private void LaunchAcidWave()
        {
            Vector3 origin = transform.position;
            origin.y = 0.08f;
            if (_telegraphPrefab != null && _pools != null)
            {
                int gen = _activationGeneration;
                TelegraphZone3D tz = _pools.Get<TelegraphZone3D>(_telegraphPrefab, origin, Quaternion.identity);
                if (tz != null)
                {
                    tz.Show(_pools, origin, 4.2f, 0.65f, new Color(0.34f, 0.98f, 0.18f), pos =>
                    {
                        if (gen != _activationGeneration || !_isAlive) return;
                        BeginExpandingAcidRing(pos);
                    });
                    TrackTelegraphZone(tz);
                    return;
                }
            }
            BeginExpandingAcidRing(origin);
        }

        private void BeginExpandingAcidRing(Vector3 origin)
        {
            _acidWaveOrigin = new Vector3(origin.x, 0.08f, origin.z);
            _acidWaveElapsed = 0f;
            _acidWaveHitPlayer = false;
            _acidWaveActive = true;

            if (_shockwaveRingPrefab != null && _pools != null)
            {
                ShockwaveRingVfx3D ring = _pools.Get<ShockwaveRingVfx3D>(_shockwaveRingPrefab, _acidWaveOrigin, Quaternion.Euler(90f, 0f, 0f));
                if (ring != null)
                {
                    ring.Play(_pools, 2.4f, SwarmAcidWaveMaxRadius * 2f, new Color(0.32f, 0.98f, 0.18f, 1f), SwarmAcidWaveDuration);
                    TrackShockwaveRing(ring);
                }
            }
        }

        private void TickArchitectCore(float dt, Vector3 playerPos, Vector3 dirToPlayer)
        {
            bool phase2 = IsPhase2;
            float enrageRate = _isDeadlyEnraged ? 0.65f : 1f;

            // Целевые скорости вращения кольца и орбиты пушек
            float targetRingSpeed;
            float targetOrbitSpeed;
            if (_architectPattern == 0)
            {
                targetRingSpeed = phase2 ? -78f : -46f;
                targetOrbitSpeed = _architectPauseTimer > 0f ? (phase2 ? 32f : 18f) : (phase2 ? 108f : 68f);
            }
            else if (_architectPattern == 1)
            {
                targetRingSpeed = phase2 ? 52f : 32f;
                targetOrbitSpeed = 0f; // Фиксируем направление пушек на время телеграфа и залпа
            }
            else
            {
                targetRingSpeed = 0f; // Перегрузка: кольцо замедляется и останавливается
                targetOrbitSpeed = 0f;
            }

            float ringAccel = _architectPattern == 2 ? 42f : 90f;
            _architectCurrentRingSpeed = Mathf.MoveTowards(_architectCurrentRingSpeed, targetRingSpeed, ringAccel * dt);
            _architectCurrentOrbitSpeed = Mathf.MoveTowards(_architectCurrentOrbitSpeed, targetOrbitSpeed, 140f * dt);

            if (architectRingPivot != null)
            {
                architectRingPivot.Rotate(0f, _architectCurrentRingSpeed * dt, 0f, Space.Self);
            }
            if (cannonOrbitPivot != null && Mathf.Abs(_architectCurrentOrbitSpeed) > 0.01f)
            {
                cannonOrbitPivot.Rotate(0f, _architectCurrentOrbitSpeed * dt, 0f, Space.Self);
            }

            // Короткая пауза между паттернами (короче во 2-й фазе)
            if (_architectPauseTimer > 0f)
            {
                _architectPauseTimer -= dt * _externalAttackRateMultiplier;
                return;
            }

            switch (_architectPattern)
            {
                case 0: // Паттерн 1: Спиральный буллит-хелл
                    _architectPatternTimer -= dt;
                    _architectShotTimer -= dt * _externalAttackRateMultiplier;
                    if (_architectShotTimer <= 0f)
                    {
                        _architectShotTimer = (phase2 ? 0.21f : 0.30f) * _coreCooldownBonusMult * enrageRate;
                        FireArchitectSpiralVolley();
                    }
                    if (_architectPatternTimer <= 0f)
                    {
                        _architectPattern = 1;
                        _architectPauseTimer = (phase2 ? 0.40f : 0.75f) * enrageRate;
                        _architectCurrentOrbitSpeed = 0f;
                    }
                    break;

                case 1: // Паттерн 2: Перекрёстный залп 4 RailBeam3D (телеграф 1.1с -> синхронный выстрел)
                    if (_beamState == 0)
                    {
                        _architectCurrentOrbitSpeed = 0f;
                        StartArchitectCrossBeams();
                    }
                    else
                    {
                        TickArchitectBeams(dt);
                        if (_beamState == 0)
                        {
                            _architectPattern = 2;
                            _architectPatternTimer = phase2 ? 3.0f : 3.4f;
                            _architectPauseTimer = (phase2 ? 0.25f : 0.45f) * enrageRate;
                            _isVulnerableOverload = true;
                            _overloadPulseTime = 0f;
                            _hitFlash?.SetVulnerabilityTint(new Color(0.35f, 0.95f, 1f, 1f), 1.35f);
                        }
                    }
                    break;

                case 2: // Паттерн 3: Перегрузка кольца — окно уязвимости ×1.5
                    _overloadPulseTime += dt * 7.5f;
                    if (_overloadPulseTime > 62.83185f) _overloadPulseTime -= 62.83185f;
                    float pulseIntensity = 1.15f + 0.55f * Mathf.Abs(Mathf.Sin(_overloadPulseTime));
                    _hitFlash?.SetVulnerabilityTint(new Color(0.35f, 0.95f, 1f, 1f), pulseIntensity);

                    _architectPatternTimer -= dt;
                    if (_architectPatternTimer <= 0f)
                    {
                        _isVulnerableOverload = false;
                        _hitFlash?.ClearVulnerabilityTint();
                        _architectPattern = 0;
                        _architectPatternTimer = phase2 ? ArchitectSpiralDurationPhase2 : ArchitectSpiralDuration;
                        _architectPauseTimer = (phase2 ? 0.20f : 0.40f) * enrageRate;
                        _architectShotTimer = 0.20f;
                    }
                    break;
            }
        }

        private void FireArchitectSpiralVolley()
        {
            if (_enemyShotPrefab == null || _pools == null || orbitalCannonPivots == null) return;
            Color plasmaTint = new Color(0.95f, 0.28f, 1f, 1f);
            float dmg = _data.projectileDamage * 0.85f * GetDamageMultiplier();
            float speed = _data.projectileSpeed * (IsPhase2 ? 1.08f : 0.92f);

            for (int i = 0; i < orbitalCannonPivots.Length; i++)
            {
                Transform cannon = orbitalCannonPivots[i];
                if (cannon == null) continue;
                Transform fp = (orbitalCannonFirePoints != null && i < orbitalCannonFirePoints.Length) ? orbitalCannonFirePoints[i] : null;
                Vector3 muzzle = fp != null ? fp.position : (cannon.position + cannon.forward * 1.25f);
                Vector3 dir = cannon.forward;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.001f) continue;
                dir.Normalize();

                EnemyProjectile3D shot = _pools.Get<EnemyProjectile3D>(_enemyShotPrefab, muzzle, Quaternion.identity);
                if (shot != null)
                {
                    shot.Launch(_pools, _player, dir, speed, dmg, _obstacleMask, _explosionPrefab);
                    shot.ConfigurePlasmaTint(plasmaTint);
                }
            }
        }

        private void StartArchitectCrossBeams()
        {
            if (_railBeamPrefab == null || _pools == null || orbitalCannonPivots == null)
            {
                _architectPattern = 2;
                _architectPatternTimer = 3.2f;
                _isVulnerableOverload = true;
                return;
            }

            CancelActiveBeams();
            int count = Mathf.Min(MaxBeamCount, orbitalCannonPivots.Length);
            _beamState = 1;
            _beamIsCross = false;
            _beamCount = count;
            _beamTimer = ArchitectTelegraphDuration;
            _beamSpinDegPerSec = 0f;
            _beamSpinAngleDeg = 0f;
            _beamHitCooldown = 0f;

            for (int i = 0; i < count; i++)
            {
                Transform cannon = orbitalCannonPivots[i];
                if (cannon == null) continue;
                Transform fp = (orbitalCannonFirePoints != null && i < orbitalCannonFirePoints.Length) ? orbitalCannonFirePoints[i] : null;
                Vector3 origin = fp != null ? fp.position : (cannon.position + cannon.forward * 1.25f);
                Vector3 dir = cannon.forward;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;

                _architectBeamOrigins[i] = origin;
                _beamBaseDirs[i] = dir;

                RailBeam3D beam = _pools.Get<RailBeam3D>(_railBeamPrefab, origin, Quaternion.identity);
                if (beam != null)
                {
                    beam.ShowTelegraph(_pools, origin, origin + dir * ArchitectBeamLength, new Color(1f, 0.25f, 0.72f), 0.24f, ArchitectTelegraphDuration + 0.08f);
                    _activeBeams[i] = beam;
                    _activeBeamGenIds[i] = beam.GenerationId;
                }
            }
        }

        private void TickArchitectBeams(float dt)
        {
            _beamTimer -= dt;

            if (_beamState == 1)
            {
                if (_beamTimer <= 0f)
                {
                    CancelActiveBeams();
                    _beamState = 2;
                    _beamTimer = ArchitectBeamActiveDuration;
                    _beamHitCooldown = 0f;
                    Color beamColor = new Color(1f, 0.16f, 0.78f);
                    for (int i = 0; i < _beamCount; i++)
                    {
                        Vector3 origin = _architectBeamOrigins[i];
                        Vector3 dir = _beamBaseDirs[i];
                        RailBeam3D beam = _pools.Get<RailBeam3D>(_railBeamPrefab, origin, Quaternion.identity);
                        if (beam != null)
                        {
                            beam.Fire(_pools, origin, origin + dir * ArchitectBeamLength, beamColor, 0.65f, ArchitectBeamActiveDuration + 0.05f);
                            _activeBeams[i] = beam;
                            _activeBeamGenIds[i] = beam.GenerationId;
                        }
                    }
                    CheckMultiOriginBeamDamageXZ(_data.projectileDamage * 1.35f * GetDamageMultiplier());
                    _beamHitCooldown = 0.25f;
                }
                return;
            }

            if (_beamState == 2)
            {
                if (_beamHitCooldown > 0f) _beamHitCooldown -= dt;
                if (_beamHitCooldown <= 0f)
                {
                    _beamHitCooldown = 0.22f;
                    CheckMultiOriginBeamDamageXZ(_data.projectileDamage * 0.95f * GetDamageMultiplier());
                }

                if (_beamTimer <= 0f)
                {
                    CancelActiveBeams();
                }
            }
        }

        private void CheckMultiOriginBeamDamageXZ(float dmg)
        {
            if (_player == null || _player.IsDead) return;
            Vector3 pPos = _player.transform.position;
            float hitRadius = ArchitectBeamHalfWidth + _player.HullRadius * 0.65f;
            float hitRadiusSq = hitRadius * hitRadius;

            for (int i = 0; i < _beamCount; i++)
            {
                Vector3 origin = _architectBeamOrigins[i];
                Vector3 dir = _beamBaseDirs[i];
                float px = pPos.x - origin.x;
                float pz = pPos.z - origin.z;
                float proj = px * dir.x + pz * dir.z;
                if (proj < 0f || proj > ArchitectBeamLength) continue;
                float perpX = px - dir.x * proj;
                float perpZ = pz - dir.z * proj;
                if (perpX * perpX + perpZ * perpZ <= hitRadiusSq)
                {
                    _player.TakeDamage(dmg, origin);
                    return;
                }
            }
        }

        private void ResetTentacleRotations()
        {
            if (tentaclePivots == null || _initialTentacleLocalRots == null) return;
            for (int i = 0; i < tentaclePivots.Length; i++)
            {
                if (tentaclePivots[i] != null && i < _initialTentacleLocalRots.Length)
                {
                    tentaclePivots[i].localRotation = _initialTentacleLocalRots[i];
                }
            }
        }

        private void TrackTelegraphZone(TelegraphZone3D tz)
        {
            if (tz == null) return;
            int idx = _trackedZoneWriteIdx;
            _trackedZoneWriteIdx = (idx + 1) % MaxTrackedZones;
            _trackedZones[idx] = tz;
            _trackedZoneGenIds[idx] = tz.GenerationId;
        }

        private void TrackAcidShot(EnemyProjectile3D shot)
        {
            if (shot == null) return;
            int idx = _trackedAcidShotWriteIdx;
            _trackedAcidShotWriteIdx = (idx + 1) % MaxTrackedAcidShots;
            _trackedAcidShots[idx] = shot;
            _trackedAcidShotGenIds[idx] = shot.GenerationId;
        }

        private void TrackShockwaveRing(ShockwaveRingVfx3D ring)
        {
            _activeShockwaveRing = ring;
            _activeShockwaveRingGenId = ring != null ? ring.GenerationId : 0;
        }

        private void CancelAllActiveHazards()
        {
            CancelActiveBeams();

            for (int i = 0; i < MaxTrackedZones; i++)
            {
                TelegraphZone3D tz = _trackedZones[i];
                if (tz != null && tz.GenerationId == _trackedZoneGenIds[i] && tz.gameObject.activeInHierarchy)
                {
                    tz.CancelImmediate();
                }
                _trackedZones[i] = null;
                _trackedZoneGenIds[i] = 0;
            }
            _trackedZoneWriteIdx = 0;

            for (int i = 0; i < MaxTrackedAcidShots; i++)
            {
                EnemyProjectile3D shot = _trackedAcidShots[i];
                if (shot != null && shot.GenerationId == _trackedAcidShotGenIds[i] && shot.gameObject.activeInHierarchy)
                {
                    shot.CancelImmediate();
                }
                _trackedAcidShots[i] = null;
                _trackedAcidShotGenIds[i] = 0;
            }
            _trackedAcidShotWriteIdx = 0;

            if (_activeShockwaveRing != null && _activeShockwaveRing.GenerationId == _activeShockwaveRingGenId && _activeShockwaveRing.gameObject.activeInHierarchy)
            {
                _activeShockwaveRing.CancelImmediate();
            }
            _activeShockwaveRing = null;
            _activeShockwaveRingGenId = 0;
        }

        public void ApplyDamage(float amount, bool isCrit)
        {
            if (!_isAlive) return;
            if (_isVulnerableOverload)
            {
                amount *= ArchitectOverloadVulnerabilityMult;
            }
            if (_status.IsVulnerable)
            {
                amount *= _status.VulnerabilityMultiplier;
            }

            BuildSynergyBonuses syn = RunSessionController.ActiveSynergyBonuses;
            if (syn.BossDamagePct > 0f)
            {
                amount *= 1f + syn.BossDamagePct;
            }
            if (syn.SlowedEnemyDamagePct > 0f && (_status.IsSlowed || _status.IsFrozen))
            {
                amount *= 1f + syn.SlowedEnemyDamagePct;
            }

            float dealt = Mathf.Clamp(amount, 0f, Mathf.Max(0f, _hp));
            _hp -= amount;
            RunSessionController.RecordDamageDealt(RunSessionController.ActiveDamageSource, dealt);
            _hitFlash?.TriggerFlash(isCrit);
            GameBootstrapper.Instance?.Audio?.PlayHitMarker();
            EvaluatePhaseTransition();
            PublishBossHud();

            if (_hp <= 0f)
            {
                DefeatBoss();
            }
            else
            {
                _damageVfx?.SetHealthRatio(_maxHp > 0f ? _hp / _maxHp : 0f);
            }
        }

        private void EvaluatePhaseTransition()
        {
            if (_data == null || _data.phases == null) return;
            float frac = _hp / _maxHp;
            for (int i = _data.phases.Length - 1; i >= 0; i--)
            {
                if (frac <= _data.phases[i].triggerHpFraction && i > _currentPhaseIndex)
                {
                    _currentPhaseIndex = i;
                    break;
                }
            }
        }

        private BossPhaseConfig GetCurrentPhaseConfig()
        {
            if (_data != null && _data.phases != null && _data.phases.Length > 0)
            {
                return _data.phases[Mathf.Clamp(_currentPhaseIndex, 0, _data.phases.Length - 1)];
            }
            return new BossPhaseConfig { primaryPattern = BossAttackPattern.PlasmaVolleyFan, attackCooldown = 3f, speedMultiplier = 1f };
        }

        private void ExecuteAttackPattern(BossAttackPattern pattern, Vector3 dirToPlayer)
        {
            switch (pattern)
            {
                case BossAttackPattern.PlasmaVolleyFan:
                {
                    Vector3 muzzle = _firePoint != null ? _firePoint.position : (transform.position + Vector3.up * 1.1f);
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector3 d = Quaternion.AngleAxis(i * 14f, Vector3.up) * dirToPlayer;
                        SpawnEnemyShot(muzzle, d);
                    }
                    break;
                }
                case BossAttackPattern.TelegraphedBarrage:
                {
                    if (_telegraphPrefab == null || _pools == null || _player == null) break;
                    Vector3 pCenter = _player.transform.position;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 off = Random.insideUnitCircle * (i == 0 ? 0.5f : 5.5f);
                        Vector3 strikePos = pCenter + new Vector3(off.x, 0f, off.y);
                        var tz = _pools.Get<TelegraphZone3D>(_telegraphPrefab, strikePos, Quaternion.identity);
                        if (tz != null)
                        {
                            tz.Show(_pools, strikePos, 3.1f, 1.05f, new Color(1f, 0.25f, 0.18f), pos =>
                            {
                                if (!_isAlive || _player == null || _player.IsDead) return;
                                if (_explosionPrefab != null)
                                {
                                    var fx = _pools.Get<Explosion3D>(_explosionPrefab, pos + Vector3.up * 0.5f, Quaternion.identity);
                                    if (fx != null) fx.Play(_pools, 3.1f, new Color(1f, 0.3f, 0.12f));
                                }
                                GameBootstrapper.Instance?.Audio?.PlayExplosion();
                                Vector3 d = _player.transform.position - pos;
                                d.y = 0f;
                                if (d.sqrMagnitude <= 3.2f * 3.2f) _player.TakeDamage(_data.projectileDamage * 1.35f * GetDamageMultiplier(), pos);
                            });
                            TrackTelegraphZone(tz);
                        }
                    }
                    break;
                }
                case BossAttackPattern.RotatingBeamSweep:
                {
                    if (_telegraphPrefab == null || _pools == null || _player == null) break;
                    Vector3 start = transform.position + Vector3.up * 1.1f;
                    Vector3 strikePos = _player.transform.position;
                    var tz = _pools.Get<TelegraphZone3D>(_telegraphPrefab, strikePos, Quaternion.identity);
                    if (tz != null)
                    {
                        tz.Show(_pools, strikePos, 2.4f, 0.9f, new Color(0.85f, 0.2f, 1f), pos =>
                        {
                            if (!_isAlive) return;
                            if (_railBeamPrefab != null)
                            {
                                var beam = _pools.Get<RailBeam3D>(_railBeamPrefab, start, Quaternion.identity);
                                if (beam != null) beam.Fire(_pools, start, pos + Vector3.up * 0.5f, new Color(1f, 0.25f, 0.9f), 0.45f, 0.35f);
                            }
                            if (_player != null && !_player.IsDead)
                            {
                                Vector3 d = _player.transform.position - pos;
                                d.y = 0f;
                                if (d.sqrMagnitude <= 2.5f * 2.5f) _player.TakeDamage(_data.projectileDamage * 1.4f * GetDamageMultiplier(), start);
                            }
                        });
                        TrackTelegraphZone(tz);
                    }
                    break;
                }
                case BossAttackPattern.FrostPulseRing:
                {
                    if (_telegraphPrefab == null || _pools == null) break;
                    Vector3 origin = transform.position;
                    var tz = _pools.Get<TelegraphZone3D>(_telegraphPrefab, origin, Quaternion.identity);
                    if (tz != null)
                    {
                        tz.Show(_pools, origin, 9.5f, 1.1f, new Color(0.25f, 0.85f, 1f), pos =>
                        {
                            if (!_isAlive || _player == null || _player.IsDead) return;
                            Vector3 d = _player.transform.position - pos;
                            d.y = 0f;
                            if (d.sqrMagnitude <= 9.5f * 9.5f)
                            {
                                bool dealt = _player.TakeDamage(_data.projectileDamage * GetDamageMultiplier(), pos);
                                if (dealt)
                                {
                                    _playerMovement?.ApplyFrostSlow(2.5f, 0.55f);
                                }
                            }
                        });
                        TrackTelegraphZone(tz);
                    }
                    break;
                }
                case BossAttackPattern.SwarmMinionCall:
                {
                    _onSpawnMinionsRequested?.Invoke(4);
                    break;
                }
            }
        }

        private float GetDamageMultiplier()
        {
            if (!_isDeadlyEnraged || _data == null) return _externalDamageMultiplier;
            float enrageMult = _data.deadlyEnrageDamageMultiplier > 1f ? _data.deadlyEnrageDamageMultiplier : 3f;
            return _externalDamageMultiplier * enrageMult;
        }

        private void SpawnEnemyShot(Vector3 pos, Vector3 dir)
        {
            if (_enemyShotPrefab == null || _pools == null) return;
            var shot = _pools.Get<EnemyProjectile3D>(_enemyShotPrefab, pos, Quaternion.identity);
            if (shot != null) shot.Launch(_pools, _player, dir, _data.projectileSpeed, _data.projectileDamage * GetDamageMultiplier(), _obstacleMask, _explosionPrefab);
        }

        private void SetupWeakpointsOrShields()
        {
            if (variant == BossVariant.PolarLeviathan && presetShieldSegments != null && presetShieldSegments.Length > 0)
            {
                _cores.Clear();
                float segHp = _maxHp * Mathf.Max(0.03f, shieldSegmentHpFraction);
                for (int i = 0; i < presetShieldSegments.Length; i++)
                {
                    BossCoreWeakpoint3D seg = presetShieldSegments[i];
                    if (seg == null) continue;
                    seg.Activate(_grid, segHp, _cachedOnShieldDestroyed);
                    _cores.Add(seg);
                }
                return;
            }

            if (variant != BossVariant.Dreadnought)
            {
                _cores.Clear();
                return;
            }

            for (int i = 0; i < _cores.Count; i++)
            {
                if (_cores[i] != null) Destroy(_cores[i].gameObject);
            }
            _cores.Clear();

            string[] socketNames = { "CorePoint_Front", "CorePoint_Left", "CorePoint_Right" };
            int maxCores = Mathf.Min(socketNames.Length, _data.destructibleCoreCount);
            float coreHp = _maxHp * _data.coreHpFraction;

            for (int i = 0; i < maxCores; i++)
            {
                Transform socket = FindChildRecursive(transform, socketNames[i]);
                if (socket == null) continue;

                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "BossCore_" + i;
                Collider col = orb.GetComponent<Collider>();
                if (col != null) Destroy(col);
                orb.transform.SetParent(socket, false);
                orb.transform.localScale = Vector3.one * 0.55f;

                var weak = orb.AddComponent<BossCoreWeakpoint3D>();
                weak.Activate(_grid, coreHp, _cachedOnCoreDestroyed);
                _cores.Add(weak);
            }
        }

        private void OnShieldSegmentDestroyed(BossCoreWeakpoint3D seg)
        {
            if (!_isAlive) return;
            if (_explosionPrefab != null && _pools != null && seg != null)
            {
                var fx = _pools.Get<Explosion3D>(_explosionPrefab, seg.transform.position, Quaternion.identity);
                if (fx != null) fx.Play(_pools, 2.2f, new Color(0.25f, 0.92f, 1f));
            }
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
            PublishBossHud();
        }

        private void OnCoreDestroyed(BossCoreWeakpoint3D core)
        {
            if (!_isAlive) return;
            _coreCooldownBonusMult += 0.14f; // Уничтожение ядра замедляет босса
            EventBus.Publish(new ToastEvent
            {
                Message = LocalizationService.T("toast_core_destroyed"),
                AccentColor = new Color(0.25f, 0.95f, 1f)
            });

            if (_explosionPrefab != null && _pools != null)
            {
                var fx = _pools.Get<Explosion3D>(_explosionPrefab, core.transform.position, Quaternion.identity);
                if (fx != null) fx.Play(_pools, 2.5f, new Color(0.2f, 0.95f, 1f));
            }
            ApplyDamage(_maxHp * 0.10f, true);
        }

        private void DefeatBoss()
        {
            if (!_isAlive || _isDead) return;
            _activationGeneration++;
            CancelAllActiveHazards();
            _status.Reset();
            _cryoRingActive = false;
            _acidWaveActive = false;
            _isVulnerableOverload = false;
            _hitFlash?.ClearStatusTint();
            _hitFlash?.ClearVulnerabilityTint();
            _burstShotsRemaining = 0;
            _isAlive = false;
            _isDead = true;
            SetCollidersEnabled(false);

            if (_combatTargetId >= 0)
            {
                CombatTargetRegistry.Unregister(_combatTargetId);
                _combatTargetId = -1;
            }

            for (int i = 0; i < _cores.Count; i++)
            {
                if (_cores[i] != null) _cores[i].DeactivateTarget();
            }

            _isDying = true;
            _deathElapsed = 0f;
            _deathStartY = transform.position.y;
            _deathStartRot = transform.rotation;
            float tiltX = (Random.value < 0.5f ? -1f : 1f) * Random.Range(25f, 40f);
            float tiltZ = (Random.value < 0.5f ? -1f : 1f) * Random.Range(25f, 40f);
            _deathTargetRot = _deathStartRot * Quaternion.Euler(tiltX, 0f, tiltZ);
            _hitFlash?.SetOverheatGlow(new Color(1f, 0.45f, 0.08f, 1f), 2.0f);
        }

        private void TickBossDeathAnimation(float dt)
        {
            _deathElapsed += dt;
            float t = Mathf.Clamp01(_deathElapsed / BossDeathDuration);

            Vector3 pos = transform.position;
            pos.y = Mathf.Lerp(_deathStartY, 0.12f, t * t);
            transform.position = pos;

            float rotT = 1f - (1f - t) * (1f - t);
            transform.rotation = Quaternion.Slerp(_deathStartRot, _deathTargetRot, rotT);

            Color overheat = Color.Lerp(new Color(1f, 0.45f, 0.08f, 1f), Color.white, t);
            _hitFlash?.SetOverheatGlow(overheat, Mathf.Lerp(2.0f, 4.0f, t));

            if (t > 0.72f)
            {
                float shrinkT = (t - 0.72f) / 0.28f;
                transform.localScale = Vector3.one * (_baseScale * (1f - shrinkT * shrinkT));
            }

            if (t < 1f) return;

            _isDying = false;
            Vector3 deathPos = transform.position;
            deathPos.y = 0f;

            if (_explosionPrefab != null && _pools != null)
            {
                var fx = _pools.Get<Explosion3D>(_explosionPrefab, deathPos + Vector3.up * 0.9f, Quaternion.identity);
                if (fx != null) fx.Play(_pools, 6.5f, new Color(1f, 0.5f, 0.15f), 0.5f);
            }
            _onSpawnDeathBurst?.Invoke(deathPos + Vector3.up * 0.4f, _baseScale * 5.2f, 5, true);
            GameBootstrapper.Instance?.Audio?.PlayEnemyKill();
            GameBootstrapper.Instance?.Audio?.PlayExplosion();

            DeactivateBossOnly();

            EventBus.Publish(new BossStateEvent { IsActive = false });
            var cb = _onBossDefeated;
            var d = _data;
            _onBossDefeated = null;
            cb?.Invoke(d, deathPos);
        }

        public void DeactivateBossOnly()
        {
            _activationGeneration++;
            CancelAllActiveHazards();
            _status.Reset();
            _cryoRingActive = false;
            _acidWaveActive = false;
            _isVulnerableOverload = false;
            _burstShotsRemaining = 0;
            _isAlive = false;
            _isDead = true;
            _isDying = false;
            _remainingTime = 0f;
            _totalTime = 0f;
            _farFromPlayerTimer = 0f;
            _enrageProgress = 0f;
            _isDeadlyEnraged = false;
            _timeoutTriggered = false;
            _onBossTimedOut = null;
            _onSpawnKamikazeRequested = null;
            _onSpawnHoverSkiffsRequested = null;
            _hasPrevPlayerPos = false;
            _playerVelocity = Vector3.zero;
            BossTrackerId = -1;
            SetCollidersEnabled(true);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * _baseScale;
            _currentPitchDeg = 0f;
            _currentBankDeg = 0f;
            _currentPetalRadius = ObeliskBasePetalRadius;
            ApplyPetalRadius(_currentPetalRadius);
            if (_visualRoot != null)
            {
                _visualRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            if (_turret != null) _turret.localRotation = _initialTurretLocalRot;
            if (turretLeftPivot != null) turretLeftPivot.localRotation = _initialTurretLeftLocalRot;
            if (turretRightPivot != null) turretRightPivot.localRotation = _initialTurretRightLocalRot;
            if (orbitPivot != null) orbitPivot.localRotation = _initialOrbitPivotLocalRot;
            if (shieldOrbitPivot != null) shieldOrbitPivot.localRotation = _initialShieldPivotLocalRot;
            if (architectRingPivot != null) architectRingPivot.localRotation = _initialArchitectRingLocalRot;
            if (cannonOrbitPivot != null) cannonOrbitPivot.localRotation = _initialCannonOrbitLocalRot;
            ResetTentacleRotations();
            _hitFlash?.ResetFlash();
            _damageVfx?.ResetState();
            if (_combatTargetId >= 0)
            {
                CombatTargetRegistry.Unregister(_combatTargetId);
                _combatTargetId = -1;
            }
            for (int i = 0; i < _cores.Count; i++)
            {
                if (_cores[i] != null) _cores[i].DeactivateTarget();
            }
            EventBus.Publish(new BossStateEvent { IsActive = false });
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }

        private void SetCollidersEnabled(bool enabled)
        {
            if (_colliders == null) return;
            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null)
                {
                    _colliders[i].enabled = enabled;
                }
            }
        }

        private void PublishBossHud()
        {
            if (!_isAlive || _data == null) return;
            EventBus.Publish(new BossStateEvent
            {
                IsActive = true,
                BossName = _data.bossTitle.Get(),
                Hp = Mathf.Max(0f, _hp),
                MaxHp = _maxHp,
                AliveCores = AliveCoreCount,
                PhaseIndex = _currentPhaseIndex,
                RemainingTime = _remainingTime,
                TotalTime = _totalTime,
                IsEnraged = IsEnraged
            });
        }

        private void OnDisable()
        {
            _status.Reset();
            _isAlive = false;
            if (_combatTargetId >= 0)
            {
                CombatTargetRegistry.Unregister(_combatTargetId);
                _combatTargetId = -1;
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == targetName) return c;
                Transform nested = FindChildRecursive(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
