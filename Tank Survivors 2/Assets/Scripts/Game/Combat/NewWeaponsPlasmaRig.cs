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
    /// Пулированный Zero-Allocation модуль ветки «Плазма»:
    /// - PlasmaPulse: быстрые циан-сгустки, мифик «Перегрузка» (каждый 5-й выстрел — большой нестабильный шар AoE).
    /// - PlasmaMortar: медленный крупный лайм-шар с большим взрывом, мифик «Расплавленная зона» (лужа 3с, тик 0.4с).
    /// - PlasmaArc: широкая горизонтальная пробивающая дуга (не чаще 1 хита на врага за пролёт), мифик «Пробой брони» (+25% урона на 3с).
    /// </summary>
    public sealed class NewWeaponsPlasmaRig
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private const int MaxBolts = 48;
        private const int MaxArcs = 16;
        private const int MaxHitsPerArc = 32;
        private const int QueryCapacity = 64;

        private struct PlasmaBoltSlot
        {
            public GameObject Go;
            public Transform Tr;
            public Renderer Rend;
            public TrailRenderer Trail;
            public Vector3 Pos;
            public Vector3 Vel;
            public float Damage;
            public float BlastRadius;
            public float HitRadius;
            public float Life;
            public float MaxTravelDist;
            public float TraveledDist;
            public bool IsCrit;
            public bool IsMortar;
            public bool IsOverload;
            public bool SpawnMoltenZone;
            public bool JustLaunched;
            public bool Active;
            public int RicochetsLeft;
            public int LastHitId;
            public int PrevHitId;
            public bool IsRicochetBounce;
        }

        private struct PlasmaArcSlot
        {
            public GameObject Go;
            public Transform Tr;
            public Renderer Rend;
            public Vector3 Pos;
            public Vector3 Dir;
            public float Speed;
            public float HalfWidth;
            public float Damage;
            public float Life;
            public float MaxLife;
            public bool IsCrit;
            public bool ApplyArmorBreak;
            public bool Active;
            public int HitCount;
            public int[] HitIds;
        }

        private readonly PlasmaBoltSlot[] _bolts = new PlasmaBoltSlot[MaxBolts];
        private readonly PlasmaArcSlot[] _arcs = new PlasmaArcSlot[MaxArcs];
        private readonly int[] _queryBuf = new int[QueryCapacity];
        private readonly int[] _aoeBuf = new int[QueryCapacity];
        private readonly int[] _ricochetCandIds = new int[12];
        private readonly float[] _ricochetCandDistSq = new float[12];

        private Transform _root;
        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private GameObject _explosionPrefab;
        private GameObject _shockwavePrefab;
        private GameObject _telegraphPrefab;
        private HitSparkPool3D _hitSparks;
        private int _obstacleMask;

        private MaterialPropertyBlock _mpb;
        private Material _glowMat;
        private Material _fxMat;
        private Material _trailMat;
        private Mesh _orbMesh;
        private Mesh _arcMesh;

        private int _boltCursor;
        private int _arcCursor;
        private int _pulseShotCounter;
        private bool _initialized;

        private static readonly Color CyanColor = new Color(0.18f, 0.94f, 1.0f, 1f);
        private static readonly Color OverloadColor = new Color(0.45f, 0.72f, 1.0f, 1f);
        private static readonly Color LimeColor = new Color(0.48f, 1.0f, 0.22f, 1f);
        private static readonly Color ArcColor = new Color(0.55f, 0.88f, 1.0f, 1f);

        public void Initialize(
            Transform parent,
            PoolService pools,
            SpatialHashGridXZ grid,
            GameObject projectilePlayerPrefab,
            GameObject explosionPrefab,
            GameObject shockwavePrefab,
            GameObject telegraphPrefab,
            HitSparkPool3D hitSparks,
            int obstacleMask)
        {
            _pools = pools;
            _grid = grid;
            _explosionPrefab = explosionPrefab;
            _shockwavePrefab = shockwavePrefab;
            _telegraphPrefab = telegraphPrefab;
            _hitSparks = hitSparks;
            _obstacleMask = obstacleMask;

            if (_initialized) return;
            _initialized = true;

            _mpb = new MaterialPropertyBlock();
            _root = new GameObject("PlasmaWeaponsPool").transform;
            _root.SetParent(parent, false);

            if (projectilePlayerPrefab != null)
            {
                MeshRenderer mr = projectilePlayerPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (mr != null) _glowMat = mr.sharedMaterial;
                MeshFilter mf = projectilePlayerPrefab.GetComponentInChildren<MeshFilter>(true);
                if (mf != null) _orbMesh = mf.sharedMesh;
                TrailRenderer tr = projectilePlayerPrefab.GetComponentInChildren<TrailRenderer>(true);
                if (tr != null) _trailMat = tr.sharedMaterial;
            }
            if (explosionPrefab != null)
            {
                MeshRenderer er = explosionPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (er != null) _fxMat = er.sharedMaterial;
            }

            if (_orbMesh == null) _orbMesh = CreateSharedSphereMesh();
            _arcMesh = CreatePlasmaArcMesh();

            for (int i = 0; i < MaxBolts; i++)
            {
                GameObject go = new GameObject($"PlasmaBolt_{i}");
                go.transform.SetParent(_root, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _orbMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _glowMat != null ? _glowMat : _fxMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                TrailRenderer trail = null;
                if (_trailMat != null)
                {
                    trail = go.AddComponent<TrailRenderer>();
                    trail.sharedMaterial = _trailMat;
                    trail.time = 0.14f;
                    trail.minVertexDistance = 0.18f;
                    trail.startWidth = 0.22f;
                    trail.endWidth = 0.02f;
                    trail.shadowCastingMode = ShadowCastingMode.Off;
                    trail.receiveShadows = false;
                    trail.emitting = false;
                }
                go.SetActive(false);

                _bolts[i] = new PlasmaBoltSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Rend = mr,
                    Trail = trail
                };
            }

            for (int i = 0; i < MaxArcs; i++)
            {
                GameObject go = new GameObject($"PlasmaArc_{i}");
                go.transform.SetParent(_root, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _arcMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _fxMat != null ? _fxMat : _glowMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);

                _arcs[i] = new PlasmaArcSlot
                {
                    Go = go,
                    Tr = go.transform,
                    Rend = mr,
                    HitIds = new int[MaxHitsPerArc]
                };
            }
        }

        public void ResetShotCounters()
        {
            _pulseShotCounter = 0;
        }

        public void ReleaseAll()
        {
            _pulseShotCounter = 0;
            for (int i = 0; i < MaxBolts; i++)
            {
                if (_bolts[i].Active)
                {
                    _bolts[i].Active = false;
                    if (_bolts[i].Trail != null) { _bolts[i].Trail.emitting = false; _bolts[i].Trail.Clear(); }
                    if (_bolts[i].Go != null) _bolts[i].Go.SetActive(false);
                }
            }
            for (int i = 0; i < MaxArcs; i++)
            {
                if (_arcs[i].Active)
                {
                    _arcs[i].Active = false;
                    _arcs[i].HitCount = 0;
                    if (_arcs[i].Go != null) _arcs[i].Go.SetActive(false);
                }
            }
        }

        public void FirePlasmaPulse(
            Vector3 pos,
            Vector3 dir,
            float speed,
            float damage,
            bool isCrit,
            float blastBonus,
            bool mythicOverload,
            bool isEcho)
        {
            if (!_initialized) return;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();

            bool triggerOverload = false;
            if (!isEcho)
            {
                _pulseShotCounter++;
                if (mythicOverload && (_pulseShotCounter % 5 == 0))
                {
                    triggerOverload = true;
                }
            }

            float scale = triggerOverload ? 0.92f : (isCrit ? 0.44f : 0.34f);
            float dmg = triggerOverload ? damage * 1.95f : damage;
            float blast = triggerOverload ? Mathf.Max(3.2f, 3.2f + blastBonus * 1.5f) : (blastBonus > 0f ? blastBonus * 2.2f : 0f);
            float hitR = triggerOverload ? 0.65f : 0.36f;
            Color col = triggerOverload ? OverloadColor : (isCrit ? new Color(0.75f, 0.98f, 1f, 1f) : CyanColor);

            SpawnBolt(pos, dir * speed, dmg, isCrit || triggerOverload, blast, hitR, 2.2f, 0f, scale, col, false, triggerOverload, false);
        }

        public void FirePlasmaMortar(
            Vector3 pos,
            Vector3 dir,
            float speed,
            float damage,
            bool isCrit,
            float blastBonus,
            bool mythicMoltenZone)
        {
            if (!_initialized) return;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();

            float targetDist = 14.5f;
            if (_grid != null && _grid.TryFindNearest(pos.x, pos.z, 26f, out int nearId, out Vector3 nearPos))
            {
                ICombatTarget t = CombatTargetRegistry.Get(nearId);
                if (t != null && t.IsTargetAlive)
                {
                    float d = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(nearPos.x, 0f, nearPos.z));
                    targetDist = Mathf.Clamp(d, 4.5f, 24f);
                }
            }

            float blast = Mathf.Max(2.77f, 2.92f + blastBonus * 2.5f);
            float mortarSpeed = Mathf.Clamp(speed * 0.58f, 8.5f, 16f);
            SpawnBolt(pos, dir * mortarSpeed, damage, isCrit, blast, 0.58f, 3.0f, targetDist, 0.85f, LimeColor, true, false, mythicMoltenZone);
        }

        public void FirePlasmaArc(
            Vector3 pos,
            Vector3 dir,
            float speed,
            float damage,
            bool isCrit,
            float blastBonus,
            bool mythicArmorBreak)
        {
            if (!_initialized) return;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();

            int idx = _arcCursor;
            _arcCursor = (_arcCursor + 1) % MaxArcs;
            PlasmaArcSlot slot = _arcs[idx];

            float halfWidth = 2.4f + Mathf.Clamp(blastBonus * 0.8f, 0f, 1.4f);
            slot.Pos = new Vector3(pos.x, Mathf.Max(0.75f, pos.y), pos.z);
            slot.Dir = dir;
            slot.Speed = Mathf.Clamp(speed * 0.82f, 12f, 22f);
            slot.HalfWidth = halfWidth;
            slot.Damage = damage;
            slot.MaxLife = 1.05f;
            slot.Life = slot.MaxLife;
            slot.IsCrit = isCrit;
            slot.ApplyArmorBreak = mythicArmorBreak;
            slot.HitCount = 0;
            slot.Active = true;

            slot.Tr.position = slot.Pos;
            slot.Tr.rotation = Quaternion.LookRotation(dir, Vector3.up);
            slot.Tr.localScale = new Vector3(halfWidth * 2f, 1f, 1.15f);
            Color c = mythicArmorBreak ? new Color(0.84f, 0.42f, 1f, 0.9f) : ArcColor;
            c.a = 0.85f;
            _mpb.Clear();
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(EmissionColorId, c * 2.4f);
            slot.Rend.SetPropertyBlock(_mpb);
            slot.Go.SetActive(true);
            _arcs[idx] = slot;
        }

        private void SpawnBolt(
            Vector3 pos,
            Vector3 vel,
            float damage,
            bool isCrit,
            float blastRadius,
            float hitRadius,
            float lifetime,
            float maxTravelDist,
            float scale,
            Color color,
            bool isMortar,
            bool isOverload,
            bool spawnMoltenZone)
        {
            int idx = _boltCursor;
            _boltCursor = (_boltCursor + 1) % MaxBolts;
            PlasmaBoltSlot slot = _bolts[idx];

            slot.Pos = pos;
            slot.Vel = vel;
            slot.Damage = damage;
            slot.IsCrit = isCrit;
            slot.BlastRadius = blastRadius;
            slot.HitRadius = hitRadius;
            slot.Life = lifetime;
            slot.MaxTravelDist = maxTravelDist;
            slot.TraveledDist = 0f;
            slot.IsMortar = isMortar;
            slot.IsOverload = isOverload;
            slot.SpawnMoltenZone = spawnMoltenZone;
            slot.JustLaunched = true;
            slot.Active = true;
            slot.RicochetsLeft = !isMortar && RunMechanicsController3D.ActiveInstance != null
                ? RunMechanicsController3D.ActiveInstance.GetRicochetCount()
                : 0;
            slot.LastHitId = -1;
            slot.PrevHitId = -1;
            slot.IsRicochetBounce = false;

            slot.Tr.position = pos;
            if (vel.sqrMagnitude > 0.01f) slot.Tr.rotation = Quaternion.LookRotation(vel.normalized, Vector3.up);
            slot.Tr.localScale = isMortar || isOverload ? Vector3.one * scale : new Vector3(scale * 0.72f, scale * 0.72f, scale * 1.9f);

            _mpb.Clear();
            _mpb.SetColor(BaseColorId, color);
            _mpb.SetColor(EmissionColorId, color * (isOverload || isMortar ? 2.8f : 2.3f));
            slot.Rend.SetPropertyBlock(_mpb);

            if (slot.Trail != null)
            {
                slot.Trail.Clear();
                slot.Trail.startWidth = isMortar ? 0.52f : (isOverload ? 0.45f : 0.18f);
                slot.Trail.startColor = color;
                slot.Trail.endColor = new Color(color.r, color.g, color.b, 0f);
                slot.Trail.emitting = true;
            }
            slot.Go.SetActive(true);
            _bolts[idx] = slot;
        }

        public void Tick(float dt)
        {
            if (!_initialized || dt <= 0f) return;
            TickBolts(dt);
            TickArcs(dt);
        }

        private void TickBolts(float dt)
        {
            for (int i = 0; i < MaxBolts; i++)
            {
                if (!_bolts[i].Active) continue;
                PlasmaBoltSlot s = _bolts[i];
                Vector3 prev = s.Pos;
                Vector3 next = prev + s.Vel * dt;
                float stepDist = s.Vel.magnitude * dt;

                bool hitObs = ObstacleCollisionHelper.TryCastObstacleSegment(
                    prev, next, s.HitRadius * 0.6f, _obstacleMask, s.JustLaunched, out RaycastHit obsHit, out Collider obsCol);
                s.JustLaunched = false;

                s.Pos = hitObs ? obsHit.point : next;
                s.Tr.position = s.Pos;
                s.TraveledDist += stepDist;
                s.Life -= dt;

                bool detonate = false;
                int directTargetId = -1;

                if (_grid != null)
                {
                    int c = _grid.QueryRadiusNonAlloc(s.Pos.x, s.Pos.z, s.HitRadius + 0.3f, _queryBuf);
                    for (int k = 0; k < c; k++)
                    {
                        int id = _queryBuf[k];
                        if (id == s.LastHitId) continue;
                        ICombatTarget t = CombatTargetRegistry.Get(id);
                        if (t == null || !t.IsTargetAlive) continue;
                        Vector3 tp = t.TargetPosition;
                        float dx = tp.x - s.Pos.x;
                        float dz = tp.z - s.Pos.z;
                        float span = s.HitRadius + t.TargetHitRadius;
                        if (dx * dx + dz * dz <= span * span)
                        {
                            directTargetId = id;
                            detonate = true;
                            t.ApplyDamage(s.Damage, s.IsCrit);
                            if (s.IsRicochetBounce)
                            {
                                RunMechanicsController3D.ActiveInstance?.RecordExternalMechanicDamage(RunMechanicId.Ricochet, s.Damage);
                            }
                            PlayerDroneController3D.NotifyWeaponDamageDealt(t, s.Damage, s.IsCrit);
                            _hitSparks?.SpawnColoredHit(s.Pos, s.Vel, s.IsMortar ? LimeColor : CyanColor, Color.white, s.IsCrit ? 5 : 3, 1.0f);
                            break;
                        }
                    }
                }

                if (!detonate && hitObs)
                {
                    ExplosiveObstacle3D exp = obsCol != null ? obsCol.GetComponentInParent<ExplosiveObstacle3D>() : null;
                    if (exp != null && exp.IsTargetAlive)
                    {
                        directTargetId = exp.CombatTargetId;
                        exp.ApplyDamage(s.Damage, s.IsCrit);
                    }
                    detonate = true;
                }

                if (!detonate && ((s.MaxTravelDist > 0f && s.TraveledDist >= s.MaxTravelDist) || s.Life <= 0f))
                {
                    if (s.IsMortar || s.IsOverload) detonate = true;
                    else
                    {
                        DeactivateBolt(i);
                        continue;
                    }
                }

                if (detonate)
                {
                    if (s.BlastRadius > 0f)
                    {
                        Color fxCol = s.IsMortar ? LimeColor : (s.IsOverload ? OverloadColor : CyanColor);
                        DetonatePlasma(s.Pos, s.BlastRadius, s.Damage * (s.IsMortar ? 1f : 0.85f), s.IsCrit, directTargetId, fxCol, s.SpawnMoltenZone, s.IsRicochetBounce);
                    }
                    if (!s.IsMortar && directTargetId >= 0 && s.RicochetsLeft > 0 && TryRicochetBolt(ref s, directTargetId))
                    {
                        _bolts[i] = s;
                    }
                    else
                    {
                        DeactivateBolt(i);
                    }
                }
                else
                {
                    _bolts[i] = s;
                }
            }
        }

        private void DetonatePlasma(Vector3 center, float radius, float dmg, bool isCrit, int excludeId, Color color, bool spawnMoltenZone, bool isRicochetBounce = false)
        {
            if (_grid != null)
            {
                float ricochetDmg = 0f;
                int c = _grid.QueryRadiusNonAlloc(center.x, center.z, radius, _aoeBuf);
                for (int i = 0; i < c; i++)
                {
                    int id = _aoeBuf[i];
                    if (id == excludeId) continue;
                    ICombatTarget t = CombatTargetRegistry.Get(id);
                    if (t == null || !t.IsTargetAlive) continue;
                    t.ApplyDamage(dmg, isCrit);
                    PlayerDroneController3D.NotifyWeaponDamageDealt(t, dmg, isCrit);
                    if (isRicochetBounce) ricochetDmg += dmg;
                }
                if (ricochetDmg > 0f)
                {
                    RunMechanicsController3D.ActiveInstance?.RecordExternalMechanicDamage(RunMechanicId.Ricochet, ricochetDmg);
                }
            }

            if (_pools != null && _explosionPrefab != null)
            {
                Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, center, Quaternion.identity);
                if (fx != null) fx.Play(_pools, radius, color, 0.28f);
            }
            if (_pools != null && _shockwavePrefab != null)
            {
                ShockwaveRingVfx3D ring = _pools.Get<ShockwaveRingVfx3D>(_shockwavePrefab, new Vector3(center.x, 0.14f, center.z), Quaternion.Euler(90f, 0f, 0f));
                if (ring != null) ring.Play(_pools, 0.8f, radius * 2.0f, color, 0.28f);
            }

            if (spawnMoltenZone && _pools != null && _telegraphPrefab != null)
            {
                Vector3 zPos = new Vector3(center.x, 0.045f, center.z);
                TelegraphZone3D zone = _pools.Get<TelegraphZone3D>(_telegraphPrefab, zPos, Quaternion.identity);
                if (zone != null)
                {
                    zone.ShowPlayerIonZone(_pools, _grid, zPos, radius * 0.92f, 3.0f, dmg * 0.32f, 0.4f, LimeColor);
                }
            }

            GameBootstrapper.Instance?.Audio?.PlayExplosion();
        }

        private void TickArcs(float dt)
        {
            for (int i = 0; i < MaxArcs; i++)
            {
                if (!_arcs[i].Active) continue;
                PlasmaArcSlot s = _arcs[i];
                s.Life -= dt;
                if (s.Life <= 0f)
                {
                    s.Active = false;
                    s.HitCount = 0;
                    s.Go.SetActive(false);
                    _arcs[i] = s;
                    continue;
                }

                s.Pos += s.Dir * (s.Speed * dt);
                s.Tr.position = s.Pos;
                float t = 1f - (s.Life / s.MaxLife);
                float widen = Mathf.Lerp(0.85f, 1.38f, t);
                s.Tr.localScale = new Vector3(s.HalfWidth * 2f * widen, 1f, Mathf.Lerp(1.05f, 1.35f, t));
                float alpha = Mathf.Clamp01(s.Life / (s.MaxLife * 0.4f));
                Color c = s.ApplyArmorBreak ? new Color(0.84f, 0.42f, 1f, alpha * 0.88f) : new Color(ArcColor.r, ArcColor.g, ArcColor.b, alpha * 0.85f);
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(EmissionColorId, c * (2.2f * alpha));
                s.Rend.SetPropertyBlock(_mpb);

                if (_grid != null)
                {
                    float effHalfW = s.HalfWidth * widen;
                    int count = _grid.QueryRadiusNonAlloc(s.Pos.x, s.Pos.z, effHalfW + 0.8f, _queryBuf);
                    Vector3 right = new Vector3(-s.Dir.z, 0f, s.Dir.x);
                    for (int k = 0; k < count; k++)
                    {
                        int id = _queryBuf[k];
                        if (ArcAlreadyHit(ref s, id)) continue;
                        ICombatTarget target = CombatTargetRegistry.Get(id);
                        if (target == null || !target.IsTargetAlive) continue;

                        Vector3 to = target.TargetPosition - s.Pos;
                        to.y = 0f;
                        float fwd = Vector3.Dot(to, s.Dir);
                        float lat = Mathf.Abs(Vector3.Dot(to, right));
                        if (Mathf.Abs(fwd) <= 1.25f + target.TargetHitRadius && lat <= effHalfW + target.TargetHitRadius)
                        {
                            MarkArcHit(ref s, id);
                            if (s.ApplyArmorBreak)
                            {
                                if (target is HoverEnemyController3D enemy) enemy.ApplyVulnerability(0.25f, 3.0f);
                                else if (target is BossController3D boss) boss.ApplyVulnerability(0.25f, 3.0f);
                            }
                            target.ApplyDamage(s.Damage, s.IsCrit);
                            PlayerDroneController3D.NotifyWeaponDamageDealt(target, s.Damage, s.IsCrit);
                            _hitSparks?.SpawnColoredHit(target.TargetPosition + Vector3.up * 0.6f, s.Dir, ArcColor, Color.white, 3, 0.9f);
                        }
                    }
                }
                _arcs[i] = s;
            }
        }

        private static bool ArcAlreadyHit(ref PlasmaArcSlot slot, int id)
        {
            for (int i = 0; i < slot.HitCount; i++) if (slot.HitIds[i] == id) return true;
            return false;
        }

        private static void MarkArcHit(ref PlasmaArcSlot slot, int id)
        {
            if (slot.HitCount < MaxHitsPerArc) slot.HitIds[slot.HitCount++] = id;
        }

        private bool TryRicochetBolt(ref PlasmaBoltSlot s, int hitTargetId)
        {
            if (_grid == null || s.RicochetsLeft <= 0) return false;
            int candCount = _grid.FindNearestCandidatesNonAlloc(
                s.Pos.x,
                s.Pos.z,
                RunMechanicsController3D.RicochetSearchRadius,
                _ricochetCandIds,
                _ricochetCandDistSq,
                _ricochetCandIds.Length);

            for (int i = 0; i < candCount; i++)
            {
                int cid = _ricochetCandIds[i];
                if (cid == hitTargetId || cid == s.LastHitId || cid == s.PrevHitId) continue;
                ICombatTarget cand = CombatTargetRegistry.Get(cid);
                if (cand == null || !cand.IsTargetAlive) continue;
                if (!(cand is HoverEnemyController3D || cand is BossController3D || cand is IStatusEffectTarget)) continue;

                Vector3 toNext = cand.TargetPosition - s.Pos;
                toNext.y = 0f;
                if (toNext.sqrMagnitude < 0.0025f) continue;

                float speed = s.Vel.magnitude;
                if (speed < 4f) speed = 16f;
                Vector3 nextDir = toNext.normalized;

                s.RicochetsLeft--;
                s.PrevHitId = s.LastHitId;
                s.LastHitId = hitTargetId;
                s.IsRicochetBounce = true;
                s.Damage *= RunMechanicsController3D.RicochetDamageMultiplier;
                s.Vel = nextDir * speed;
                s.Life = Mathf.Max(s.Life, 1.0f);
                s.JustLaunched = true;
                s.Tr.rotation = Quaternion.LookRotation(nextDir, Vector3.up);
                _hitSparks?.SpawnColoredHit(s.Pos, nextDir, CyanColor, new Color(1f, 0.90f, 0.35f, 1f), 4, 0.95f);
                return true;
            }
            return false;
        }

        private void DeactivateBolt(int i)
        {
            _bolts[i].Active = false;
            if (_bolts[i].Trail != null) { _bolts[i].Trail.emitting = false; _bolts[i].Trail.Clear(); }
            if (_bolts[i].Go != null) _bolts[i].Go.SetActive(false);
        }

        public void Dispose()
        {
            if (_arcMesh != null) Object.Destroy(_arcMesh);
            if (_root != null) Object.Destroy(_root.gameObject);
            _initialized = false;
        }

        private static Mesh CreatePlasmaArcMesh()
        {
            const int segs = 12;
            var verts = new Vector3[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float ang = Mathf.Lerp(-0.95f, 0.95f, u);
                float x = Mathf.Sin(ang) * 0.52f;
                float zOuter = Mathf.Cos(ang) * 0.55f;
                float zInner = zOuter - 0.34f;
                verts[i * 2] = new Vector3(x, 0.08f, zOuter);
                verts[i * 2 + 1] = new Vector3(x, -0.02f, zInner);
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
            }
            var m = new Mesh { name = "PlasmaArcSharedMesh" };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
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
