using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Data;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Enemies.Bosses
{
    /// <summary>
    /// Финальный босс уровня на базе Enemy_Dreadnought:
    /// - 3 фазы HP с возрастанием агрессии
    /// - Разрушаемые энергоядра CorePoint_Front/Left/Right
    /// - Телеграф-атаки по площади, вращающийся лазерный луч, замораживающее кольцо и призыв роя.
    /// </summary>
    public sealed class BossController3D : MonoBehaviour, ICombatTarget
    {
        private readonly List<BossCoreWeakpoint3D> _cores = new List<BossCoreWeakpoint3D>(3);

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private PlayerTankController3D _player;
        private TankMovement3D _playerMovement;
        private BossEncounterData _data;

        private GameObject _enemyShotPrefab;
        private GameObject _explosionPrefab;
        private GameObject _telegraphPrefab;
        private GameObject _railBeamPrefab;

        private Transform _visualRoot;
        private Transform _turret;
        private Transform _firePoint;
        private Transform _firePointL;
        private Transform _firePointR;
        private EnemyHitFlash _hitFlash;
        private Collider[] _colliders;
        private Quaternion _initialTurretLocalRot = Quaternion.identity;

        private int _combatTargetId = -1;
        private float _hp;
        private float _maxHp;
        private int _currentPhaseIndex;
        private float _attackTimer = 2.5f;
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
        private float _deathElapsed;
        private const float BossDeathDuration = 0.40f;
        private float _deathStartY;
        private Quaternion _deathStartRot;
        private Quaternion _deathTargetRot;

        private System.Action<BossEncounterData, Vector3> _onBossDefeated;
        private System.Action<BossEncounterData> _onBossTimedOut;
        private System.Action<int> _onSpawnMinionsRequested;
        private System.Action<Vector3, float, int, bool> _onSpawnDeathBurst;

        private float _timeLimit;
        private float _timeRemaining;
        private float _farFromPlayerTimer;
        private bool _isLethalEnraged;
        private bool _timeoutTriggered;
        private int _lastPublishedSecond = -1;
        private int _hudBossId;
        private bool _hudActive;

        public int CombatTargetId => _combatTargetId;
        public bool IsTargetAlive => _isAlive && !_isDead && gameObject.activeInHierarchy;
        public bool IsDying => _isDying;
        public Vector3 TargetPosition => transform.position;
        public float TargetHitRadius => _data != null ? _data.hitRadius : 2.4f;
        public float Hp => _hp;
        public float MaxHp => _maxHp;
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
            _hudBossId = BossStateEvent.AllocateBossId();
            _hitFlash = GetComponent<EnemyHitFlash>();
            if (_hitFlash == null)
            {
                _hitFlash = gameObject.AddComponent<EnemyHitFlash>();
            }
            _colliders = GetComponentsInChildren<Collider>(true);
            _visualRoot = transform.Find("VisualRoot");
            _turret = FindChildRecursive(transform, "Alien_Turret");
            if (_turret != null)
            {
                _initialTurretLocalRot = _turret.localRotation;
            }
            _firePoint = FindChildRecursive(transform, "FirePoint");
            _firePointL = FindChildRecursive(transform, "FirePoint_L");
            _firePointR = FindChildRecursive(transform, "FirePoint_R");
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
            System.Action<BossEncounterData> onTimedOut = null)
        {
            _pools = pools;
            _grid = grid;
            _player = player;
            _playerMovement = playerMovement;
            _data = data;
            _enemyShotPrefab = enemyShotPrefab;
            _explosionPrefab = explosionPrefab;
            _telegraphPrefab = telegraphPrefab;
            _railBeamPrefab = railBeamPrefab;
            _onBossDefeated = onDefeated;
            _onBossTimedOut = onTimedOut;
            _onSpawnMinionsRequested = onSpawnMinions;
            _onSpawnDeathBurst = onSpawnDeathBurst;
            _obstacleMask = obstacleMask;
            _slideSign = 0f;
            _slideMemoryTimer = 0f;

            _timeLimit = data.timeLimitSeconds > 0f ? data.timeLimitSeconds : 110f;
            _timeRemaining = _timeLimit;
            _farFromPlayerTimer = 0f;
            _isLethalEnraged = false;
            _timeoutTriggered = false;
            _lastPublishedSecond = Mathf.CeilToInt(_timeRemaining);

            _maxHp = Mathf.Max(500f, data.maxHp);
            _hp = _maxHp;
            _currentPhaseIndex = 0;
            _attackTimer = 2.2f;
            _coreCooldownBonusMult = 1f;
            _baseScale = Mathf.Max(0.8f, data.scale);
            _isAlive = true;
            _isDead = false;
            _isDying = false;
            _deathElapsed = 0f;
            _hoverPhase = Random.Range(0f, Mathf.PI * 2f);
            _currentPitchDeg = 0f;
            _currentBankDeg = 0f;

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
            if (_turret != null)
            {
                _turret.localRotation = _initialTurretLocalRot;
            }
            _hitFlash?.ResetFlash();

            if (_combatTargetId < 0)
            {
                _combatTargetId = CombatTargetRegistry.Register(this);
            }

            SetupWeakpointCores();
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

            _timeRemaining = Mathf.Max(0f, _timeRemaining - dt);
            if (_timeRemaining <= 0f && !_timeoutTriggered)
            {
                _timeoutTriggered = true;
                if (_data.lethalEnrageOnTimeout)
                {
                    _isLethalEnraged = true;
                    EventBus.Publish(new ToastEvent
                    {
                        Message = LocalizationService.T("toast_boss_enrage"),
                        AccentColor = new Color(1f, 0.15f, 0.15f)
                    });
                    PublishBossHud();
                }
                else
                {
                    PublishBossHud();
                    var timeoutCb = _onBossTimedOut;
                    var d = _data;
                    _onBossTimedOut = null;
                    timeoutCb?.Invoke(d);
                    return;
                }
            }

            BossPhaseConfig phase = GetCurrentPhaseConfig();
            Vector3 myPos = transform.position;
            Vector3 playerPos = _player.transform.position;
            Vector3 toPlayer = playerPos - myPos;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dir = dist > 0.01f ? toPlayer / dist : Vector3.forward;

            // Прогрессивное ускорение при попытке убежать или приближении таймера к концу
            float chaseDist = _data.chaseDistanceThreshold > 0f ? _data.chaseDistanceThreshold : 16f;
            if (dist > chaseDist) _farFromPlayerTimer += dt;
            else _farFromPlayerTimer = Mathf.Max(0f, _farFromPlayerTimer - dt * 2f);

            float maxEnrageMult = Mathf.Max(1f, _data.maxEnrageSpeedMultiplier);
            float chaseDelay = Mathf.Max(0.5f, _data.chaseDelaySeconds);
            float chaseT = _farFromPlayerTimer > chaseDelay
                ? Mathf.Clamp01((_farFromPlayerTimer - chaseDelay) / 6f)
                : 0f;
            float timeFracElapsed = _timeLimit > 0.01f ? 1f - (_timeRemaining / _timeLimit) : 1f;
            float timerT = Mathf.Clamp01((timeFracElapsed - 0.55f) / 0.45f);
            float enrageSpeedMult = Mathf.Lerp(1f, maxEnrageMult, Mathf.Max(chaseT, timerT));
            if (_isLethalEnraged)
            {
                enrageSpeedMult = Mathf.Max(maxEnrageMult, 3.0f);
                _hitFlash?.SetOverheatGlow(new Color(1f, 0.12f, 0.1f, 1f), 1.5f);
            }

            // Медленное грозное сближение и левитация (с ускорением погони)
            float speed = _data.moveSpeed * Mathf.Max(0.8f, phase.speedMultiplier) * enrageSpeedMult;
            bool isAdvancing = dist > 7.5f;
            Vector3 desiredVel = isAdvancing ? dir * speed : Vector3.zero;
            myPos = ObstacleCollisionHelper.MoveAndSlideXZ(
                myPos,
                desiredVel,
                speed,
                TargetHitRadius * 0.85f,
                _obstacleMask,
                dt,
                ref _slideSign,
                ref _slideMemoryTimer,
                _combatTargetId);
            myPos.y = _data.hoverMinY;
            transform.position = myPos;

            Vector3 prevForward = transform.forward;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 75f * dt);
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
                _visualRoot.localPosition = new Vector3(0f, bobY, 0f);
                _visualRoot.localRotation = Quaternion.Euler(_currentPitchDeg, 0f, _currentBankDeg);
            }
            else
            {
                myPos.y = _data.hoverMinY + bobY;
                transform.position = myPos;
            }
            if (_turret != null)
            {
                _turret.rotation = Quaternion.RotateTowards(_turret.rotation, Quaternion.LookRotation(dir, Vector3.up), 140f * dt);
            }

            if (_contactTimer > 0f) _contactTimer -= dt;
            if (dist <= TargetHitRadius + 1.2f && _contactTimer <= 0f)
            {
                _contactTimer = _isLethalEnraged ? 0.35f : 0.7f;
                _player.TakeDamage(_data.contactDamage * (_isLethalEnraged ? 3f : 1f));
            }

            _attackTimer -= dt;
            if (_attackTimer <= 0f)
            {
                float baseCd = phase.attackCooldown > 0.5f ? phase.attackCooldown : 3f;
                _attackTimer = baseCd * _coreCooldownBonusMult * (_isLethalEnraged ? 0.5f : 1f);
                ExecuteAttackPattern(phase.primaryPattern, dir);
                if (_currentPhaseIndex >= 1)
                {
                    ExecuteAttackPattern(phase.secondaryPattern, dir);
                }
            }

            int sec = Mathf.CeilToInt(_timeRemaining);
            if (sec != _lastPublishedSecond)
            {
                _lastPublishedSecond = sec;
                PublishBossHud();
            }
        }

        public void ApplyDamage(float amount, bool isCrit)
        {
            if (!_isAlive) return;
            _hp -= amount;
            _hitFlash?.TriggerFlash(isCrit);
            GameBootstrapper.Instance?.Audio?.PlayHitMarker();
            EvaluatePhaseTransition();
            PublishBossHud();

            if (_hp <= 0f)
            {
                DefeatBoss();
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
                                if (d.sqrMagnitude <= 3.2f * 3.2f) _player.TakeDamage(_data.projectileDamage * 1.35f);
                            });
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
                                if (d.sqrMagnitude <= 2.5f * 2.5f) _player.TakeDamage(_data.projectileDamage * 1.4f);
                            }
                        });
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
                                _player.TakeDamage(_data.projectileDamage);
                                _playerMovement?.ApplyFrostSlow(2.5f, 0.55f);
                            }
                        });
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

        private void SpawnEnemyShot(Vector3 pos, Vector3 dir)
        {
            if (_enemyShotPrefab == null || _pools == null) return;
            var shot = _pools.Get<EnemyProjectile3D>(_enemyShotPrefab, pos, Quaternion.identity);
            float dmg = _data.projectileDamage * (_isLethalEnraged ? 3f : 1f);
            if (shot != null) shot.Launch(_pools, _player, dir, _data.projectileSpeed, dmg, _obstacleMask, _explosionPrefab);
        }

        private void SetupWeakpointCores()
        {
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
                weak.Activate(_grid, coreHp, OnCoreDestroyed);
                _cores.Add(weak);
            }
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
            _isAlive = false;
            _isDead = true;
            SetCollidersEnabled(false);
            PublishBossHidden();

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

            var cb = _onBossDefeated;
            var d = _data;
            _onBossDefeated = null;
            cb?.Invoke(d, deathPos);
        }

        public void DeactivateBossOnly()
        {
            _isAlive = false;
            _isDead = true;
            _isDying = false;
            SetCollidersEnabled(true);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * _baseScale;
            _currentPitchDeg = 0f;
            _currentBankDeg = 0f;
            if (_visualRoot != null)
            {
                _visualRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            if (_turret != null)
            {
                _turret.localRotation = _initialTurretLocalRot;
            }
            _hitFlash?.ResetFlash();
            if (_combatTargetId >= 0)
            {
                CombatTargetRegistry.Unregister(_combatTargetId);
                _combatTargetId = -1;
            }
            for (int i = 0; i < _cores.Count; i++)
            {
                if (_cores[i] != null) _cores[i].DeactivateTarget();
            }
            PublishBossHidden();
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
            _hudActive = true;
            EventBus.Publish(new BossStateEvent
            {
                BossInstanceId = _hudBossId,
                IsActive = true,
                IsFinalBoss = true,
                IsEnraged = _isLethalEnraged,
                BossName = _data.bossTitle.Get(),
                Hp = Mathf.Max(0f, _hp),
                MaxHp = _maxHp,
                TimeRemaining = _timeRemaining,
                TimeLimit = _timeLimit,
                AliveCores = AliveCoreCount,
                PhaseIndex = _currentPhaseIndex
            });
        }

        private void PublishBossHidden()
        {
            if (!_hudActive) return;
            _hudActive = false;
            EventBus.Publish(new BossStateEvent
            {
                BossInstanceId = _hudBossId,
                IsActive = false,
                IsFinalBoss = true
            });
        }

        private void OnDisable()
        {
            _isAlive = false;
            PublishBossHidden();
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
