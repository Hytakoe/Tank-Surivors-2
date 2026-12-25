using Game.Core;
using Game.Data;
using Game.Tank;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Телеграф-зона опасности на земле и пулируемая периодическая зона урона (кислотная лужа).</summary>
    public sealed class TelegraphZone3D : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int[] IonHitBuffer = new int[32];

        private PoolService _pools;
        private PlayerTankController3D _player;
        private SpatialHashGridXZ _enemyGrid;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private float _elapsed;
        private float _duration;
        private float _radius;
        private float _diameter;
        private Color _color;
        private System.Action<Vector3> _onComplete;

        private bool _isHazardPool;
        private bool _isPlayerIonZone;
        private float _tickDamage;
        private float _tickInterval;
        private float _tickTimer;
        private DamageSourceCategory _damageSource = DamageSourceCategory.AbilitiesAndMythic;

        public int GenerationId { get; private set; }

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void Show(PoolService pools, Vector3 groundPos, float radius, float duration, Color color, System.Action<Vector3> onComplete)
        {
            GenerationId++;
            _pools = pools;
            _player = null;
            _enemyGrid = null;
            _isHazardPool = false;
            _isPlayerIonZone = false;
            _tickDamage = 0f;
            _tickInterval = 0.5f;
            _tickTimer = 0f;
            _duration = Mathf.Max(0.1f, duration);
            _elapsed = 0f;
            _radius = Mathf.Max(0.5f, radius);
            _diameter = _radius * 2f;
            _color = color;
            _onComplete = onComplete;

            groundPos.y = 0.04f;
            transform.position = groundPos;
            transform.localScale = new Vector3(_diameter, 0.02f, _diameter);
            UpdateVisual(0f);
        }

        public void ShowAcidPool(
            PoolService pools,
            PlayerTankController3D player,
            Vector3 groundPos,
            float radius,
            float duration,
            float tickDamage,
            float tickInterval,
            Color color)
        {
            GenerationId++;
            _pools = pools;
            _player = player;
            _enemyGrid = null;
            _isHazardPool = true;
            _isPlayerIonZone = false;
            _onComplete = null;
            _duration = Mathf.Max(0.2f, duration);
            _elapsed = 0f;
            _radius = Mathf.Max(0.5f, radius);
            _diameter = _radius * 2f;
            _tickDamage = Mathf.Max(0f, tickDamage);
            _tickInterval = Mathf.Max(0.1f, tickInterval);
            _tickTimer = 0.1f;
            _color = color;

            groundPos.y = 0.04f;
            transform.position = groundPos;
            transform.localScale = new Vector3(_diameter, 0.02f, _diameter);
            UpdateHazardVisual(0f);
        }

        public void ShowPlayerIonZone(
            PoolService pools,
            SpatialHashGridXZ enemyGrid,
            Vector3 groundPos,
            float radius,
            float duration,
            float tickDamage,
            float tickInterval,
            Color color,
            DamageSourceCategory damageSource = DamageSourceCategory.AbilitiesAndMythic)
        {
            GenerationId++;
            _pools = pools;
            _player = null;
            _enemyGrid = enemyGrid;
            _isHazardPool = false;
            _isPlayerIonZone = true;
            _damageSource = damageSource;
            _onComplete = null;
            _duration = Mathf.Max(0.25f, duration);
            _elapsed = 0f;
            _radius = Mathf.Max(0.6f, radius);
            _diameter = _radius * 2f;
            _tickDamage = Mathf.Max(0f, tickDamage);
            _tickInterval = Mathf.Max(0.15f, tickInterval);
            _tickTimer = 0.05f;
            _color = color;

            groundPos.y = 0.045f;
            transform.position = groundPos;
            transform.localScale = new Vector3(_diameter, 0.02f, _diameter);
            UpdateHazardVisual(0f);
        }

        public void CancelImmediate()
        {
            _onComplete = null;
            _isHazardPool = false;
            _isPlayerIonZone = false;
            _player = null;
            _enemyGrid = null;
            if (!gameObject.activeSelf) return;
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _elapsed += dt;
            float t = Mathf.Clamp01(_elapsed / _duration);

            if (_isHazardPool)
            {
                TickHazardDamage(dt);
                if (t >= 1f)
                {
                    _isHazardPool = false;
                    _player = null;
                    if (_pools != null) _pools.Release(gameObject);
                    else gameObject.SetActive(false);
                    return;
                }
                UpdateHazardVisual(t);
                return;
            }

            if (_isPlayerIonZone)
            {
                TickPlayerIonZone(dt);
                if (t >= 1f)
                {
                    _isPlayerIonZone = false;
                    _enemyGrid = null;
                    if (_pools != null) _pools.Release(gameObject);
                    else gameObject.SetActive(false);
                    return;
                }
                UpdateHazardVisual(t);
                return;
            }

            if (t >= 1f)
            {
                System.Action<Vector3> cb = _onComplete;
                _onComplete = null;
                Vector3 pos = transform.position;
                if (_pools != null) _pools.Release(gameObject);
                else gameObject.SetActive(false);
                cb?.Invoke(pos);
                return;
            }

            UpdateVisual(t);
        }

        private void TickHazardDamage(float dt)
        {
            if (_tickTimer > 0f) _tickTimer -= dt;
            if (_player == null || _player.IsDead || _tickDamage <= 0f) return;

            Vector3 p = _player.transform.position;
            Vector3 me = transform.position;
            float dx = p.x - me.x;
            float dz = p.z - me.z;
            float hitR = _radius + _player.HullRadius * 0.35f;
            if (dx * dx + dz * dz <= hitR * hitR && _tickTimer <= 0f)
            {
                _tickTimer = _tickInterval;
                _player.TakeDamage(_tickDamage, null);
            }
        }

        private void TickPlayerIonZone(float dt)
        {
            if (_tickTimer > 0f) _tickTimer -= dt;
            if (_enemyGrid == null || _tickDamage <= 0f || _tickTimer > 0f) return;

            _tickTimer = _tickInterval;
            Vector3 me = transform.position;
            int count = _enemyGrid.QueryRadiusNonAlloc(me.x, me.z, _radius, IonHitBuffer);
            DamageSourceCategory prevSrc = RunSessionController.ActiveDamageSource;
            RunSessionController.ActiveDamageSource = _damageSource;
            for (int i = 0; i < count; i++)
            {
                ICombatTarget target = CombatTargetRegistry.Get(IonHitBuffer[i]);
                if (target != null && target.IsTargetAlive)
                {
                    target.ApplyDamage(_tickDamage, false);
                    PlayerDroneController3D.NotifyWeaponDamageDealt(target, _tickDamage, false);
                }
            }
            RunSessionController.ActiveDamageSource = prevSrc;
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

        private void UpdateHazardVisual(float t)
        {
            if (_renderer == null) return;
            float fadeOut = t > 0.85f ? Mathf.Clamp01((1f - t) / 0.15f) : 1f;
            float bubblePulse = 0.48f + 0.14f * Mathf.Sin(_elapsed * 7.5f);
            Color c = _color;
            c.a = bubblePulse * fadeOut;
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(EmissionColorId, _color * ((1.5f + 0.35f * Mathf.Sin(_elapsed * 7.5f)) * fadeOut));
            _renderer.SetPropertyBlock(_mpb);
        }

        private void OnDisable()
        {
            _onComplete = null;
            _isHazardPool = false;
            _isPlayerIonZone = false;
            _player = null;
            _enemyGrid = null;
            _tickDamage = 0f;
            _tickTimer = 0f;
            if (_renderer != null)
            {
                _renderer.SetPropertyBlock(null);
            }
        }
    }
}
