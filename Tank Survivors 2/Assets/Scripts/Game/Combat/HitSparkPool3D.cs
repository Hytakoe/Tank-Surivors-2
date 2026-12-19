using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Combat
{
    /// <summary>
    /// Жёстко ограниченный Zero-Allocation Object Pool для ярких эффектов попадания по врагам:
    /// направленный веер 3D-искр (Mesh_TriangularShard + Mat_CombatGlowOpaque)
    /// и короткая аддитивная вспышка в точке контакта (VFX_MuzzleFlash + Mat_MuzzleFlash).
    /// Обновляется одним плотным циклом из RunSessionController.Update без MonoBehaviour.Update на каждый объект.
    /// </summary>
    public sealed class HitSparkPool3D
    {
        private const int MaxSparks = 96;
        private const int MaxFlashes = 32;
        private const float SparkGravity = 16f;
        private const float FloorY = 0.06f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private struct SparkSlot
        {
            public GameObject Go;
            public Transform Tr;
            public Renderer Rend;
            public Vector3 Velocity;
            public Vector3 BaseScale;
            public Color Color;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private struct FlashSlot
        {
            public GameObject Go;
            public Transform Tr;
            public Renderer Rend;
            public Color Color;
            public float StartScale;
            public float EndScale;
            public float Elapsed;
            public float Duration;
            public bool Active;
        }

        private SparkSlot[] _sparks;
        private FlashSlot[] _flashes;
        private MaterialPropertyBlock _mpb;
        private Transform _container;
        private int _activeSparkCount;
        private int _activeFlashCount;
        private int _nextSparkCursor;
        private int _nextFlashCursor;
        private bool _initialized;

        public void Prewarm(
            GameObject debrisPrefab,
            GameObject glowSourcePrefab,
            GameObject muzzleFlashPrefab,
            GameObject fallbackFlashPrefab,
            Transform parentRoot)
        {
            if (_initialized) return;
            _initialized = true;
            _mpb = new MaterialPropertyBlock();

            if (_container == null)
            {
                var rootGo = new GameObject("HitSparkPool");
                if (parentRoot != null) rootGo.transform.SetParent(parentRoot, false);
                _container = rootGo.transform;
            }

            Mesh sparkMesh = ExtractSharedMesh(debrisPrefab);
            Material sparkMat = ExtractSharedMaterial(glowSourcePrefab) ?? ExtractSharedMaterial(debrisPrefab);

            Mesh flashMesh = ExtractSharedMesh(muzzleFlashPrefab) ?? ExtractSharedMesh(fallbackFlashPrefab);
            Material flashMat = ExtractSharedMaterial(muzzleFlashPrefab) ?? ExtractSharedMaterial(fallbackFlashPrefab);

            _sparks = new SparkSlot[MaxSparks];
            for (int i = 0; i < MaxSparks; i++)
            {
                var go = CreateVisualObject("HitSpark", sparkMesh, sparkMat, out Renderer rend);
                _sparks[i] = new SparkSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Rend = rend
                };
            }

            _flashes = new FlashSlot[MaxFlashes];
            for (int i = 0; i < MaxFlashes; i++)
            {
                var go = CreateVisualObject("HitFlash", flashMesh, flashMat, out Renderer rend);
                _flashes[i] = new FlashSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Rend = rend
                };
            }
        }

        /// <summary>
        /// Спавнит направленный веер искр и короткую вспышку контакта.
        /// hitDir — направление входящего снаряда/луча; искры разлетаются в обратную полусферу.
        /// </summary>
        public void SpawnHit(Vector3 hitPos, Vector3 hitDir, bool isCrit, float intensity = 1f)
        {
            if (!_initialized) return;

            Color primaryColor = isCrit
                ? new Color(1f, 0.72f, 0.14f, 1f)
                : new Color(1f, 0.90f, 0.36f, 1f);
            Color secondaryColor = isCrit
                ? new Color(1f, 0.36f, 0.08f, 1f)
                : new Color(1f, 0.62f, 0.16f, 1f);

            int sparkCount = isCrit ? 7 : 4;
            float scaleMult = isCrit ? 1.32f : 1f;
            float speedMult = isCrit ? 1.28f : 1f;
            float flashStart = (isCrit ? 0.52f : 0.34f) * intensity;
            float flashEnd = (isCrit ? 1.25f : 0.80f) * intensity;
            float flashDur = isCrit ? 0.105f : 0.072f;

            SpawnHitCore(hitPos, hitDir, primaryColor, secondaryColor, sparkCount, scaleMult * intensity, speedMult, flashStart, flashEnd, flashDur);
        }

        /// <summary>
        /// Вариант с явным цветом (рельсовый луч, щит босса и т.п.).
        /// </summary>
        public void SpawnColoredHit(Vector3 hitPos, Vector3 hitDir, Color primaryColor, Color secondaryColor, int sparkCount, float intensity = 1f)
        {
            if (!_initialized) return;
            float flashStart = 0.42f * intensity;
            float flashEnd = 1.05f * intensity;
            SpawnHitCore(hitPos, hitDir, primaryColor, secondaryColor, sparkCount, intensity, 1.15f, flashStart, flashEnd, 0.085f);
        }

        private void SpawnHitCore(
            Vector3 hitPos,
            Vector3 hitDir,
            Color primaryColor,
            Color secondaryColor,
            int sparkCount,
            float scaleMult,
            float speedMult,
            float flashStartScale,
            float flashEndScale,
            float flashDuration)
        {
            Vector3 baseOutDir = -hitDir;
            baseOutDir.y = 0f;
            if (baseOutDir.sqrMagnitude > 0.0001f) baseOutDir.Normalize();
            else baseOutDir = Vector3.back;

            // Вспышка в точке контакта (поворот к выстрелу + случайный поворот для разнообразия)
            SpawnFlash(hitPos, baseOutDir, primaryColor, flashStartScale, flashEndScale, flashDuration);

            // Направленный веер вытянутых 3D-искр (без GC-аллокаций)
            float baseYaw = Mathf.Atan2(baseOutDir.x, baseOutDir.z) * Mathf.Rad2Deg;
            for (int i = 0; i < sparkCount; i++)
            {
                float fanOffset = (sparkCount > 1)
                    ? Mathf.Lerp(-68f, 68f, (float)i / (sparkCount - 1)) + Random.Range(-14f, 14f)
                    : Random.Range(-45f, 45f);
                float yaw = baseYaw + fanOffset;
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), Random.Range(0.28f, 0.85f), Mathf.Cos(rad)).normalized;

                float speed = Random.Range(6.5f, 12.5f) * speedMult;
                float duration = Random.Range(0.14f, 0.26f);
                float len = Random.Range(0.32f, 0.58f) * scaleMult;
                float thick = Random.Range(0.065f, 0.11f) * scaleMult;
                Color col = (i & 1) == 0 ? primaryColor : secondaryColor;

                SpawnSpark(hitPos, dir * speed, dir, new Vector3(thick, thick, len), col, duration);
            }
        }

        private void SpawnSpark(Vector3 pos, Vector3 velocity, Vector3 lookDir, Vector3 baseScale, Color color, float duration)
        {
            int idx = AcquireSparkIndex();
            ref SparkSlot s = ref _sparks[idx];
            if (!s.Active) _activeSparkCount++;

            s.Active = true;
            s.Elapsed = 0f;
            s.Duration = duration;
            s.Velocity = velocity;
            s.BaseScale = baseScale;
            s.Color = color;

            s.Tr.position = pos;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                s.Tr.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
            }
            s.Tr.localScale = baseScale;

            if (s.Rend != null)
            {
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, color);
                s.Rend.SetPropertyBlock(_mpb);
            }

            if (!s.Go.activeSelf) s.Go.SetActive(true);
        }

        private void SpawnFlash(Vector3 pos, Vector3 outDir, Color color, float startScale, float endScale, float duration)
        {
            int idx = AcquireFlashIndex();
            ref FlashSlot f = ref _flashes[idx];
            if (!f.Active) _activeFlashCount++;

            f.Active = true;
            f.Elapsed = 0f;
            f.Duration = duration;
            f.StartScale = startScale;
            f.EndScale = endScale;
            color.a = 0.95f;
            f.Color = color;

            f.Tr.position = pos;
            float roll = Random.Range(0f, 360f);
            f.Tr.rotation = Quaternion.LookRotation(outDir, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            f.Tr.localScale = Vector3.one * startScale;

            if (f.Rend != null)
            {
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, color);
                f.Rend.SetPropertyBlock(_mpb);
            }

            if (!f.Go.activeSelf) f.Go.SetActive(true);
        }

        public void Tick(float dt)
        {
            if (!_initialized || dt <= 0f) return;

            if (_activeSparkCount > 0)
            {
                for (int i = 0; i < MaxSparks; i++)
                {
                    ref SparkSlot s = ref _sparks[i];
                    if (!s.Active) continue;

                    s.Elapsed += dt;
                    float t = s.Elapsed / s.Duration;
                    if (t >= 1f)
                    {
                        s.Active = false;
                        s.Go.SetActive(false);
                        _activeSparkCount--;
                        continue;
                    }

                    Vector3 pos = s.Tr.position;
                    pos += s.Velocity * dt;
                    s.Velocity.y -= SparkGravity * dt;

                    if (pos.y < FloorY)
                    {
                        pos.y = FloorY;
                        s.Velocity.y = Mathf.Abs(s.Velocity.y) * 0.25f;
                        s.Velocity.x *= 0.6f;
                        s.Velocity.z *= 0.6f;
                    }

                    s.Tr.position = pos;
                    if (s.Velocity.sqrMagnitude > 0.01f)
                    {
                        s.Tr.rotation = Quaternion.LookRotation(s.Velocity, Vector3.up);
                    }

                    float fade = 1f - t * t;
                    s.Tr.localScale = new Vector3(
                        s.BaseScale.x * fade,
                        s.BaseScale.y * fade,
                        s.BaseScale.z * (0.35f + 0.65f * fade));
                }
            }

            if (_activeFlashCount > 0)
            {
                for (int i = 0; i < MaxFlashes; i++)
                {
                    ref FlashSlot f = ref _flashes[i];
                    if (!f.Active) continue;

                    f.Elapsed += dt;
                    float t = f.Elapsed / f.Duration;
                    if (t >= 1f)
                    {
                        f.Active = false;
                        f.Go.SetActive(false);
                        _activeFlashCount--;
                        continue;
                    }

                    float easeOut = 1f - (1f - t) * (1f - t);
                    float scale = Mathf.Lerp(f.StartScale, f.EndScale, easeOut);
                    f.Tr.localScale = Vector3.one * scale;

                    if (f.Rend != null)
                    {
                        Color c = f.Color;
                        c.a = (1f - t) * 0.95f;
                        _mpb.Clear();
                        _mpb.SetColor(BaseColorId, c);
                        f.Rend.SetPropertyBlock(_mpb);
                    }
                }
            }
        }

        public void ReleaseAll()
        {
            if (!_initialized) return;

            for (int i = 0; i < MaxSparks; i++)
            {
                if (_sparks[i].Active)
                {
                    _sparks[i].Active = false;
                    _sparks[i].Go.SetActive(false);
                }
            }
            _activeSparkCount = 0;
            _nextSparkCursor = 0;

            for (int i = 0; i < MaxFlashes; i++)
            {
                if (_flashes[i].Active)
                {
                    _flashes[i].Active = false;
                    _flashes[i].Go.SetActive(false);
                }
            }
            _activeFlashCount = 0;
            _nextFlashCursor = 0;
        }

        private int AcquireSparkIndex()
        {
            // При переполнении пула жёстко перезаписываем старейший слот без Instantiate
            for (int i = 0; i < MaxSparks; i++)
            {
                int candidate = (_nextSparkCursor + i) % MaxSparks;
                if (!_sparks[candidate].Active)
                {
                    _nextSparkCursor = (candidate + 1) % MaxSparks;
                    return candidate;
                }
            }
            int reuse = _nextSparkCursor;
            _nextSparkCursor = (_nextSparkCursor + 1) % MaxSparks;
            return reuse;
        }

        private int AcquireFlashIndex()
        {
            for (int i = 0; i < MaxFlashes; i++)
            {
                int candidate = (_nextFlashCursor + i) % MaxFlashes;
                if (!_flashes[candidate].Active)
                {
                    _nextFlashCursor = (candidate + 1) % MaxFlashes;
                    return candidate;
                }
            }
            int reuse = _nextFlashCursor;
            _nextFlashCursor = (_nextFlashCursor + 1) % MaxFlashes;
            return reuse;
        }

        private GameObject CreateVisualObject(string name, Mesh mesh, Material mat, out Renderer rend)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_container, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(false);
            rend = mr;
            return go;
        }

        private static Mesh ExtractSharedMesh(GameObject prefab)
        {
            if (prefab == null) return null;
            MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>(true);
            return mf != null ? mf.sharedMesh : null;
        }

        private static Material ExtractSharedMaterial(GameObject prefab)
        {
            if (prefab == null) return null;
            MeshRenderer mr = prefab.GetComponentInChildren<MeshRenderer>(true);
            return mr != null ? mr.sharedMaterial : null;
        }
    }
}
