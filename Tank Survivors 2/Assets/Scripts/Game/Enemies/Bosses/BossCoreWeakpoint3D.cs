using Game.Core;
using UnityEngine;

namespace Game.Enemies.Bosses
{
    /// <summary>
    /// Уязвимое энергоядро на корпусе Финального Босса (в точках CorePoint_Front/Left/Right).
    /// Уничтожение ядра наносит критический урон боссу и ослабляет темп его атак.
    /// </summary>
    public sealed class BossCoreWeakpoint3D : MonoBehaviour, ICombatTarget
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private SpatialHashGridXZ _grid;
        private int _targetId = -1;
        private float _hp;
        private bool _alive;
        private System.Action<BossCoreWeakpoint3D> _onDestroyed;

        public int CombatTargetId => _targetId;
        public bool IsTargetAlive => _alive && gameObject.activeInHierarchy;
        public Vector3 TargetPosition => transform.position;
        public float TargetHitRadius => 0.95f;

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void Activate(SpatialHashGridXZ grid, float maxHp, System.Action<BossCoreWeakpoint3D> onDestroyed)
        {
            _grid = grid;
            _hp = Mathf.Max(50f, maxHp);
            _onDestroyed = onDestroyed;
            _alive = true;
            gameObject.SetActive(true);

            if (_renderer != null)
            {
                _mpb.SetColor(EmissionColorId, new Color(0.2f, 1f, 0.95f) * 2.5f);
                _renderer.SetPropertyBlock(_mpb);
            }

            if (_targetId < 0)
            {
                _targetId = CombatTargetRegistry.Register(this);
            }
        }

        public void RegisterInGrid()
        {
            if (_alive && _targetId >= 0 && _grid != null)
            {
                Vector3 p = transform.position;
                _grid.Insert(_targetId, p.x, p.z, TargetHitRadius);
            }
        }

        public void ApplyDamage(float amount, bool isCrit)
        {
            if (!_alive) return;
            _hp -= amount;
            GameBootstrapper.Instance?.Audio?.PlayHitMarker();
            if (_hp <= 0f)
            {
                _alive = false;
                DeactivateTarget();
                gameObject.SetActive(false);
                _onDestroyed?.Invoke(this);
            }
        }

        public void DeactivateTarget()
        {
            _alive = false;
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
    }
}
