using UnityEngine;

namespace Game.Tank
{
    /// <summary>
    /// Лёгкий Zero-Allocation процедурный аниматор ног шагоходов (без Unity Animator).
    /// Поддерживает:
    /// - 2-ногого шагохода с обратным суставом (Strider: Leg_L -> Shin_L, Leg_R -> Shin_R)
    /// - 4-ногих шагоходов (Arachnid / Colossus: Leg_FL/FR/RL/RR -> Shin_FL/FR/RL/RR)
    /// Фаза шага жёстко привязана к реальному пройденному расстоянию танка (учитывает ВСЕ источники скорости:
    /// базу, модули, мета-апгрейды, карточки, замедления и упор в препятствия) — без проскальзывания ног.
    /// </summary>
    public sealed class WalkerLegAnimator3D : MonoBehaviour
    {
        private const float TwoPi = 6.2831853f;
        private const int MaxLegs = 4;

        private struct LegRig
        {
            public Transform LegTransform;
            public Transform ShinTransform;
            public Quaternion BaseLegLocalRot;
            public Quaternion BaseShinLocalRot;
            public Vector3 LegParentStrideAxis;
            public Vector3 LegParentLiftAxis;
            public Vector3 ShinParentBendAxis;
            public float PhaseOffset;
            public float YawSign;
            public bool Valid;
        }

        [Header("Gait Tuning (Auto-configured per hull archetype on Init)")]
        [SerializeField] private float baseStrideLengthMeters = 0.95f;
        [SerializeField] private float strideAngleDeg = 24f;
        [SerializeField] private float liftAngleDeg = 18f;
        [SerializeField] private float kneeBendDeg = 14f;
        [SerializeField] private float stanceSquashDeg = 3.5f;
        [SerializeField] private float bodyBobAmplitudeY = 0.045f;
        [SerializeField] private float bodyRollAmplitudeDeg = 1.6f;
        [SerializeField] private float idleBreathAmplitudeY = 0.012f;
        [SerializeField] private float idleBreathSpeed = 1.8f;
        [SerializeField] private float idleLegFlexDeg = 1.1f;
        [SerializeField] private float blendSmoothSpeed = 11f;

        private readonly LegRig[] _legs = new LegRig[MaxLegs];
        private Transform _hullRoot;
        private Vector3 _baseHullLocalPos;
        private int _legCount;
        private bool _isBipedal;
        private bool _isHeavyQuad;
        private bool _isInitialized;

        private float _gaitPhase;
        private float _idlePhase;
        private float _moveBlend;
        private float _speedStrideScale = 1f;
        private float _crouchOffsetY;
        private float _stompDip;
        private int _lastHalfCycleIndex;
        private bool _pendingStepEvent;

        public bool IsInitialized => _isInitialized;
        public bool IsBipedal => _isBipedal;
        public int LegCount => _legCount;
        public Vector3 BaseHullLocalPos => _baseHullLocalPos;
        public float BodyBobOffsetY { get; private set; }
        public float BodyPitchOffsetDeg { get; private set; }
        public float BodyRollOffsetDeg { get; private set; }

        public void Initialize(Transform hullRoot)
        {
            _hullRoot = hullRoot != null ? hullRoot : transform;
            _baseHullLocalPos = _hullRoot.localPosition;
            _legCount = 0;
            _isBipedal = false;
            _isHeavyQuad = false;
            _gaitPhase = 0f;
            _idlePhase = 0f;
            _moveBlend = 0f;
            _speedStrideScale = 1f;
            _crouchOffsetY = 0f;
            _stompDip = 0f;
            _lastHalfCycleIndex = 0;
            _pendingStepEvent = false;
            BodyBobOffsetY = 0f;
            BodyPitchOffsetDeg = 0f;
            BodyRollOffsetDeg = 0f;

            for (int i = 0; i < MaxLegs; i++)
            {
                _legs[i] = default;
            }

            ApplyArchetypeDefaults(_hullRoot.name);

            Transform legL = FindChildRecursive(_hullRoot, "Leg_L");
            Transform legR = FindChildRecursive(_hullRoot, "Leg_R");
            if (legL != null && legR != null)
            {
                _isBipedal = true;
                AddBipedLeg(legL, FindChildRecursive(legL, "Shin_L"), 0f);
                AddBipedLeg(legR, FindChildRecursive(legR, "Shin_R"), Mathf.PI);
            }
            else
            {
                _isBipedal = false;
                // Диагональные пары: (FL + RR) в фазе 0, (FR + RL) в противофазе PI
                AddQuadLeg(FindChildRecursive(_hullRoot, "Leg_FL"), "Shin_FL", 0f, new Vector3(-1f, 0f, 1f));
                AddQuadLeg(FindChildRecursive(_hullRoot, "Leg_FR"), "Shin_FR", Mathf.PI, new Vector3(1f, 0f, 1f));
                AddQuadLeg(FindChildRecursive(_hullRoot, "Leg_RL"), "Shin_RL", Mathf.PI, new Vector3(-1f, 0f, -1f));
                AddQuadLeg(FindChildRecursive(_hullRoot, "Leg_RR"), "Shin_RR", 0f, new Vector3(1f, 0f, -1f));
            }

            _isInitialized = _legCount > 0;
        }

