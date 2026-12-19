using Game.Combat;
using Game.Core;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Взрываемый объект биома (цистерны Obstacle_FuelTank, бочки Decor_ToxicBarrels).
    /// При получении урона детонирует, нанося урон по площади окружающим врагам.
    /// </summary>
    public sealed class ExplosiveObstacle3D : MonoBehaviour, ICombatTarget
    {
        private readonly int[] _aoeBuffer = new int[64];

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private GameObject _explosionPrefab;
        private float _hp = 35f;
        private float _blastDamage = 95f;
        private float _blastRadius = 6.5f;
        private bool _detonated;
        private int _targetId = -1;

        public int CombatTargetId => _targetId;
        public bool IsTargetAlive => !_detonated && gameObject.activeInHierarchy;
        public Vector3 TargetPosition => transform.position;
        public float TargetHitRadius => 1.35f;

        public void Activate(PoolService pools, SpatialHashGridXZ grid, GameObject explosionPrefab, float damageScale = 1f)
        {
            _pools = pools;
            _grid = grid;
            _explosionPrefab = explosionPrefab;
            _hp = 30f;
            _blastDamage = 110f * Mathf.Max(1f, damageScale);
            _detonated = false;

            if (_targetId < 0)
            {
                _targetId = CombatTargetRegistry.Register(this);
            }
        }

        public void RegisterInGrid()
        {
            if (IsTargetAlive && _targetId >= 0 && _grid != null)
            {
                Vector3 p = transform.position;
                _grid.Insert(_targetId, p.x, p.z, TargetHitRadius);
            }
        }

        public void DeactivateTarget()
        {
            if (_targetId >= 0)
            {
                CombatTargetRegistry.Unregister(_targetId);
                _targetId = -1;
            }
        }

        private void OnDisable()
        {
            DeactivateTarget();
        }

        public void ApplyDamage(float amount, bool isCrit)
        {
            if (_detonated) return;
            _hp -= amount;
            if (_hp <= 0f)
            {
                Detonate();
            }
        }

        private void Detonate()
        {
            if (_detonated) return;
            _detonated = true;
            Vector3 center = transform.position;
            DeactivateTarget();

            if (_grid != null)
            {
                int count = _grid.QueryRadiusNonAlloc(center.x, center.z, _blastRadius, _aoeBuffer);
                for (int i = 0; i < count; i++)
                {
                    ICombatTarget target = CombatTargetRegistry.Get(_aoeBuffer[i]);
                    if (target != null && target.IsTargetAlive)
                    {
                        target.ApplyDamage(_blastDamage, true);
                    }
                }
            }

            if (_explosionPrefab != null && _pools != null)
            {
                var fx = _pools.Get<Explosion3D>(_explosionPrefab, center + Vector3.up * 0.6f, Quaternion.identity);
                if (fx != null) fx.Play(_pools, _blastRadius, new Color(1f, 0.42f, 0.12f), 0.35f);
            }

            RunSessionController.Instance?.Achievements?.NotifyDecorDestroyed();
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
