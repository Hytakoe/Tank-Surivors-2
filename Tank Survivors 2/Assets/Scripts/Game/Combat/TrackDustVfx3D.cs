using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Лёгкий плоский Quad-эффект облачка пыли/следа из-под гусениц (URP/Unlit Transparent).
    /// Плавно увеличивается и растворяется по альфе через MaterialPropertyBlock без аллокаций.
    /// </summary>
    public sealed class TrackDustVfx3D : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private TrackDustPool3D _pool;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;

        private float _elapsed;
        private float _duration = 0.45f;
        private float _startScale = 0.38f;
        private float _endScale = 1.15f;
        private Color _baseColor = new Color(0.76f, 0.71f, 0.62f, 0.52f);
        private bool _isPlaying;

        internal int ActiveIndex = -1;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_renderer == null)
            {
                _renderer = GetComponentInChildren<Renderer>();
            }
            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }
        }

        public void Play(
            TrackDustPool3D pool,
            Vector3 worldPos,
            float yawDeg,
            float startScale,
            float endScale,
            float duration,
            Color color)
        {
            EnsureInitialized();
            _pool = pool;
            _startScale = Mathf.Max(0.05f, startScale);
            _endScale = Mathf.Max(_startScale + 0.05f, endScale);
            _duration = Mathf.Max(0.05f, duration);
            _baseColor = color;
            _elapsed = 0f;
            _isPlaying = true;

            Transform tr = transform;
            tr.SetPositionAndRotation(worldPos, Quaternion.Euler(90f, yawDeg, 0f));
            tr.localScale = new Vector3(_startScale, _startScale, 1f);
            ApplyAlpha(_baseColor.a);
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
                if (_pool != null) _pool.Release(this);
                else gameObject.SetActive(false);
                return;
            }

            float easedScale = 1f - (1f - t) * (1f - t);
            float scale = Mathf.Lerp(_startScale, _endScale, easedScale);
            transform.localScale = new Vector3(scale, scale, 1f);

            float fade = 1f - t;
            ApplyAlpha(_baseColor.a * fade * fade);
        }

        private void ApplyAlpha(float alpha)
        {
            if (_renderer == null) return;
            Color c = _baseColor;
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
