using Game.Core;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Мина тяжелого мифического корпуса (Hull_Heavy): ставится из пула, активируется через 0.5с.</summary>
    public sealed class Mine3D : MonoBehaviour
    {
        private readonly int[] _queryBuffer = new int[64];

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private GameObject _explosionPrefab;
        private float _damage;
        private float _armTimer;
        private float _lifeTimer;

        public void Arm(PoolService pools, SpatialHashGridXZ grid, GameObject explosionPrefab, float damage)
        {
            _pools = pools;
            _grid = grid;
            _explosionPrefab = explosionPrefab;
            _damage = damage;
            _armTimer = 0.5f;
            _lifeTimer = 14f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_armTimer > 0f) _armTimer -= dt;
            _lifeTimer -= dt;
            if (_lifeTimer <= 0f)
            {
                ReleaseSelf();
                return;
            }

            if (_armTimer > 0f || _grid == null) return;

            Vector3 p = transform.position;
            int hits = _grid.QueryRadiusNonAlloc(p.x, p.z, 1.4f, _queryBuffer);
            bool triggered = false;
            for (int i = 0; i < hits; i++)
            {
                ICombatTarget t = CombatTargetRegistry.Get(_queryBuffer[i]);
                if (t != null && t.IsTargetAlive)
                {
                    triggered = true;
                    break;
                }
            }

            if (!triggered) return;

            int aoe = _grid.QueryRadiusNonAlloc(p.x, p.z, 3.2f, _queryBuffer);
            for (int i = 0; i < aoe; i++)
            {
                ICombatTarget t = CombatTargetRegistry.Get(_queryBuffer[i]);
                if (t != null && t.IsTargetAlive)
                {
                    t.ApplyDamage(_damage, false);
                }
            }

            if (_explosionPrefab != null && _pools != null)
            {
                var fx = _pools.Get<Explosion3D>(_explosionPrefab, p + Vector3.up * 0.4f, Quaternion.identity);
                if (fx != null) fx.Play(_pools, 3.0f, new Color(1f, 0.35f, 0.1f));
            }
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
            ReleaseSelf();
        }

        private void ReleaseSelf()
        {
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
