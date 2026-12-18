using Game.Core;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Мгновенный пробивающий луч рельсотрона и тонкий луч-телеграф снайпера из пула.</summary>
    public sealed class RailBeam3D : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private PoolService _pools;
        private float _timer;
        private float _duration = 0.18f;
        private float _width = 0.28f;
        private Color _color = Color.white;
        private Vector3 _baseScale;
        private LineRenderer _lr;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private bool _isTelegraph;

        public int GenerationId { get; private set; }

        private void Awake()
        {
            _lr = GetComponent<LineRenderer>();
            _renderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void Fire(PoolService pools, Vector3 start, Vector3 end, Color color, float width = 0.28f, float duration = 0.18f)
        {
            GenerationId++;
            _pools = pools;
            _isTelegraph = false;
            _duration = Mathf.Max(0.05f, duration);
            _timer = _duration;
            _width = width;
            _color = color;

            ApplyGeometry(start, end, width);
            ApplyColor(color, 2.2f);
        }

        public void ShowTelegraph(PoolService pools, Vector3 start, Vector3 end, Color color, float width, float duration)
        {
            GenerationId++;
            _pools = pools;
            _isTelegraph = true;
            _duration = Mathf.Max(0.05f, duration);
            _timer = _duration;
            _width = width;
            _color = color;

            ApplyGeometry(start, end, width);
            ApplyColor(color, 1.4f);
        }

        public void UpdateEndpoints(Vector3 start, Vector3 end)
        {
            ApplyGeometry(start, end, _width);
        }

        public void CancelImmediate()
        {
            _isTelegraph = false;
            if (!gameObject.activeSelf) return;
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }

        private void ApplyGeometry(Vector3 start, Vector3 end, float width)
        {
            if (_lr != null)
            {
                _lr.positionCount = 2;
                _lr.SetPosition(0, start);
                _lr.SetPosition(1, end);
                _lr.startWidth = width;
                _lr.endWidth = _isTelegraph ? width : width * 0.55f;
                _lr.widthMultiplier = 1f;
            }
            else
            {
                Vector3 diff = end - start;
                float len = diff.magnitude;
                transform.position = (start + end) * 0.5f;
                if (len > 0.001f) transform.rotation = Quaternion.LookRotation(diff / len, Vector3.up);
                _baseScale = new Vector3(width, width, Mathf.Max(0.05f, len));
                transform.localScale = _baseScale;
            }
        }

        private void ApplyColor(Color color, float emissionMult)
        {
            if (_lr != null)
            {
                _lr.startColor = color;
                _lr.endColor = color;
            }
            else if (_renderer != null)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _mpb.SetColor(BaseColorId, color);
                _mpb.SetColor(EmissionColorId, color * emissionMult);
                _renderer.SetPropertyBlock(_mpb);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _timer -= dt;
            if (_timer <= 0f)
            {
                if (_pools != null) _pools.Release(gameObject);
                else gameObject.SetActive(false);
                return;
            }

            if (_isTelegraph)
            {
                float progress = 1f - Mathf.Clamp01(_timer / _duration);
                float pulse = 0.7f + 0.5f * Mathf.Sin(progress * 26f);
                float wFactor = Mathf.Lerp(1f, 0.65f, progress) * (0.85f + 0.15f * pulse);
                if (_lr != null)
                {
                    _lr.widthMultiplier = wFactor;
                }
                else
                {
                    transform.localScale = new Vector3(_baseScale.x * wFactor, _baseScale.y * wFactor, _baseScale.z);
                }
                ApplyColor(_color, 1.3f + progress * 1.6f);
                return;
            }

            float k = _timer / _duration;
            if (_lr != null)
            {
                _lr.widthMultiplier = k;
            }
            else
            {
                transform.localScale = new Vector3(_baseScale.x * k, _baseScale.y * k, _baseScale.z);
            }
        }

        private void OnDisable()
        {
            _isTelegraph = false;
            if (_renderer != null)
            {
                _renderer.SetPropertyBlock(null);
            }
        }
    }
}
