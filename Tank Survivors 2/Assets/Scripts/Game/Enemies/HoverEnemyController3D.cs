using Game.Core;
using Game.Data;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// Рядовой/мини-босс инопланетный ховер-юнит из пула:
    /// - Левитация и крен без физики/NavMesh
    /// - Расталкивание через SpatialHashGridXZ (0 аллокаций)
    /// - Полное сохранение SRP Batcher (SetPropertyBlock(null) вне вспышки урона).
    /// </summary>
    public sealed class HoverEnemyController3D : MonoBehaviour, ICombatTarget
    {
        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private PlayerTankController3D _player;
        private EnemyArchetypeData _data;

        private EnemyHitFlash _hitFlash;
        private EnemyDamageStateVfx _damageVfx;
        private Collider[] _colliders;
        private Transform _visualRoot;
        private Transform _alienTurret;
        private Transform _firePoint;
        private Quaternion _initialTurretLocalRot = Quaternion.identity;

        private int _combatTargetId = -1;
        private float _hp;
        private float _maxHp;
        private float _damageMult = 1f;
        private float _speedMult = 1f;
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

        private float _deathElapsed;
        private float _deathDuration;
        private float _deathStartY;
        private Quaternion _deathStartRot;
        private Quaternion _deathTargetRot;

        private System.Action<HoverEnemyController3D, EnemyArchetypeData, Vector3> _onKilled;
        private System.Action<Vector3, Vector3, float, float> _onSpawnEnemyShot;
        private System.Action<Vector3, float, int, bool> _onSpawnDeathBurst;
        private System.Action<HoverEnemyController3D> _onMiniBossTimedOut;

        private bool _isMiniBoss;
        private float _miniBossRemainingTime;
        private float _miniBossTotalTime;
        private bool _miniBossEnraged;

        public int BossTrackerId { get; set; } = -1;
        public float Hp => _hp;
        public float MaxHp => _maxHp;
        public float MiniBossRemainingTime => _miniBossRemainingTime;
        public float MiniBossTotalTime => _miniBossTotalTime;
        public bool IsMiniBossEnraged => _miniBossEnraged;

        public int CombatTargetId => _combatTargetId;
        public bool IsTargetAlive => _isAlive && !_isDead && gameObject.activeInHierarchy;
        public bool IsDead => _isDead;
        public bool IsDying => _isDying;
        public Vector3 TargetPosition => transform.position;
        public float TargetHitRadius => _data != null ? _data.hitRadius : 0.9f;
        public EnemyArchetypeData Data => _data;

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
            _firePoint = _alienTurret != null ? FindChildRecursive(_alienTurret, "FirePoint") : null;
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
            float miniBossDurationOverride = 0f,
            System.Action<HoverEnemyController3D> onMiniBossTimedOut = null)
        {
            _pools = pools;
            _grid = grid;
            _player = player;
            _data = data;
            _damageMult = dmgMult;
            _speedMult = Mathf.Max(0.1f, speedMult);
            _onKilled = onKilled;
            _onSpawnEnemyShot = onSpawnEnemyShot;
            _onSpawnDeathBurst = onSpawnDeathBurst;
            _onMiniBossTimedOut = onMiniBossTimedOut;
            _obstacleMask = obstacleMask;
            _slideSign = 0f;
            _slideMemoryTimer = 0f;

            _isMiniBoss = data != null && data.isMiniBoss;
            if (_isMiniBoss)
            {
                float fallback = data.miniBossDurationSeconds > 0f ? data.miniBossDurationSeconds : 60f;
                _miniBossTotalTime = miniBossDurationOverride > 0f ? miniBossDurationOverride : fallback;
                _miniBossRemainingTime = _miniBossTotalTime;
            }
            else
            {
                _miniBossTotalTime = 0f;
                _miniBossRemainingTime = 0f;
            }
            _miniBossEnraged = false;
            BossTrackerId = -1;

            _maxHp = Mathf.Max(1f, data.maxHp * hpMult);
            _hp = _maxHp;
            _contactTimer = 0f;
            _shotTimer = Random.Range(0.4f, data.shotInterval);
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

            if (_isMiniBoss)
            {
                _miniBossRemainingTime = Mathf.Max(0f, _miniBossRemainingTime - dt);
                if (_miniBossRemainingTime <= 0f)
                {
                    if (_data.miniBossTimeoutBehavior == MiniBossTimeoutBehavior.DespawnWithoutReward)
                    {
                        var timeoutCb = _onMiniBossTimedOut;
                        _onMiniBossTimedOut = null;
                        timeoutCb?.Invoke(this);
                        return;
                    }
                    if (!_miniBossEnraged)
                    {
                        _miniBossEnraged = true;
                        float spdBoost = _data.miniBossEnrageSpeedMultiplier > 1f ? _data.miniBossEnrageSpeedMultiplier : 1.6f;
                        float dmgBoost = _data.miniBossEnrageDamageMultiplier > 1f ? _data.miniBossEnrageDamageMultiplier : 1.5f;
                        _speedMult *= spdBoost;
                        _damageMult *= dmgBoost;
                        _hitFlash?.SetOverheatGlow(new Color(1f, 0.22f, 0.1f, 1f), 1.4f);
                    }
                }
            }

            Vector3 myPos = transform.position;
            Vector3 playerPos = _player.transform.position;
            Vector3 toPlayer = playerPos - myPos;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 moveDir = dist > 0.01f ? toPlayer / dist : Vector3.forward;

            // Стрелки держат оптимальную дистанцию
            bool holdRange = _data.isRanged && dist <= _data.preferredRange;
            Vector3 steerDir = moveDir;

            // Волнообразное маневрирование для мелких быстрых глайдеров
            if (_data.enableSwarmWeave && !holdRange && dist > 1.2f)
            {
                _weavePhase += dt * _data.weaveFrequency;
                if (_weavePhase > 62.83185f) _weavePhase -= 62.83185f;
                float weaveFade = Mathf.Clamp01((dist - 1.2f) / 2.2f);
                float lateral = Mathf.Sin(_weavePhase) * _data.weaveAmplitude * 0.4f * weaveFade;
                Vector3 right = new Vector3(-moveDir.z, 0f, moveDir.x);
                steerDir = (moveDir + right * lateral).normalized;
            }

            float effectiveSpeed = _data.moveSpeed * _speedMult;
            Vector3 desiredVel = holdRange ? Vector3.zero : steerDir * effectiveSpeed;

            if (_grid != null && _combatTargetId >= 0)
            {
                Vector3 sep = _grid.ComputeSeparation(_combatTargetId, myPos.x, myPos.z, TargetHitRadius);
                desiredVel += sep * (effectiveSpeed * 1.4f);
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
            nextPos.y = _data.hoverMinY;

            // Деспавн слишком далеко улетевших врагов (если игрок быстро уехал)
            if (dist > 58f && !_data.isMiniBoss)
            {
                float ang = Random.value * Mathf.PI * 2f;
                nextPos = playerPos + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 28f;
                ObstacleCollisionHelper.PushOutOfObstacles(ref nextPos, obstacleRadius, _obstacleMask);
                nextPos.y = _data.hoverMinY;
            }

            transform.position = nextPos;

            Vector3 actualVel = dt > 0.0001f ? (nextPos - myPos) / dt : desiredVel;
            actualVel.y = 0f;

            float yawRateDeg = 0f;
            Vector3 headingDir = actualVel.sqrMagnitude > 0.04f ? actualVel.normalized : moveDir;
            if (headingDir.sqrMagnitude > 0.01f)
            {
                Vector3 prevForward = transform.forward;
                Quaternion targetRot = Quaternion.LookRotation(headingDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 240f * dt);
                float yawDelta = Vector3.SignedAngle(prevForward, transform.forward, Vector3.up);
                yawRateDeg = dt > 0.0001f ? yawDelta / dt : 0f;
            }

            // Процедурная левитация, наклон вперёд и виражный крен строго на дочернем VisualRoot
            TickVisualHoverMotion(actualVel, holdRange, yawRateDeg, dt);

            if (_alienTurret != null && dist > 0.05f)
            {
                _alienTurret.rotation = Quaternion.LookRotation(moveDir, Vector3.up);
            }

            // Контактный урон
            if (_contactTimer > 0f) _contactTimer -= dt;
            float contactDist = TargetHitRadius + 1.05f;
            if (dist <= contactDist && _contactTimer <= 0f)
            {
                _contactTimer = _data.contactCooldown;
                _player.TakeDamage(_data.contactDamage * _damageMult);
            }

            // Дистанционная стрельба
            if (_data.isRanged && dist <= _data.attackRange)
            {
                _shotTimer -= dt;
                if (_shotTimer <= 0f)
                {
                    _shotTimer = _data.shotInterval;
                    Vector3 muzzle = _firePoint != null ? _firePoint.position : (transform.position + Vector3.up * 0.8f + moveDir * 0.8f);
                    _onSpawnEnemyShot?.Invoke(muzzle, moveDir, _data.shotSpeed, _data.shotDamage * _damageMult);
                }
            }
        }

        public void ApplyDamage(float amount, bool isCrit)
        {
            if (!_isAlive || _isDead) return;
            _hp -= amount;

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
            _isAlive = false;
            _isDead = true;
            _isDying = false;
            _isMiniBoss = false;
            _miniBossRemainingTime = 0f;
            _miniBossTotalTime = 0f;
            _miniBossEnraged = false;
            _onMiniBossTimedOut = null;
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

            // 1. Мгновенное отключение логики, коллайдеров и регистрации цели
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
            _isAlive = false;
            _isDying = false;
            UnregisterTarget();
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
