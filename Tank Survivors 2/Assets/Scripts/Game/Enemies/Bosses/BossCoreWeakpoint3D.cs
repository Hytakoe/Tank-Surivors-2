using Game.Core;
using UnityEngine;

namespace Game.Enemies.Bosses
{
    /// <summary>
    /// Уязвимое энергоядро или разрушаемый сегмент щита Финального Босса.
    /// В режиме энергоядра (CorePoint_*) уничтожение наносит крит-урон боссу и ослабляет темп атак.
    /// В режиме щита (isShieldSegment = true) блокирует снаряды игрока (включая пробитие) и открывает окно для урона по корпусу.
    /// </summary>
    public sealed class BossCoreWeakpoint3D : MonoBehaviour, ICombatTarget
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private bool isShieldSegment;
        [SerializeField] private float hitRadius = 0.95f;
        [SerializeField] private Color activeGlowColor = new Color(0.2f, 1f, 0.95f);
        [SerializeField] private float glowIntensity = 2.5f;
        [SerializeField] private Color hitFlashColor = Color.white;
        [SerializeField] private float hitFlashDuration = 0.06f;

        private Renderer _renderer;
        private Collider _collider;
        private MaterialPropertyBlock _mpb;
        private SpatialHashGridXZ _grid;
        private int _targetId = -1;
        private float _hp;
        private float _maxHp;
        private float _flashTimer;
        private bool _isFlashing;
        private bool _alive;
        private System.Action<BossCoreWeakpoint3D> _onDestroyed;

        public int CombatTargetId => _targetId;
        public bool IsTargetAlive => _alive && gameObject.activeInHierarchy;
        public bool IsShieldSegment => isShieldSegment;
        public bool BlocksProjectiles => isShieldSegment && _alive && gameObject.activeInHierarchy;
        public Vector3 TargetPosition => transform.position;
        public float TargetHitRadius => hitRadius;
        public float Hp => _hp;
        public float MaxHp => _maxHp;

        private void Awake()
        {
            CacheComponents();
        }

        private void CacheComponents()
        {
            if (_renderer == null) _renderer = GetComponentInChildren<Renderer>(true);
            if (_collider == null) _collider = GetComponent<Collider>();
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
        }

        public void ConfigureAsShield(float radius, Color glowColor, float intensity = 0.8f)
        {
            isShieldSegment = true;
            hitRadius = Mathf.Max(0.4f, radius);
            activeGlowColor = glowColor;
            glowIntensity = intensity;
        }

        public void Activate(SpatialHashGridXZ grid, float maxHp, System.Action<BossCoreWeakpoint3D> onDestroyed)
        {
            CacheComponents();
            _grid = grid;
            _maxHp = Mathf.Max(50f, maxHp);
            _hp = _maxHp;
            _onDestroyed = onDestroyed;
            _alive = true;
            _isFlashing = false;
            _flashTimer = 0f;

            if (_collider != null) _collider.enabled = true;
            gameObject.SetActive(true);
            ApplyBaseGlow();

            if (_targetId < 0)
            {
                _targetId = CombatTargetRegistry.Register(this);
            }
        }

        public void TickVisual(float dt)
        {
            if (!_isFlashing) return;
            _flashTimer -= dt;
            if (_flashTimer <= 0f)
            {
                _isFlashing = false;
                ApplyBaseGlow();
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
            TriggerFlash();
            GameBootstrapper.Instance?.Audio?.PlayHitMarker();
            if (_hp <= 0f)
            {
                _alive = false;
                if (_collider != null) _collider.enabled = false;
                DeactivateTarget();
                gameObject.SetActive(false);
                _onDestroyed?.Invoke(this);
            }
        }

        public void DeactivateTarget()
        {
            _alive = false;
            _isFlashing = false;
            _flashTimer = 0f;
            if (_targetId >= 0)
            {
                CombatTargetRegistry.Unregister(_targetId);
                _targetId = -1;
            }
        }

        private void TriggerFlash()
        {
            if (_renderer == null || _mpb == null) return;
            _isFlashing = true;
            _flashTimer = hitFlashDuration;
            _mpb.SetColor(BaseColorId, hitFlashColor);
            _mpb.SetColor(EmissionColorId, hitFlashColor * 2.2f);
            _renderer.SetPropertyBlock(_mpb);
        }

        private void ApplyBaseGlow()
        {
            if (_renderer == null || _mpb == null) return;
            if (isShieldSegment)
            {
                _mpb.Clear();
                _mpb.SetColor(EmissionColorId, activeGlowColor * glowIntensity);
                _renderer.SetPropertyBlock(_mpb);
            }
            else
            {
                _mpb.SetColor(EmissionColorId, activeGlowColor * glowIntensity);
                _renderer.SetPropertyBlock(_mpb);
            }
        }

        private void OnDisable()
        {
            DeactivateTarget();
            if (_renderer != null)
            {
                _renderer.SetPropertyBlock(null);
            }
        }
    }
}
