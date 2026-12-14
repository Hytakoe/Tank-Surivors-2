using Game.Core;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Мгновенный пробивающий луч рельсотрона с затуханием в пуле.</summary>
    public sealed class RailBeam3D : MonoBehaviour
    {
        private PoolService _pools;
        private float _timer;
        private float _duration = 0.18f;
        private Vector3 _baseScale;
        private LineRenderer _lr;

        private void Awake()
        {
            _lr = GetComponent<LineRenderer>();
        }

        public void Fire(PoolService pools, Vector3 start, Vector3 end, Color color, float width = 0.28f, float duration = 0.18f)
        {
            _pools = pools;
            _duration = Mathf.Max(0.05f, duration);
            _timer = _duration;

            if (_lr != null)
            {
                _lr.positionCount = 2;
                _lr.SetPosition(0, start);
                _lr.SetPosition(1, end);
                _lr.startWidth = width;
                _lr.endWidth = width * 0.55f;
                _lr.startColor = color;
                _lr.endColor = color;
            }
            else
            {
                Vector3 diff = end - start;
                float len = diff.magnitude;
                transform.position = (start + end) * 0.5f;
                if (len > 0.01f) transform.rotation = Quaternion.LookRotation(diff / len, Vector3.up);
                _baseScale = new Vector3(width, width, len);
                transform.localScale = _baseScale;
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
    }
}
