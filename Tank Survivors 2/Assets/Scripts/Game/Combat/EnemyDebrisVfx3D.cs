using Game.Core;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Лёгкий низкополигональный треугольный осколок из пула (без Rigidbody и Collider).
    /// Разлетается по простой параболе в коде за 0.35 сек и сжимается в ноль перед возвратом в пул.
    /// </summary>
    public sealed class EnemyDebrisVfx3D : MonoBehaviour
    {
        private const float Gravity = 22f;
        private const float FloorY = 0.05f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private PoolService _pools;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;

        private Vector3 _velocity;
        private Vector3 _angularVelDeg;
        private float _baseScale = 0.25f;
        private float _elapsed;
        private float _duration = 0.35f;
        private bool _isPlaying;

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void Launch(
            PoolService pools,
            Vector3 velocity,
            Vector3 angularVelDeg,
            float baseScale,
            Color color,
            float duration = 0.35f)
        {
            _pools = pools;
            _velocity = velocity;
            _angularVelDeg = angularVelDeg;
            _baseScale = Mathf.Max(0.08f, baseScale);
            _duration = Mathf.Max(0.10f, duration);
            _elapsed = 0f;
            _isPlaying = true;

            transform.localScale = Vector3.one * _baseScale;
            if (_renderer != null)
            {
                _mpb.SetColor(BaseColorId, color);
                _renderer.SetPropertyBlock(_mpb);
            }
        }

        private void Update()
        {
            if (!_isPlaying) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _elapsed += dt;
            float t = Mathf.Clamp01(_elapsed / _duration);
            if (t >= 1f)
            {
                _isPlaying = false;
                if (_pools != null) _pools.Release(gameObject);
                else gameObject.SetActive(false);
                return;
            }

            Vector3 pos = transform.position;
            pos += _velocity * dt;
            _velocity.y -= Gravity * dt;

            if (pos.y < FloorY)
            {
                pos.y = FloorY;
                _velocity.y = Mathf.Abs(_velocity.y) * 0.25f;
                _velocity.x *= 0.65f;
                _velocity.z *= 0.65f;
            }

            transform.position = pos;
            transform.Rotate(_angularVelDeg * dt, Space.Self);

            if (t > 0.60f)
            {
                float shrinkT = (t - 0.60f) / 0.40f;
                float s = _baseScale * (1f - shrinkT * shrinkT);
                transform.localScale = Vector3.one * s;
            }
        }

        private void OnDisable()
        {
            _isPlaying = false;
        }
    }
}
