using Game.Combat;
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

        private readonly Collider[] _overlapHits = new Collider[8];
        private TrackDustPool3D _trackDustPool;
        private Vector2 _mobileJoystickInput;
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
        private Transform _lastHullRoot;

        public Vector3 MoveDirection { get; private set; }
        public bool IsMoving { get; private set; }

        public void SetObstacleLayerMask(LayerMask mask) => obstacleMask = mask;

        public void SetTrackDustPool(TrackDustPool3D pool) => _trackDustPool = pool;

        public void SetJoystickInput(Vector2 input)
        {
            _mobileJoystickInput = input;
        }

        public void ApplySlow(float multiplier, float duration)
        {
            if (duration <= 0f) return;
            float clamped = Mathf.Clamp(multiplier, 0.1f, 1f);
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
            _trackDustTimer = 0f;

            if (_lastHullRoot != null && _lastHullRoot != transform)
            {
                _lastHullRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            _lastHullRoot = null;
        }

        public void TickMovement(float speed, float hullTurnSpeed, float hullRadius, float dt)
        {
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

            if (!IsMoving)
            {
                MoveDirection = Vector3.zero;
                _yawRateDegPerSec = 0f;
                return;
            }

            Vector3 dir = new Vector3(raw.x, 0f, raw.y);
            MoveDirection = dir;

            // Поворот только корневого объекта танка + расчёт угловой скорости для центробежного крена
            Vector3 prevForward = transform.forward;
            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, hullTurnSpeed * dt);
            float yawDelta = Vector3.SignedAngle(prevForward, transform.forward, Vector3.up);
            _yawRateDegPerSec = dt > 0.0001f ? yawDelta / dt : 0f;

            float effSpeed = speed * _externalSpeedFactor;
            Vector3 nextPos = transform.position + dir * (effSpeed * dt);
            nextPos.y = 0f;

            ResolveObstacleCollisions(ref nextPos, hullRadius);
            transform.position = nextPos;

            TickTrackDustSpawn(hullRadius, dt);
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
        public void TickVisualSuspension(Transform hullRoot, float recoilPitchDeg, float dt)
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

            // 3. Микро-вибрация двигателя на холостом ходу (±0.012 м по оси Y)
            float targetVibBlend = IsMoving ? 0.15f : 1f;
            _idleVibrationBlend = Mathf.Lerp(_idleVibrationBlend, targetVibBlend, 1f - Mathf.Exp(-8f * dt));
            _idleVibrationPhase += dt * idleVibrationFreq;
            if (_idleVibrationPhase > 62.83185f) _idleVibrationPhase -= 62.83185f;
            float vibY = Mathf.Sin(_idleVibrationPhase) * idleVibrationAmp * _idleVibrationBlend;

            // В левосторонней СК Unity отрицательный X поднимает нос (+Z) вверх, положительный — клюёт вниз
            float finalPitchX = -(_suspensionPitchDeg + recoilPitchDeg);
            hullRoot.localPosition = new Vector3(0f, vibY, 0f);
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
