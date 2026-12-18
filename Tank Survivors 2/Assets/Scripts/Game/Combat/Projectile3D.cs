using Game.Core;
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
        private const float BlastRadiusMultiplier = 3f;

        private readonly int[] _hitQueryBuffer = new int[32];
        private readonly int[] _alreadyHitIds = new int[MaxHitTracking];
        private readonly int[] _aoeBuffer = new int[64];
        private readonly RaycastHit[] _muzzleCastHits = new RaycastHit[8];
        private readonly Collider[] _muzzleOverlapHits = new Collider[8];

        private int _alreadyHitCount;
        private Vector3 _velocity;
        private float _damage;
        private bool _isCrit;
        private int _pierceLeft;
        private float _blastRadius;
        private float _life;
        private int _obstacleMask;
        private bool _justLaunched;
        private Color _projColor;

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private GameObject _explosionPrefab;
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
            Vector3? muzzleCheckOrigin = null)
        {
            _pools = pools;
            _grid = grid;
            _explosionPrefab = explosionPrefab;
            _velocity = velocity;
            _damage = damage;
            _isCrit = isCrit;
            _pierceLeft = pierce;
            _blastRadius = blastRadius > 0f ? blastRadius * BlastRadiusMultiplier : 0f;
            _life = MaxLifetime;
            _alreadyHitCount = 0;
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

            if (ObstacleCollisionHelper.TryCastObstacleSegment(
                castOrigin,
                muzzlePos,
                0.18f,
                _obstacleMask,
                true,
                out RaycastHit obstacleHit,
                out Collider obstacleCollider))
            {
                HandleObstacleImpact(obstacleHit.point, obstacleCollider);
                ReleaseSelf();
                return true;
            }

            int enemyCastMask = (_obstacleMask != 0 ? ~_obstacleMask : Physics.DefaultRaycastLayers) & ~(1 << 2);

            int overlapCount = Physics.OverlapSphereNonAlloc(
                castOrigin,
                ProjectileRadius,
                _muzzleOverlapHits,
                enemyCastMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < overlapCount; i++)
            {
                if (TryHitColliderTarget(_muzzleOverlapHits[i], castOrigin))
                {
                    return true;
                }
            }

            int castCount = Physics.SphereCastNonAlloc(
                castOrigin,
                ProjectileRadius,
                delta / dist,
                _muzzleCastHits,
                dist,
                enemyCastMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < castCount; i++)
            {
                RaycastHit hit = _muzzleCastHits[i];
                if (TryHitColliderTarget(hit.collider, hit.point))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryHitColliderTarget(Collider col, Vector3 hitPos)
        {
            if (col == null) return false;
            ICombatTarget target = col.GetComponentInParent<ICombatTarget>();
            if (target == null || !target.IsTargetAlive) return false;

            int targetId = target.CombatTargetId;
            if (WasAlreadyHit(targetId)) return false;

            MarkHit(targetId);
            target.ApplyDamage(_damage, _isCrit);

            if (_blastRadius > 0f)
            {
                ExplodeAt(hitPos, targetId);
            }

            if (_pierceLeft <= 0)
            {
                ReleaseSelf();
                return true;
            }

            _pierceLeft--;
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
            else if (_explosionPrefab != null && _pools != null)
            {
                var fx = _pools.Get<Explosion3D>(_explosionPrefab, pos, Quaternion.identity);
                if (fx != null) fx.Play(_pools, 0.35f, _projColor, 0.12f);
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
            if (_grid != null)
            {
                int count = _grid.QueryRadiusNonAlloc(pos.x, pos.z, ProjectileRadius, _hitQueryBuffer);

                for (int i = 0; i < count; i++)
                {
                    int targetId = _hitQueryBuffer[i];
                    if (WasAlreadyHit(targetId)) continue;

                    ICombatTarget target = CombatTargetRegistry.Get(targetId);
                    if (target == null || !target.IsTargetAlive) continue;

                    Vector3 tPos = target.TargetPosition;
                    float dx = tPos.x - pos.x;
                    float dz = tPos.z - pos.z;
                    float hitSpan = ProjectileRadius + target.TargetHitRadius;
                    if (dx * dx + dz * dz > hitSpan * hitSpan) continue;

                    MarkHit(targetId);
                    target.ApplyDamage(_damage, _isCrit);

                    if (_blastRadius > 0f)
                    {
                        ExplodeAt(pos, targetId);
                    }

                    if (_pierceLeft <= 0)
                    {
                        ReleaseSelf();
                        return;
                    }
                    _pierceLeft--;
                }
            }

            if (hitObstacle)
            {
                HandleObstacleImpact(pos, obstacleCollider);
                ReleaseSelf();
            }
        }

        private void ExplodeAt(Vector3 center, int directTargetId)
        {
            int count = _grid.QueryRadiusNonAlloc(center.x, center.z, _blastRadius, _aoeBuffer);
            for (int i = 0; i < count; i++)
            {
                int id = _aoeBuffer[i];
                if (id == directTargetId) continue;
                ICombatTarget t = CombatTargetRegistry.Get(id);
                if (t == null || !t.IsTargetAlive) continue;
                t.ApplyDamage(_damage, _isCrit);
            }

            if (_explosionPrefab != null && _pools != null)
            {
                var fx = _pools.Get<Explosion3D>(_explosionPrefab, center, Quaternion.identity);
                if (fx != null) fx.Play(_pools, _blastRadius, new Color(1f, 0.58f, 0.15f));
            }
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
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

        private void OnDisable()
        {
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
