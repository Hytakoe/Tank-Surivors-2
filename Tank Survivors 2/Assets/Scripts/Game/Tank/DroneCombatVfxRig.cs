using Game.Combat;
using Game.Core;
using Game.Data;
using Game.Enemies;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Tank
{
    /// <summary>
    /// Переиспользуемый Zero-Allocation набор VFX для 5 боевых дронов:
    /// - Мира: расширяющийся зелёный луч хила (LineRenderer)
    /// - Кира: конус оранжево-красного пламени (процедурный меш + MPB)
    /// - Айрис: пулированные крио-снаряды (кольцевой буфер без Instantiate в бою)
    /// - Нова: еле заметная Fresnel-сфера щита + фронтальная изогнутая дуга (ур. 5)
    /// - Вольта: пул ломаных фиолетово-циан молний (LineRenderer)
    /// </summary>
    public sealed class DroneCombatVfxRig
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        private static readonly int CenterAlphaId = Shader.PropertyToID("_CenterAlpha");
        private static readonly int EdgeAlphaId = Shader.PropertyToID("_EdgeAlpha");
        private static readonly int EdgeFadeId = Shader.PropertyToID("_EdgeFade");
        private static readonly int ScanStrengthId = Shader.PropertyToID("_ScanStrength");
        private static readonly int PulsePhaseId = Shader.PropertyToID("_PulsePhase");
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");

        private const int MaxCryoShots = 12;
        private const int MaxLightningArcs = 8;
        private const int PointsPerLightningArc = 7;

        private struct CryoShotSlot
        {
            public GameObject Go;
            public Transform Tr;
            public Renderer Rend;
            public Vector3 Pos;
            public Vector3 Velocity;
            public int LockedTargetId;
            public float Damage;
            public float FreezeDuration;
            public float SplashRadius;
            public float Life;
            public bool Active;
        }

        private struct LightningArcSlot
        {
            public GameObject Go;
            public LineRenderer Lr;
            public float Elapsed;
            public float Duration;
            public float BaseWidth;
            public bool Active;
        }

        private MaterialPropertyBlock _mpb;
        private readonly CryoShotSlot[] _cryoShots = new CryoShotSlot[MaxCryoShots];
        private readonly LightningArcSlot[] _lightningArcs = new LightningArcSlot[MaxLightningArcs];
        private readonly int[] _cryoHitBuffer = new int[48];

        private Transform _vfxRoot;
        private Material _shieldMaterial;
        private Material _additiveLineMaterial;
        private Material _transparentFxMaterial;
        private Material _glowOpaqueMaterial;
        private Mesh _cryoMesh;
        private Mesh _flameConeMesh;
        private Mesh _sphereMesh;
        private Mesh _frontalArcMesh;

        private LineRenderer _healBeamLr;
        private float _healBeamAlpha;

        private GameObject _flameConeGo;
        private Renderer _flameConeRenderer;
        private float _flameConeTimer;
        private float _flameConeDuration = 0.28f;
        private float _flameConeRange = 3.2f;

        private GameObject _sphereShieldGo;
        private Renderer _sphereShieldRenderer;
        private float _sphereShieldFlash;
        private float _sphereShieldFadeIn = 1f;

        private GameObject _frontalShieldGo;
        private MeshFilter _frontalShieldMf;
        private Renderer _frontalShieldRenderer;
        private float _frontalShieldFlash;
        private float _frontalShieldArcDeg = -1f;
        private float _pulsePhase;

        private int _nextCryoCursor;
        private int _nextArcCursor;
        private bool _initialized;

        public void Initialize(
            Transform vfxParent,
            Material additiveLineMat,
            Material transparentFxMat,
            Material glowOpaqueMat,
            Mesh cryoMesh)
        {
            if (_initialized) return;
            _initialized = true;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _vfxRoot = vfxParent;
            _additiveLineMaterial = additiveLineMat;
            _transparentFxMaterial = transparentFxMat;
            _glowOpaqueMaterial = glowOpaqueMat;
            _cryoMesh = cryoMesh;
            _shieldMaterial = Resources.Load<Material>("Materials/Mat_EnergyShield");
            _sphereMesh = CreateSphereSharedMesh();

            InitHealBeam();
            InitFlameCone();
            InitCryoShotPool();
            InitShieldVisuals();
            InitLightningPool();
        }

        public void SetHealBeam(bool active, Vector3 startPos, Vector3 endPos, float dt)
        {
            if (_healBeamLr == null) return;
            float targetAlpha = active ? 0.72f : 0f;
            float speed = active ? 10f : 7f;
            _healBeamAlpha = Mathf.MoveTowards(_healBeamAlpha, targetAlpha, speed * dt);

            if (_healBeamAlpha <= 0.01f)
            {
                if (_healBeamLr.gameObject.activeSelf) _healBeamLr.gameObject.SetActive(false);
                return;
            }

            if (!_healBeamLr.gameObject.activeSelf) _healBeamLr.gameObject.SetActive(true);
            _healBeamLr.SetPosition(0, startPos);
            _healBeamLr.SetPosition(1, endPos);

            float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 10f);
            _healBeamLr.startWidth = 0.09f * pulse;
            _healBeamLr.endWidth = 0.46f * pulse;
            Color cStart = new Color(0.55f, 1.0f, 0.58f, _healBeamAlpha);
            Color cEnd = new Color(0.18f, 0.96f, 0.44f, _healBeamAlpha * 0.65f);
            _healBeamLr.startColor = cStart;
            _healBeamLr.endColor = cEnd;
        }

        public void TriggerFlameBurst(Transform dronePivot, float range, float duration = 0.28f)
        {
            if (_flameConeGo == null || dronePivot == null) return;
            _flameConeRange = Mathf.Max(1.8f, range);
            _flameConeDuration = Mathf.Max(0.14f, duration);
            _flameConeTimer = _flameConeDuration;

            _flameConeGo.transform.SetParent(dronePivot, false);
            _flameConeGo.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, 0.35f), Quaternion.identity);
            if (!_flameConeGo.activeSelf) _flameConeGo.SetActive(true);
            UpdateFlameConeVisual(1f);
        }

        public void SpawnCryoShot(Vector3 origin, Vector3 dir, int lockedTargetId, float speed, float damage, float freezeDuration, float splashRadius = 0f)
        {
            int idx = _nextCryoCursor;
            _nextCryoCursor = (_nextCryoCursor + 1) % MaxCryoShots;
            ref CryoShotSlot s = ref _cryoShots[idx];
            if (s.Go == null) return;

            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            else dir.Normalize();

            s.Active = true;
            s.Pos = origin;
            s.Velocity = dir * speed;
            s.LockedTargetId = lockedTargetId;
            s.Damage = damage;
            s.FreezeDuration = freezeDuration;
            s.SplashRadius = splashRadius;
            s.Life = 1.6f;

            s.Tr.position = origin;
            s.Tr.rotation = Quaternion.LookRotation(dir, Vector3.up);
            s.Tr.localScale = new Vector3(0.24f, 0.24f, 0.65f);
            if (s.Rend != null)
            {
                _mpb.Clear();
                Color ice = new Color(0.25f, 0.92f, 1.0f, 1.0f);
                _mpb.SetColor(BaseColorId, ice);
                _mpb.SetColor(EmissionColorId, ice * 2.2f);
                s.Rend.SetPropertyBlock(_mpb);
            }
            if (!s.Go.activeSelf) s.Go.SetActive(true);
        }

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public void SpawnLightningArc(Vector3 start, Vector3 end, float width = 0.16f, float duration = 0.18f)
        {
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            if (dist < 0.15f || dist > 25f || float.IsNaN(dist) || float.IsInfinity(dist)) return;

            int idx = _nextArcCursor;
            _nextArcCursor = (_nextArcCursor + 1) % MaxLightningArcs;
            ref LightningArcSlot a = ref _lightningArcs[idx];
            if (a.Lr == null) return;

            a.Active = true;
            a.Elapsed = 0f;
            a.Duration = Mathf.Max(0.08f, duration);
            float safeWidth = Mathf.Clamp(width, 0.05f, 0.14f);
            a.BaseWidth = safeWidth;

            Vector3 fwd = delta / dist;
            Vector3 side = Vector3.Cross(fwd, Vector3.up);
            if (side.sqrMagnitude < 0.001f) side = Vector3.right;
            else side.Normalize();

            a.Lr.positionCount = PointsPerLightningArc;
            float jitterAmp = Mathf.Min(dist * 0.10f, 0.30f);
            for (int i = 0; i < PointsPerLightningArc; i++)
            {
                float t = (float)i / (PointsPerLightningArc - 1);
                Vector3 pt = Vector3.Lerp(start, end, t);
                if (i > 0 && i < PointsPerLightningArc - 1)
                {
                    pt += side * Random.Range(-jitterAmp, jitterAmp);
                    pt.y += Random.Range(-jitterAmp * 0.30f, jitterAmp * 0.30f);
                }
                a.Lr.SetPosition(i, pt);
            }

            a.Lr.widthMultiplier = safeWidth;
            a.Lr.startColor = new Color(0.76f, 0.36f, 1.0f, 1.0f);
            a.Lr.endColor = new Color(0.26f, 0.96f, 1.0f, 1.0f);
            if (!a.Go.activeSelf) a.Go.SetActive(true);
        }

        public void TriggerSphereShieldBreak(Vector3 center, PoolService pools, GameObject explosionPrefab, HitSparkPool3D sparks)
        {
            _sphereShieldFlash = 1f;
            _sphereShieldFadeIn = 0f;
            sparks?.SpawnColoredHit(
                center + Vector3.up * 0.75f,
                Vector3.up,
                new Color(0.32f, 0.85f, 1.0f, 1.0f),
                new Color(0.85f, 0.98f, 1.0f, 1.0f),
                10,
                1.25f);
            if (explosionPrefab != null && pools != null)
            {
                Explosion3D fx = pools.Get<Explosion3D>(explosionPrefab, center + Vector3.up * 0.75f, Quaternion.identity);
                fx?.Play(pools, 2.2f, new Color(0.30f, 0.80f, 1.0f, 1.0f), 0.24f);
            }
        }

        public void TriggerFrontalShieldBlock(Vector3 tankPos, Vector3 dirToSource, HitSparkPool3D sparks)
        {
            _frontalShieldFlash = 1f;
            Vector3 hitPos = tankPos + dirToSource * 2.1f + Vector3.up * 0.82f;
            sparks?.SpawnColoredHit(
                hitPos,
                -dirToSource,
                new Color(0.28f, 0.88f, 1.0f, 1.0f),
                new Color(0.88f, 0.98f, 1.0f, 1.0f),
                5,
                0.95f);
        }

        public void TickAll(
            float dt,
            Vector3 tankPos,
            Vector3 turretPos,
            Quaternion turretRot,
            bool showSphereShield,
            bool sphereShieldReady,
            bool showFrontalShield,
            float frontalArcAngleDeg,
            SpatialHashGridXZ enemyGrid,
            HitSparkPool3D sparks,
            PoolService pools,
            GameObject explosionPrefab,
            GameObject shockwaveRingPrefab = null)
        {
            _pulsePhase += dt;
            if (_pulsePhase > 62.83185f) _pulsePhase -= 62.83185f;

            TickFlameCone(dt);
            TickCryoShots(dt, enemyGrid, sparks, pools, explosionPrefab, shockwaveRingPrefab);
            TickLightningArcs(dt);
            TickSphereShield(dt, tankPos, showSphereShield, sphereShieldReady);
            TickFrontalShield(dt, turretPos, turretRot, showFrontalShield, frontalArcAngleDeg);
        }

        public void HideAll()
        {
            _healBeamAlpha = 0f;
            if (_healBeamLr != null && _healBeamLr.gameObject.activeSelf) _healBeamLr.gameObject.SetActive(false);

            _flameConeTimer = 0f;
            if (_flameConeGo != null && _flameConeGo.activeSelf)
            {
                _flameConeGo.transform.SetParent(_vfxRoot, false);
                _flameConeGo.SetActive(false);
            }

            for (int i = 0; i < MaxCryoShots; i++)
            {
                _cryoShots[i].Active = false;
                if (_cryoShots[i].Go != null && _cryoShots[i].Go.activeSelf) _cryoShots[i].Go.SetActive(false);
            }
            for (int i = 0; i < MaxLightningArcs; i++)
            {
                _lightningArcs[i].Active = false;
                if (_lightningArcs[i].Lr != null) _lightningArcs[i].Lr.widthMultiplier = 0f;
                if (_lightningArcs[i].Go != null && _lightningArcs[i].Go.activeSelf) _lightningArcs[i].Go.SetActive(false);
            }

            _sphereShieldFlash = 0f;
            _frontalShieldFlash = 0f;
            if (_sphereShieldGo != null && _sphereShieldGo.activeSelf) _sphereShieldGo.SetActive(false);
            if (_frontalShieldGo != null && _frontalShieldGo.activeSelf) _frontalShieldGo.SetActive(false);
        }

        public void Dispose()
        {
            HideAll();
            if (_flameConeMesh != null)
            {
                Object.Destroy(_flameConeMesh);
                _flameConeMesh = null;
            }
            if (_frontalArcMesh != null)
            {
                Object.Destroy(_frontalArcMesh);
                _frontalArcMesh = null;
            }
        }

        private void TickFlameCone(float dt)
        {
            if (_flameConeTimer <= 0f || _flameConeGo == null) return;
            _flameConeTimer -= dt;
            if (_flameConeTimer <= 0f)
            {
                _flameConeTimer = 0f;
                _flameConeGo.SetActive(false);
                return;
            }
            UpdateFlameConeVisual(_flameConeTimer / _flameConeDuration);
        }

        private void UpdateFlameConeVisual(float remainingFrac)
        {
            float grow = 1f - remainingFrac;
            float len = Mathf.Lerp(_flameConeRange * 0.45f, _flameConeRange, 1f - (1f - grow) * (1f - grow));
            float width = len * 0.52f * (0.9f + 0.18f * Mathf.Sin(Time.time * 42f));
            _flameConeGo.transform.localScale = new Vector3(width, width * 0.72f, len);

            if (_flameConeRenderer != null)
            {
                Color c = Color.Lerp(new Color(1f, 0.24f, 0.05f, 1f), new Color(1f, 0.68f, 0.12f, 1f), remainingFrac);
                c.a = remainingFrac * 0.72f;
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, c);
                _flameConeRenderer.SetPropertyBlock(_mpb);
            }
        }

        private void TickCryoShots(float dt, SpatialHashGridXZ enemyGrid, HitSparkPool3D sparks, PoolService pools, GameObject explosionPrefab, GameObject shockwaveRingPrefab)
        {
            for (int i = 0; i < MaxCryoShots; i++)
            {
                ref CryoShotSlot s = ref _cryoShots[i];
                if (!s.Active) continue;

                s.Life -= dt;
                if (s.Life <= 0f)
                {
                    s.Active = false;
                    s.Go.SetActive(false);
                    continue;
                }

                // Лёгкое самонаведение на исходную цель, если она ещё жива.
                if (s.LockedTargetId >= 0)
                {
                    ICombatTarget locked = CombatTargetRegistry.Get(s.LockedTargetId);
                    if (locked != null && locked.IsTargetAlive)
                    {
                        Vector3 toTarget = locked.TargetPosition - s.Pos;
                        toTarget.y = 0f;
                        if (toTarget.sqrMagnitude > 0.05f)
                        {
                            float spd = s.Velocity.magnitude;
                            Vector3 desiredDir = toTarget.normalized;
                            Vector3 curDir = s.Velocity / Mathf.Max(0.01f, spd);
                            Vector3 steered = Vector3.RotateTowards(curDir, desiredDir, 6.5f * dt, 0f).normalized;
                            s.Velocity = steered * spd;
                        }
                    }
                }

                s.Pos += s.Velocity * dt;
                s.Tr.position = s.Pos;
                if (s.Velocity.sqrMagnitude > 0.01f)
                {
                    s.Tr.rotation = Quaternion.LookRotation(s.Velocity, Vector3.up);
                }

                if (enemyGrid == null) continue;
                int hits = enemyGrid.QueryRadiusNonAlloc(s.Pos.x, s.Pos.z, 0.55f, _cryoHitBuffer);
                for (int h = 0; h < hits; h++)
                {
                    ICombatTarget t = CombatTargetRegistry.Get(_cryoHitBuffer[h]);
                    if (t == null || !t.IsTargetAlive) continue;

                    int primaryId = t.CombatTargetId;
                    Vector3 hitPos = s.Pos;
                    float damage = s.Damage;
                    float freezeDur = s.FreezeDuration;
                    float splashRadius = s.SplashRadius;

                    DamageSourceCategory prevSrc = RunSessionController.ActiveDamageSource;
                    RunSessionController.ActiveDamageSource = DamageSourceCategory.Drone;
                    t.ApplyDamage(damage, false);
                    if (t.IsTargetAlive && t is IStatusEffectTarget statusTarget)
                    {
                        statusTarget.ApplyFreeze(freezeDur);
                    }

                    if (splashRadius > 0.05f)
                    {
                        int splashHits = enemyGrid.QueryRadiusNonAlloc(hitPos.x, hitPos.z, splashRadius, _cryoHitBuffer);
                        for (int sh = 0; sh < splashHits; sh++)
                        {
                            int candId = _cryoHitBuffer[sh];
                            if (candId == primaryId) continue;
                            ICombatTarget splashTarget = CombatTargetRegistry.Get(candId);
                            if (splashTarget == null || !splashTarget.IsTargetAlive || !(splashTarget is IStatusEffectTarget splashStatus)) continue;
                            splashTarget.ApplyDamage(damage, false);
                            if (splashTarget.IsTargetAlive)
                            {
                                splashStatus.ApplyFreeze(freezeDur);
                            }
                        }
                    }
                    RunSessionController.ActiveDamageSource = prevSrc;

                    sparks?.SpawnColoredHit(hitPos, s.Velocity, new Color(0.28f, 0.94f, 1.0f, 1.0f), Color.white, 6, 1.05f);
                    if (shockwaveRingPrefab != null && pools != null && splashRadius > 0.05f)
                    {
                        Vector3 ringPos = new Vector3(hitPos.x, 0.14f, hitPos.z);
                        ShockwaveRingVfx3D ring = pools.Get<ShockwaveRingVfx3D>(shockwaveRingPrefab, ringPos, Quaternion.Euler(90f, 0f, 0f));
                        ring?.Play(pools, 0.55f, Mathf.Max(1.0f, splashRadius * 2f), new Color(0.28f, 0.90f, 1.0f, 1.0f), 0.24f);
                    }
                    if (explosionPrefab != null && pools != null)
                    {
                        Explosion3D fx = pools.Get<Explosion3D>(explosionPrefab, hitPos, Quaternion.identity);
                        fx?.Play(pools, 0.85f, new Color(0.28f, 0.90f, 1.0f, 1.0f), 0.16f);
                    }
                    s.Active = false;
                    s.Go.SetActive(false);
                    break;
                }
            }
        }

        private void TickLightningArcs(float dt)
        {
            for (int i = 0; i < MaxLightningArcs; i++)
            {
                ref LightningArcSlot a = ref _lightningArcs[i];
                if (!a.Active) continue;

                a.Elapsed += dt;
                float t = a.Elapsed / a.Duration;
                if (t >= 1f)
                {
                    a.Active = false;
                    a.Lr.widthMultiplier = 0f;
                    a.Go.SetActive(false);
                    continue;
                }

                float k = 1f - t;
                a.Lr.widthMultiplier = a.BaseWidth * k;
                a.Lr.startColor = new Color(0.76f, 0.36f, 1.0f, k);
                a.Lr.endColor = new Color(0.26f, 0.96f, 1.0f, k);
            }
        }

        private void TickSphereShield(float dt, Vector3 tankPos, bool showSphere, bool ready)
        {
            if (_sphereShieldGo == null) return;
            if (_sphereShieldFlash > 0f) _sphereShieldFlash = Mathf.Max(0f, _sphereShieldFlash - dt * 4.5f);

            bool shouldBeVisible = showSphere && (ready || _sphereShieldFlash > 0.01f);
            if (!shouldBeVisible)
            {
                if (_sphereShieldGo.activeSelf) _sphereShieldGo.SetActive(false);
                return;
            }

            if (ready) _sphereShieldFadeIn = Mathf.MoveTowards(_sphereShieldFadeIn, 1f, dt * 3.5f);
            if (!_sphereShieldGo.activeSelf) _sphereShieldGo.SetActive(true);

            _sphereShieldGo.transform.position = tankPos + Vector3.up * 0.78f;
            float scale = ready ? 3.85f : Mathf.Lerp(4.6f, 3.85f, _sphereShieldFlash);
            _sphereShieldGo.transform.localScale = Vector3.one * scale;

            if (_sphereShieldRenderer != null)
            {
                float alphaMul = ready ? _sphereShieldFadeIn : _sphereShieldFlash;
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, new Color(0.26f, 0.72f, 1.0f, alphaMul));
                _mpb.SetColor(RimColorId, new Color(0.58f, 0.95f, 1.0f, 1.0f));
                _mpb.SetFloat(RimPowerId, 3.9f);
                _mpb.SetFloat(CenterAlphaId, 0.012f);
                _mpb.SetFloat(EdgeAlphaId, 0.56f);
                _mpb.SetFloat(EdgeFadeId, 0f);
                _mpb.SetFloat(ScanStrengthId, 0f);
                _mpb.SetFloat(PulsePhaseId, _pulsePhase);
                _mpb.SetFloat(HitFlashId, _sphereShieldFlash);
                _sphereShieldRenderer.SetPropertyBlock(_mpb);
            }
        }

        private void TickFrontalShield(float dt, Vector3 turretPos, Quaternion turretRot, bool showFrontal, float arcAngleDeg)
        {
            if (_frontalShieldGo == null) return;
            if (_frontalShieldFlash > 0f) _frontalShieldFlash = Mathf.Max(0f, _frontalShieldFlash - dt * 5.0f);

            if (!showFrontal)
            {
                if (_frontalShieldGo.activeSelf) _frontalShieldGo.SetActive(false);
                return;
            }

            if (Mathf.Abs(arcAngleDeg - _frontalShieldArcDeg) > 0.5f)
            {
                _frontalShieldArcDeg = arcAngleDeg;
                RebuildFrontalArcMesh(arcAngleDeg);
            }

            if (_frontalShieldGo.transform.parent != _vfxRoot)
            {
                _frontalShieldGo.transform.SetParent(_vfxRoot, false);
            }
            _frontalShieldGo.transform.SetPositionAndRotation(turretPos, turretRot);
            if (!_frontalShieldGo.activeSelf) _frontalShieldGo.SetActive(true);

            if (_frontalShieldRenderer != null)
            {
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, new Color(0.20f, 0.78f, 1.0f, 1.0f));
                _mpb.SetColor(RimColorId, new Color(0.70f, 0.98f, 1.0f, 1.0f));
                _mpb.SetFloat(RimPowerId, 1.8f);
                _mpb.SetFloat(CenterAlphaId, 0.17f);
                _mpb.SetFloat(EdgeAlphaId, 0.88f);
                _mpb.SetFloat(EdgeFadeId, 1.0f);
                _mpb.SetFloat(ScanStrengthId, 0.45f);
                _mpb.SetFloat(PulsePhaseId, _pulsePhase);
                _mpb.SetFloat(HitFlashId, _frontalShieldFlash);
                _frontalShieldRenderer.SetPropertyBlock(_mpb);
            }
        }

        private void InitHealBeam()
        {
            var go = new GameObject("DroneVfx_HealBeam");
            go.transform.SetParent(_vfxRoot, false);
            _healBeamLr = go.AddComponent<LineRenderer>();
            _healBeamLr.positionCount = 2;
            _healBeamLr.useWorldSpace = true;
            _healBeamLr.sharedMaterial = _additiveLineMaterial != null ? _additiveLineMaterial : _transparentFxMaterial;
            _healBeamLr.shadowCastingMode = ShadowCastingMode.Off;
            _healBeamLr.receiveShadows = false;
            _healBeamLr.alignment = LineAlignment.View;
            _healBeamLr.numCapVertices = 4;
            go.SetActive(false);
        }

        private void InitFlameCone()
        {
            _flameConeMesh = BuildConeMesh(12);
            _flameConeGo = new GameObject("DroneVfx_FlameCone");
            _flameConeGo.transform.SetParent(_vfxRoot, false);
            var mf = _flameConeGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _flameConeMesh;
            var mr = _flameConeGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _transparentFxMaterial != null ? _transparentFxMaterial : _additiveLineMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _flameConeRenderer = mr;
            _flameConeGo.SetActive(false);
        }

        private void InitCryoShotPool()
        {
            Mesh mesh = _cryoMesh != null ? _cryoMesh : _sphereMesh;
            Material mat = _glowOpaqueMaterial != null ? _glowOpaqueMaterial : _transparentFxMaterial;
            for (int i = 0; i < MaxCryoShots; i++)
            {
                var go = new GameObject("DroneVfx_CryoShot");
                go.transform.SetParent(_vfxRoot, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _cryoShots[i] = new CryoShotSlot { Go = go, Tr = go.transform, Rend = mr };
            }
        }

        private void InitShieldVisuals()
        {
            Material mat = _shieldMaterial != null ? _shieldMaterial : _transparentFxMaterial;

            _sphereShieldGo = new GameObject("DroneVfx_NovaSphereShield");
            _sphereShieldGo.transform.SetParent(_vfxRoot, false);
            var smf = _sphereShieldGo.AddComponent<MeshFilter>();
            smf.sharedMesh = _sphereMesh;
            var smr = _sphereShieldGo.AddComponent<MeshRenderer>();
            smr.sharedMaterial = mat;
            smr.shadowCastingMode = ShadowCastingMode.Off;
            smr.receiveShadows = false;
            _sphereShieldRenderer = smr;
            _sphereShieldGo.SetActive(false);

            _frontalShieldGo = new GameObject("DroneVfx_NovaFrontalShield");
            _frontalShieldGo.transform.SetParent(_vfxRoot, false);
            _frontalShieldMf = _frontalShieldGo.AddComponent<MeshFilter>();
            var fmr = _frontalShieldGo.AddComponent<MeshRenderer>();
            fmr.sharedMaterial = mat;
            fmr.shadowCastingMode = ShadowCastingMode.Off;
            fmr.receiveShadows = false;
            _frontalShieldRenderer = fmr;
            _frontalShieldGo.SetActive(false);
        }

        private void InitLightningPool()
        {
            Material mat = _additiveLineMaterial != null ? _additiveLineMaterial : _transparentFxMaterial;
            for (int i = 0; i < MaxLightningArcs; i++)
            {
                var go = new GameObject("DroneVfx_LightningArc");
                go.transform.SetParent(_vfxRoot, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = PointsPerLightningArc;
                lr.useWorldSpace = true;
                lr.sharedMaterial = mat;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.alignment = LineAlignment.View;
                lr.numCornerVertices = 0;
                lr.numCapVertices = 0;
                lr.textureMode = LineTextureMode.Stretch;
                lr.widthMultiplier = 1f;
                lr.startWidth = 1f;
                lr.endWidth = 0.72f;
                lr.widthMultiplier = 0f;
                go.SetActive(false);
                _lightningArcs[i] = new LightningArcSlot { Go = go, Lr = lr };
            }
        }

        private void RebuildFrontalArcMesh(float totalArcDeg)
        {
            if (_frontalArcMesh == null)
            {
                _frontalArcMesh = new Mesh { name = "NovaFrontalArcMesh" };
            }
            else
            {
                _frontalArcMesh.Clear();
            }

            const int segX = 16;
            const int segY = 5;
            const float radius = 2.25f;
            const float halfHeight = 0.72f;
            const float centerY = 0.05f;
            float halfRad = Mathf.Clamp(totalArcDeg, 30f, 160f) * 0.5f * Mathf.Deg2Rad;

            int sideVerts = (segX + 1) * (segY + 1);
            var verts = new Vector3[sideVerts * 2];
            var norms = new Vector3[sideVerts * 2];
            var uvs = new Vector2[sideVerts * 2];
            var tris = new int[segX * segY * 12];

            for (int y = 0; y <= segY; y++)
            {
                float v = (float)y / segY;
                float pitch = (v - 0.5f) * 2f; // -1..1
                float py = centerY + pitch * halfHeight;
                float curveR = radius * (1f - pitch * pitch * 0.14f);

                for (int x = 0; x <= segX; x++)
                {
                    float u = (float)x / segX;
                    float ang = Mathf.Lerp(-halfRad, halfRad, u);
                    float sinA = Mathf.Sin(ang);
                    float cosA = Mathf.Cos(ang);
                    Vector3 n = new Vector3(sinA, pitch * 0.18f, cosA).normalized;
                    Vector3 p = new Vector3(sinA * curveR, py, cosA * curveR);

                    int iOut = y * (segX + 1) + x;
                    int iIn = sideVerts + iOut;
                    verts[iOut] = p;
                    norms[iOut] = n;
                    uvs[iOut] = new Vector2(u, v);

                    verts[iIn] = p;
                    norms[iIn] = -n;
                    uvs[iIn] = new Vector2(u, v);
                }
            }

            int ti = 0;
            for (int y = 0; y < segY; y++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int a = y * (segX + 1) + x;
                    int b = a + 1;
                    int c = a + (segX + 1);
                    int d = c + 1;

                    // Outer face
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;

                    // Inner face (double-sided while keeping Sphere Cull=Back)
                    int ai = sideVerts + a;
                    int bi = sideVerts + b;
                    int ci = sideVerts + c;
                    int di = sideVerts + d;
                    tris[ti++] = ai; tris[ti++] = bi; tris[ti++] = ci;
                    tris[ti++] = bi; tris[ti++] = di; tris[ti++] = ci;
                }
            }

            _frontalArcMesh.vertices = verts;
            _frontalArcMesh.normals = norms;
            _frontalArcMesh.uv = uvs;
            _frontalArcMesh.triangles = tris;
            _frontalArcMesh.RecalculateBounds();
            if (_frontalShieldMf != null) _frontalShieldMf.sharedMesh = _frontalArcMesh;
        }

        private static Mesh BuildConeMesh(int segments)
        {
            var mesh = new Mesh { name = "KiraFlameConeMesh" };
            var verts = new Vector3[segments + 2];
            var uvs = new Vector2[segments + 2];
            var tris = new int[segments * 6];

            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0f);
            verts[segments + 1] = new Vector3(0f, 0f, 1f);
            uvs[segments + 1] = new Vector2(0.5f, 1f);

            for (int i = 0; i < segments; i++)
            {
                float ang = (float)i / segments * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(ang) * 0.5f, Mathf.Sin(ang) * 0.5f, 1f);
                uvs[i + 1] = new Vector2((float)i / segments, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int cur = i + 1;
                int next = ((i + 1) % segments) + 1;
                tris[ti++] = 0; tris[ti++] = cur; tris[ti++] = next;
                tris[ti++] = segments + 1; tris[ti++] = next; tris[ti++] = cur;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh CreateSphereSharedMesh()
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temp);
            return mesh;
        }
    }
}
