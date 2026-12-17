using Game.Core;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Телеграф-зона опасности на земле (для Орбитального удара и атак Финального Босса).</summary>
    public sealed class TelegraphZone3D : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private PoolService _pools;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private float _elapsed;
        private float _duration;
        private float _diameter;
        private Color _color;
        private System.Action<Vector3> _onComplete;

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void Show(PoolService pools, Vector3 groundPos, float radius, float duration, Color color, System.Action<Vector3> onComplete)
        {
            _pools = pools;
            _duration = Mathf.Max(0.1f, duration);
            _elapsed = 0f;
            _diameter = Mathf.Max(1f, radius * 2f);
            _color = color;
            _onComplete = onComplete;

            groundPos.y = 0.04f;
            transform.position = groundPos;
            transform.localScale = new Vector3(_diameter, 0.02f, _diameter);
            UpdateVisual(0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _elapsed += dt;
            float t = Mathf.Clamp01(_elapsed / _duration);
            if (t >= 1f)
            {
                var cb = _onComplete;
                _onComplete = null;
                Vector3 pos = transform.position;
                if (_pools != null) _pools.Release(gameObject);
                else gameObject.SetActive(false);
                cb?.Invoke(pos);
                return;
            }

            UpdateVisual(t);
        }

        private void UpdateVisual(float t)
        {
            if (_renderer == null) return;
            float pulse = 0.35f + 0.5f * t;
            Color c = _color;
            c.a = pulse;
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(EmissionColorId, _color * (1.2f + t * 1.4f));
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