        public void ResetPose()
        {
            _gaitPhase = 0f;
            _idlePhase = 0f;
            _moveBlend = 0f;
            _speedStrideScale = 1f;
            _crouchOffsetY = 0f;
            _stompDip = 0f;
            _lastHalfCycleIndex = 0;
            _pendingStepEvent = false;
            BodyBobOffsetY = 0f;
            BodyPitchOffsetDeg = 0f;
            BodyRollOffsetDeg = 0f;

            for (int i = 0; i < _legCount; i++)
            {
                if (_legs[i].LegTransform != null)
                {
                    _legs[i].LegTransform.localRotation = _legs[i].BaseLegLocalRot;
                }
                if (_legs[i].ShinTransform != null)
                {
                    _legs[i].ShinTransform.localRotation = _legs[i].BaseShinLocalRot;
                }
            }
        }

        public void TriggerStompDip(float amount = 0.14f)
        {
            if (amount > _stompDip) _stompDip = amount;
        }

        public bool ConsumeStepEvent()
        {
            if (!_pendingStepEvent) return false;
            _pendingStepEvent = false;
            return true;
        }

        /// <summary>
        /// Обновление ног в бою (Zero-Allocation).
        /// Принимает реальное пройденное расстояние за кадр (distanceMovedMeters) и фактическую скорость (actualSpeedMetersPerSec),
        /// автоматически учитывая все модификаторы скорости танка (база, модули, апгрейды, карточки, замедления).
        /// </summary>
        public void TickBattleAnimation(
            float distanceMovedMeters,
            float actualSpeedMetersPerSec,
            bool isMovingInput,
            float targetCrouchOffsetY,
            float dt)
        {
            if (!_isInitialized || dt <= 0f) return;

            bool hasMotion = distanceMovedMeters > 0.0002f;
            float targetBlend = hasMotion
                ? Mathf.Clamp01(actualSpeedMetersPerSec / 1.8f)
                : (isMovingInput ? 0.25f : 0f);
            float smooth = 1f - Mathf.Exp(-blendSmoothSpeed * dt);
            _moveBlend = Mathf.Lerp(_moveBlend, targetBlend, smooth);
            _crouchOffsetY = Mathf.Lerp(_crouchOffsetY, targetCrouchOffsetY, 1f - Mathf.Exp(-7.5f * dt));

            // На высоких скоростях (карточки/апгрейды скорости) плавно расширяем длину шага до +28%,
            // чтобы частота шагов оставалась читаемой и синхронизированной с землёй.
            float targetStrideScale = Mathf.Clamp(0.95f + actualSpeedMetersPerSec * 0.032f, 1f, 1.28f);
            _speedStrideScale = Mathf.Lerp(_speedStrideScale, targetStrideScale, smooth);

            if (_stompDip > 0f)
            {
                _stompDip = Mathf.MoveTowards(_stompDip, 0f, dt * 0.72f);
            }

            if (hasMotion)
            {
                float effectiveStrideMeters = Mathf.Max(0.35f, baseStrideLengthMeters * _speedStrideScale);
                float deltaPhase = (distanceMovedMeters / effectiveStrideMeters) * Mathf.PI;
                _gaitPhase += deltaPhase;

                int halfCycle = Mathf.FloorToInt(_gaitPhase / Mathf.PI);
                if (halfCycle != _lastHalfCycleIndex)
                {
                    _lastHalfCycleIndex = halfCycle;
                    if (_moveBlend > 0.35f) _pendingStepEvent = true;
                }
                if (_gaitPhase >= TwoPi * 100f)
                {
                    _gaitPhase -= TwoPi * 100f;
                    _lastHalfCycleIndex = Mathf.FloorToInt(_gaitPhase / Mathf.PI);
                }
            }

            _idlePhase += idleBreathSpeed * dt;
            if (_idlePhase > TwoPi) _idlePhase -= TwoPi;

            float idleWave = Mathf.Sin(_idlePhase);

            // Вес корпуса проседает в момент постановки ноги (cos^2 на 0 и PI), а не в середине переноса
            float cosGait = Mathf.Cos(_gaitPhase);
            float touchdownWeight = cosGait * cosGait;
            float walkBob = -touchdownWeight * bodyBobAmplitudeY * _moveBlend;
            float idleBob = idleWave * idleBreathAmplitudeY * (1f - _moveBlend);
            BodyBobOffsetY = walkBob + idleBob + _crouchOffsetY - _stompDip;

            BodyPitchOffsetDeg = Mathf.Sin(_gaitPhase * 2f) * (_isBipedal ? 1.5f : (_isHeavyQuad ? 1.1f : 0.8f)) * _moveBlend;
            BodyRollOffsetDeg = Mathf.Sin(_gaitPhase) * bodyRollAmplitudeDeg * _moveBlend;

            float crouchFlexNorm = Mathf.Clamp01(Mathf.Abs(_crouchOffsetY) / 0.16f);
            ApplyLegPoses(idleWave, crouchFlexNorm);
        }

