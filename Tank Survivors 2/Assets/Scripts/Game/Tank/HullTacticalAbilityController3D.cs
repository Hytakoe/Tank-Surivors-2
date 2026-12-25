using System;
using Game.Combat;
using Game.Core;
using Game.Data;
using Game.Enemies;
using Game.Enemies.Bosses;
using Game.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Game.Tank
{
    /// <summary>
    /// Изолированный контроллер активной тактической способности класса корпуса (доступна с 1-й секунды боя):
    /// - Гусеничный (Tracked): «Таранный щит» (КД 7.0с, 0.45с рывок 5.5м, щит +0.4с, 140% урона и отбрасывание)
    /// - Шагоход (Walker): «Сейсмический скачок» (КД 7.5с, 0.55с дуга Y=2.4м на 6.5м, ударная волна 5.2м 180% урона, -50% скорости на 2с)
    /// - Ховер (Hover): «Фазовый дэш» (КД 6.0с, 0.30с телепорт-рывок 7.5м, i-frames +0.25с, импульсы 3.0м 85% урона и снос вражеских пуль)
    /// Строгий Zero-Allocation в Update.
    /// </summary>
    public sealed class HullTacticalAbilityController3D : MonoBehaviour
    {
        // Параметры способностей по классам корпуса
        public const float TrackedCooldownSec = 7.0f;
        public const float TrackedDurationSec = 0.45f;
        public const float TrackedPostShieldSec = 0.40f;
        public const float TrackedDistance = 5.5f;
        public const float TrackedDamageMult = 1.40f;
        public const float TrackedKnockbackDist = 3.4f;

        public const float WalkerCooldownSec = 7.5f;
        public const float WalkerDurationSec = 0.55f;
        public const float WalkerDistance = 6.5f;
        public const float WalkerPeakHeightY = 2.4f;
        public const float WalkerSlamRadius = 5.2f;
        public const float WalkerDamageMult = 1.80f;
        public const float WalkerKnockbackDist = 3.1f;
        public const float WalkerSlowMult = 0.50f;
        public const float WalkerSlowDuration = 2.0f;

        public const float HoverCooldownSec = 6.0f;
        public const float HoverDurationSec = 0.30f;
        public const float HoverPostInvulnSec = 0.25f;
        public const float HoverDistance = 7.5f;
        public const float HoverPulseRadius = 3.0f;
        public const float HoverDamageMult = 0.85f;

        private const float MaxWorldCoord = 45000f;
        private const float SubStepMaxDist = 0.45f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int CenterAlphaId = Shader.PropertyToID("_CenterAlpha");
        private static readonly int EdgeAlphaId = Shader.PropertyToID("_EdgeAlpha");

        private static readonly Color TrackedColor = new Color(0.18f, 0.78f, 1.0f, 1f);
        private static readonly Color WalkerColor = new Color(1.0f, 0.58f, 0.14f, 1f);
        private static readonly Color HoverColor = new Color(0.56f, 0.42f, 1.0f, 1f);

        private readonly int[] _enemyQueryBuffer = new int[64];
        private readonly int[] _hitTargetIds = new int[64];
        private readonly Collider[] _obstacleBuffer = new Collider[12];
        private int _hitTargetCount;

        private ModularTankAssembler _assembler;
        private TankMovement3D _movement;
        private PlayerTankController3D _playerHealth;
        private RunStatsCalculator _stats;
        private PoolService _pools;
        private SpatialHashGridXZ _enemyGrid;
        private InfiniteBiomeChunkStreamer _biomeStreamer;
        private TopDownCameraRig3D _cameraRig;
        private HitSparkPool3D _hitSparks;
        private GameObject _explosionPrefab;
        private GameObject _shockwavePrefab;
        private int _obstacleMask;

        // Предаллоцированный лёгкий VFX-купол энергощита/фазы
        private GameObject _auraGo;
        private Renderer _auraRenderer;
        private MaterialPropertyBlock _auraMpb;
        private bool _auraUsesShieldShader;

        private HullLocomotionType _currentHullClass = HullLocomotionType.Tracked;
        private HullLocomotionType _activeAbilityClass = HullLocomotionType.Tracked;
        private bool _isActive;
        private float _activeElapsed;
        private float _activeDuration;
        private float _cooldownRemaining;
        private float _cooldownTotal = TrackedCooldownSec;
        private float _externalCooldownMult = 1f;
        private float _postShieldVisualTimer;
        private float _postShieldVisualTotal;
        private float _inputGraceTimer;
        private float _visualLiftY;

        private Vector3 _dashDir = Vector3.forward;
        private Vector3 _startPos;
        private Vector3 _targetPos;
        private float _lastProgress01;

        public HullLocomotionType CurrentHullClass => _currentHullClass;
        public bool IsAbilityActive => _isActive;
        public bool IsMovementOverridden => _isActive;
        public float CooldownRemaining => _cooldownRemaining;
        public float CooldownTotal => _cooldownTotal;
        public float CooldownProgress01 => _cooldownTotal > 0.001f ? Mathf.Clamp01(1f - _cooldownRemaining / _cooldownTotal) : 1f;
        public bool CanActivate => !_isActive && _cooldownRemaining <= 0f && _playerHealth != null && !_playerHealth.IsDead;
        public float VisualLiftOffsetY => _visualLiftY;
        public float TotalHullAbilityDamageDealt { get; private set; }

        public event Action<HullLocomotionType, float> OnHullAbilityDamageDealt;
        public event Action<HullLocomotionType> OnHullClassChanged;

        public static float GetCooldownForClass(HullLocomotionType hullClass)
        {
            return hullClass switch
            {
                HullLocomotionType.Walker => WalkerCooldownSec,
                HullLocomotionType.Hover => HoverCooldownSec,
                _ => TrackedCooldownSec
            };
        }

        public static Color GetAccentColorForClass(HullLocomotionType hullClass)
        {
            return hullClass switch
            {
                HullLocomotionType.Walker => WalkerColor,
                HullLocomotionType.Hover => HoverColor,
                _ => TrackedColor
            };
        }

        public void Init(
            ModularTankAssembler assembler,
            TankMovement3D movement,
            PlayerTankController3D playerHealth,
            RunStatsCalculator stats,
            PoolService pools,
            SpatialHashGridXZ enemyGrid,
            InfiniteBiomeChunkStreamer biomeStreamer,
            TopDownCameraRig3D cameraRig,
            HitSparkPool3D hitSparks,
            GameObject explosionPrefab,
            GameObject shockwavePrefab,
            int obstacleMask)
        {
            _assembler = assembler;
            _movement = movement;
            _playerHealth = playerHealth;
            _stats = stats;
            _pools = pools;
            _enemyGrid = enemyGrid;
            _biomeStreamer = biomeStreamer;
            _cameraRig = cameraRig;
            _hitSparks = hitSparks;
            _explosionPrefab = explosionPrefab;
            _shockwavePrefab = shockwavePrefab;
            _obstacleMask = obstacleMask;

            EnsureAuraVisualBuilt();
            SyncHullClass(resetCooldown: true);
        }

        public void SetObstacleLayerMask(int mask)
        {
            _obstacleMask = mask;
        }

        public void SetInputGrace(float seconds)
        {
            if (seconds > _inputGraceTimer) _inputGraceTimer = seconds;
        }

        public void ResetForNewRun()
        {
            CancelActiveState();
            TotalHullAbilityDamageDealt = 0f;
            _cooldownRemaining = 0f;
            _inputGraceTimer = 0f;
            SyncHullClass(resetCooldown: true);
        }

        public void Deactivate()
        {
            CancelActiveState();
            _cooldownRemaining = 0f;
            _inputGraceTimer = 0f;
        }

        public void SetCooldownMultiplier(float mult)
        {
            _externalCooldownMult = Mathf.Clamp(mult, 0.35f, 1.5f);
            _cooldownTotal = GetCooldownForClass(_currentHullClass) * _externalCooldownMult;
            if (_cooldownRemaining > _cooldownTotal)
            {
                _cooldownRemaining = _cooldownTotal;
            }
        }

        public void SyncHullClass(bool resetCooldown)
        {
            HullLocomotionType nextClass = _assembler != null ? _assembler.CurrentLocomotionType : HullLocomotionType.Tracked;
            bool changed = nextClass != _currentHullClass;
            if (changed)
            {
                CancelActiveState();
                _currentHullClass = nextClass;
            }

            _cooldownTotal = GetCooldownForClass(_currentHullClass) * _externalCooldownMult;
            if (resetCooldown || changed)
            {
                _cooldownRemaining = 0f;
            }

            if (changed)
            {
                OnHullClassChanged?.Invoke(_currentHullClass);
            }
        }

        public void TickAbility(float dt, bool isMobile)
        {
            if (dt <= 0f) return;

            SyncHullClass(resetCooldown: false);

            if (_inputGraceTimer > 0f)
            {
                _inputGraceTimer -= dt;
                if (_inputGraceTimer < 0f) _inputGraceTimer = 0f;
            }

            if (_cooldownRemaining > 0f && !_isActive)
            {
                _cooldownRemaining -= dt;
                if (_cooldownRemaining < 0f) _cooldownRemaining = 0f;
            }

            if (!_isActive && _inputGraceTimer <= 0f && !isMobile && CanActivate && CheckDesktopInputPressed())
            {
                TryActivate();
            }

            if (_isActive)
            {
                TickActiveAbility(dt);
            }

            TickAuraVisual(dt);
        }

        public bool TryActivate()
        {
            SyncHullClass(resetCooldown: false);
            if (!CanActivate) return false;

            _activeAbilityClass = _currentHullClass;
            _hitTargetCount = 0;
            _activeElapsed = 0f;
            _lastProgress01 = 0f;
            _visualLiftY = 0f;

            Vector3 dir = ResolveAbilityDirection();
            _dashDir = dir;
            _startPos = ClampWorldBounds(transform.position);
            _startPos.y = 0f;
            transform.position = _startPos;

            float hullRadius = _playerHealth != null ? _playerHealth.HullRadius : 1.15f;

            switch (_activeAbilityClass)
            {
                case HullLocomotionType.Tracked:
                    _activeDuration = TrackedDurationSec;
                    _targetPos = _startPos + _dashDir * TrackedDistance;
                    _isActive = true;
                    _playerHealth?.GrantInvulnerability(TrackedDurationSec + TrackedPostShieldSec);
                    _playerHealth?.SetTacticalIntangible(false);
                    _postShieldVisualTotal = TrackedDurationSec + TrackedPostShieldSec;
                    _postShieldVisualTimer = _postShieldVisualTotal;
                    SpawnRingVfx(_startPos, 0.8f, 3.6f, TrackedColor, 0.24f);
                    _cameraRig?.AddTrauma(0.14f);
                    GameBootstrapper.Instance?.Audio?.PlayHullTacticalAbility(HullLocomotionType.Tracked);
                    break;

                case HullLocomotionType.Walker:
                    _activeDuration = WalkerDurationSec;
                    Vector3 desiredLand = ClampWorldBounds(_startPos + _dashDir * WalkerDistance);
                    _biomeStreamer?.UpdateChunksAround(desiredLand);
                    _targetPos = ResolveSafeLandingPointXZ(_startPos, desiredLand, hullRadius);
                    _isActive = true;
                    _playerHealth?.GrantInvulnerability(WalkerDurationSec + 0.08f);
                    _playerHealth?.SetTacticalIntangible(true);
                    _postShieldVisualTimer = 0f;
                    SpawnRingVfx(_startPos, 0.6f, 2.8f, WalkerColor, 0.22f);
                    _assembler?.WalkerAnimator?.TriggerStompDip(0.16f);
                    GameBootstrapper.Instance?.Audio?.PlayHullTacticalAbility(HullLocomotionType.Walker);
                    break;

                case HullLocomotionType.Hover:
                    _activeDuration = HoverDurationSec;
                    Vector3 desiredExit = ClampWorldBounds(_startPos + _dashDir * HoverDistance);
                    _biomeStreamer?.UpdateChunksAround(desiredExit);
                    _targetPos = ResolveSafeLandingPointXZ(_startPos, desiredExit, hullRadius);
                    _isActive = true;
                    _playerHealth?.GrantInvulnerability(HoverDurationSec + HoverPostInvulnSec);
                    _playerHealth?.SetTacticalIntangible(true);
                    _postShieldVisualTotal = HoverDurationSec + HoverPostInvulnSec;
                    _postShieldVisualTimer = _postShieldVisualTotal;
                    TriggerHoverPhaseImpulse(_startPos, HoverPulseRadius);
                    GameBootstrapper.Instance?.Audio?.PlayHullTacticalAbility(HullLocomotionType.Hover);
                    break;
            }

            if (_dashDir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(_dashDir, Vector3.up);
            }

            RunSessionController.Instance?.DailyContracts?.RecordHullAbilityUsed();
            return true;
        }

        private void TickActiveAbility(float dt)
        {
            _activeElapsed += dt;
            float t = _activeDuration > 0.0001f ? Mathf.Clamp01(_activeElapsed / _activeDuration) : 1f;
            float hullRadius = _playerHealth != null ? _playerHealth.HullRadius : 1.15f;

            switch (_activeAbilityClass)
            {
                case HullLocomotionType.Tracked:
                    TickTrackedRammingDash(t, hullRadius);
                    break;

                case HullLocomotionType.Walker:
                    TickWalkerSeismicLeap(t, hullRadius);
                    break;

                case HullLocomotionType.Hover:
                    TickHoverPhaseDash(t, hullRadius);
                    break;
            }

            if (t >= 1f)
            {
                FinishActiveAbility(hullRadius);
            }
        }

        private void TickTrackedRammingDash(float t, float hullRadius)
        {
            // Ease-out прогресс для мощного стартового импульса и контролируемой остановки
            float eased = 1f - (1f - t) * (1f - t);
            float deltaProgress = Mathf.Max(0f, eased - _lastProgress01);
            _lastProgress01 = eased;

            float stepDist = TrackedDistance * deltaProgress;
            Vector3 curPos = transform.position;
            MoveWithObstacleSubsteps(ref curPos, _dashDir, stepDist, hullRadius);
            transform.position = curPos;

            float dmg = (_stats != null ? _stats.Get(StatType.Damage) : 16f) * TrackedDamageMult;
            ApplyTrackedRammingHits(curPos, hullRadius, dmg);
        }

        private void TickWalkerSeismicLeap(float t, float hullRadius)
        {
            Vector3 nextPos = Vector3.Lerp(_startPos, _targetPos, t);
            nextPos = ClampWorldBounds(nextPos);
            nextPos.y = 0f;
            transform.position = nextPos;
            _visualLiftY = 4f * t * (1f - t) * WalkerPeakHeightY;
        }

        private void TickHoverPhaseDash(float t, float hullRadius)
        {
            // Сверхбыстрый плавный сдвиг с лёгким ускорением/выходом
            float smooth = t * t * (3f - 2f * t);
            Vector3 nextPos = Vector3.Lerp(_startPos, _targetPos, smooth);
            nextPos = ClampWorldBounds(nextPos);
            nextPos.y = 0f;
            transform.position = nextPos;

            // Снос вражеских пуль и урон врагам вдоль линии рывка
            if (_pools != null)
            {
                EnemyProjectile3D.DestroyInRadius(nextPos, HoverPulseRadius, _pools, _explosionPrefab);
            }
            float dmg = (_stats != null ? _stats.Get(StatType.Damage) : 16f) * HoverDamageMult;
            ApplyHoverLineDamage(nextPos, Mathf.Max(HoverPulseRadius * 0.85f, hullRadius + 1.35f), dmg);
        }

        private void FinishActiveAbility(float hullRadius)
        {
            _isActive = false;
            _visualLiftY = 0f;
            _cooldownTotal = GetCooldownForClass(_currentHullClass) * _externalCooldownMult;
            _cooldownRemaining = _cooldownTotal;

            Vector3 finalPos = ClampWorldBounds(transform.position);
            finalPos.y = 0f;
            _biomeStreamer?.UpdateChunksAround(finalPos);

            if (_activeAbilityClass == HullLocomotionType.Walker || _activeAbilityClass == HullLocomotionType.Hover)
            {
                if (HasObstacleOverlap(finalPos, hullRadius))
                {
                    finalPos = ResolveSafeLandingPointXZ(_startPos, finalPos, hullRadius);
                }
                else
                {
                    ObstacleCollisionHelper.PushOutOfObstacles(ref finalPos, hullRadius, _obstacleMask);
                }
                finalPos.y = 0f;
                transform.position = finalPos;
            }

            _playerHealth?.SetTacticalIntangible(false);

            if (_activeAbilityClass == HullLocomotionType.Walker)
            {
                ExecuteWalkerLandingSlam(finalPos);
            }
            else if (_activeAbilityClass == HullLocomotionType.Hover)
            {
                TriggerHoverPhaseImpulse(finalPos, HoverPulseRadius);
                _playerHealth?.GrantInvulnerability(HoverPostInvulnSec);
            }
            else if (_activeAbilityClass == HullLocomotionType.Tracked)
            {
                _playerHealth?.GrantInvulnerability(TrackedPostShieldSec);
            }
        }

        private void ApplyTrackedRammingHits(Vector3 tankPos, float hullRadius, float damage)
        {
            if (_enemyGrid == null) return;
            float queryRadius = hullRadius + 1.5f;
            int count = _enemyGrid.QueryRadiusNonAlloc(tankPos.x, tankPos.z, queryRadius, _enemyQueryBuffer);
            for (int i = 0; i < count; i++)
            {
                int targetId = _enemyQueryBuffer[i];
                if (HasAlreadyHit(targetId)) continue;

                ICombatTarget target = CombatTargetRegistry.Get(targetId);
                if (target == null || !target.IsTargetAlive) continue;

                Vector3 toTarget = target.TargetPosition - tankPos;
                toTarget.y = 0f;
                float hitRadius = hullRadius + target.TargetHitRadius + 0.35f;
                if (toTarget.sqrMagnitude > hitRadius * hitRadius) continue;

                MarkHit(targetId);
                DealHullAbilityDamage(HullLocomotionType.Tracked, target, damage, false);

                if (target is HoverEnemyController3D enemy)
                {
                    // Сильно отбрасываем врагов в стороны от линии тарана, пробивая дорогу из окружения
                    Vector3 sideRight = new Vector3(-_dashDir.z, 0f, _dashDir.x);
                    float sideSign = Vector3.Dot(toTarget, sideRight) >= 0f ? 1f : -1f;
                    Vector3 knockDir = (sideRight * (sideSign * 0.82f) + _dashDir * 0.58f).normalized;
                    enemy.ApplyKnockback(knockDir, TrackedKnockbackDist);
                }

                Vector3 sparkPos = target.TargetPosition;
                sparkPos.y = Mathf.Max(0.7f, sparkPos.y + 0.5f);
                _hitSparks?.SpawnColoredHit(sparkPos, _dashDir, TrackedColor, Color.white, 5, 1.15f);
                _cameraRig?.AddTrauma(0.06f);
            }
        }

        private void ExecuteWalkerLandingSlam(Vector3 landPos)
        {
            float dmg = (_stats != null ? _stats.Get(StatType.Damage) : 16f) * WalkerDamageMult;

            if (_enemyGrid != null)
            {
                int count = _enemyGrid.QueryRadiusNonAlloc(landPos.x, landPos.z, WalkerSlamRadius, _enemyQueryBuffer);
                for (int i = 0; i < count; i++)
                {
                    int targetId = _enemyQueryBuffer[i];
                    if (HasAlreadyHit(targetId)) continue;

                    ICombatTarget target = CombatTargetRegistry.Get(targetId);
                    if (target == null || !target.IsTargetAlive) continue;

                    Vector3 delta = target.TargetPosition - landPos;
                    delta.y = 0f;
                    float effRadius = WalkerSlamRadius + target.TargetHitRadius * 0.5f;
                    if (delta.sqrMagnitude > effRadius * effRadius) continue;

                    MarkHit(targetId);
                    DealHullAbilityDamage(HullLocomotionType.Walker, target, dmg, false);

                    if (target is HoverEnemyController3D enemy)
                    {
                        Vector3 push = delta.sqrMagnitude > 0.0001f ? delta : _dashDir;
                        enemy.ApplyKnockback(push, WalkerKnockbackDist);
                        enemy.ApplySlow(WalkerSlowMult, WalkerSlowDuration);
                    }
                    else if (target is IStatusEffectTarget statusTarget)
                    {
                        statusTarget.ApplySlow(WalkerSlowMult, WalkerSlowDuration);
                    }
                }
            }

            _assembler?.WalkerAnimator?.TriggerStompDip(0.24f);
            SpawnRingVfx(landPos, 0.9f, WalkerSlamRadius * 2.05f, WalkerColor, 0.34f);
            SpawnExplosionVfx(landPos, 2.3f, WalkerColor, 0.24f);
            _cameraRig?.AddTrauma(0.32f);
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
        }

        private void TriggerHoverPhaseImpulse(Vector3 centerPos, float radius)
        {
            if (_pools != null)
            {
                EnemyProjectile3D.DestroyInRadius(centerPos, radius, _pools, _explosionPrefab);
            }

            float dmg = (_stats != null ? _stats.Get(StatType.Damage) : 16f) * HoverDamageMult;
            ApplyHoverLineDamage(centerPos, radius, dmg);
            SpawnRingVfx(centerPos, 0.65f, radius * 2.05f, HoverColor, 0.24f);
            SpawnExplosionVfx(centerPos, 1.35f, HoverColor, 0.16f);
        }

        private void ApplyHoverLineDamage(Vector3 centerPos, float radius, float damage)
        {
            if (_enemyGrid == null) return;
            int count = _enemyGrid.QueryRadiusNonAlloc(centerPos.x, centerPos.z, radius, _enemyQueryBuffer);
            for (int i = 0; i < count; i++)
            {
                int targetId = _enemyQueryBuffer[i];
                if (HasAlreadyHit(targetId)) continue;

                ICombatTarget target = CombatTargetRegistry.Get(targetId);
                if (target == null || !target.IsTargetAlive) continue;

                Vector3 delta = target.TargetPosition - centerPos;
                delta.y = 0f;
                float effRadius = radius + target.TargetHitRadius * 0.45f;
                if (delta.sqrMagnitude > effRadius * effRadius) continue;

                MarkHit(targetId);
                DealHullAbilityDamage(HullLocomotionType.Hover, target, damage, false);

                Vector3 sparkPos = target.TargetPosition;
                sparkPos.y = Mathf.Max(0.7f, sparkPos.y + 0.5f);
                _hitSparks?.SpawnColoredHit(sparkPos, _dashDir, HoverColor, Color.white, 4, 1.0f);
            }
        }

        /// <summary>
        /// Единая помеченная точка нанесения урона от активной способности корпуса
        /// (для учёта в статистике урона «Корпус/Мифик» на следующем этапе).
        /// </summary>
        public void DealHullAbilityDamage(HullLocomotionType hullClass, ICombatTarget target, float damage, bool isCrit = false)
        {
            if (target == null || !target.IsTargetAlive || damage <= 0f) return;
            DamageSourceCategory prevSrc = RunSessionController.ActiveDamageSource;
            RunSessionController.ActiveDamageSource = DamageSourceCategory.AbilitiesAndMythic;
            target.ApplyDamage(damage, isCrit);
            RunSessionController.ActiveDamageSource = prevSrc;
            TotalHullAbilityDamageDealt += damage;
            OnHullAbilityDamageDealt?.Invoke(hullClass, damage);
            PlayerDroneController3D.NotifyWeaponDamageDealt(target, damage, isCrit);
        }

        private void MoveWithObstacleSubsteps(ref Vector3 pos, Vector3 dir, float totalDistance, float hullRadius)
        {
            if (totalDistance <= 0.0001f) return;
            int steps = Mathf.Max(1, Mathf.CeilToInt(totalDistance / SubStepMaxDist));
            float stepLen = totalDistance / steps;

            for (int s = 0; s < steps; s++)
            {
                Vector3 candidate = ClampWorldBounds(pos + dir * stepLen);
                candidate.y = 0f;
                _biomeStreamer?.UpdateChunksAround(candidate);

                if (_obstacleMask != 0)
                {
                    ObstacleCollisionHelper.ResolveOverlapXZ(ref candidate, hullRadius, _obstacleMask, out _, out _);
                    _movement?.ResolveObstacleCollisionsPublic(ref candidate, hullRadius);
                }

                candidate = ClampWorldBounds(candidate);
                candidate.y = 0f;
                pos = candidate;
            }
        }

        private Vector3 ResolveSafeLandingPointXZ(Vector3 originPos, Vector3 desiredPos, float hullRadius)
        {
            desiredPos = ClampWorldBounds(desiredPos);
            desiredPos.y = 0f;
            if (_obstacleMask == 0) return desiredPos;

            if (!HasObstacleOverlap(desiredPos, hullRadius)) return desiredPos;

            // 1. Пробуем мягко вытолкнуть из задетого препятствия на ближайшую свободную точку
            Vector3 pushed = desiredPos;
            for (int i = 0; i < 4; i++)
            {
                ObstacleCollisionHelper.ResolveOverlapXZ(ref pushed, hullRadius, _obstacleMask, out _, out _);
                if (!HasObstacleOverlap(pushed, hullRadius))
                {
                    pushed = ClampWorldBounds(pushed);
                    pushed.y = 0f;
                    return pushed;
                }
            }

            // 2. Проверяем 8 радиальных смещений вокруг целевой точки
            float ringR = hullRadius * 1.45f;
            for (int ring = 1; ring <= 2; ring++)
            {
                float r = ringR * ring;
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * (Mathf.PI * 0.25f);
                    Vector3 cand = ClampWorldBounds(new Vector3(desiredPos.x + Mathf.Cos(ang) * r, 0f, desiredPos.z + Mathf.Sin(ang) * r));
                    if (!HasObstacleOverlap(cand, hullRadius)) return cand;
                }
            }

            // 3. Откат по траектории (остановка перед непроходимым барьером)
            for (int step = 8; step >= 1; step--)
            {
                float frac = step / 10f;
                Vector3 backCand = Vector3.Lerp(originPos, desiredPos, frac);
                backCand = ClampWorldBounds(backCand);
                backCand.y = 0f;
                if (!HasObstacleOverlap(backCand, hullRadius)) return backCand;
            }

            originPos = ClampWorldBounds(originPos);
            originPos.y = 0f;
            return originPos;
        }

        private bool HasObstacleOverlap(Vector3 pos, float radius)
        {
            if (_obstacleMask == 0) return false;
            Vector3 probe = new Vector3(pos.x, 0.7f, pos.z);
            int count = Physics.OverlapSphereNonAlloc(probe, radius, _obstacleBuffer, _obstacleMask, QueryTriggerInteraction.Ignore);
            return count > 0;
        }

        private static Vector3 ClampWorldBounds(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, -MaxWorldCoord, MaxWorldCoord);
            pos.z = Mathf.Clamp(pos.z, -MaxWorldCoord, MaxWorldCoord);
            pos.y = 0f;
            return pos;
        }

        private Vector3 ResolveAbilityDirection()
        {
            if (_movement != null && _movement.MoveDirection.sqrMagnitude > 0.01f)
            {
                Vector3 md = _movement.MoveDirection;
                md.y = 0f;
                if (md.sqrMagnitude > 0.0001f) return md.normalized;
            }

            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            return fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;
        }

        private static bool CheckDesktopInputPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUi) return true;
            }

            return false;
        }

        private bool HasAlreadyHit(int targetId)
        {
            for (int i = 0; i < _hitTargetCount; i++)
            {
                if (_hitTargetIds[i] == targetId) return true;
            }
            return false;
        }

        private void MarkHit(int targetId)
        {
            if (_hitTargetCount < _hitTargetIds.Length)
            {
                _hitTargetIds[_hitTargetCount++] = targetId;
            }
        }

        private void CancelActiveState()
        {
            _isActive = false;
            _activeElapsed = 0f;
            _visualLiftY = 0f;
            _postShieldVisualTimer = 0f;
            _hitTargetCount = 0;
            _playerHealth?.SetTacticalIntangible(false);
            if (_auraGo != null && _auraGo.activeSelf)
            {
                _auraGo.SetActive(false);
            }
        }

        private void SpawnRingVfx(Vector3 center, float startDiameter, float endDiameter, Color color, float duration)
        {
            if (_pools == null || _shockwavePrefab == null) return;
            Vector3 ringPos = new Vector3(center.x, 0.14f, center.z);
            ShockwaveRingVfx3D ring = _pools.Get<ShockwaveRingVfx3D>(_shockwavePrefab, ringPos, Quaternion.Euler(90f, 0f, 0f));
            if (ring != null)
            {
                ring.Play(_pools, startDiameter, endDiameter, color, duration);
            }
        }

        private void SpawnExplosionVfx(Vector3 center, float radius, Color color, float duration)
        {
            if (_pools == null || _explosionPrefab == null) return;
            Vector3 fxPos = new Vector3(center.x, 0.45f, center.z);
            Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, fxPos, Quaternion.identity);
            if (fx != null)
            {
                fx.Play(_pools, radius, color, duration);
            }
        }

        private void EnsureAuraVisualBuilt()
        {
            if (_auraGo != null) return;
            _auraMpb = new MaterialPropertyBlock();

            GameObject tempSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh sphereMesh = tempSphere.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tempSphere);

            _auraGo = new GameObject("HullTacticalAuraVfx");
            _auraGo.transform.SetParent(transform, false);
            _auraGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            _auraGo.transform.localScale = new Vector3(3.05f, 1.85f, 3.35f);

            MeshFilter mf = _auraGo.AddComponent<MeshFilter>();
            mf.sharedMesh = sphereMesh;

            MeshRenderer mr = _auraGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Material shieldMat = Resources.Load<Material>("Materials/Mat_EnergyShield");
            if (shieldMat != null)
            {
                mr.sharedMaterial = shieldMat;
                _auraUsesShieldShader = true;
            }
            else if (_explosionPrefab != null)
            {
                Renderer expRend = _explosionPrefab.GetComponentInChildren<Renderer>(true);
                if (expRend != null) mr.sharedMaterial = expRend.sharedMaterial;
                _auraUsesShieldShader = false;
            }

            _auraRenderer = mr;
            _auraGo.SetActive(false);
        }

        private void TickAuraVisual(float dt)
        {
            if (_auraGo == null || _auraRenderer == null) return;

            if (_postShieldVisualTimer > 0f)
            {
                _postShieldVisualTimer -= dt;
                if (_postShieldVisualTimer <= 0f)
                {
                    _postShieldVisualTimer = 0f;
                    if (_auraGo.activeSelf) _auraGo.SetActive(false);
                    return;
                }

                if (!_auraGo.activeSelf) _auraGo.SetActive(true);
                float alpha01 = _postShieldVisualTotal > 0.01f ? Mathf.Clamp01(_postShieldVisualTimer / _postShieldVisualTotal) : 1f;
                Color c = _activeAbilityClass == HullLocomotionType.Hover ? HoverColor : TrackedColor;

                _auraMpb.Clear();
                if (_auraUsesShieldShader)
                {
                    _auraMpb.SetColor(BaseColorId, c);
                    _auraMpb.SetColor(RimColorId, Color.Lerp(c, Color.white, 0.45f));
                    _auraMpb.SetFloat(CenterAlphaId, 0.08f * alpha01);
                    _auraMpb.SetFloat(EdgeAlphaId, 0.65f * alpha01);
                }
                else
                {
                    Color faded = c;
                    faded.a = 0.36f * alpha01;
                    _auraMpb.SetColor(BaseColorId, faded);
                    _auraMpb.SetColor(EmissionColorId, c * (1.8f * alpha01));
                }
                _auraRenderer.SetPropertyBlock(_auraMpb);
            }
            else if (_auraGo.activeSelf)
            {
                _auraGo.SetActive(false);
            }
        }
    }
}
