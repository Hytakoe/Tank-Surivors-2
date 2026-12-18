using Game.Core;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Лёгкое плоское Quad-кольцо ударной волны из пула (URP/Unlit Transparent).
    /// Расширяется и затухает по альфе за 0.2 сек через MaterialPropertyBlock (0 аллокаций).
    /// </summary>
    public sealed class ShockwaveRingVfx3D : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private PoolService _pools;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;

        private float _elapsed;
        private float _duration = 0.20f;
        private float _startScale = 0.5f;
        private float _endScale = 2.5f;
        private Color _color = Color.white;
        private bool _isPlaying;

        public int GenerationId { get; private set; }

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void Play(PoolService pools, float startDiameter, float endDiameter, Color color, float duration = 0.20f)
        {
            GenerationId++;
            _pools = pools;
            _startScale = Mathf.Max(0.15f, startDiameter);
            _endScale = Mathf.Max(_startScale + 0.2f, endDiameter);
            _duration = Mathf.Max(0.05f, duration);
            _color = color;
            _elapsed = 0f;
            _isPlaying = true;

            transform.localScale = new Vector3(_startScale, _startScale, 1f);
            ApplyAlpha(0.95f);
        }

        public void CancelImmediate()
        {
            _isPlaying = false;
            if (!gameObject.activeSelf) return;
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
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

            float eased = 1f - (1f - t) * (1f - t);
            float scale = Mathf.Lerp(_startScale, _endScale, eased);
            transform.localScale = new Vector3(scale, scale, 1f);
            ApplyAlpha((1f - t) * 0.95f);
        }

        private void ApplyAlpha(float alpha)
        {
            if (_renderer == null) return;
            Color c = _color;
            c.a = alpha;
            _mpb.SetColor(BaseColorId, c);
            _renderer.SetPropertyBlock(_mpb);
        }

        private void OnDisable()
        {
            _isPlaying = false;
        }
    }
}
