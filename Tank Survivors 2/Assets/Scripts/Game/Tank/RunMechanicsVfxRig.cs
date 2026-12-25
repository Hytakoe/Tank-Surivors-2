using Game.Combat;
using Game.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Tank
{
    /// <summary>
    /// Переиспользуемый Zero-Allocation пул 3D-визуалов для механических карточек забега:
    /// - 3 орбитальных энерголезвия (процедурный 3D-меш + Mat_CombatGlowOpaque через MaterialPropertyBlock)
    /// - кольцевой пул из 8 крио-зон (диск TelegraphZone3D + Mat_CombatFxTransparent через MPB)
    /// - кольцевой пул из 12 молний Грозовой дуги (LineRenderer)
    /// </summary>
    public sealed class RunMechanicsVfxRig
    {
        public const int MaxOrbitalBlades = 3;
        public const int CryoPoolCapacity = 8;
        private const int MaxSparkArcs = 12;
        private const int PointsPerArc = 6;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color BladeBaseColor = new Color(0.24f, 0.96f, 1.0f, 1f);
        private static readonly Color BladeEmissionColor = new Color(0.24f, 0.96f, 1.0f, 1f) * 2.5f;
        private static readonly Color CryoZoneColor = new Color(0.28f, 0.88f, 1.0f, 1f);
        private static readonly Color SparkStartColor = new Color(0.55f, 0.94f, 1.0f, 1f);
        private static readonly Color SparkEndColor = new Color(0.95f, 0.98f, 1.0f, 1f);

        private struct SparkArcSlot
        {
            public GameObject Go;
            public LineRenderer Lr;
            public float Elapsed;
            public float Duration;
            public float BaseWidth;
            public bool Active;
        }

        private readonly GameObject[] _bladeGos = new GameObject[MaxOrbitalBlades];
        private readonly Transform[] _bladeTrs = new Transform[MaxOrbitalBlades];
        private readonly Renderer[] _bladeRends = new Renderer[MaxOrbitalBlades];

        private readonly GameObject[] _cryoGos = new GameObject[CryoPoolCapacity];
        private readonly Transform[] _cryoTrs = new Transform[CryoPoolCapacity];
        private readonly Renderer[] _cryoRends = new Renderer[CryoPoolCapacity];

        private readonly SparkArcSlot[] _sparkArcs = new SparkArcSlot[MaxSparkArcs];

        private Transform _root;
        private Material _glowOpaqueMat;
        private Material _fxTransparentMat;
        private Material _lineMat;
        private Mesh _bladeMesh;
        private Mesh _discMesh;
        private bool _ownsDiscMesh;
        private bool _ownsLineMat;
        private MaterialPropertyBlock _mpb;
        private int _sparkCursor;
        private bool _initialized;

        public void Initialize(
            Transform parent,
            GameObject projectilePlayerPrefab,
            GameObject explosionPrefab,
            GameObject telegraphPrefab)
        {
            if (_initialized) return;
            _initialized = true;

            _mpb = new MaterialPropertyBlock();
            var rootGo = new GameObject("RunMechanicsVfxPool");
            if (parent != null) rootGo.transform.SetParent(parent, false);
            _root = rootGo.transform;

            ResolveSharedMaterialsAndMeshes(projectilePlayerPrefab, explosionPrefab, telegraphPrefab);
            _bladeMesh = CreateOrbitalBladeMesh();

            InitOrbitalBlades();
            InitCryoZones();
            InitSparkArcs();
        }

        private void ResolveSharedMaterialsAndMeshes(
            GameObject projectilePlayerPrefab,
            GameObject explosionPrefab,
            GameObject telegraphPrefab)
        {
            if (projectilePlayerPrefab != null)
            {
                MeshRenderer mr = projectilePlayerPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (mr != null) _glowOpaqueMat = mr.sharedMaterial;
                TrailRenderer tr = projectilePlayerPrefab.GetComponentInChildren<TrailRenderer>(true);
                if (tr != null) _lineMat = tr.sharedMaterial;
            }

            if (telegraphPrefab != null)
            {
                MeshRenderer mr = telegraphPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (mr != null) _fxTransparentMat = mr.sharedMaterial;
                MeshFilter mf = telegraphPrefab.GetComponentInChildren<MeshFilter>(true);
                if (mf != null) _discMesh = mf.sharedMesh;
            }

            if (_fxTransparentMat == null && explosionPrefab != null)
            {
                MeshRenderer mr = explosionPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (mr != null) _fxTransparentMat = mr.sharedMaterial;
            }

            if (_lineMat == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    _lineMat = new Material(sh);
                    _ownsLineMat = true;
                }
            }

            if (_discMesh == null)
            {
                GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _discMesh = temp.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(temp);
                _ownsDiscMesh = false;
            }
        }

        private void InitOrbitalBlades()
        {
            Material mat = _glowOpaqueMat != null ? _glowOpaqueMat : _fxTransparentMat;
            for (int i = 0; i < MaxOrbitalBlades; i++)
            {
                var go = new GameObject($"OrbitalBlade_{i}");
                go.transform.SetParent(_root, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _bladeMesh;
                var mr = go.AddComponent<MeshRenderer>();
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                _mpb.Clear();
                _mpb.SetColor(BaseColorId, BladeBaseColor);
                _mpb.SetColor(EmissionColorId, BladeEmissionColor);
                mr.SetPropertyBlock(_mpb);

                go.SetActive(false);
                _bladeGos[i] = go;
                _bladeTrs[i] = go.transform;
                _bladeRends[i] = mr;
            }
        }

        private void InitCryoZones()
        {
            Material mat = _fxTransparentMat != null ? _fxTransparentMat : _glowOpaqueMat;
            for (int i = 0; i < CryoPoolCapacity; i++)
            {
                var go = new GameObject($"CryoWakeZone_{i}");
                go.transform.SetParent(_root, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _discMesh;
                var mr = go.AddComponent<MeshRenderer>();
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                go.SetActive(false);
                _cryoGos[i] = go;
                _cryoTrs[i] = go.transform;
                _cryoRends[i] = mr;
            }
        }

        private void InitSparkArcs()
        {
            Material mat = _lineMat != null ? _lineMat : _fxTransparentMat;
            for (int i = 0; i < MaxSparkArcs; i++)
            {
                var go = new GameObject($"CritSparkArc_{i}");
                go.transform.SetParent(_root, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = PointsPerArc;
                lr.useWorldSpace = true;
                if (mat != null) lr.sharedMaterial = mat;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.alignment = LineAlignment.View;
                lr.numCornerVertices = 0;
                lr.numCapVertices = 0;
                lr.startWidth = 1f;
                lr.endWidth = 0.65f;
                lr.widthMultiplier = 0f;
                go.SetActive(false);

                _sparkArcs[i] = new SparkArcSlot { Go = go, Lr = lr };
            }
        }

        public void SetBladeState(int index, bool active, Vector3 worldPos, Quaternion worldRot)
        {
            if (!_initialized || index < 0 || index >= MaxOrbitalBlades) return;
            GameObject go = _bladeGos[index];
            if (go == null) return;
            if (!active)
            {
                if (go.activeSelf) go.SetActive(false);
                return;
            }
            _bladeTrs[index].SetPositionAndRotation(worldPos, worldRot);
            if (!go.activeSelf) go.SetActive(true);
        }

        public void HideAllBlades()
        {
            if (!_initialized) return;
            for (int i = 0; i < MaxOrbitalBlades; i++)
            {
                if (_bladeGos[i] != null && _bladeGos[i].activeSelf) _bladeGos[i].SetActive(false);
            }
        }

        public void UpdateCryoZoneVisual(int index, bool active, Vector3 worldPos, float radius, float normalizedAge, float elapsed)
        {
            if (!_initialized || index < 0 || index >= CryoPoolCapacity) return;
            GameObject go = _cryoGos[index];
            if (go == null) return;
            if (!active)
            {
                if (go.activeSelf) go.SetActive(false);
                return;
            }

            float diameter = radius * 2f;
            _cryoTrs[index].position = new Vector3(worldPos.x, 0.045f, worldPos.z);
            _cryoTrs[index].localScale = new Vector3(diameter, 0.02f, diameter);

            Renderer rend = _cryoRends[index];
            if (rend != null)
            {
                float fadeOut = normalizedAge > 0.80f ? Mathf.Clamp01((1f - normalizedAge) / 0.20f) : 1f;
                float pulse = 0.42f + 0.12f * Mathf.Sin(elapsed * 6.5f);
                Color c = CryoZoneColor;
                c.a = pulse * fadeOut;
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(EmissionColorId, CryoZoneColor * (1.35f * fadeOut));
                rend.SetPropertyBlock(_mpb);
            }

            if (!go.activeSelf) go.SetActive(true);
        }

        public void SpawnSparkArc(Vector3 start, Vector3 end, float width = 0.13f, float duration = 0.15f)
        {
            if (!_initialized) return;
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            if (dist < 0.1f || dist > 20f || float.IsNaN(dist)) return;

            int idx = _sparkCursor;
            _sparkCursor = (_sparkCursor + 1) % MaxSparkArcs;
            ref SparkArcSlot slot = ref _sparkArcs[idx];
            if (slot.Lr == null) return;

            slot.Active = true;
            slot.Elapsed = 0f;
            slot.Duration = Mathf.Max(0.06f, duration);
            slot.BaseWidth = Mathf.Clamp(width, 0.05f, 0.16f);

            Vector3 fwd = delta / dist;
            Vector3 side = Vector3.Cross(fwd, Vector3.up);
            if (side.sqrMagnitude < 0.001f) side = Vector3.right;
            else side.Normalize();

            float jitter = Mathf.Min(dist * 0.10f, 0.28f);
            slot.Lr.positionCount = PointsPerArc;
            for (int i = 0; i < PointsPerArc; i++)
            {
                float t = (float)i / (PointsPerArc - 1);
                Vector3 pt = Vector3.Lerp(start, end, t);
                if (i > 0 && i < PointsPerArc - 1)
                {
                    pt += side * Random.Range(-jitter, jitter);
                    pt.y += Random.Range(-jitter * 0.25f, jitter * 0.25f);
                }
                slot.Lr.SetPosition(i, pt);
            }

            slot.Lr.widthMultiplier = slot.BaseWidth;
            slot.Lr.startColor = SparkStartColor;
            slot.Lr.endColor = SparkEndColor;
            if (!slot.Go.activeSelf) slot.Go.SetActive(true);
        }

        public void TickSparkArcs(float dt)
        {
            if (!_initialized || dt <= 0f) return;
            for (int i = 0; i < MaxSparkArcs; i++)
            {
                ref SparkArcSlot slot = ref _sparkArcs[i];
                if (!slot.Active) continue;

                slot.Elapsed += dt;
                float t = slot.Elapsed / slot.Duration;
                if (t >= 1f)
                {
                    slot.Active = false;
                    slot.Lr.widthMultiplier = 0f;
                    slot.Go.SetActive(false);
                    continue;
                }

                float k = 1f - t;
                slot.Lr.widthMultiplier = slot.BaseWidth * k;
                slot.Lr.startColor = new Color(SparkStartColor.r, SparkStartColor.g, SparkStartColor.b, k);
                slot.Lr.endColor = new Color(SparkEndColor.r, SparkEndColor.g, SparkEndColor.b, k);
            }
        }

        public static void SpawnShockwaveRing(PoolService pools, GameObject shockwavePrefab, Vector3 center, float radius, Color color, float duration)
        {
            if (pools == null || shockwavePrefab == null) return;
            Vector3 pos = new Vector3(center.x, 0.14f, center.z);
            ShockwaveRingVfx3D ring = pools.Get<ShockwaveRingVfx3D>(shockwavePrefab, pos, Quaternion.Euler(90f, 0f, 0f));
            if (ring != null)
            {
                ring.Play(pools, Mathf.Max(0.45f, radius * 0.22f), radius * 2.05f, color, duration);
            }
        }

        public void HideAll()
        {
            if (!_initialized) return;
            HideAllBlades();
            for (int i = 0; i < CryoPoolCapacity; i++)
            {
                if (_cryoGos[i] != null && _cryoGos[i].activeSelf) _cryoGos[i].SetActive(false);
            }
            for (int i = 0; i < MaxSparkArcs; i++)
            {
                _sparkArcs[i].Active = false;
                if (_sparkArcs[i].Lr != null) _sparkArcs[i].Lr.widthMultiplier = 0f;
                if (_sparkArcs[i].Go != null && _sparkArcs[i].Go.activeSelf) _sparkArcs[i].Go.SetActive(false);
            }
        }

        public void Dispose()
        {
            HideAll();
            if (_bladeMesh != null)
            {
                Object.Destroy(_bladeMesh);
                _bladeMesh = null;
            }
            if (_ownsDiscMesh && _discMesh != null)
            {
                Object.Destroy(_discMesh);
                _discMesh = null;
            }
            if (_ownsLineMat && _lineMat != null)
            {
                Object.Destroy(_lineMat);
                _lineMat = null;
                _ownsLineMat = false;
            }
            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
                _root = null;
            }
            _initialized = false;
        }

        private static Mesh CreateOrbitalBladeMesh()
        {
            // Компактный плоский ромбовидный энергоклинок (вытянут по +Z, хорошо читается сверху)
            var verts = new Vector3[]
            {
                new Vector3( 0.00f,  0.00f,  0.68f), // 0: переднее острие
                new Vector3(-0.22f,  0.00f,  0.05f), // 1: левая кромка
                new Vector3( 0.22f,  0.00f,  0.05f), // 2: правая кромка
                new Vector3( 0.00f,  0.00f, -0.52f), // 3: тыльный хвост
                new Vector3( 0.00f,  0.10f,  0.05f), // 4: верхний гребень
                new Vector3( 0.00f, -0.10f,  0.05f)  // 5: нижний гребень
            };

            var tris = new int[]
            {
                // Верхние грани
                0, 2, 4,
                0, 4, 1,
                3, 4, 2,
                3, 1, 4,
                // Нижние грани
                0, 5, 2,
                0, 1, 5,
                3, 2, 5,
                3, 5, 1
            };

            var m = new Mesh { name = "OrbitalBladeMesh" };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
