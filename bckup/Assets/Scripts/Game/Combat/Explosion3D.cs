using Game.Core;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Оптимизированный 3D-эффект взрыва из пула (расширяющаяся сфера-вспышка без тяжелых частиц WebGL).</summary>
    public sealed class Explosion3D : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private PoolService _pools;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private float _elapsed;
        private float _duration = 0.28f;
        private float _targetDiameter = 3f;
        private Color _color;

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void Play(PoolService pools, float radius, Color color, float duration = 0.26f)
        {
            _pools = pools;
            _targetDiameter = Mathf.Max(0.45f, radius * 2.1f);
            _duration = Mathf.Max(0.1f, duration);
            _elapsed = 0f;
            _color = color;
            transform.localScale = Vector3.one * (_targetDiameter * 0.25f);
            UpdateColor(1f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _elapsed += dt;
            float t = Mathf.Clamp01(_elapsed / _duration);
            if (t >= 1f)
            {
                if (_pools != null) _pools.Release(gameObject);
                else gameObject.SetActive(false);
                return;
            }

            float scale = Mathf.Lerp(_targetDiameter * 0.28f, _targetDiameter, 1f - Mathf.Pow(1f - t, 2f));
            transform.localScale = Vector3.one * scale;
            UpdateColor(1f - t);
        }

        private void UpdateColor(float alpha)
        {
            if (_renderer == null) return;
            Color c = _color;
            c.a = alpha * 0.72f;
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(EmissionColorId, _color * (2.2f * alpha));
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
