using System.Collections.Generic;
using Game.Data;
using UnityEngine;

namespace Game.Tank
{
    /// <summary>
    /// Лёгкий Zero-Allocation процедурный аниматор для тактических башен (без Unity Animator):
    /// - Orbital: плавное сканирующее вращение/покачивание дочернего меша Orbital_Dish строго вокруг вертикальной оси +Y башни.
    /// - PulseCore: пульсация свечения через MaterialPropertyBlock, отражающая накопление заряда и вспышку разряда.
    /// Работает и в бою, и на подиуме Ангара без создания экземпляров материалов.
    /// </summary>
    public sealed class TacticalTurretAnimator3D : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SkinBlendId = Shader.PropertyToID("_SkinBlend");
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");

        private const float TwoPi = 6.2831853f;
        private static readonly Color PulseChargeColor = new Color(0.25f, 0.92f, 1.0f, 1f);
        private static readonly Color PulseReadyColor = new Color(1.0f, 0.62f, 0.16f, 1f);

        [Header("Orbital Dish Scan")]
        [SerializeField] private float orbitalSpinSpeedDegPerSec = 52f;
        [SerializeField] private float orbitalScanSweepDeg = 28f;
        [SerializeField] private float orbitalScanFreq = 1.15f;

        [Header("PulseCore Glow")]
        [SerializeField] private float pulseIdleSpeed = 2.6f;
        [SerializeField] private float pulseMaxSpeed = 11.5f;

        private Transform _turretRoot;
        private Transform _orbitalDish;
        private Quaternion _baseDishLocalRot = Quaternion.identity;
        private Vector3 _dishParentUpAxis = Vector3.up;

        private TacticalTurretBehavior _behavior = TacticalTurretBehavior.None;
        private List<Renderer> _renderers;
        private MaterialPropertyBlock _mpb;

        private Color _baseTint = Color.white;
        private Color _rarityEmission = Color.black;
        private float _skinBlend;
        private bool _isHitFlashing;

        private float _dishAngleDeg;
        private float _phase;
        private float _dischargeFlashTimer;
        private bool _isInitialized;

        public bool IsInitialized => _isInitialized;
        public TacticalTurretBehavior Behavior => _behavior;
        public bool HasOrbitalDish => _orbitalDish != null;

        public void Initialize(Transform turretRoot, TacticalTurretBehavior behavior, List<Renderer> turretRenderers)
        {
            _turretRoot = turretRoot != null ? turretRoot : transform;
            _behavior = behavior;
            _renderers = turretRenderers;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            _dishAngleDeg = 0f;
            _phase = 0f;
            _dischargeFlashTimer = 0f;
            _isHitFlashing = false;
            _orbitalDish = null;
            _baseDishLocalRot = Quaternion.identity;
            _dishParentUpAxis = Vector3.up;

            if (_behavior == TacticalTurretBehavior.Orbital)
            {
                _orbitalDish = FindChildByNameOrPrefix(_turretRoot, "Orbital_Dish");
                if (_orbitalDish != null)
                {
                    _baseDishLocalRot = _orbitalDish.localRotation;
                    Vector3 upWorld = _turretRoot.TransformDirection(Vector3.up);
                    _dishParentUpAxis = _orbitalDish.parent != null
                        ? _orbitalDish.parent.InverseTransformDirection(upWorld).normalized
                        : Vector3.up;
                    if (_dishParentUpAxis.sqrMagnitude < 0.0001f) _dishParentUpAxis = Vector3.up;
                }
            }

            _isInitialized = true;
        }

        public void SyncSkinState(Color baseTint, Color rarityEmission, float skinBlend, bool isHitFlashing)
        {
            _baseTint = baseTint;
            _rarityEmission = rarityEmission;
            _skinBlend = skinBlend;
            _isHitFlashing = isHitFlashing;
        }

        public void TriggerPulseDischargeFlash()
        {
            _dischargeFlashTimer = 0.28f;
        }

