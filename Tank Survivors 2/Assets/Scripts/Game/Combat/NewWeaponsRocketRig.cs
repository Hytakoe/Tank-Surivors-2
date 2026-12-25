using Game.Core;
using Game.Data;
using Game.Enemies;
using Game.Enemies.Bosses;
using Game.Tank;
using Game.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Combat
{
    /// <summary>
    /// Пулированный Zero-Allocation модуль ветки «Ракеты»:
    /// - RocketSwarm: веер 3–4 самонаводящихся микроракет по разным целям; мифик «Рой» (2 мини-ракеты при убийстве, лимит глубины = 1).
    /// - RocketHunter: 1–2 тяжёлые ракеты с приоритетом Босс > мини-босс > макс. HP; мифик «Кластерная боеголовка» (3 мини-заряда через 0.25с).
    /// - RocketSalvo: быстрый веер 4 НЕУПРАВЛЯЕМЫХ ракет с сильным отталкиванием; мифик «Выжженная земля» (+радиус, статус Burn).
    /// </summary>
    public sealed class NewWeaponsRocketRig
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private const int MaxRockets = 48;
        private const int MaxClusters = 24;
        private const int QueryCap = 64;
        private const int CandCap = 24;
        private const float MaxRocketKnockbackDist = 0.40f;

        private struct RocketSlot
        {
            public GameObject Go;
            public Transform Tr;
            public TrailRenderer Trail;
            public GameObject NozzleGlow;
            public Vector3 Pos;
            public Vector3 Dir;
            public float Speed;
            public float TurnRateDeg;
            public float Damage;
            public float BlastRadius;
            public float KnockbackDist;
            public float Life;
            public int TargetId;
            public int CascadeDepth;
            public WeaponFireArchetype Archetype;
            public bool IsCrit;
            public bool Homing;
            public bool ApplyMythic;
            public bool JustLaunched;
            public bool Active;
        }

        private struct ClusterSlot
        {
            public GameObject Go;
            public Transform Tr;
            public Vector3 StartPos;
            public Vector3 TargetPos;
            public float Elapsed;
            public float Duration;
            public float Damage;
            public float Radius;
            public bool IsCrit;
            public bool Active;
        }

        private readonly RocketSlot[] _swarmPool = new RocketSlot[MaxRockets];
        private readonly RocketSlot[] _hunterPool = new RocketSlot[20];
        private readonly RocketSlot[] _salvoPool = new RocketSlot[MaxRockets];
        private readonly ClusterSlot[] _clusters = new ClusterSlot[MaxClusters];

        private readonly int[] _queryBuf = new int[QueryCap];
        private readonly int[] _candIds = new int[CandCap];
        private readonly float[] _candDistSq = new float[CandCap];

        private Transform _root;
        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private GameObject _explosionPrefab;
        private GameObject _shockwavePrefab;
        private HitSparkPool3D _hitSparks;
        private Material _glowMat;
        private Material _trailMat;
        private Mesh _sphereMesh;
        private int _obstacleMask;
        private MaterialPropertyBlock _mpb;

        private GameObject _prefabSwarm;
        private GameObject _prefabHunter;
        private GameObject _prefabSalvo;

        private int _swarmCursor;
        private int _hunterCursor;
        private int _salvoCursor;
        private int _clusterCursor;
        private bool _initialized;

        private static readonly Color SwarmColor = new Color(1.0f, 0.72f, 0.24f, 1f);
        private static readonly Color HunterColor = new Color(1.0f, 0.36f, 0.16f, 1f);
        private static readonly Color SalvoColor = new Color(1.0f, 0.56f, 0.12f, 1f);

        public void Initialize(
            Transform parent,
            PoolService pools,
            SpatialHashGridXZ grid,
            GameObject projectilePlayerPrefab,
            GameObject explosionPrefab,
            GameObject shockwavePrefab,
            HitSparkPool3D hitSparks,
            int obstacleMask,
            GameObject swarmPrefab,
            GameObject hunterPrefab,
            GameObject salvoPrefab)
        {
            _pools = pools;
            _grid = grid;
            _explosionPrefab = explosionPrefab;
            _shockwavePrefab = shockwavePrefab;
            _hitSparks = hitSparks;
            _obstacleMask = obstacleMask;

            if (_initialized) return;
            _initialized = true;

            _prefabSwarm = swarmPrefab;
            _prefabHunter = hunterPrefab;
            _prefabSalvo = salvoPrefab;
            _mpb = new MaterialPropertyBlock();

            _root = new GameObject("RocketWeaponsPool").transform;
            _root.SetParent(parent, false);

            if (projectilePlayerPrefab != null)
            {
                MeshRenderer mr = projectilePlayerPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (mr != null) _glowMat = mr.sharedMaterial;
                TrailRenderer tr = projectilePlayerPrefab.GetComponentInChildren<TrailRenderer>(true);
                if (tr != null) _trailMat = tr.sharedMaterial;
            }
            _sphereMesh = CreateSharedSphereMesh();

            BuildPool(_swarmPool, _prefabSwarm, "RocketSwarm", 0.75f, SwarmColor, 0.16f);
            BuildPool(_hunterPool, _prefabHunter, "RocketHunter", 1.15f, HunterColor, 0.28f);
            BuildPool(_salvoPool, _prefabSalvo, "RocketSalvo", 0.90f, SalvoColor, 0.20f);

            for (int i = 0; i < MaxClusters; i++)
            {
                GameObject go = new GameObject($"ClusterCharge_{i}");
                go.transform.SetParent(_root, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _sphereMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _glowMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.transform.localScale = Vector3.one * 0.34f;
                go.SetActive(false);
                _clusters[i] = new ClusterSlot { Go = go, Tr = go.transform };
            }
        }

        private void BuildPool(RocketSlot[] pool, GameObject prefab, string prefix, float scale, Color trailCol, float trailWidth)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                GameObject go = prefab != null ? Object.Instantiate(prefab, _root, false) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = $"{prefix}_{i}";
                if (prefab == null)
                {
                    go.transform.SetParent(_root, false);
                    Collider col = go.GetComponent<Collider>();
                    if (col != null) Object.Destroy(col);
                    MeshRenderer mr = go.GetComponent<MeshRenderer>();
                    if (mr != null && _glowMat != null) mr.sharedMaterial = _glowMat;
                    go.transform.localScale = new Vector3(0.22f, 0.4f, 0.22f) * scale;
                }
                else
                {
                    go.transform.localScale = prefab.transform.localScale * scale;
                }

                // Пулированный огонёк сопла (дочерний объект без аллокаций в бою)
                GameObject nozzle = new GameObject("NozzleGlow");
                nozzle.transform.SetParent(go.transform, false);
                nozzle.transform.localPosition = new Vector3(0f, 0f, -0.45f);
                nozzle.transform.localScale = Vector3.one * (0.24f * scale);
                MeshFilter nmf = nozzle.AddComponent<MeshFilter>();
                nmf.sharedMesh = _sphereMesh;
                MeshRenderer nmr = nozzle.AddComponent<MeshRenderer>();
                nmr.sharedMaterial = _glowMat;
                nmr.shadowCastingMode = ShadowCastingMode.Off;
                nmr.receiveShadows = false;
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, new Color(1f, 0.85f, 0.35f, 1f));
                _mpb.SetColor(EmissionColorId, trailCol * 2.8f);
                nmr.SetPropertyBlock(_mpb);

                TrailRenderer tr = null;
                if (_trailMat != null)
                {
                    tr = go.AddComponent<TrailRenderer>();
                    tr.sharedMaterial = _trailMat;
                    tr.time = 0.24f;
                    tr.minVertexDistance = 0.16f;
                    tr.startWidth = trailWidth;
                    tr.endWidth = 0.02f;
                    tr.startColor = new Color(trailCol.r, trailCol.g, trailCol.b, 0.9f);
                    tr.endColor = new Color(0.35f, 0.35f, 0.35f, 0f);
                    tr.shadowCastingMode = ShadowCastingMode.Off;
                    tr.receiveShadows = false;
                    tr.emitting = false;
                }

                go.SetActive(false);
                pool[i] = new RocketSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Trail = tr,
                    NozzleGlow = nozzle
                };
            }
        }

        public void ReleaseAll()
        {
            ClearPool(_swarmPool);
            ClearPool(_hunterPool);
            ClearPool(_salvoPool);
            for (int i = 0; i < MaxClusters; i++)
            {
                if (_clusters[i].Active)
                {
                    _clusters[i].Active = false;
                    if (_clusters[i].Go != null) _clusters[i].Go.SetActive(false);
                }
            }
        }

        private static void ClearPool(RocketSlot[] pool)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i].Active)
                {
                    pool[i].Active = false;
                    if (pool[i].Trail != null) { pool[i].Trail.emitting = false; pool[i].Trail.Clear(); }
                    if (pool[i].Go != null) pool[i].Go.SetActive(false);
                }
            }
        }

        public void FireRocketSwarm(Vector3 origin, Vector3 baseDir, int count, float speed, float damage, bool isCrit, float blastBonus, bool mythicCascade, int cascadeDepth = 0)
        {
            if (!_initialized) return;
            baseDir.y = 0f;
            if (baseDir.sqrMagnitude < 0.0001f) baseDir = Vector3.forward;
            baseDir.Normalize();

            int missileCount = cascadeDepth == 0 ? Mathf.Clamp(count, 3, 6) : Mathf.Clamp(count, 1, 2);
            int candCount = _grid != null ? _grid.FindNearestCandidatesNonAlloc(origin.x, origin.z, 26f, _candIds, _candDistSq, CandCap) : 0;

            float spreadTotal = cascadeDepth == 0 ? 46f : 70f;
            for (int i = 0; i < missileCount; i++)
            {
                float angle = missileCount == 1 ? 0f : Mathf.Lerp(-spreadTotal * 0.5f, spreadTotal * 0.5f, i / (float)(missileCount - 1));
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * baseDir;

                int targetId = -1;
                if (candCount > 0)
                {
                    for (int pick = 0; pick < candCount; pick++)
                    {
                        int id = _candIds[(i + pick) % candCount];
                        ICombatTarget t = CombatTargetRegistry.Get(id);
                        if (t != null && t.IsTargetAlive && (t is HoverEnemyController3D || t is BossController3D || t is IStatusEffectTarget))
                        {
                            targetId = id;
                            break;
                        }
                    }
                }

                float blast = Mathf.Max(1.6f, 1.8f + blastBonus * 1.4f);
                SpawnInPool(
                    _swarmPool, ref _swarmCursor, origin, dir,
                    Mathf.Clamp(speed * 0.85f, 13f, 22f), 280f,
                    cascadeDepth == 0 ? damage : damage * 0.72f,
                    blast, 0.14f, 2.8f, targetId, cascadeDepth,
                    WeaponFireArchetype.RocketSwarm, isCrit, true, mythicCascade);
            }
        }

        public void FireRocketHunter(Vector3 origin, Vector3 baseDir, int count, float speed, float damage, bool isCrit, float blastBonus, bool mythicCluster)
        {
            if (!_initialized) return;
            baseDir.y = 0f;
            if (baseDir.sqrMagnitude < 0.0001f) baseDir = Vector3.forward;
            baseDir.Normalize();

            int missileCount = Mathf.Clamp(count, 1, 3);
            int priorityTargetId = FindHunterPriorityTarget(origin, 30f);

            for (int i = 0; i < missileCount; i++)
            {
                float angle = missileCount == 1 ? 0f : Mathf.Lerp(-16f, 16f, i / (float)(missileCount - 1));
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * baseDir;
                float blast = Mathf.Max(2.8f, 3.0f + blastBonus * 1.8f);
                SpawnInPool(
                    _hunterPool, ref _hunterCursor, origin, dir,
                    Mathf.Clamp(speed * 0.72f, 11f, 18f), 190f,
                    damage, blast, 0.28f, 3.6f, priorityTargetId, 0,
                    WeaponFireArchetype.RocketHunter, isCrit, true, mythicCluster);
            }
        }

        public void FireRocketSalvo(Vector3 origin, Vector3 baseDir, int count, float speed, float damage, bool isCrit, float blastBonus, bool mythicScorchedEarth)
        {
            if (!_initialized) return;
            baseDir.y = 0f;
            if (baseDir.sqrMagnitude < 0.0001f) baseDir = Vector3.forward;
            baseDir.Normalize();

            int missileCount = Mathf.Clamp(count, 4, 7);
            float spreadTotal = 28f;
            float blast = Mathf.Max(2.2f, 2.4f + blastBonus * 1.7f) * (mythicScorchedEarth ? 1.45f : 1f);

            for (int i = 0; i < missileCount; i++)
            {
                float angle = Mathf.Lerp(-spreadTotal * 0.5f, spreadTotal * 0.5f, i / (float)(missileCount - 1));
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * baseDir;
                SpawnInPool(
                    _salvoPool, ref _salvoCursor, origin, dir,
                    Mathf.Clamp(speed * 1.1f, 18f, 28f), 0f,
                    damage, blast, 0.35f, 2.2f, -1, 0,
                    WeaponFireArchetype.RocketSalvo, isCrit, false, mythicScorchedEarth);
            }
        }

        private int FindHunterPriorityTarget(Vector3 origin, float range)
        {
            if (_grid == null) return -1;
            int c = _grid.QueryRadiusNonAlloc(origin.x, origin.z, range, _queryBuf);
            int bestId = -1;
            int bestTier = -1; // 2 = Boss, 1 = MiniBoss, 0 = Normal
            float bestHp = -1f;

            for (int i = 0; i < c; i++)
            {
                int id = _queryBuf[i];
                ICombatTarget t = CombatTargetRegistry.Get(id);
                if (t == null || !t.IsTargetAlive) continue;

                int tier = -1;
                float hp = 0f;
                if (t is BossController3D boss)
                {
                    tier = 2;
                    hp = boss.Hp;
                }
                else if (t is HoverEnemyController3D enemy)
                {
                    tier = (enemy.Data != null && enemy.Data.isMiniBoss) ? 1 : 0;
                    hp = enemy.Hp;
                }
                else if (t is IStatusEffectTarget)
                {
                    // Высокоприоритетная цель события (например, золотой Дрон-курьер)
                    tier = 1;
                    hp = 500f;
                }
                else continue;

                if (tier > bestTier || (tier == bestTier && hp > bestHp))
                {
                    bestTier = tier;
                    bestHp = hp;
                    bestId = id;
                }
            }
            return bestId;
        }

        private void SpawnInPool(
            RocketSlot[] pool,
            ref int cursor,
            Vector3 pos,
            Vector3 dir,
            float speed,
            float turnRateDeg,
            float dmg,
            float blast,
            float knockback,
            float life,
            int targetId,
            int cascadeDepth,
            WeaponFireArchetype arch,
            bool isCrit,
            bool homing,
            bool applyMythic)
        {
            int idx = cursor;
            cursor = (cursor + 1) % pool.Length;
            RocketSlot s = pool[idx];

            s.Pos = pos;
            s.Dir = dir;
            s.Speed = speed;
            s.TurnRateDeg = turnRateDeg;
            s.Damage = dmg;
            s.BlastRadius = blast;
            s.KnockbackDist = Mathf.Clamp(knockback, 0f, MaxRocketKnockbackDist);
            s.Life = life;
            s.TargetId = targetId;
            s.CascadeDepth = cascadeDepth;
            s.Archetype = arch;
            s.IsCrit = isCrit;
            s.Homing = homing;
            s.ApplyMythic = applyMythic;
            s.JustLaunched = true;
            s.Active = true;

            s.Tr.position = pos;
            if (dir.sqrMagnitude > 0.001f) s.Tr.rotation = Quaternion.LookRotation(dir, Vector3.up);
            if (s.Trail != null) { s.Trail.Clear(); s.Trail.emitting = true; }
            s.Go.SetActive(true);
            pool[idx] = s;
        }

        public void Tick(float dt)
        {
            if (!_initialized || dt <= 0f) return;
            TickPool(_swarmPool, dt);
            TickPool(_hunterPool, dt);
            TickPool(_salvoPool, dt);
            TickClusters(dt);
        }

        private void TickPool(RocketSlot[] pool, float dt)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                if (!pool[i].Active) continue;
                RocketSlot s = pool[i];

                if (s.Homing && _grid != null)
                {
                    ICombatTarget t = s.TargetId >= 0 ? CombatTargetRegistry.Get(s.TargetId) : null;
                    if (t == null || !t.IsTargetAlive)
                    {
                        s.TargetId = s.Archetype == WeaponFireArchetype.RocketHunter
                            ? FindHunterPriorityTarget(s.Pos, 28f)
                            : FindNearestAliveEnemy(s.Pos, 22f);
                        t = s.TargetId >= 0 ? CombatTargetRegistry.Get(s.TargetId) : null;
                    }
                    if (t != null && t.IsTargetAlive)
                    {
                        Vector3 to = t.TargetPosition - s.Pos;
                        to.y = 0f;
                        if (to.sqrMagnitude > 0.04f)
                        {
                            Quaternion curRot = Quaternion.LookRotation(s.Dir, Vector3.up);
                            Quaternion targetRot = Quaternion.LookRotation(to.normalized, Vector3.up);
                            s.Dir = Quaternion.RotateTowards(curRot, targetRot, s.TurnRateDeg * dt) * Vector3.forward;
                            s.Dir.y = 0f;
                            if (s.Dir.sqrMagnitude > 0.0001f) s.Dir.Normalize();
                        }
                    }
                }

                Vector3 prev = s.Pos;
                Vector3 next = prev + s.Dir * (s.Speed * dt);
                bool hitObs = ObstacleCollisionHelper.TryCastObstacleSegment(
                    prev, next, 0.2f, _obstacleMask, s.JustLaunched, out RaycastHit obsHit, out Collider obsCol);
                s.JustLaunched = false;

                s.Pos = hitObs ? obsHit.point : next;
                s.Tr.position = s.Pos;
                if (s.Dir.sqrMagnitude > 0.001f) s.Tr.rotation = Quaternion.LookRotation(s.Dir, Vector3.up);
                s.Life -= dt;

                bool explode = hitObs || s.Life <= 0f;
                int directId = -1;

                if (!explode && _grid != null)
                {
                    int c = _grid.QueryRadiusNonAlloc(s.Pos.x, s.Pos.z, 0.65f, _queryBuf);
                    for (int k = 0; k < c; k++)
                    {
                        int id = _queryBuf[k];
                        ICombatTarget t = CombatTargetRegistry.Get(id);
                        if (t == null || !t.IsTargetAlive) continue;
                        Vector3 tp = t.TargetPosition;
                        float dx = tp.x - s.Pos.x;
                        float dz = tp.z - s.Pos.z;
                        float r = 0.42f + t.TargetHitRadius;
                        if (dx * dx + dz * dz <= r * r)
                        {
                            directId = id;
                            explode = true;
                            break;
                        }
                    }
                }

                if (explode)
                {
                    if (hitObs && obsCol != null)
                    {
                        ExplosiveObstacle3D exp = obsCol.GetComponentInParent<ExplosiveObstacle3D>();
                        if (exp != null && exp.IsTargetAlive) exp.ApplyDamage(s.Damage, s.IsCrit);
                    }
                    DetonateRocket(ref s, directId);
                    s.Active = false;
                    if (s.Trail != null) { s.Trail.emitting = false; s.Trail.Clear(); }
                    s.Go.SetActive(false);
                }
                pool[i] = s;
            }
        }

        private void DetonateRocket(ref RocketSlot s, int directId)
        {
            Color fxCol = s.Archetype == WeaponFireArchetype.RocketHunter ? HunterColor
                : (s.Archetype == WeaponFireArchetype.RocketSalvo ? SalvoColor : SwarmColor);

            int killedCount = 0;
            Vector3 lastKillPos = s.Pos;

            if (_grid != null)
            {
                int c = _grid.QueryRadiusNonAlloc(s.Pos.x, s.Pos.z, s.BlastRadius, _queryBuf);
                for (int i = 0; i < c; i++)
                {
                    int id = _queryBuf[i];
                    ICombatTarget t = CombatTargetRegistry.Get(id);
                    if (t == null || !t.IsTargetAlive) continue;

                    bool isDirect = id == directId;
                    float dmg = isDirect ? s.Damage : s.Damage * 0.78f;

                    if (s.Archetype == WeaponFireArchetype.RocketSalvo && s.ApplyMythic && t is IStatusEffectTarget burnTarget)
                    {
                        burnTarget.ApplyBurn(dmg * 0.45f, 3.0f);
                    }

                    t.ApplyDamage(dmg, s.IsCrit);
                    PlayerDroneController3D.NotifyWeaponDamageDealt(t, dmg, s.IsCrit);

                    if (s.KnockbackDist > 0.05f && t.IsTargetAlive && t is HoverEnemyController3D knockEnemy)
                    {
                        Vector3 push = knockEnemy.TargetPosition - s.Pos;
                        push.y = 0f;
                        if (push.sqrMagnitude < 0.001f) push = s.Dir;
                        knockEnemy.ApplyKnockback(push, s.KnockbackDist);
                    }

                    if (!t.IsTargetAlive)
                    {
                        killedCount++;
                        lastKillPos = t.TargetPosition;
                    }
                }
            }

            if (_pools != null && _explosionPrefab != null)
            {
                Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, s.Pos, Quaternion.identity);
                if (fx != null) fx.Play(_pools, s.BlastRadius, fxCol, 0.28f);
            }
            if (_pools != null && _shockwavePrefab != null)
            {
                ShockwaveRingVfx3D ring = _pools.Get<ShockwaveRingVfx3D>(_shockwavePrefab, new Vector3(s.Pos.x, 0.14f, s.Pos.z), Quaternion.Euler(90f, 0f, 0f));
                if (ring != null) ring.Play(_pools, 0.5f, s.BlastRadius * 1.9f, fxCol, 0.24f);
            }
            _hitSparks?.SpawnColoredHit(s.Pos, s.Dir, fxCol, Color.white, 4, 1.0f);
            GameBootstrapper.Instance?.Audio?.PlayExplosion();

            // Мифик «Рой» (Swarm): 2 мини-ракеты из точки гибели, строго depth == 0 -> 1
            if (s.Archetype == WeaponFireArchetype.RocketSwarm && s.ApplyMythic && s.CascadeDepth == 0 && killedCount > 0)
            {
                FireRocketSwarm(lastKillPos + Vector3.up * 0.7f, s.Dir, 2, s.Speed * 1.15f, s.Damage, s.IsCrit, 0f, false, cascadeDepth: 1);
            }

            // Мифик «Кластерная боеголовка» (Hunter): 3 мини-заряда, детонация через 0.25с
            if (s.Archetype == WeaponFireArchetype.RocketHunter && s.ApplyMythic)
            {
                SpawnClusterBomblets(s.Pos, s.Damage * 0.55f, Mathf.Max(2.0f, s.BlastRadius * 0.7f), s.IsCrit);
            }
        }

        private void SpawnClusterBomblets(Vector3 origin, float dmg, float radius, bool isCrit)
        {
            float baseAng = Random.Range(0f, 360f);
            for (int i = 0; i < 3; i++)
            {
                int idx = _clusterCursor;
                _clusterCursor = (_clusterCursor + 1) % MaxClusters;
                ClusterSlot c = _clusters[idx];
                float ang = (baseAng + i * 120f) * Mathf.Deg2Rad;
                Vector3 dst = origin + new Vector3(Mathf.Cos(ang) * 2.4f, 0f, Mathf.Sin(ang) * 2.4f);
                c.StartPos = new Vector3(origin.x, 0.8f, origin.z);
                c.TargetPos = new Vector3(dst.x, 0.2f, dst.z);
                c.Elapsed = 0f;
                c.Duration = 0.25f;
                c.Damage = dmg;
                c.Radius = radius;
                c.IsCrit = isCrit;
                c.Active = true;
                c.Tr.position = c.StartPos;
                c.Go.SetActive(true);
                _clusters[idx] = c;
            }
        }

        private void TickClusters(float dt)
        {
            for (int i = 0; i < MaxClusters; i++)
            {
                if (!_clusters[i].Active) continue;
                ClusterSlot c = _clusters[i];
                c.Elapsed += dt;
                float t = Mathf.Clamp01(c.Elapsed / c.Duration);
                Vector3 pos = Vector3.Lerp(c.StartPos, c.TargetPos, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * 1.4f;
                c.Tr.position = pos;

                if (t >= 1f)
                {
                    if (_grid != null)
                    {
                        int n = _grid.QueryRadiusNonAlloc(c.TargetPos.x, c.TargetPos.z, c.Radius, _queryBuf);
                        for (int k = 0; k < n; k++)
                        {
                            ICombatTarget target = CombatTargetRegistry.Get(_queryBuf[k]);
                            if (target != null && target.IsTargetAlive)
                            {
                                target.ApplyDamage(c.Damage, c.IsCrit);
                                PlayerDroneController3D.NotifyWeaponDamageDealt(target, c.Damage, c.IsCrit);
                            }
                        }
                    }
                    if (_pools != null && _explosionPrefab != null)
                    {
                        Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, c.TargetPos, Quaternion.identity);
                        if (fx != null) fx.Play(_pools, c.Radius, HunterColor, 0.22f);
                    }
                    GameBootstrapper.Instance?.Audio?.PlayExplosion();
                    c.Active = false;
                    c.Go.SetActive(false);
                }
                _clusters[i] = c;
            }
        }

        private int FindNearestAliveEnemy(Vector3 origin, float range)
        {
            if (_grid == null) return -1;
            int count = _grid.FindNearestCandidatesNonAlloc(origin.x, origin.z, range, _candIds, _candDistSq, 8);
            for (int i = 0; i < count; i++)
            {
                ICombatTarget t = CombatTargetRegistry.Get(_candIds[i]);
                if (t != null && t.IsTargetAlive && (t is HoverEnemyController3D || t is BossController3D || t is IStatusEffectTarget)) return _candIds[i];
            }
            return -1;
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root.gameObject);
            _initialized = false;
        }

        private static Mesh CreateSharedSphereMesh()
        {
            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh m = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temp);
            return m;
        }
    }
}