        /// <summary>
        /// Спокойная стойка с едва заметным «дыханием» гидравлики на подиуме в ангаре.
        /// </summary>
        public void TickHangarIdle(float dt)
        {
            if (!_isInitialized || dt <= 0f) return;

            _moveBlend = Mathf.Lerp(_moveBlend, 0f, 1f - Mathf.Exp(-6f * dt));
            _crouchOffsetY = Mathf.Lerp(_crouchOffsetY, 0f, 1f - Mathf.Exp(-6f * dt));
            _stompDip = 0f;

            _idlePhase += idleBreathSpeed * dt;
            if (_idlePhase > TwoPi) _idlePhase -= TwoPi;

            float idleWave = Mathf.Sin(_idlePhase);
            BodyBobOffsetY = idleWave * idleBreathAmplitudeY;
            BodyPitchOffsetDeg = 0f;
            BodyRollOffsetDeg = 0f;

            ApplyLegPoses(idleWave, 0f);

            if (_hullRoot != null)
            {
                _hullRoot.localPosition = new Vector3(_baseHullLocalPos.x, _baseHullLocalPos.y + BodyBobOffsetY, _baseHullLocalPos.z);
            }
        }

        private void ApplyLegPoses(float idleWave, float crouchFlexNorm)
        {
            float idleFlex = idleWave * idleLegFlexDeg * (1f - _moveBlend);
            float activeStrideDeg = strideAngleDeg * _speedStrideScale;

            for (int i = 0; i < _legCount; i++)
            {
                ref LegRig leg = ref _legs[i];
                if (!leg.Valid || leg.LegTransform == null) continue;

                float phase = _gaitPhase + leg.PhaseOffset;
                float sinP = Mathf.Sin(phase);
                float cosP = Mathf.Cos(phase);

                // swing: -1 (сзади) -> +1 (спереди) во время переноса (sinP > 0),
                // и +1 -> -1 (толчок назад по земле) во время опоры (sinP <= 0).
                float swing = -cosP * _moveBlend;
                float rawLift = sinP > 0f ? sinP : 0f;
                // Сглаженный, но чёткий подъём стопы над землёй (быстрый отрыв, мягкая постановка)
                float lift = Mathf.Sqrt(rawLift) * _moveBlend;
                float stancePress = (sinP < 0f ? -sinP : 0f) * _moveBlend;

                if (_isBipedal)
                {
                    // Strider — шагоход с ОБРАТНЫМ суставом (колено назад, голень вниз-вперёд).
                    // Отрицательный X выносит стопу вперёд (+Z) и поднимает голень вверх (+Y) от земли.
                    float hipPitchDeg = -swing * activeStrideDeg - lift * liftAngleDeg - idleFlex;
                    leg.LegTransform.localRotation =
                        Quaternion.AngleAxis(hipPitchDeg, leg.LegParentStrideAxis) * leg.BaseLegLocalRot;

                    if (leg.ShinTransform != null)
                    {
                        // При подъёме стопы голень подгибается вверх (-X), при опоре слегка пружинит (+X).
                        float kneeDeg = -lift * kneeBendDeg + stancePress * stanceSquashDeg + idleFlex * 1.2f;
                        leg.ShinTransform.localRotation =
                            Quaternion.AngleAxis(kneeDeg, leg.ShinParentBendAxis) * leg.BaseShinLocalRot;
                    }
                }
                else
                {
                    // 4-ногий шагоход (Arachnid / Colossus):
                    // 1) При приседании (Colossus Siege -0.16м) поднимаем бедро вверх (+14°) и чуть поджимаем голень (-5°),
                    //    чтобы стопы оставались на уровне земли, а не проваливались под пол.
                    // 2) В фазе переноса (lift > 0) бедро поднимается вверх (+liftAngle), голень мягко поджимается (-kneeBend < liftAngle),
                    //    оставляя заметный клиренс над землёй.
                    // 3) В фазе опоры (stancePress > 0) лёгкое прижатие компенсирует проседание корпуса.
                    float crouchHipDeg = crouchFlexNorm * 14.0f;
                    float crouchShinDeg = -crouchFlexNorm * 5.0f;

                    float yawDeg = swing * activeStrideDeg * leg.YawSign;
                    float legLiftDeg = lift * liftAngleDeg + stancePress * stanceSquashDeg - idleFlex + crouchHipDeg;

                    Quaternion deltaLeg =
                        Quaternion.AngleAxis(yawDeg, leg.LegParentStrideAxis) *
                        Quaternion.AngleAxis(legLiftDeg, leg.LegParentLiftAxis);
                    leg.LegTransform.localRotation = deltaLeg * leg.BaseLegLocalRot;

                    if (leg.ShinTransform != null)
                    {
                        float shinBendDeg = -lift * kneeBendDeg - stancePress * (stanceSquashDeg * 0.55f) + idleFlex * 0.6f + crouchShinDeg;
                        leg.ShinTransform.localRotation =
                            Quaternion.AngleAxis(shinBendDeg, leg.ShinParentBendAxis) * leg.BaseShinLocalRot;
                    }
                }
            }
        }

