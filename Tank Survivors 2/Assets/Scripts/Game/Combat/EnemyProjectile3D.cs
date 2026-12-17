using Game.Core;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Снаряд пришельцев из пула, летящий в плоскости XZ.</summary>
    public sealed class EnemyProjectile3D : MonoBehaviour
    {
        private const float MaxLifetime = 5.5f;
        private const float PlayerHitRadius = 1.15f;

        private PoolService _pools;
        private PlayerTankController3D _player;
        private Vector3 _velocity;
        private float _damage;
        private float _life;
        private int _obstacleMask;
        private GameObject _impactPrefab;
        private bool _justLaunched;

        public void Launch(PoolService pools, PlayerTankController3D player, Vector3 dir, float speed, float damage, int obstacleMask = 0, GameObject impactPrefab = null)
        {
            _pools = pools;
            _player = player;
            dir.y = 0f;
            _velocity = dir.normalized * speed;
            _damage = damage;
            _life = MaxLifetime;
            _obstacleMask = obstacleMask;
            _impactPrefab = impactPrefab;
            _justLaunched = true;

            if (_velocity.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity, Vector3.up);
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
                0.16f,
                _obstacleMask,
                _justLaunched,
                out RaycastHit obstacleHit,
                out _);
            _justLaunched = false;

            transform.position = hitObstacle ? obstacleHit.point : nextPos;
            _life -= dt;

            if (_player != null && !_player.IsDead)
            {
                Vector3 p = _player.transform.position;
                Vector3 me = transform.position;
                float dx = p.x - me.x;
                float dz = p.z - me.z;
                if (dx * dx + dz * dz <= PlayerHitRadius * PlayerHitRadius)
                {
                    _player.TakeDamage(_damage);
                    ReleaseSelf();
                    return;
                }
            }

            if (hitObstacle)
            {
                if (_impactPrefab != null && _pools != null)
                {
                    var fx = _pools.Get<Explosion3D>(_impactPrefab, transform.position, Quaternion.identity);
                    if (fx != null) fx.Play(_pools, 0.35f, new Color(1f, 0.38f, 0.22f), 0.12f);
                }
                ReleaseSelf();
                return;
            }

            if (_life <= 0f) ReleaseSelf();
        }

        private void ReleaseSelf()
        {
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
