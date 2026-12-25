using System.Collections.Generic;
using UnityEngine;

namespace Game.Meta
{
    /// <summary>
    /// Лёгкий Zero-Allocation аниматор элементов закрытого sci-fi ангара:
    /// - плавно вращает вентиляторы (Hangar_VentFan_*),
    /// - плавно вращает диагностическое кольцо (Hangar_ScannerRing),
    /// - вращает маячки (Hangar_Beacon_*) и мягко пульсирует их свечением через MaterialPropertyBlock.
    /// Работает по unscaledDeltaTime, не создаёт аллокаций в Update.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HangarEnvironmentAnimator : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Rotation Speeds (deg/sec)")]
        [SerializeField] private float ventFanSpeedDegPerSec = 95f;
        [SerializeField] private float scannerRingSpeedDegPerSec = 10f;
        [SerializeField] private float beaconSpinDegPerSec = 110f;

        [Header("Rotation Axes (Local)")]
        [SerializeField] private Vector3 ventFanAxis = Vector3.up;
        [SerializeField] private Vector3 scannerRingAxis = Vector3.forward;
        [SerializeField] private Vector3 beaconAxis = Vector3.forward;

        [Header("Beacon Emission Pulse")]
        [SerializeField] private Color beaconBaseEmission = new Color(1.45f, 0.92f, 0.30f, 1f);
        [SerializeField] private float beaconPulseSpeed = 2.6f;
        [SerializeField] private float beaconPulseMin = 0.45f;
        [SerializeField] private float beaconPulseMax = 1.65f;

        private Transform[] _ventFans;
        private Transform[] _beacons;
        private Renderer[] _beaconRenderers;
        private Transform _scannerRing;
        private MaterialPropertyBlock _mpb;
        private float _pulsePhase;
        private bool _initialized;

        public int VentFanCount => _ventFans != null ? _ventFans.Length : 0;
        public int BeaconCount => _beacons != null ? _beacons.Length : 0;
        public bool HasScannerRing => _scannerRing != null;

        private void Awake()
        {
            CacheTargets();
        }

        public void CacheTargets()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            var fans = new List<Transform>(4);
            var beacons = new List<Transform>(4);
            var beaconRends = new List<Renderer>(4);
            Transform scanner = null;

            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || t == transform) continue;
                string n = t.name;

                if (n.StartsWith("Hangar_VentFan_", System.StringComparison.OrdinalIgnoreCase))
                {
                    fans.Add(t);
                }
                else if (n.StartsWith("Hangar_Beacon_", System.StringComparison.OrdinalIgnoreCase))
                {
                    beacons.Add(t);
                    Renderer r = t.GetComponent<Renderer>();
                    if (r == null) r = t.GetComponentInChildren<Renderer>(true);
                    if (r != null) beaconRends.Add(r);
                }
                else if (scanner == null &&
                         (n.StartsWith("Hangar_ScannerRing", System.StringComparison.OrdinalIgnoreCase) ||
                          n.StartsWith("Hangar_CraneArm", System.StringComparison.OrdinalIgnoreCase)))
                {
                    scanner = t;
                }
            }

            _ventFans = fans.ToArray();
            _beacons = beacons.ToArray();
            _beaconRenderers = beaconRends.ToArray();
            _scannerRing = scanner;
            _initialized = true;
        }

        private void Update()
        {
            if (!_initialized) CacheTargets();

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            if (_ventFans != null && _ventFans.Length > 0)
            {
                float delta = ventFanSpeedDegPerSec * dt;
                for (int i = 0; i < _ventFans.Length; i++)
                {
                    Transform fan = _ventFans[i];
                    if (fan != null)
                    {
                        fan.Rotate(ventFanAxis, (i & 1) == 0 ? delta : -delta, Space.Self);
                    }
                }
            }

            if (_scannerRing != null)
            {
                _scannerRing.Rotate(scannerRingAxis, scannerRingSpeedDegPerSec * dt, Space.Self);
            }

            if (_beacons != null && _beacons.Length > 0)
            {
                float bDelta = beaconSpinDegPerSec * dt;
                for (int i = 0; i < _beacons.Length; i++)
                {
                    Transform b = _beacons[i];
                    if (b != null)
                    {
                        b.Rotate(beaconAxis, bDelta, Space.Self);
                    }
                }
            }

            if (_beaconRenderers != null && _beaconRenderers.Length > 0)
            {
                _pulsePhase += dt * beaconPulseSpeed;
                if (_pulsePhase > 62.83185f) _pulsePhase -= 62.83185f;
                float t = 0.5f + 0.5f * Mathf.Sin(_pulsePhase);
                float mult = Mathf.Lerp(beaconPulseMin, beaconPulseMax, t);

                Color c;
                c.r = beaconBaseEmission.r * mult;
                c.g = beaconBaseEmission.g * mult;
                c.b = beaconBaseEmission.b * mult;
                c.a = 1f;

                _mpb.SetColor(EmissionColorId, c);
                for (int i = 0; i < _beaconRenderers.Length; i++)
                {
                    Renderer r = _beaconRenderers[i];
                    if (r != null) r.SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