        public void ResetPose()
        {
            _dishAngleDeg = 0f;
            _phase = 0f;
            _dischargeFlashTimer = 0f;
            if (_orbitalDish != null)
            {
                _orbitalDish.localRotation = _baseDishLocalRot;
            }
        }

        public void TickBattleAnimation(float dt, float pulseCharge01)
        {
            if (!_isInitialized || dt <= 0f) return;

            if (_behavior == TacticalTurretBehavior.Orbital)
            {
                TickOrbitalDish(dt);
            }
            else if (_behavior == TacticalTurretBehavior.PulseCore)
            {
                TickPulseGlow(dt, Mathf.Clamp01(pulseCharge01));
            }
        }

        public void TickHangarIdle(float dt)
        {
            if (!_isInitialized || dt <= 0f) return;

            if (_behavior == TacticalTurretBehavior.Orbital)
            {
                TickOrbitalDish(dt);
            }
            else if (_behavior == TacticalTurretBehavior.PulseCore)
            {
                _phase += dt * 1.9f;
                if (_phase > TwoPi) _phase -= TwoPi;
                float previewCharge = 0.5f + 0.35f * Mathf.Sin(_phase * 0.7f);
                TickPulseGlow(dt, previewCharge);
            }
        }

        private void TickOrbitalDish(float dt)
        {
            if (_orbitalDish == null) return;

            _phase += dt * orbitalScanFreq;
            if (_phase > TwoPi) _phase -= TwoPi;

            _dishAngleDeg += orbitalSpinSpeedDegPerSec * dt;
            if (_dishAngleDeg >= 360f) _dishAngleDeg -= 360f;

            float sweepOffset = Mathf.Sin(_phase) * orbitalScanSweepDeg;
            Quaternion spin = Quaternion.AngleAxis(_dishAngleDeg + sweepOffset, _dishParentUpAxis);
            _orbitalDish.localRotation = spin * _baseDishLocalRot;
        }

        private void TickPulseGlow(float dt, float charge01)
        {
            if (_renderers == null || _renderers.Count == 0 || _isHitFlashing) return;

            if (_dischargeFlashTimer > 0f)
            {
                _dischargeFlashTimer = Mathf.Max(0f, _dischargeFlashTimer - dt);
            }

            float speed = Mathf.Lerp(pulseIdleSpeed, pulseMaxSpeed, charge01);
            _phase += dt * speed;
            if (_phase > TwoPi) _phase -= TwoPi;

            float wave = 0.5f + 0.5f * Mathf.Sin(_phase);
            Color targetGlow;
            if (_dischargeFlashTimer > 0f)
            {
                float flash01 = _dischargeFlashTimer / 0.28f;
                targetGlow = Color.Lerp(_rarityEmission, Color.white * 2.8f, flash01);
            }
            else
            {
                Color chargeTint = Color.Lerp(PulseChargeColor, PulseReadyColor, Mathf.Clamp01((charge01 - 0.65f) / 0.35f));
                float intensity = Mathf.Lerp(0.35f, 2.15f, charge01) * Mathf.Lerp(0.65f, 1.35f, wave);
                targetGlow = _rarityEmission + chargeTint * intensity;
            }

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < _renderers.Count; i++)
            {
                Renderer r = _renderers[i];
                if (r == null) continue;
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, _baseTint);
                _mpb.SetColor(EmissionColorId, targetGlow);
                _mpb.SetFloat(SkinBlendId, _skinBlend);
                _mpb.SetFloat(HitFlashId, 0f);
                r.SetPropertyBlock(_mpb);
            }
        }

        private static Transform FindChildByNameOrPrefix(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                string n = c.name;
                if (n == targetName || (n.StartsWith(targetName, System.StringComparison.Ordinal) && n.Length > targetName.Length && n[targetName.Length] == '.'))
                    return c;
                Transform nested = FindChildByNameOrPrefix(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