        private void ApplyArchetypeDefaults(string hullName)
        {
            if (string.IsNullOrEmpty(hullName)) return;

            if (hullName.IndexOf("Strider", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                baseStrideLengthMeters = 0.96f;
                strideAngleDeg = 27f;
                liftAngleDeg = 8f;
                kneeBendDeg = 22f;
                stanceSquashDeg = 5f;
                bodyBobAmplitudeY = 0.055f;
                bodyRollAmplitudeDeg = 2.2f;
                idleBreathAmplitudeY = 0.014f;
                idleBreathSpeed = 2.0f;
                idleLegFlexDeg = 1.2f;
            }
            else if (hullName.IndexOf("Colossus", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _isHeavyQuad = true;
                baseStrideLengthMeters = 0.92f;
                strideAngleDeg = 22f;
                liftAngleDeg = 15f;
                kneeBendDeg = 8f;
                stanceSquashDeg = 3.2f;
                bodyBobAmplitudeY = 0.042f;
                bodyRollAmplitudeDeg = 1.6f;
                idleBreathAmplitudeY = 0.009f;
                idleBreathSpeed = 1.4f;
                idleLegFlexDeg = 0.8f;
            }
            else
            {
                // Arachnid / default agile quadruped
                baseStrideLengthMeters = 0.96f;
                strideAngleDeg = 24f;
                liftAngleDeg = 19f;
                kneeBendDeg = 11f;
                stanceSquashDeg = 3.5f;
                bodyBobAmplitudeY = 0.036f;
                bodyRollAmplitudeDeg = 1.3f;
                idleBreathAmplitudeY = 0.012f;
                idleBreathSpeed = 2.0f;
                idleLegFlexDeg = 1.1f;
            }
        }

        private void AddBipedLeg(Transform leg, Transform shin, float phaseOffset)
        {
            if (leg == null || _legCount >= MaxLegs) return;

            Vector3 hullRightWorld = _hullRoot.TransformDirection(Vector3.right);
            Vector3 legParentRight = leg.parent != null ? leg.parent.InverseTransformDirection(hullRightWorld).normalized : Vector3.right;
            Vector3 shinParentRight = shin != null && shin.parent != null
                ? shin.parent.InverseTransformDirection(hullRightWorld).normalized
                : Vector3.right;

            _legs[_legCount++] = new LegRig
            {
                LegTransform = leg,
                ShinTransform = shin,
                BaseLegLocalRot = leg.localRotation,
                BaseShinLocalRot = shin != null ? shin.localRotation : Quaternion.identity,
                LegParentStrideAxis = legParentRight,
                LegParentLiftAxis = legParentRight,
                ShinParentBendAxis = shinParentRight,
                PhaseOffset = phaseOffset,
                YawSign = 1f,
                Valid = true
            };
        }

        private void AddQuadLeg(Transform leg, string shinName, float phaseOffset, Vector3 fallbackOutwardHull)
        {
            if (leg == null || _legCount >= MaxLegs) return;
            Transform shin = FindChildRecursive(leg, shinName);

            // Берём фактическое направление бедра (от тазобедренного шарнира к колену),
            // чтобы ось подъёма и сгиба колена идеально совпадала с механическим шарниром ноги.
            Vector3 legPosHull = _hullRoot.InverseTransformPoint(leg.position);
            Vector3 outwardHull;
            if (shin != null)
            {
                outwardHull = _hullRoot.InverseTransformPoint(shin.position) - legPosHull;
            }
            else
            {
                outwardHull = legPosHull;
            }
            outwardHull.y = 0f;
            if (outwardHull.sqrMagnitude < 0.0001f)
            {
                outwardHull = fallbackOutwardHull;
            }
            outwardHull.Normalize();

            // В левосторонней СК Unity положительный угол вокруг Cross(outward, Up) поднимает луч outward к +Y.
            Vector3 liftAxisHull = Vector3.Cross(outwardHull, Vector3.up);
            if (liftAxisHull.sqrMagnitude < 0.0001f) liftAxisHull = Vector3.right;
            liftAxisHull.Normalize();

            Vector3 upWorld = _hullRoot.TransformDirection(Vector3.up);
            Vector3 liftAxisWorld = _hullRoot.TransformDirection(liftAxisHull);

            Vector3 legParentUp = leg.parent != null ? leg.parent.InverseTransformDirection(upWorld).normalized : Vector3.up;
            Vector3 legParentLift = leg.parent != null ? leg.parent.InverseTransformDirection(liftAxisWorld).normalized : Vector3.right;
            Vector3 shinParentLift = shin != null && shin.parent != null
                ? shin.parent.InverseTransformDirection(liftAxisWorld).normalized
                : Vector3.right;

            float yawSign = legPosHull.x >= 0f ? -1f : 1f;

            _legs[_legCount++] = new LegRig
            {
                LegTransform = leg,
                ShinTransform = shin,
                BaseLegLocalRot = leg.localRotation,
                BaseShinLocalRot = shin != null ? shin.localRotation : Quaternion.identity,
                LegParentStrideAxis = legParentUp,
                LegParentLiftAxis = legParentLift,
                ShinParentBendAxis = shinParentLift,
                PhaseOffset = phaseOffset,
                YawSign = yawSign,
                Valid = true
            };
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                string n = c.name;
                if (n == targetName || (n.StartsWith(targetName, System.StringComparison.Ordinal) && n.Length > targetName.Length && n[targetName.Length] == '.'))
                    return c;
                Transform nested = FindChildRecursive(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
