using Game.Combat;
using Game.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Tank
{
    /// <summary>
    /// Перемещение корпуса танка в 3D (плоскость XZ) со сглаженным разворотом
    /// и раскладно-независимыми клавишами WASD/Стрелки (п. 1.6.2.4) + виртуальный джойстик.
    /// </summary>
    public sealed class TankMovement3D : MonoBehaviour
    {
        [SerializeField] private LayerMask obstacleMask;

        [Header("Secondary Motion (Visual Hull Only)")]
        [SerializeField] private float accelPitchDeg = 2.5f;
        [SerializeField] private float cruisePitchDeg = 0.65f;
        [SerializeField] private float brakePitchDeg = -3.5f;
        [SerializeField] private float pitchSpringStiffness = 140f;
        [SerializeField] private float pitchSpringDamping = 11f;
        [SerializeField] private float maxRollDeg = 4.5f;
        [SerializeField] private float rollYawSensitivity = 0.022f;
        [SerializeField] private float rollSmoothSpeed = 10f;
        [SerializeField] private float idleVibrationAmp = 0.012f;
        [SerializeField] private float idleVibrationFreq = 38f;

        [Header("Track Dust VFX (Pooled)")]
        [SerializeField] private float trackDustInterval = 0.15f;
        [SerializeField] private float trackDustDuration = 0.45f;
        [SerializeField] private float trackDustStartScale = 0.57f;
        [SerializeField] private float trackDustEndScale = 1.72f;
        [SerializeField] private Color trackDustColor = new Color(0.76f, 0.71f, 0.62f, 0.52f);

        [Header("Walker Locomotion")]
        [SerializeField] private float walkerTurnSpeedMult = 1.45f;
        [SerializeField] private float walkerSlowPenaltyFactor = 0.45f;
        [SerializeField] private float walkerSlowDurationFactor = 0.65f;
        [SerializeField] private float walkerKnockbackResistance = 0.75f;

        [Header("Hover Locomotion")]
        [SerializeField] private float hoverBobAmplitude = 0.085f;
        [SerializeField] private float hoverBobFreq = 2.6f;
        [SerializeField] private float hoverAccelRate = 10.5f;
        [SerializeField] private float hoverDragRate = 7.5f;
        [SerializeField] private float hoverMaxPitchDeg = 8.5f;
        [SerializeField] private float hoverMaxRollDeg = 10.0f;
        [SerializeField] private float hoverTiltSmoothSpeed = 7.5f;

        private readonly Collider[] _overlapHits = new Collider[8];
        private TrackDustPool3D _trackDustPool;
        private HullLocomotionType _locomotionType = HullLocomotionType.Tracked;
        private Vector2 _mobileJoystickInput;
        private Vector3 _currentVelocityXZ;
        private float _lastEffectiveSpeed = 5.4f;
        private float _currentSpeedRatio;
        private float _externalSpeedFactor = 1f;
        private float _frostSlowTimer;
        private float _trackDustTimer;

        private bool _wasMoving;
        private float _yawRateDegPerSec;
        private float _suspensionPitchDeg;
        private float _suspensionPitchVel;
        private float _pitchImpulseTimer;
        private float _pitchImpulseTarget;
        private float _currentRollDeg;
        private float _idleVibrationPhase;
        private float _idleVibrationBlend = 1f;
        private float _hoverBobPhase;
        private float _hoverPitchDeg;
        private float _hoverRollDeg;
        private Transform _lastHullRoot;

        public Vector3 MoveDirection { get; private set; }
        public Vector3 CurrentVelocity => _currentVelocityXZ;
        public float CurrentSpeedRatio => _currentSpeedRatio;
        public HullLocomotionType LocomotionType => _locomotionType;
        public float KnockbackResistance => _locomotionType == HullLocomotionType.Walker ? walkerKnockbackResistance : 0f;
        public bool IsMoving { get; private set; }

        public void SetObstacleLayerMask(LayerMask mask) => obstacleMask = mask;
        public LayerMask ObstacleLayerMask => obstacleMask;

        public void ResolveObstacleCollisionsPublic(ref Vector3 pos, float radius)
        {
            ResolveObstacleCollisions(ref pos, radius);
        }

        public void SetTrackDustPool(TrackDustPool3D pool)
        {
            _trackDustPool = pool;
            if (_trackDustPool != null)
            {
                _trackDustPool.IsEmissionEnabled = _locomotionType != HullLocomotionType.Hover;
            }
        }

        public void SetLocomotionType(HullLocomotionType type)
        {
            if (_locomotionType != type)
            {
                _locomotionType = type;
                _currentVelocityXZ = Vector3.zero;
                _currentSpeedRatio = 0f;
                _hoverPitchDeg = 0f;
                _hoverRollDeg = 0f;
            }
            if (_trackDustPool != null)
            {
                _trackDustPool.IsEmissionEnabled = type != HullLocomotionType.Hover;
            }
        }

        public void ApplyExternalImpulse(Vector3 impulseXZ)
        {
            impulseXZ.y = 0f;
            float scale = 1f - KnockbackResistance;
            if (scale <= 0.001f) return;
            _currentVelocityXZ += impulseXZ * scale;
        }

        public void SetJoystickInput(Vector2 input)
        {
            _mobileJoystickInput = input;
        }

        public void ApplySlow(float multiplier, float duration)
        {
            if (duration <= 0f) return;
            float clamped = Mathf.Clamp(multiplier, 0.1f, 1f);
            if (_locomotionType == HullLocomotionType.Walker)
            {
                clamped = Mathf.Lerp(1f, clamped, walkerSlowPenaltyFactor);
                duration *= walkerSlowDurationFactor;
            }
            if (_frostSlowTimer <= 0f)
            {
                _externalSpeedFactor = clamped;
                _frostSlowTimer = duration;
            }
            else
            {
                _externalSpeedFactor = Mathf.Min(_externalSpeedFactor, clamped);
                _frostSlowTimer = Mathf.Max(_frostSlowTimer, duration);
            }
        }

        public void ClearSlow()
        {
            _frostSlowTimer = 0f;
            _externalSpeedFactor = 1f;
        }

        public void ApplyFrostSlow(float duration, float factor = 0.55f)
        {
            ApplySlow(factor, duration);
        }

        public void ResetMovementState()
        {
            _mobileJoystickInput = Vector2.zero;
            _frostSlowTimer = 0f;
            _externalSpeedFactor = 1f;
            _currentVelocityXZ = Vector3.zero;
            _currentSpeedRatio = 0f;
            MoveDirection = Vector3.zero;
            IsMoving = false;
            _wasMoving = false;
            _yawRateDegPerSec = 0f;
            _suspensionPitchDeg = 0f;
            _suspensionPitchVel = 0f;
            _pitchImpulseTimer = 0f;
            _pitchImpulseTarget = 0f;
            _currentRollDeg = 0f;
            _idleVibrationPhase = 0f;
            _idleVibrationBlend = 1f;
            _hoverBobPhase = 0f;
            _hoverPitchDeg = 0f;
            _hoverRollDeg = 0f;
            _trackDustTimer = 0f;

            if (_lastHullRoot != null && _lastHullRoot != transform)
            {
                _lastHullRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            _lastHullRoot = null;
        }

        public void TickMovement(
            float speed,
            float hullTurnSpeed,
            float hullRadius,
            float dt,
            HullLocomotionType locomotionType = HullLocomotionType.Tracked,
            WalkerLegAnimator3D walkerAnimator = null,
            float walkerCrouchOffsetY = 0f)
        {
            if (_locomotionType != locomotionType)
            {
                SetLocomotionType(locomotionType);
            }

            if (_frostSlowTimer > 0f)
            {
                _frostSlowTimer -= dt;
                if (_frostSlowTimer <= 0f) _externalSpeedFactor = 1f;
            }

            Vector2 raw = _mobileJoystickInput;
            Keyboard kb = Keyboard.current;
            if (kb != null && raw.sqrMagnitude < 0.01f)
            {
                float x = 0f;
                float z = 0f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) z += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) z -= 1f;
                raw = new Vector2(x, z);
            }

            if (raw.sqrMagnitude > 1f) raw.Normalize();
            bool isMovingNow = raw.sqrMagnitude > 0.015f;

            // Импульсы разгона и торможения для пружины подвески
            if (isMovingNow && !_wasMoving)
            {
                _pitchImpulseTarget = accelPitchDeg;
                _pitchImpulseTimer = 0.16f;
                if (_suspensionPitchVel < 14f) _suspensionPitchVel = 14f;
            }
            else if (!isMovingNow && _wasMoving)
            {
                _pitchImpulseTarget = brakePitchDeg;
                _pitchImpulseTimer = 0.18f;
                if (_suspensionPitchVel > -24f) _suspensionPitchVel = -24f;
            }

            _wasMoving = isMovingNow;
            IsMoving = isMovingNow;

            Vector3 dir = isMovingNow ? new Vector3(raw.x, 0f, raw.y) : Vector3.zero;
            MoveDirection = dir;

            float effSpeed = Mathf.Max(0.1f, speed * _externalSpeedFactor);
            _lastEffectiveSpeed = effSpeed;

            if (isMovingNow)
            {
                // Поворот только корневого объекта танка + расчёт угловой скорости для центробежного крена
                float effTurnSpeed = _locomotionType == HullLocomotionType.Walker
                    ? hullTurnSpeed * walkerTurnSpeedMult
                    : hullTurnSpeed;
                Vector3 prevForward = transform.forward;
                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, effTurnSpeed * dt);
                float yawDelta = Vector3.SignedAngle(prevForward, transform.forward, Vector3.up);
                _yawRateDegPerSec = dt > 0.0001f ? yawDelta / dt : 0f;
            }
            else
            {
                _yawRateDegPerSec = 0f;
            }

            if (_locomotionType == HullLocomotionType.Hover)
            {
                // Контролируемая инерция и мягкое скольжение ховера без потери отзывчивости
                Vector3 targetVel = dir * effSpeed;
                float blendRate = isMovingNow ? hoverAccelRate : hoverDragRate;
                _currentVelocityXZ = Vector3.Lerp(_currentVelocityXZ, targetVel, 1f - Mathf.Exp(-blendRate * dt));
                if (!isMovingNow && _currentVelocityXZ.sqrMagnitude < 0.001f)
                {
                    _currentVelocityXZ = Vector3.zero;
                }

                float curSpeedMag = Mathf.Sqrt(_currentVelocityXZ.x * _currentVelocityXZ.x + _currentVelocityXZ.z * _currentVelocityXZ.z);
                _currentSpeedRatio = Mathf.Clamp01(curSpeedMag / effSpeed);

                if (curSpeedMag > 0.0005f)
                {
                    Vector3 nextPos = transform.position + _currentVelocityXZ * dt;
                    nextPos.y = 0f;
                    ResolveObstacleCollisions(ref nextPos, hullRadius);
                    transform.position = nextPos;
                }
                return;
            }

            if (!isMovingNow)
            {
                _currentVelocityXZ = Vector3.zero;
                _currentSpeedRatio = 0f;
                if (_locomotionType == HullLocomotionType.Walker && walkerAnimator != null)
                {
                    walkerAnimator.TickBattleAnimation(0f, 0f, false, walkerCrouchOffsetY, dt);
                }
                return;
            }

            _currentVelocityXZ = dir * effSpeed;
            _currentSpeedRatio = Mathf.Clamp01(raw.magnitude * _externalSpeedFactor);

            Vector3 prevPos = transform.position;
            Vector3 movedPos = prevPos + _currentVelocityXZ * dt;
            movedPos.y = 0f;
            ResolveObstacleCollisions(ref movedPos, hullRadius);
            transform.position = movedPos;

            if (_locomotionType == HullLocomotionType.Walker)
            {
                if (walkerAnimator != null)
                {
                    float dx = movedPos.x - prevPos.x;
                    float dz = movedPos.z - prevPos.z;
                    float actualDistMoved = Mathf.Sqrt(dx * dx + dz * dz);
                    // Учитываем и переступание при резком развороте корпуса на месте
                    float turnArc = Mathf.Abs(_yawRateDegPerSec * Mathf.Deg2Rad * dt) * (hullRadius * 0.45f);
                    float stepDist = actualDistMoved + turnArc;
                    float actualSpeed = dt > 0.0001f ? (stepDist / dt) : effSpeed;

                    walkerAnimator.TickBattleAnimation(stepDist, actualSpeed, true, walkerCrouchOffsetY, dt);
                    if (walkerAnimator.ConsumeStepEvent() && _trackDustPool != null)
                    {
                        Vector3 footPos = transform.position - transform.forward * (hullRadius * 0.25f);
                        footPos.y = 0.03f;
                        Color softDust = trackDustColor;
                        softDust.a *= 0.55f;
                        _trackDustPool.SpawnStepPuff(
                            footPos,
                            trackDustStartScale * 0.65f,
                            trackDustEndScale * 0.85f,
                            trackDustDuration * 0.72f,
                            softDust);
                    }
                }
            }
            else
            {
                TickTrackDustSpawn(hullRadius, dt);
            }
        }

        private void TickTrackDustSpawn(float hullRadius, float dt)
        {
            if (_trackDustPool == null) return;

            _trackDustTimer -= dt;
            if (_trackDustTimer > 0f) return;

            _trackDustTimer = trackDustInterval;
            float halfTrackWidth = hullRadius * 0.68f;
            float rearOffset = hullRadius * 0.92f;
            Vector3 rearCenter = transform.position - transform.forward * rearOffset;
            rearCenter.y = 0.035f;
            Vector3 rightOffset = transform.right * halfTrackWidth;

            float leftScaleJitter = Random.Range(0.9f, 1.1f);
            float rightScaleJitter = Random.Range(0.9f, 1.1f);

            _trackDustPool.Spawn(
                rearCenter - rightOffset,
                Random.Range(0f, 360f),
                trackDustStartScale * leftScaleJitter,
                trackDustEndScale * leftScaleJitter,
                trackDustDuration,
                trackDustColor);

            _trackDustPool.Spawn(
                rearCenter + rightOffset,
                Random.Range(0f, 360f),
                trackDustStartScale * rightScaleJitter,
                trackDustEndScale * rightScaleJitter,
                trackDustDuration,
                trackDustColor);
        }

        /// <summary>
        /// Применяет вторичные движения (крен разгона/торможения, центробежный крен в повороте,
        /// отдачу от выстрела и микро-вибрацию двигателя на холостом ходу) строго к дочернему мешу корпуса.
        /// </summary>
        public void TickVisualSuspension(
            Transform hullRoot,
            float recoilPitchDeg,
            float dt,
            HullLocomotionType locomotionType = HullLocomotionType.Tracked,
            WalkerLegAnimator3D walkerAnimator = null,
            float extraVisualOffsetY = 0f)
        {
            if (hullRoot == null || hullRoot == transform) return;

            if (_lastHullRoot != hullRoot)
            {
                if (_lastHullRoot != null && _lastHullRoot != transform)
                {
                    _lastHullRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                }
                _lastHullRoot = hullRoot;
            }

            if (locomotionType == HullLocomotionType.Hover)
            {
                // Плавное синусоидальное парение по Y (~0.085 м) + динамический pitch/roll по вектору движения
                _hoverBobPhase += dt * hoverBobFreq;
                if (_hoverBobPhase > 62.83185f) _hoverBobPhase -= 62.83185f;
                float bobY = Mathf.Sin(_hoverBobPhase) * hoverBobAmplitude;

                float refSpeed = Mathf.Max(1f, _lastEffectiveSpeed);
                Vector3 localVel = transform.InverseTransformDirection(_currentVelocityXZ);
                float normZ = Mathf.Clamp(localVel.z / refSpeed, -1f, 1f);
                float normX = Mathf.Clamp(localVel.x / refSpeed, -1f, 1f);

                // Положительный X наклоняет нос (+Z) вперёд/вниз; отрицательный Z кренит правый борт (+X) вниз.
                float targetPitchX = normZ * hoverMaxPitchDeg - recoilPitchDeg * 0.65f;
                float targetRollZ = Mathf.Clamp(-normX * hoverMaxRollDeg - _yawRateDegPerSec * 0.022f, -hoverMaxRollDeg, hoverMaxRollDeg);
                float smooth = 1f - Mathf.Exp(-hoverTiltSmoothSpeed * dt);
                _hoverPitchDeg = Mathf.Lerp(_hoverPitchDeg, targetPitchX, smooth);
                _hoverRollDeg = Mathf.Lerp(_hoverRollDeg, targetRollZ, smooth);

                hullRoot.localPosition = new Vector3(0f, bobY + extraVisualOffsetY, 0f);
                hullRoot.localRotation = Quaternion.Euler(_hoverPitchDeg, 0f, _hoverRollDeg);
                return;
            }

            // 1. Пружина тангажа (Pitch): +2.5° при разгоне, -3.5° при остановке с пружинистым возвратом
            if (_pitchImpulseTimer > 0f)
            {
                _pitchImpulseTimer -= dt;
            }
            float targetPitch = _pitchImpulseTimer > 0f
                ? _pitchImpulseTarget
                : (IsMoving ? cruisePitchDeg : 0f);

            float springAccel = (targetPitch - _suspensionPitchDeg) * pitchSpringStiffness;
            _suspensionPitchVel += springAccel * dt;
            _suspensionPitchVel *= Mathf.Exp(-pitchSpringDamping * dt);
            _suspensionPitchDeg += _suspensionPitchVel * dt;
            _suspensionPitchDeg = Mathf.Clamp(_suspensionPitchDeg, -7f, 7f);

            // 2. Центробежный крен в поворотах (Roll, 3–5° по Z в противоположную сторону поворота)
            float targetRoll = IsMoving
                ? Mathf.Clamp(_yawRateDegPerSec * rollYawSensitivity, -maxRollDeg, maxRollDeg)
                : 0f;
            _currentRollDeg = Mathf.Lerp(_currentRollDeg, targetRoll, 1f - Mathf.Exp(-rollSmoothSpeed * dt));

            if (locomotionType == HullLocomotionType.Walker)
            {
                float bobY = walkerAnimator != null ? walkerAnimator.BodyBobOffsetY : 0f;
                float walkPitch = walkerAnimator != null ? walkerAnimator.BodyPitchOffsetDeg : 0f;
                float walkRoll = walkerAnimator != null ? walkerAnimator.BodyRollOffsetDeg : 0f;
                float walkerPitchX = -(_suspensionPitchDeg * 0.65f + recoilPitchDeg * 0.75f + walkPitch);
                hullRoot.localPosition = new Vector3(0f, bobY + extraVisualOffsetY, 0f);
                hullRoot.localRotation = Quaternion.Euler(walkerPitchX, 0f, _currentRollDeg * 0.65f + walkRoll);
                return;
            }

            // 3. Микро-вибрация двигателя на холостом ходу (±0.012 м по оси Y)
            float targetVibBlend = IsMoving ? 0.15f : 1f;
            _idleVibrationBlend = Mathf.Lerp(_idleVibrationBlend, targetVibBlend, 1f - Mathf.Exp(-8f * dt));
            _idleVibrationPhase += dt * idleVibrationFreq;
            if (_idleVibrationPhase > 62.83185f) _idleVibrationPhase -= 62.83185f;
            float vibY = Mathf.Sin(_idleVibrationPhase) * idleVibrationAmp * _idleVibrationBlend;

            // В левосторонней СК Unity отрицательный X поднимает нос (+Z) вверх, положительный — клюёт вниз
            float finalPitchX = -(_suspensionPitchDeg + recoilPitchDeg);
            hullRoot.localPosition = new Vector3(0f, vibY + extraVisualOffsetY, 0f);
            hullRoot.localRotation = Quaternion.Euler(finalPitchX, 0f, _currentRollDeg);
        }

        private void ResolveObstacleCollisions(ref Vector3 pos, float radius)
        {
            if (obstacleMask.value == 0) return;

            int count = Physics.OverlapSphereNonAlloc(pos + Vector3.up * 0.7f, radius, _overlapHits, obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapHits[i];
                if (col == null) continue;
                Vector3 closest = col.ClosestPoint(pos + Vector3.up * 0.7f);
                Vector3 delta = pos - closest;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist < radius && dist > 0.0001f)
                {
                    pos += (delta / dist) * (radius - dist);
                }
                else if (dist <= 0.0001f)
                {
                    Vector3 centerPush = pos - col.bounds.center;
                    centerPush.y = 0f;
                    if (centerPush.sqrMagnitude > 0.0001f)
                        pos += centerPush.normalized * radius * 0.5f;
                }
            }
        }
    }
}
