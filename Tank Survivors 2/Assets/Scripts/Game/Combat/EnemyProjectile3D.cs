using Game.Core;
using Game.Tank;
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

        public void Launch(PoolService pools, PlayerTankController3D player, Vector3 dir, float speed, float damage)
        {
            _pools = pools;
            _player = player;
            dir.y = 0f;
            _velocity = dir.normalized * speed;
            _damage = damage;
            _life = MaxLifetime;

            if (_velocity.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity, Vector3.up);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            transform.position += _velocity * dt;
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

            if (_life <= 0f) ReleaseSelf();
        }

        private void ReleaseSelf()
        {
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
