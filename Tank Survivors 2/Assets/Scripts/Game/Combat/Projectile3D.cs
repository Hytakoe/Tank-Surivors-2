using Game.Core;
using Game.Data;
using Game.Enemies;
using Game.Enemies.Bosses;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Снаряд игрока из пула: пробивает цели, взрывается при контакте (BlastRadius),
    /// проверяет попадания через SpatialHashGridXZ с 0 аллокаций.
    /// </summary>
    public sealed class Projectile3D : MonoBehaviour
    {
        private const float ProjectileRadius = 0.25f;
        private const float MaxLifetime = 3.2f;
        private const int MaxHitTracking = 16;
        private const int MaxQueryCandidates = 64;
        private const float BlastRadiusMultiplier = 3f;

        private readonly int[] _hitQueryBuffer = new int[MaxQueryCandidates];
        private readonly int[] _pendingHitIds = new int[MaxQueryCandidates];
        private readonly float[] _pendingHitT = new float[MaxQueryCandidates];
        private readonly int[] _alreadyHitIds = new int[MaxHitTracking];
        private readonly int[] _aoeBuffer = new int[64];
        private readonly int[] _ricochetCandIds = new int[12];
        private readonly float[] _ricochetCandDistSq = new float[12];

        private int _alreadyHitCount;
        private Vector3 _velocity;
        private float _damage;
        private bool _isCrit;
        private int _pierceLeft;
        private int _ricochetsLeft;
        private bool _isRicochetBounce;
        private float _blastRadius;
        private float _life;
        private int _obstacleMask;
        private bool _justLaunched;
        private Color _projColor;

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private GameObject _explosionPrefab;
        private HitSparkPool3D _hitSparks;
        private Renderer _renderer;
        private TrailRenderer _trail;
        private MaterialPropertyBlock _mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _renderer = GetComponentInChildren<MeshRenderer>();
            _trail = GetComponentInChildren<TrailRenderer>(true);
            _mpb = new MaterialPropertyBlock();
        }

        public void Launch(
            PoolService pools,
            SpatialHashGridXZ grid,
            GameObject explosionPrefab,
            Vector3 velocity,
            float damage,
            bool isCrit,
            int pierce,
            float blastRadius,
            float scaleMult,
            int obstacleMask = 0,
            Vector3? muzzleCheckOrigin = null,
            HitSparkPool3D hitSparks = null,
            int ricochets = 0)
        {
            _pools = pools;
            _grid = grid;
            _explosionPrefab = explosionPrefab;
            _hitSparks = hitSparks;
            _velocity = velocity;
            _damage = damage;
            _isCrit = isCrit;
            _pierceLeft = pierce;
            _ricochetsLeft = Mathf.Max(0, ricochets);
            _isRicochetBounce = false;
            _blastRadius = blastRadius > 0f ? blastRadius * BlastRadiusMultiplier : 0f;
            _life = MaxLifetime;
            _alreadyHitCount = 0;
            System.Array.Clear(_alreadyHitIds, 0, MaxHitTracking);
            _obstacleMask = obstacleMask;
            _justLaunched = true;

            float baseScale = isCrit ? 1.28f : 1f;
            transform.localScale = Vector3.one * (baseScale * scaleMult);
            if (_velocity.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
            }

            Color projColor = isCrit ? new Color(1f, 0.7f, 0.2f, 1f) : new Color(0.35f, 0.92f, 1f, 1f);
            _projColor = projColor;
            if (_renderer != null)
            {
                _mpb.SetColor(BaseColorId, projColor);
                _mpb.SetColor(EmissionColorId, projColor * 2.2f);
                _renderer.SetPropertyBlock(_mpb);
            }

            if (_trail != null)
            {
                _trail.Clear();
                _trail.startColor = projColor;
                _trail.endColor = new Color(projColor.r, projColor.g, projColor.b, 0f);
                _trail.emitting = true;
            }

            if (muzzleCheckOrigin.HasValue && TryResolveMuzzleBlindZone(muzzleCheckOrigin.Value, transform.position))
            {
                return;
            }
        }

        private bool TryResolveMuzzleBlindZone(Vector3 turretCenter, Vector3 muzzlePos)
        {
            Vector3 castOrigin = new Vector3(turretCenter.x, muzzlePos.y, turretCenter.z);
            Vector3 delta = muzzlePos - castOrigin;
            float dist = delta.magnitude;
            if (dist <= 0.05f) return false;

            bool hitObstacle = ObstacleCollisionHelper.TryCastObstacleSegment(
                castOrigin,
                muzzlePos,
                0.18f,
                _obstacleMask,
                true,
                out RaycastHit obstacleHit,
                out Collider obstacleCollider);

            Vector3 sweepEnd = hitObstacle ? obstacleHit.point : muzzlePos;

            // Проверяем врагов в слепой зоне через XZ SpatialHashGridXZ (не зависит от смещения BoxCollider по Y и слоёв Default).
            if (SweepGridSegment(castOrigin, sweepEnd, out bool releasedByTarget))
            {
                return releasedByTarget;
            }

            if (hitObstacle)
            {
                HandleObstacleImpact(obstacleHit.point, obstacleCollider);
                ReleaseSelf();
                return true;
            }

            return false;
        }

        private bool SweepGridSegment(Vector3 start, Vector3 end, out bool released)
        {
            released = false;
            if (_grid == null) return false;

            float segDx = end.x - start.x;
            float segDz = end.z - start.z;
            float segLenSq = segDx * segDx + segDz * segDz;
            float segHalfLen = segLenSq > 0.000001f ? Mathf.Sqrt(segLenSq) * 0.5f : 0f;
            float midX = (start.x + end.x) * 0.5f;
            float midZ = (start.z + end.z) * 0.5f;

            int count = _grid.QueryRadiusNonAlloc(midX, midZ, segHalfLen + ProjectileRadius, _hitQueryBuffer);
            if (count <= 0) return false;

            int pendingCount = 0;
            for (int i = 0; i < count; i++)
            {
                int targetId = _hitQueryBuffer[i];
                if (WasAlreadyHit(targetId)) continue;

                ICombatTarget target = CombatTargetRegistry.Get(targetId);
                if (target == null || !target.IsTargetAlive) continue;

                Vector3 tPos = target.TargetPosition;
                float t = 0f;
                if (segLenSq > 0.000001f)
                {
                    t = Mathf.Clamp01(((tPos.x - start.x) * segDx + (tPos.z - start.z) * segDz) / segLenSq);
                }

                float closestX = start.x + segDx * t;
                float closestZ = start.z + segDz * t;
                float dx = tPos.x - closestX;
                float dz = tPos.z - closestZ;
                float hitSpan = ProjectileRadius + target.TargetHitRadius;
                if (dx * dx + dz * dz > hitSpan * hitSpan) continue;

                // Сортировка попаданий вставкой по параметру t (0..1) без аллокаций,
                // чтобы снаряд всегда поражал ближайшую по траектории цель первой.
                int insertAt = pendingCount++;
                while (insertAt > 0 && t < _pendingHitT[insertAt - 1])
                {
                    _pendingHitT[insertAt] = _pendingHitT[insertAt - 1];
                    _pendingHitIds[insertAt] = _pendingHitIds[insertAt - 1];
                    insertAt--;
                }
                _pendingHitT[insertAt] = t;
                _pendingHitIds[insertAt] = targetId;
            }

            if (pendingCount == 0) return false;

            for (int i = 0; i < pendingCount; i++)
            {
                int targetId = _pendingHitIds[i];
                if (WasAlreadyHit(targetId)) continue;

                ICombatTarget target = CombatTargetRegistry.Get(targetId);
                if (target == null || !target.IsTargetAlive) continue;

                float hitT = _pendingHitT[i];
                Vector3 hitPos = new Vector3(start.x + segDx * hitT, end.y, start.z + segDz * hitT);

                MarkHit(targetId);
                bool blockedByShield = target is BossCoreWeakpoint3D weakpoint && weakpoint.BlocksProjectiles;
                target.ApplyDamage(_damage, _isCrit);

                if (blockedByShield)
                {
                    _hitSparks?.SpawnColoredHit(hitPos, _velocity, new Color(0.35f, 0.92f, 1f, 1f), new Color(0.85f, 0.98f, 1f, 1f), 5, 1.0f);
                    if (_explosionPrefab != null && _pools != null)
                    {
                        Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, hitPos, Quaternion.identity);
                        if (fx != null) fx.Play(_pools, 0.45f, new Color(0.35f, 0.9f, 1f), 0.14f);
                    }
                    transform.position = hitPos;
                    ReleaseSelf();
                    released = true;
                    return true;
                }

                _hitSparks?.SpawnHit(hitPos, _velocity, _isCrit);
                if (_isRicochetBounce)
                {
                    RunMechanicsController3D.ActiveInstance?.RecordExternalMechanicDamage(RunMechanicId.Ricochet, _damage);
                }
                PlayerDroneController3D.NotifyWeaponDamageDealt(target, _damage, _isCrit);

                if (_blastRadius > 0f)
                {
                    ExplodeAt(hitPos, targetId);
                }

                if (_pierceLeft <= 0)
                {
                    if (_ricochetsLeft > 0 && TryRicochetFrom(hitPos, targetId))
                    {
                        return false;
                    }
                    transform.position = hitPos;
                    ReleaseSelf();
                    released = true;
                    return true;
                }
                _pierceLeft--;
            }

            return false;
        }

        private void HandleObstacleImpact(Vector3 pos, Collider obstacleCollider)
        {
            ExplosiveObstacle3D explosive = obstacleCollider != null
                ? obstacleCollider.GetComponentInParent<ExplosiveObstacle3D>()
                : null;
            if (explosive != null && explosive.IsTargetAlive && !WasAlreadyHit(explosive.CombatTargetId))
            {
                MarkHit(explosive.CombatTargetId);
                explosive.ApplyDamage(_damage, _isCrit);
            }

            if (_blastRadius > 0f)
            {
                ExplodeAt(pos, explosive != null ? explosive.CombatTargetId : -1);
            }
            else
            {
                _hitSparks?.SpawnColoredHit(pos, _velocity, _projColor, new Color(1f, 0.85f, 0.45f, 1f), 3, 0.8f);
                if (_explosionPrefab != null && _pools != null)
                {
                    var fx = _pools.Get<Explosion3D>(_explosionPrefab, pos, Quaternion.identity);
                    if (fx != null) fx.Play(_pools, 0.35f, _projColor, 0.12f);
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 prevPos = transform.position;
            Vector3 nextPos = prevPos + _velocity * dt;
            bool hitObstacle = ObstacleCollisionHelper.TryCastObstacleSegment(
                prevPos,
                nextPos,
                0.18f,
                _obstacleMask,
                _justLaunched,
                out RaycastHit obstacleHit,
                out Collider obstacleCollider);
            _justLaunched = false;

            transform.position = hitObstacle ? obstacleHit.point : nextPos;
            _life -= dt;
            if (_life <= 0f)
            {
                ReleaseSelf();
                return;
            }

            Vector3 pos = transform.position;
            SweepGridSegment(prevPos, pos, out bool releasedByTarget);
            if (releasedByTarget)
            {
                return;
            }

            if (hitObstacle)
            {
                HandleObstacleImpact(pos, obstacleCollider);
                ReleaseSelf();
            }
        }

        private void ExplodeAt(Vector3 center, int directTargetId)
        {
            if (_grid == null) return;
            GameBootstrapper.Instance?.Audio?.PlayExplosion();

            int count = _grid.QueryRadiusNonAlloc(center.x, center.z, _blastRadius, _aoeBuffer);
            for (int i = 0; i < count; i++)
            {
                int id = _aoeBuffer[i];
                if (id == directTargetId) continue;
                ICombatTarget t = CombatTargetRegistry.Get(id);
                if (t == null || !t.IsTargetAlive) continue;
                t.ApplyDamage(_damage, _isCrit);
                PlayerDroneController3D.NotifyWeaponDamageDealt(t, _damage, _isCrit);
            }

            if (_explosionPrefab != null && _pools != null)
            {
                var fx = _pools.Get<Explosion3D>(_explosionPrefab, center, Quaternion.identity);
                if (fx != null) fx.Play(_pools, _blastRadius, new Color(1f, 0.58f, 0.15f));
            }
        }

        private bool WasAlreadyHit(int targetId)
        {
            for (int i = 0; i < _alreadyHitCount; i++)
            {
                if (_alreadyHitIds[i] == targetId) return true;
            }
            return false;
        }

        private void MarkHit(int targetId)
        {
            if (_alreadyHitCount < MaxHitTracking)
            {
                _alreadyHitIds[_alreadyHitCount++] = targetId;
            }
        }

        private bool TryRicochetFrom(Vector3 hitPos, int hitTargetId)
        {
            if (_grid == null || _ricochetsLeft <= 0) return false;
            int candCount = _grid.FindNearestCandidatesNonAlloc(
                hitPos.x,
                hitPos.z,
                RunMechanicsController3D.RicochetSearchRadius,
                _ricochetCandIds,
                _ricochetCandDistSq,
                _ricochetCandIds.Length);

            for (int i = 0; i < candCount; i++)
            {
                int cid = _ricochetCandIds[i];
                if (cid == hitTargetId || WasAlreadyHit(cid)) continue;
                ICombatTarget cand = CombatTargetRegistry.Get(cid);
                if (cand == null || !cand.IsTargetAlive) continue;
                if (!(cand is HoverEnemyController3D || cand is BossController3D || cand is IStatusEffectTarget)) continue;

                Vector3 toNext = cand.TargetPosition - hitPos;
                toNext.y = 0f;
                if (toNext.sqrMagnitude < 0.0025f) continue;

                float speed = _velocity.magnitude;
                if (speed < 4f) speed = 16f;
                Vector3 nextDir = toNext.normalized;

                _ricochetsLeft--;
                _isRicochetBounce = true;
                _damage *= RunMechanicsController3D.RicochetDamageMultiplier;
                _velocity = nextDir * speed;
                _life = Mathf.Max(_life, 1.2f);
                _justLaunched = true;

                transform.position = hitPos;
                transform.rotation = Quaternion.LookRotation(nextDir, Vector3.up);
                _hitSparks?.SpawnColoredHit(hitPos, nextDir, new Color(0.28f, 0.96f, 1f, 1f), new Color(1f, 0.90f, 0.35f, 1f), 4, 0.95f);
                return true;
            }
            return false;
        }

        private void OnDisable()
        {
            _alreadyHitCount = 0;
            System.Array.Clear(_alreadyHitIds, 0, MaxHitTracking);
            _velocity = Vector3.zero;
            _hitSparks = null;
            _pierceLeft = 0;
            _ricochetsLeft = 0;
            _isRicochetBounce = false;
            _blastRadius = 0f;
            _life = 0f;
            _justLaunched = false;

            if (_trail != null)
            {
                _trail.emitting = false;
                _trail.Clear();
            }
        }

        private void ReleaseSelf()
        {
            if (_trail != null)
            {
                _trail.emitting = false;
                _trail.Clear();
            }
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
