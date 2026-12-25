using Game.Combat;
using Game.Core;
using Game.Data;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Enemies
{
    public struct EnemyCombatPrefabs
    {
        public GameObject enemyShotPrefab;
        public GameObject explosionPrefab;
        public GameObject telegraphPrefab;
        public GameObject railBeamPrefab;
        public GameObject minePrefab;
    }

    /// <summary>
    /// Рядовой/мини-босс инопланетный ховер-юнит из пула:
    /// - Левитация и крен без физики/NavMesh
    /// - Расталкивание через SpatialHashGridXZ (0 аллокаций)
    /// - Поддержка 5 уникальных биомных механик (Bombardier, CrystalSniper, CryoInterceptor, AcidSprayer, PrismGuard)
    /// - Полное сохранение SRP Batcher (SetPropertyBlock(null) вне вспышки урона).
    /// </summary>
    public sealed class HoverEnemyController3D : MonoBehaviour, ICombatTarget, IStatusEffectTarget
    {
        [SerializeField] private Transform rotatingRingTransform;

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private PlayerTankController3D _player;
        private EnemyArchetypeData _data;
        private EnemyCombatPrefabs _combatPrefabs;

        private EnemyHitFlash _hitFlash;
        private EnemyDamageStateVfx _damageVfx;
        private Collider[] _colliders;
        private Transform _visualRoot;
        private Transform _alienTurret;
        private Transform _firePoint;
        private Quaternion _initialTurretLocalRot = Quaternion.identity;
        private Quaternion _initialRingLocalRot = Quaternion.identity;
        private Vector3 _initialRingLocalScale = Vector3.one;

        private int _combatTargetId = -1;
        private float _hp;
        private float _maxHp;
        private float _damageMult = 1f;
        private float _speedMult = 1f;
        private float _attackRateMult = 1f;
        private float _contactTimer;
        private float _shotTimer;
        private float _hoverPhase;
        private float _weavePhase;
        private float _currentPitchDeg;
        private float _currentBankDeg;
        private float _baseScale = 1f;
        private int _obstacleMask;
        private float _slideSign;
        private float _slideMemoryTimer;
        private bool _isAlive;
        private bool _isDead;
        private bool _isDying;

        // Состояния спец-поведений биомных врагов (сбрасываются при возврате в пул)
        private float _specialCooldownTimer;
        private float _specialStateTimer;
        private float _flankSign = 1f;
        private bool _isSniperAiming;
        private Vector3 _lockedAimDir = Vector3.forward;
        private RailBeam3D _activeTelegraphBeam;
        private int _activeTelegraphGenId = -1;
        private bool _isDashing;
        private Vector3 _dashDir = Vector3.forward;
        private bool _fireAfterDash;
        private bool _shieldActive;
        private float _shieldTimer;
        private float _shieldRemainingCapacity;
        private float _ringAngleDeg;
        private float _ringScaleFactor = 1f;

        private EnemyStatusState _status;
        private float _shockJitterPhase;
        private float _deathElapsed;
        private float _deathDuration;
        private float _deathStartY;
        private Quaternion _deathStartRot;
        private Quaternion _deathTargetRot;

        private System.Action<HoverEnemyController3D, EnemyArchetypeData, Vector3> _onKilled;
        private System.Action<Vector3, Vector3, float, float> _onSpawnEnemyShot;
        private System.Action<Vector3, float, int, bool> _onSpawnDeathBurst;

        public int BossTrackerId { get; set; } = -1;
        public float Hp => _hp;
        public float MaxHp => _maxHp;

        public int CombatTargetId => _combatTargetId;
        public bool IsTargetAlive => _isAlive && !_isDead && gameObject.activeInHierarchy;
        public bool IsDead => _isDead;
        public bool IsDying => _isDying;
        public Vector3 TargetPosition => transform.position;
        public float TargetHitRadius => _data != null ? _data.hitRadius : 0.9f;
        public EnemyArchetypeData Data => _data;
        public bool IsBossTarget => false;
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
            bool isMiniBoss = _data != null && _data.isMiniBoss;
            _status.ApplyFreeze(duration, isBoss: false, isMiniBoss: isMiniBoss);
            if (_status.IsFrozen && _isSniperAiming)
            {
                CancelActiveTelegraph();
                _isSniperAiming = false;
                _shotTimer = Mathf.Max(_shotTimer, 0.45f);
            }
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) SyncStatusVisualTint();
        }

        public void ApplyShockStun(float duration)
        {
            if (!_isAlive || _isDead) return;
            _status.ApplyShockStun(duration, isBoss: false);
            if (_status.IsShockStunned && _isSniperAiming)
            {
                CancelActiveTelegraph();
                _isSniperAiming = false;
                _shotTimer = Mathf.Max(_shotTimer, 0.45f);
            }
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) SyncStatusVisualTint();
        }

        public void ApplyVulnerability(float bonusPercent, float duration)
        {
            if (!_isAlive || _isDead) return;
            bool wasVuln = _status.IsVulnerable;
            _status.ApplyVulnerability(bonusPercent, duration);
            if (!wasVuln && _status.IsVulnerable)
            {
                _hitFlash?.SetVulnerabilityTint(new Color(0.82f, 0.36f, 1f, 1f), 1.3f);
            }
        }

        public void ApplyKnockback(Vector3 worldDirectionXZ, float distance)
        {
            if (!_isAlive || _isDead || distance <= 0.001f) return;
            worldDirectionXZ.y = 0f;
            float sqrMag = worldDirectionXZ.sqrMagnitude;
            if (sqrMag < 0.0001f) return;
            worldDirectionXZ /= Mathf.Sqrt(sqrMag);

            bool isMiniBoss = _data != null && _data.isMiniBoss;
            float clampedDist = Mathf.Clamp(distance, 0f, 3.5f);
            float effectiveDist = isMiniBoss ? clampedDist * 0.30f : clampedDist;
            Vector3 nextPos = transform.position + worldDirectionXZ * effectiveDist;
            ObstacleCollisionHelper.PushOutOfObstacles(ref nextPos, TargetHitRadius * 0.85f, _obstacleMask);
            nextPos.y = _data != null ? _data.hoverMinY : transform.position.y;
            transform.position = nextPos;
        }

        private void SyncStatusVisualTint()
        {
            if (_status.TryGetVisualTint(out Color col, out float intensity))
            {
                _hitFlash?.SetStatusTint(col, intensity, overrideVulnerability: true);
            }
            else
            {
                _hitFlash?.ClearStatusTint();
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
            _visualRoot = transform.Find("VisualRoot");
            _alienTurret = FindChildRecursive(transform, "Alien_Turret");
            if (_alienTurret != null)
            {
                _initialTurretLocalRot = _alienTurret.localRotation;
            }
            _firePoint = _alienTurret != null
                ? FindChildRecursive(_alienTurret, "FirePoint")
                : FindChildRecursive(transform, "FirePoint");

            if (rotatingRingTransform == null)
            {
                rotatingRingTransform = FindChildRecursive(transform, "Enemy_PrismGuard_Ring");
            }
            if (rotatingRingTransform != null)
            {
                _initialRingLocalRot = rotatingRingTransform.localRotation;
                _initialRingLocalScale = rotatingRingTransform.localScale;
            }
        }

        public void Activate(
            PoolService pools,
            SpatialHashGridXZ grid,
            PlayerTankController3D player,
            EnemyArchetypeData data,
            float hpMult,
            float dmgMult,
            System.Action<HoverEnemyController3D, EnemyArchetypeData, Vector3> onKilled,
            System.Action<Vector3, Vector3, float, float> onSpawnEnemyShot,
            System.Action<Vector3, float, int, bool> onSpawnDeathBurst = null,
            int obstacleMask = 0,
            float speedMult = 1f,
            EnemyCombatPrefabs combatPrefabs = default,
            float attackRateMult = 1f)
        {
            ResetSpecialState();

            _pools = pools;
            _grid = grid;
            _player = player;
            _data = data;
            _combatPrefabs = combatPrefabs;
            _damageMult = dmgMult;
            _speedMult = Mathf.Max(0.1f, speedMult);
            _attackRateMult = Mathf.Max(0.1f, attackRateMult);
            _onKilled = onKilled;
            _onSpawnEnemyShot = onSpawnEnemyShot;
            _onSpawnDeathBurst = onSpawnDeathBurst;
            _obstacleMask = obstacleMask;
            _slideSign = 0f;
            _slideMemoryTimer = 0f;
            BossTrackerId = -1;

            _maxHp = Mathf.Max(1f, data.maxHp * hpMult);
            _hp = _maxHp;
            _contactTimer = 0f;
            _shotTimer = Random.Range(0.4f, Mathf.Max(0.5f, data.shotInterval));
            _hoverPhase = Random.Range(0f, Mathf.PI * 2f);
            _weavePhase = Random.Range(0f, Mathf.PI * 2f);
            _currentPitchDeg = 0f;
            _currentBankDeg = 0f;
            _baseScale = Mathf.Max(0.4f, data.scale);
            _isAlive = true;
            _isDead = false;
            _isDying = false;
            _deathElapsed = 0f;

            // Чистый сброс трансформов, дочернего визуала, коллайдеров и MaterialPropertyBlock при спавне из пула
            SetCollidersEnabled(true);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * _baseScale;
            ResetVisualTransform();
            Vector3 p = transform.position;
            p.y = data.hoverMinY;
            transform.position = p;
            if (_alienTurret != null)
            {
                _alienTurret.localRotation = _initialTurretLocalRot;
            }
            _hitFlash?.ResetFlash();
            _damageVfx?.ResetState();

            if (_combatTargetId < 0)
            {
                _combatTargetId = CombatTargetRegistry.Register(this);
            }

            InitSpecialStateForSpawn(data);
        }

        public void RegisterInGrid()
        {
            if (_isAlive && _combatTargetId >= 0 && _grid != null)
            {
                Vector3 p = transform.position;
                _grid.Insert(_combatTargetId, p.x, p.z, TargetHitRadius);
            }
        }

        public void TickEnemy(float dt)
        {
            if (!_isAlive || _player == null || _player.IsDead || _data == null) return;

            _hitFlash?.TickFlash(dt);

            _status.Tick(dt, out float burnDmg, out bool statusVisualChanged);
            if (!_status.IsVulnerable)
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
                    transform.position + Vector3.up * 0.65f,
                    Vector3.down,
                    new Color(1f, 0.46f, 0.08f, 1f),
                    new Color(1f, 0.82f, 0.22f, 1f),
                    2,
                    0.72f);
                DamageSourceCategory prevSrc = RunSessionController.ActiveDamageSource;
                RunSessionController.ActiveDamageSource = DamageSourceCategory.Drone;
                ApplyDamage(burnDmg, false);
                RunSessionController.ActiveDamageSource = prevSrc;
                if (!_isAlive || _isDead) return;
            }

            Vector3 myPos = transform.position;
            Vector3 playerPos = _player.transform.position;
            Vector3 toPlayer = playerPos - myPos;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 moveDir = dist > 0.01f ? toPlayer / dist : Vector3.forward;
            Vector3 right = new Vector3(-moveDir.z, 0f, moveDir.x);

            float minPlayerDist = _player.HullRadius + TargetHitRadius;
            if (_status.IsHardControlActive)
            {
                // Полная остановка от Freeze / ShockStun: сохраняем только выталкивание при наезде игрока.
                Vector3 fromPlayerStun = myPos - playerPos;
                fromPlayerStun.y = 0f;
                float stunDist = fromPlayerStun.magnitude;
                if (stunDist < minPlayerDist)
                {
                    Vector3 pushDir = stunDist > 0.001f ? fromPlayerStun / stunDist : -moveDir;
                    float targetDist = Mathf.Lerp(stunDist, minPlayerDist, 1f - Mathf.Exp(-14f * dt));
                    Vector3 pushed = new Vector3(playerPos.x + pushDir.x * targetDist, myPos.y, playerPos.z + pushDir.z * targetDist);
                    ObstacleCollisionHelper.PushOutOfObstacles(ref pushed, TargetHitRadius * 0.85f, _obstacleMask);
                    pushed.y = _data.hoverMinY;
                    transform.position = pushed;
                }
                if (_visualRoot != null && _status.IsShockStunned)
                {
                    _shockJitterPhase += dt * 46f;
                    if (_shockJitterPhase > 62.83185f) _shockJitterPhase -= 62.83185f;
                    float jx = Mathf.Sin(_shockJitterPhase) * 0.045f;
                    float jz = Mathf.Cos(_shockJitterPhase * 1.3f) * 0.045f;
                    _visualRoot.localPosition = new Vector3(jx, 0f, jz);
                }
                return;
            }

            EnemySpecialBehavior behavior = _data.specialBehavior;
            if (behavior == EnemySpecialBehavior.PrismGuard)
            {
                TickPrismGuardShieldAndRing(dt);
            }

            float effectiveSpeed = _data.moveSpeed * _speedMult * _status.EffectiveSpeedMultiplier;
            bool atPlayerContact = dist <= minPlayerDist;
            bool holdRange = _data.isRanged && dist <= _data.preferredRange;
            Vector3 desiredVel;

            if (behavior == EnemySpecialBehavior.CrystalSniper && _isSniperAiming)
            {
                holdRange = true;
                desiredVel = Vector3.zero;
            }
            else if (behavior == EnemySpecialBehavior.Bombardier)
            {
                holdRange = dist <= _data.preferredRange + 0.8f && dist >= _data.preferredRange - 1.4f;
                if (atPlayerContact)
                {
                    desiredVel = Vector3.zero;
                }
                else if (dist > _data.preferredRange + 0.8f)
                {
                    Vector3 approach = (moveDir + right * (_flankSign * 0.30f)).normalized;
                    desiredVel = approach * effectiveSpeed;
                }
                else if (dist < _data.preferredRange - 1.4f)
                {
                    Vector3 retreat = (-moveDir * 0.65f + right * (_flankSign * 0.75f)).normalized;
                    desiredVel = retreat * (effectiveSpeed * 0.85f);
                }
                else
                {
                    desiredVel = right * (_flankSign * effectiveSpeed * 0.55f);
                }
            }
            else if (behavior == EnemySpecialBehavior.CryoInterceptor)
            {
                desiredVel = ComputeCryoInterceptorVelocity(moveDir, right, dist, atPlayerContact, ref effectiveSpeed, ref holdRange, dt);
            }
            else if (behavior == EnemySpecialBehavior.CrystalSniper && holdRange && !atPlayerContact)
            {
                Vector3 checkMuzzle = GetMuzzlePosition(moveDir);
                float clearDist = ComputeRayClearDistance(checkMuzzle, moveDir, dist);
                desiredVel = (clearDist + 0.4f < dist) ? right * (_flankSign * effectiveSpeed * 0.72f) : Vector3.zero;
            }
            else
            {
                Vector3 steerDir = moveDir;
                if (_data.enableSwarmWeave && !holdRange && dist > 1.2f)
                {
                    _weavePhase += dt * _data.weaveFrequency;
                    if (_weavePhase > 62.83185f) _weavePhase -= 62.83185f;
                    float weaveFade = Mathf.Clamp01((dist - 1.2f) / 2.2f);
                    float lateral = Mathf.Sin(_weavePhase) * _data.weaveAmplitude * 0.4f * weaveFade;
                    steerDir = (moveDir + right * lateral).normalized;
                }

                if (atPlayerContact)
                {
                    desiredVel = Vector3.zero;
                }
                else if (holdRange)
                {
                    bool gentleStrafe = behavior == EnemySpecialBehavior.AcidSprayer || behavior == EnemySpecialBehavior.PrismGuard;
                    desiredVel = gentleStrafe ? right * (_flankSign * effectiveSpeed * 0.28f) : Vector3.zero;
                }
                else
                {
                    desiredVel = steerDir * effectiveSpeed;
                }
            }

            if (!_isSniperAiming && _grid != null && _combatTargetId >= 0)
            {
                Vector3 sep = _grid.ComputeSeparation(_combatTargetId, myPos.x, myPos.z, TargetHitRadius);
                desiredVel += sep * (effectiveSpeed * 1.4f);
            }

            if (atPlayerContact)
            {
                float inwardVel = Vector3.Dot(desiredVel, moveDir);
                if (inwardVel > 0f)
                {
                    desiredVel -= moveDir * inwardVel;
                }
            }

            float obstacleRadius = TargetHitRadius * 0.85f;
            Vector3 nextPos = ObstacleCollisionHelper.MoveAndSlideXZ(
                myPos,
                desiredVel,
                effectiveSpeed,
                obstacleRadius,
                _obstacleMask,
                dt,
                ref _slideSign,
                ref _slideMemoryTimer,
                _combatTargetId);

            // Мягкое выталкивание врага наружу от центра танка игрока, если его продавила толпа или наехал игрок
            if (!_player.IsTacticalIntangible)
            {
                Vector3 fromPlayer = nextPos - playerPos;
                fromPlayer.y = 0f;
                float nextDist = fromPlayer.magnitude;
                if (nextDist < minPlayerDist)
                {
                    Vector3 pushDir = nextDist > 0.001f ? fromPlayer / nextDist : -moveDir;
                    float targetDist = Mathf.Lerp(nextDist, minPlayerDist, 1f - Mathf.Exp(-14f * dt));
                    nextPos = new Vector3(playerPos.x + pushDir.x * targetDist, nextPos.y, playerPos.z + pushDir.z * targetDist);
                    ObstacleCollisionHelper.PushOutOfObstacles(ref nextPos, obstacleRadius, _obstacleMask);
                }
            }
            nextPos.y = _data.hoverMinY;

            // Деспавн слишком далеко улетевших врагов (если игрок быстро уехал)
            if (dist > 58f && !_data.isMiniBoss)
            {
                CancelActiveTelegraph();
                _isSniperAiming = false;
                float ang = Random.value * Mathf.PI * 2f;
                nextPos = playerPos + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 28f;
                ObstacleCollisionHelper.PushOutOfObstacles(ref nextPos, obstacleRadius, _obstacleMask);
                nextPos.y = _data.hoverMinY;
            }

            transform.position = nextPos;

            Vector3 actualVel = dt > 0.0001f ? (nextPos - myPos) / dt : desiredVel;
            actualVel.y = 0f;

            float yawRateDeg = 0f;
            Vector3 headingDir;
            if (_isSniperAiming)
            {
                headingDir = _lockedAimDir;
            }
            else if (holdRange || actualVel.sqrMagnitude <= 0.06f)
            {
                headingDir = moveDir;
            }
            else
            {
                headingDir = actualVel.normalized;
            }

            if (headingDir.sqrMagnitude > 0.01f)
            {
                Vector3 prevForward = transform.forward;
                Quaternion targetRot = Quaternion.LookRotation(headingDir, Vector3.up);
                float turnSpeed = _isSniperAiming ? 360f : 240f;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);
                float yawDelta = Vector3.SignedAngle(prevForward, transform.forward, Vector3.up);
                yawRateDeg = dt > 0.0001f ? yawDelta / dt : 0f;
            }

            // Процедурная левитация, наклон вперёд и виражный крен строго на дочернем VisualRoot
            TickVisualHoverMotion(actualVel, holdRange, yawRateDeg, dt);

            if (_alienTurret != null && dist > 0.05f)
            {
                Vector3 turretDir = _isSniperAiming ? _lockedAimDir : moveDir;
                _alienTurret.rotation = Quaternion.LookRotation(turretDir, Vector3.up);
            }

            // Контактный урон (учитываем minPlayerDist + небольшой зазор для срабатывания при касании)
            if (_contactTimer > 0f) _contactTimer -= dt * _attackRateMult;
            float contactDist = minPlayerDist + 0.15f;
            if (!_player.IsTacticalIntangible && dist <= contactDist && _contactTimer <= 0f)
            {
                _contactTimer = _data.contactCooldown;
                _player.TakeDamage(_data.contactDamage * _damageMult, transform.position);
            }

            // Стрельба и спец-атаки биомных архетипов
            TickCombatAttacks(nextPos, playerPos, moveDir, dist, dt);
        }

        public void ApplyDamage(float amount, bool isCrit)
        {
            if (!_isAlive || _isDead) return;

            if (_data != null && _data.specialBehavior == EnemySpecialBehavior.PrismGuard && _shieldActive)
            {
                float mult = Mathf.Clamp(_data.shieldDamageMultiplier, 0.1f, 1f);
                amount *= mult;
                _shieldRemainingCapacity -= amount;
                if (_shieldRemainingCapacity <= 0f)
                {
                    _shieldActive = false;
                    _shieldTimer = Mathf.Max(0.8f, _data.shieldRechargeDuration);
                }
            }

            if (_status.IsVulnerable)
            {
                amount *= _status.VulnerabilityMultiplier;
            }

            // Бонусы синергий сборки (нулевые аллокации, прямой доступ к struct)
            BuildSynergyBonuses syn = RunSessionController.ActiveSynergyBonuses;
            if (syn.BossDamagePct > 0f && _data != null && _data.isMiniBoss)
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

            if (_hp <= 0f)
            {
                Die();
            }
            else
            {
                _damageVfx?.SetHealthRatio(_maxHp > 0f ? _hp / _maxHp : 0f);
            }
        }

        public void ForceReleaseToPool()
        {
            ResetSpecialState();
            _isAlive = false;
            _isDead = true;
            _isDying = false;
            BossTrackerId = -1;
            SetCollidersEnabled(true);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * _baseScale;
            ResetVisualTransform();
            if (_alienTurret != null)
            {
                _alienTurret.localRotation = _initialTurretLocalRot;
            }
            _hitFlash?.ResetFlash();
            _damageVfx?.ResetState();
            UnregisterTarget();
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }

        private void Die()
        {
            if (!_isAlive || _isDead) return;

            // 1. Мгновенное отключение логики, телеграфов, коллайдеров и регистрации цели
            CancelActiveTelegraph();
            _status.Reset();
            _hitFlash?.ClearStatusTint();
            _isSniperAiming = false;
            _isDashing = false;
            _isAlive = false;
            _isDead = true;
            SetCollidersEnabled(false);
            UnregisterTarget();

            Vector3 deathPos = transform.position;
            deathPos.y = 0f;

            var cb = _onKilled;
            var d = _data;
            _onKilled = null;

            // Запускаем процедурную анимацию смерти в зависимости от размера врага
            _isDying = true;
            _deathElapsed = 0f;
            _deathStartY = transform.position.y;
            _deathStartRot = transform.rotation;

            bool isHeavy = d != null && (d.deathStyle == EnemyDeathStyle.HeavyCrashAndExplode || d.isMiniBoss);
            if (!isHeavy)
            {
                _deathDuration = 0.05f;
                _deathTargetRot = _deathStartRot;
                _hitFlash?.SetOverheatGlow(new Color(1f, 0.72f, 0.25f, 1f), 3.0f);
            }
            else
            {
                _deathDuration = d.isMiniBoss ? 0.40f : Random.Range(0.28f, 0.36f);
                float tiltX = (Random.value < 0.5f ? -1f : 1f) * Random.Range(25f, 45f);
                float tiltZ = (Random.value < 0.5f ? -1f : 1f) * Random.Range(25f, 45f);
                _deathTargetRot = _deathStartRot * Quaternion.Euler(tiltX, 0f, tiltZ);
                _hitFlash?.SetOverheatGlow(new Color(1f, 0.45f, 0.08f, 1f), 1.8f);
            }

            cb?.Invoke(this, d, deathPos);
        }

        public bool TickDeathAnimation(float dt)
        {
            if (!_isDying) return false;

            _deathElapsed += dt;
            float t = _deathDuration > 0.001f ? Mathf.Clamp01(_deathElapsed / _deathDuration) : 1f;
            bool isHeavy = _data != null && (_data.deathStyle == EnemyDeathStyle.HeavyCrashAndExplode || _data.isMiniBoss);

            if (!isHeavy)
            {
                // Мелкие враги: быстрая вспышка перегрева и раздутие до 1.2x за 0.05 сек
                float scale = _baseScale * Mathf.Lerp(1f, 1.2f, t);
                transform.localScale = Vector3.one * scale;
                Color overheat = Color.Lerp(new Color(1f, 0.68f, 0.20f, 1f), Color.white, t);
                _hitFlash?.SetOverheatGlow(overheat, 3.2f);
            }
            else
            {
                // Средние и большие враги: потеря левитации (проседание по Y), крен 25-45°, перегрев и сжатие в ноль
                Vector3 pos = transform.position;
                pos.y = Mathf.Lerp(_deathStartY, 0.08f, t * t);
                transform.position = pos;

                float rotT = 1f - (1f - t) * (1f - t);
                transform.rotation = Quaternion.Slerp(_deathStartRot, _deathTargetRot, rotT);

                Color overheat = Color.Lerp(new Color(1f, 0.45f, 0.08f, 1f), Color.white, t);
                _hitFlash?.SetOverheatGlow(overheat, Mathf.Lerp(1.8f, 3.8f, t));

                if (t > 0.72f)
                {
                    float shrinkT = (t - 0.72f) / 0.28f;
                    float scale = _baseScale * (1f - shrinkT * shrinkT);
                    transform.localScale = Vector3.one * scale;
                }
            }

            if (t >= 1f)
            {
                Vector3 burstPos = transform.position;
                float ringDiameter;
                int debrisCount;
                bool cameraImpulse = false;

                if (!isHeavy)
                {
                    ringDiameter = _baseScale * 2.1f;
                    debrisCount = Random.Range(2, 4); // 2-3 мелких осколка
                }
                else
                {
                    bool miniBoss = _data != null && _data.isMiniBoss;
                    ringDiameter = _baseScale * (miniBoss ? 4.6f : 3.2f);
                    debrisCount = Random.Range(4, 6); // 4-5 осколков
                    cameraImpulse = miniBoss;
                }

                GameBootstrapper.Instance?.Audio?.PlayEnemyKill();
                _onSpawnDeathBurst?.Invoke(burstPos, ringDiameter, debrisCount, cameraImpulse);

                ForceReleaseToPool();
                return false;
            }

            return true;
        }

        private void TickVisualHoverMotion(Vector3 velocity, bool holdRange, float yawRateDeg, float dt)
        {
            _hoverPhase += dt * 3.8f;
            if (_hoverPhase > 62.83185f) _hoverPhase -= 62.83185f;
            float bobY = Mathf.Sin(_hoverPhase) * 0.10f;

            if (_visualRoot == null)
            {
                Vector3 fallbackPos = transform.position;
                fallbackPos.y = _data.hoverMinY + bobY;
                transform.position = fallbackPos;
                return;
            }

            float horizSpeed = Mathf.Sqrt(velocity.x * velocity.x + velocity.z * velocity.z);
            float speedRatio = _data.moveSpeed > 0.01f ? Mathf.Clamp01(horizSpeed / _data.moveSpeed) : 0f;
            float targetPitch = holdRange ? 0f : Mathf.Lerp(0f, 6.8f, speedRatio);

            // Крен внутрь поворота (12–22°): поворот вправо (+yawRate) -> крен вправо (-Z в Unity)
            float targetBank = Mathf.Clamp(-yawRateDeg * 0.11f, -22f, 22f);

            float smooth = 1f - Mathf.Exp(-8.5f * dt);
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

        private void ResetVisualTransform()
        {
            _currentPitchDeg = 0f;
            _currentBankDeg = 0f;
            if (_visualRoot != null)
            {
                _visualRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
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

        private void OnDisable()
        {
            ResetSpecialState();
            _isAlive = false;
            _isDying = false;
            UnregisterTarget();
        }

        private void InitSpecialStateForSpawn(EnemyArchetypeData data)
        {
            _flankSign = _combatTargetId >= 0
                ? ((_combatTargetId & 1) == 0 ? 1f : -1f)
                : (Random.value < 0.5f ? -1f : 1f);
            if (data == null) return;

            switch (data.specialBehavior)
            {
                case EnemySpecialBehavior.Bombardier:
                    _specialCooldownTimer = Random.Range(0.9f, Mathf.Max(1.1f, data.specialCooldown * 0.8f));
                    break;
                case EnemySpecialBehavior.CrystalSniper:
                    _shotTimer = Random.Range(0.7f, Mathf.Max(0.9f, data.shotInterval * 0.75f));
                    break;
                case EnemySpecialBehavior.CryoInterceptor:
                    _specialCooldownTimer = Random.Range(0.8f, Mathf.Max(1.1f, data.specialCooldown));
                    _shotTimer = Random.Range(0.5f, Mathf.Max(0.8f, data.shotInterval));
                    break;
                case EnemySpecialBehavior.AcidSprayer:
                    _shotTimer = Random.Range(0.6f, Mathf.Max(0.9f, data.shotInterval * 0.75f));
                    break;
                case EnemySpecialBehavior.PrismGuard:
                    _shieldActive = true;
                    _shieldTimer = Mathf.Max(1.0f, data.specialDuration);
                    _shieldRemainingCapacity = _maxHp * 0.55f;
                    _ringScaleFactor = 1f;
                    _shotTimer = Random.Range(0.8f, Mathf.Max(1.2f, data.shotInterval));
                    break;
            }
        }

        private void ResetSpecialState()
        {
            CancelActiveTelegraph();
            _status.Reset();
            _shockJitterPhase = 0f;
            _specialCooldownTimer = 0f;
            _specialStateTimer = 0f;
            _isSniperAiming = false;
            _lockedAimDir = Vector3.forward;
            _isDashing = false;
            _dashDir = Vector3.forward;
            _fireAfterDash = false;
            _shieldActive = false;
            _shieldTimer = 0f;
            _shieldRemainingCapacity = 0f;
            _ringAngleDeg = 0f;
            _ringScaleFactor = 1f;

            if (rotatingRingTransform != null)
            {
                rotatingRingTransform.localRotation = _initialRingLocalRot;
                rotatingRingTransform.localScale = _initialRingLocalScale;
            }
        }

        private void TickPrismGuardShieldAndRing(float dt)
        {
            _shieldTimer -= dt;
            if (_shieldTimer <= 0f)
            {
                if (_shieldActive)
                {
                    _shieldActive = false;
                    _shieldTimer = Mathf.Max(0.8f, _data.shieldRechargeDuration);
                }
                else
                {
                    _shieldActive = true;
                    _shieldTimer = Mathf.Max(1.0f, _data.specialDuration);
                    _shieldRemainingCapacity = _maxHp * 0.55f;
                }
            }

            float spinSpeedDeg = _shieldActive ? 165f : 48f;
            _ringAngleDeg += spinSpeedDeg * dt;
            if (_ringAngleDeg >= 360f) _ringAngleDeg -= 360f;

            float targetScale = _shieldActive ? 1f : 0.80f;
            _ringScaleFactor = Mathf.Lerp(_ringScaleFactor, targetScale, 1f - Mathf.Exp(-10f * dt));

            if (rotatingRingTransform != null)
            {
                rotatingRingTransform.localRotation = Quaternion.Euler(0f, _ringAngleDeg, 0f) * _initialRingLocalRot;
                rotatingRingTransform.localScale = _initialRingLocalScale * _ringScaleFactor;
            }
        }

        private Vector3 ComputeCryoInterceptorVelocity(
            Vector3 moveDir,
            Vector3 right,
            float dist,
            bool atPlayerContact,
            ref float effectiveSpeed,
            ref bool holdRange,
            float dt)
        {
            if (_isDashing)
            {
                _specialStateTimer -= dt;
                effectiveSpeed *= Mathf.Max(1.2f, _data.dashSpeedMultiplier);
                holdRange = false;
                if (_specialStateTimer <= 0f)
                {
                    _isDashing = false;
                    if (_fireAfterDash && dist <= _data.attackRange + 2.0f)
                    {
                        _fireAfterDash = false;
                        _shotTimer = Mathf.Max(0.8f, _data.shotInterval);
                        FireCryoShot(moveDir);
                    }
                }
                return atPlayerContact ? right * (_flankSign * effectiveSpeed) : _dashDir * effectiveSpeed;
            }

            _specialCooldownTimer -= dt * _attackRateMult;
            if (_specialCooldownTimer <= 0f && dist <= 18.5f && !atPlayerContact)
            {
                _specialCooldownTimer = Mathf.Max(1.2f, _data.specialCooldown);
                _isDashing = true;
                _specialStateTimer = Mathf.Max(0.2f, _data.specialDuration);
                _fireAfterDash = true;
                if (dist > _data.preferredRange + 1.5f)
                {
                    _dashDir = (moveDir * 0.76f + right * (_flankSign * 0.65f)).normalized;
                }
                else
                {
                    _flankSign = -_flankSign;
                    _dashDir = (right * (_flankSign * 0.90f) + moveDir * 0.25f).normalized;
                }
                effectiveSpeed *= Mathf.Max(1.2f, _data.dashSpeedMultiplier);
                holdRange = false;
                return _dashDir * effectiveSpeed;
            }

            if (atPlayerContact)
            {
                holdRange = true;
                return Vector3.zero;
            }

            if (dist > _data.preferredRange + 1.2f)
            {
                holdRange = false;
                return (moveDir * 0.74f + right * (_flankSign * 0.67f)).normalized * effectiveSpeed;
            }

            if (dist < _data.preferredRange - 1.2f)
            {
                holdRange = false;
                return (-moveDir * 0.45f + right * (_flankSign * 0.89f)).normalized * effectiveSpeed;
            }

            holdRange = true;
            return right * (_flankSign * effectiveSpeed * 0.88f);
        }

        private void TickCombatAttacks(Vector3 myPos, Vector3 playerPos, Vector3 moveDir, float dist, float dt)
        {
            switch (_data.specialBehavior)
            {
                case EnemySpecialBehavior.Bombardier:
                    _specialCooldownTimer -= dt * _attackRateMult;
                    if (_specialCooldownTimer <= 0f && dist <= _data.attackRange)
                    {
                        _specialCooldownTimer = Mathf.Max(1.2f, _data.specialCooldown);
                        DropBombardierMines(myPos, playerPos, moveDir);
                    }
                    break;

                case EnemySpecialBehavior.CrystalSniper:
                    TickCrystalSniperAttack(moveDir, dist, dt);
                    break;

                case EnemySpecialBehavior.CryoInterceptor:
                    if (!_isDashing && dist <= _data.attackRange)
                    {
                        _shotTimer -= dt * _attackRateMult;
                        if (_shotTimer <= 0f)
                        {
                            _shotTimer = Mathf.Max(0.8f, _data.shotInterval);
                            FireCryoShot(moveDir);
                        }
                    }
                    break;

                case EnemySpecialBehavior.AcidSprayer:
                    if (dist <= _data.attackRange)
                    {
                        _shotTimer -= dt * _attackRateMult;
                        if (_shotTimer <= 0f)
                        {
                            _shotTimer = Mathf.Max(1.0f, _data.shotInterval);
                            FireAcidFan(moveDir, dist);
                        }
                    }
                    break;

                case EnemySpecialBehavior.PrismGuard:
                    if (dist <= _data.attackRange)
                    {
                        _shotTimer -= dt * _attackRateMult;
                        if (_shotTimer <= 0f)
                        {
                            _shotTimer = Mathf.Max(1.0f, _data.shotInterval);
                            FirePrismTripleFan(moveDir);
                        }
                    }
                    break;

                default:
                    if (_data.isRanged && dist <= _data.attackRange)
                    {
                        _shotTimer -= dt * _attackRateMult;
                        if (_shotTimer <= 0f)
                        {
                            _shotTimer = _data.shotInterval;
                            Vector3 muzzle = GetMuzzlePosition(moveDir);
                            _onSpawnEnemyShot?.Invoke(muzzle, moveDir, _data.shotSpeed, _data.shotDamage * _damageMult);
                        }
                    }
                    break;
            }
        }

        private void DropBombardierMines(Vector3 myPos, Vector3 playerPos, Vector3 moveDir)
        {
            if (_pools == null || _combatPrefabs.minePrefab == null) return;

            int minC = Mathf.Max(1, _data.specialMinCount);
            int maxC = Mathf.Max(minC, _data.specialMaxCount);
            int count = Random.Range(minC, maxC + 1);

            Vector3 dropCenter = Vector3.Lerp(myPos, playerPos, 0.76f);
            Vector3 right = new Vector3(-moveDir.z, 0f, moveDir.x);
            float dmg = _data.shotDamage * _damageMult;
            float blastRadius = Mathf.Max(1.2f, _data.specialRadius);
            float fuseDuration = Mathf.Max(0.6f, _data.specialDuration);

            for (int i = 0; i < count; i++)
            {
                float lateral = count == 1
                    ? Random.Range(-0.75f, 0.75f)
                    : (i == 0 ? -1.6f : 1.6f);
                Vector3 minePos = dropCenter + right * lateral + moveDir * Random.Range(-0.55f, 0.55f);
                ObstacleCollisionHelper.PushOutOfObstacles(ref minePos, 0.55f, _obstacleMask);
                minePos.y = 0.08f;

                Mine3D mine = _pools.Get<Mine3D>(_combatPrefabs.minePrefab, minePos, Quaternion.identity);
                if (mine != null)
                {
                    mine.ArmEnemyTimedMine(
                        _pools,
                        _player,
                        _combatPrefabs.explosionPrefab,
                        _combatPrefabs.telegraphPrefab,
                        dmg,
                        blastRadius,
                        fuseDuration);
                }
            }
        }

        private void TickCrystalSniperAttack(Vector3 moveDir, float dist, float dt)
        {
            float maxBeamLen = _data.attackRange + 6f;

            if (_isSniperAiming)
            {
                Vector3 lockedMuzzle = GetMuzzlePosition(_lockedAimDir);
                float clearLen = ComputeRayClearDistance(lockedMuzzle, _lockedAimDir, maxBeamLen);
                if (_activeTelegraphBeam != null && _activeTelegraphBeam.GenerationId == _activeTelegraphGenId)
                {
                    _activeTelegraphBeam.UpdateEndpoints(lockedMuzzle, lockedMuzzle + _lockedAimDir * clearLen);
                }

                _specialStateTimer -= dt;
                if (_specialStateTimer <= 0f)
                {
                    CancelActiveTelegraph();
                    _isSniperAiming = false;
                    _shotTimer = Mathf.Max(1.0f, _data.shotInterval);
                    FireSniperPiercingBeam(lockedMuzzle, _lockedAimDir, maxBeamLen);
                }
                return;
            }

            if (dist > _data.attackRange) return;

            _shotTimer -= dt * _attackRateMult;
            if (_shotTimer > 0f) return;

            Vector3 muzzle = GetMuzzlePosition(moveDir);
            float clearToPlayer = ComputeRayClearDistance(muzzle, moveDir, dist);
            if (clearToPlayer + 0.4f < dist)
            {
                _shotTimer = 0.28f;
                return;
            }

            _isSniperAiming = true;
            _lockedAimDir = moveDir;
            float windup = Mathf.Max(0.4f, _data.specialDuration);
            _specialStateTimer = windup;

            float beamLen = ComputeRayClearDistance(muzzle, _lockedAimDir, maxBeamLen);
            SpawnSniperTelegraph(muzzle, muzzle + _lockedAimDir * beamLen, windup);
        }

        private void SpawnSniperTelegraph(Vector3 start, Vector3 end, float duration)
        {
            CancelActiveTelegraph();
            if (_pools == null || _combatPrefabs.railBeamPrefab == null) return;

            RailBeam3D beam = _pools.Get<RailBeam3D>(_combatPrefabs.railBeamPrefab, start, Quaternion.identity);
            if (beam != null)
            {
                beam.ShowTelegraph(_pools, start, end, new Color(1f, 0.16f, 0.36f, 0.9f), 0.20f, duration + 0.1f);
                _activeTelegraphBeam = beam;
                _activeTelegraphGenId = beam.GenerationId;
            }
        }

        private void CancelActiveTelegraph()
        {
            if (_activeTelegraphBeam != null && _activeTelegraphBeam.GenerationId == _activeTelegraphGenId)
            {
                _activeTelegraphBeam.CancelImmediate();
            }
            _activeTelegraphBeam = null;
            _activeTelegraphGenId = -1;
        }

        private void FireSniperPiercingBeam(Vector3 muzzle, Vector3 dir, float maxBeamLen)
        {
            float actualLen = ComputeRayClearDistance(muzzle, dir, maxBeamLen);
            Vector3 endPos = muzzle + dir * actualLen;

            if (_pools != null && _combatPrefabs.railBeamPrefab != null)
            {
                RailBeam3D beam = _pools.Get<RailBeam3D>(_combatPrefabs.railBeamPrefab, muzzle, Quaternion.identity);
                if (beam != null)
                {
                    beam.Fire(_pools, muzzle, endPos, new Color(1f, 0.22f, 0.48f, 1f), 0.62f, 0.22f);
                }
            }

            if (_player != null && !_player.IsDead)
            {
                Vector3 toPlayer = _player.transform.position - muzzle;
                toPlayer.y = 0f;
                float proj = Vector3.Dot(toPlayer, dir);
                if (proj >= -0.4f && proj <= actualLen + 0.25f)
                {
                    Vector3 perp = toPlayer - dir * proj;
                    float hitWidth = 0.35f + _player.HullRadius * 0.75f;
                    if (perp.sqrMagnitude <= hitWidth * hitWidth)
                    {
                        _player.TakeDamage(_data.shotDamage * _damageMult, muzzle);
                    }
                }
            }
        }

        private void FireCryoShot(Vector3 dir)
        {
            if (_pools == null || _combatPrefabs.enemyShotPrefab == null) return;
            Vector3 muzzle = GetMuzzlePosition(dir);
            EnemyProjectile3D shot = _pools.Get<EnemyProjectile3D>(_combatPrefabs.enemyShotPrefab, muzzle, Quaternion.identity);
            if (shot != null)
            {
                shot.Launch(_pools, _player, dir, _data.shotSpeed, _data.shotDamage * _damageMult, _obstacleMask, _combatPrefabs.explosionPrefab);
                shot.ConfigureCryoSlow(_data.slowMultiplier, _data.slowDuration, new Color(0.24f, 0.92f, 1f, 1f));
            }
        }

        private void FireAcidFan(Vector3 centerDir, float distToPlayer)
        {
            if (_pools == null || _combatPrefabs.enemyShotPrefab == null) return;

            Vector3 muzzle = GetMuzzlePosition(centerDir);
            float spread = Mathf.Max(6f, _data.fanSpreadAngleDeg);
            float flightDist = Mathf.Clamp(distToPlayer + 0.6f, 4.0f, _data.attackRange + 0.6f);
            float shotDmg = _data.shotDamage * _damageMult;
            float tickDmg = _data.hazardTickDamage * _damageMult;
            float poolRadius = Mathf.Max(1.0f, _data.specialRadius);
            float poolDuration = Mathf.Max(1.0f, _data.hazardDuration);
            float tickInterval = Mathf.Max(0.2f, _data.hazardTickInterval);
            Color acidTint = new Color(0.36f, 1f, 0.20f, 1f);

            for (int i = -1; i <= 1; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(i * spread, Vector3.up) * centerDir;
                EnemyProjectile3D shot = _pools.Get<EnemyProjectile3D>(_combatPrefabs.enemyShotPrefab, muzzle, Quaternion.identity);
                if (shot != null)
                {
                    shot.Launch(_pools, _player, dir, _data.shotSpeed, shotDmg, _obstacleMask, _combatPrefabs.explosionPrefab);
                    shot.ConfigureAcidPayload(
                        _combatPrefabs.telegraphPrefab,
                        flightDist,
                        poolRadius,
                        poolDuration,
                        tickDmg,
                        tickInterval,
                        acidTint);
                }
            }
        }

        private void FirePrismTripleFan(Vector3 centerDir)
        {
            if (_pools == null || _combatPrefabs.enemyShotPrefab == null) return;

            Vector3 muzzle = GetMuzzlePosition(centerDir);
            float spread = Mathf.Max(6f, _data.fanSpreadAngleDeg);
            float shotDmg = _data.shotDamage * _damageMult;
            Color plasmaTint = new Color(0.88f, 0.28f, 1f, 1f);

            for (int i = -1; i <= 1; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(i * spread, Vector3.up) * centerDir;
                EnemyProjectile3D shot = _pools.Get<EnemyProjectile3D>(_combatPrefabs.enemyShotPrefab, muzzle, Quaternion.identity);
                if (shot != null)
                {
                    shot.Launch(_pools, _player, dir, _data.shotSpeed, shotDmg, _obstacleMask, _combatPrefabs.explosionPrefab);
                    shot.ConfigurePlasmaTint(plasmaTint);
                }
            }
        }

        private Vector3 GetMuzzlePosition(Vector3 aimDir)
        {
            if (_firePoint != null) return _firePoint.position;
            return transform.position + Vector3.up * 0.8f + aimDir * 0.85f;
        }

        private float ComputeRayClearDistance(Vector3 origin, Vector3 dir, float maxDist)
        {
            if (_obstacleMask == 0 || maxDist <= 0.01f) return maxDist;
            Vector3 castOrigin = new Vector3(origin.x, 0.8f, origin.z);
            Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
            if (flatDir.sqrMagnitude < 0.0001f) return maxDist;
            flatDir.Normalize();
            if (Physics.SphereCast(castOrigin, 0.14f, flatDir, out RaycastHit hit, maxDist, _obstacleMask, QueryTriggerInteraction.Ignore))
            {
                return Mathf.Max(0.2f, hit.distance);
            }
            return maxDist;
        }

        private void UnregisterTarget()
        {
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
