using Game.Core;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Снаряд пришельцев из пула, летящий в плоскости XZ (с поддержкой крио-замедления и кислотных луж).</summary>
    public sealed class EnemyProjectile3D : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private const float MaxLifetime = 5.5f;
        private const float PlayerHitRadius = 1.15f;
        private const int ActiveRegistryCapacity = 256;

        private static readonly EnemyProjectile3D[] ActiveRegistry = new EnemyProjectile3D[ActiveRegistryCapacity];
        private static int _activeCount;

        private int _activeRegistryIndex = -1;
        private PoolService _pools;
        private PlayerTankController3D _player;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private Vector3 _velocity;
        private float _speed;
        private float _damage;
        private float _life;
        private int _obstacleMask;
        private GameObject _impactPrefab;
        private bool _justLaunched;

        private bool _applySlow;
        private float _slowMultiplier = 1f;
        private float _slowDuration;

        private bool _spawnAcidOnEnd;
        private GameObject _telegraphPrefab;
        private float _maxTravelDistance;
        private float _traveledDistance;
        private float _acidRadius;
        private float _acidDuration;
        private float _acidTickDamage;
        private float _acidTickInterval;
        private System.Action<TelegraphZone3D> _onAcidPoolSpawned;

        public int GenerationId { get; private set; }

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void Launch(PoolService pools, PlayerTankController3D player, Vector3 dir, float speed, float damage, int obstacleMask = 0, GameObject impactPrefab = null)
        {
            GenerationId++;
            _pools = pools;
            _player = player;
            dir.y = 0f;
            _speed = speed;
            _velocity = dir.normalized * speed;
            _damage = damage;
            _life = MaxLifetime;
            _obstacleMask = obstacleMask;
            _impactPrefab = impactPrefab;
            _justLaunched = true;

            ResetModifiers();
            SetTint(false, Color.white);
            RegisterActive();

            if (_velocity.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity, Vector3.up);
            }
        }

        public void ConfigureCryoSlow(float slowMultiplier, float slowDuration, Color tintColor)
        {
            _applySlow = true;
            _slowMultiplier = Mathf.Clamp(slowMultiplier, 0.1f, 1f);
            _slowDuration = Mathf.Max(0.1f, slowDuration);
            SetTint(true, tintColor);
        }

        public void ConfigureAcidPayload(
            GameObject telegraphPrefab,
            float maxTravelDistance,
            float poolRadius,
            float poolDuration,
            float tickDamage,
            float tickInterval,
            Color tintColor,
            System.Action<TelegraphZone3D> onPoolSpawned = null)
        {
            _spawnAcidOnEnd = telegraphPrefab != null;
            _telegraphPrefab = telegraphPrefab;
            _maxTravelDistance = Mathf.Max(1.5f, maxTravelDistance);
            _traveledDistance = 0f;
            _acidRadius = Mathf.Max(0.6f, poolRadius);
            _acidDuration = Mathf.Max(0.5f, poolDuration);
            _acidTickDamage = Mathf.Max(0f, tickDamage);
            _acidTickInterval = Mathf.Max(0.1f, tickInterval);
            _onAcidPoolSpawned = onPoolSpawned;
            SetTint(true, tintColor);
        }

        public void ConfigurePlasmaTint(Color tintColor)
        {
            SetTint(true, tintColor);
        }

        public void CancelImmediate()
        {
            ResetModifiers();
            if (!gameObject.activeSelf)
            {
                UnregisterActive();
                return;
            }
            ReleaseSelf();
        }

        /// <summary>
        /// Безмусорно уничтожает все активные вражеские снаряды в заданном XZ-радиусе,
        /// корректно возвращая их в пул. Используется мифическим бонусом PulseCore («Защитный сброс»).
        /// </summary>
        public static int DestroyInRadius(Vector3 center, float radius, PoolService pools = null, GameObject popFxPrefab = null)
        {
            float rSq = radius * radius;
            int destroyed = 0;
            for (int i = _activeCount - 1; i >= 0; i--)
            {
                EnemyProjectile3D proj = ActiveRegistry[i];
                if (proj == null || !proj.gameObject.activeSelf)
                {
                    if (proj != null) proj.UnregisterActive();
                    else RemoveRegistrySlotAt(i);
                    continue;
                }

                Vector3 pos = proj.transform.position;
                float dx = pos.x - center.x;
                float dz = pos.z - center.z;
                if (dx * dx + dz * dz <= rSq)
                {
                    if (pools != null && popFxPrefab != null)
                    {
                        Explosion3D fx = pools.Get<Explosion3D>(popFxPrefab, pos, Quaternion.identity);
                        if (fx != null) fx.Play(pools, 0.42f, new Color(0.32f, 0.94f, 1f), 0.14f);
                    }
                    proj.CancelImmediate();
                    destroyed++;
                }
            }
            return destroyed;
        }

        public static void ClearActiveRegistry()
        {
            for (int i = 0; i < _activeCount; i++)
            {
                if (ActiveRegistry[i] != null)
                {
                    ActiveRegistry[i]._activeRegistryIndex = -1;
                    ActiveRegistry[i] = null;
                }
            }
            _activeCount = 0;
        }

        private void RegisterActive()
        {
            if (_activeRegistryIndex >= 0) return;
            if (_activeCount >= ActiveRegistryCapacity) return;
            _activeRegistryIndex = _activeCount;
            ActiveRegistry[_activeCount++] = this;
        }

        private void UnregisterActive()
        {
            int idx = _activeRegistryIndex;
            if (idx < 0 || idx >= _activeCount)
            {
                _activeRegistryIndex = -1;
                return;
            }
            RemoveRegistrySlotAt(idx);
        }

        private static void RemoveRegistrySlotAt(int idx)
        {
            int lastIdx = _activeCount - 1;
            EnemyProjectile3D removed = ActiveRegistry[idx];
            if (removed != null) removed._activeRegistryIndex = -1;

            if (idx < lastIdx)
            {
                EnemyProjectile3D swapped = ActiveRegistry[lastIdx];
                ActiveRegistry[idx] = swapped;
                if (swapped != null) swapped._activeRegistryIndex = idx;
            }

            ActiveRegistry[lastIdx] = null;
            _activeCount = lastIdx;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 prevPos = transform.position;
            Vector3 step = _velocity * dt;
            Vector3 nextPos = prevPos + step;
            bool hitObstacle = ObstacleCollisionHelper.TryCastObstacleSegment(
                prevPos,
                nextPos,
                0.16f,
                _obstacleMask,
                _justLaunched,
                out RaycastHit obstacleHit,
                out _);
            _justLaunched = false;

            transform.position = hitObstacle ? obstacleHit.point : nextPos;
            _traveledDistance += _speed * dt;
            _life -= dt;

            if (_player != null && !_player.IsDead && !_player.IsTacticalIntangible)
            {
                Vector3 p = _player.transform.position;
                Vector3 me = transform.position;
                float dx = p.x - me.x;
                float dz = p.z - me.z;
                if (dx * dx + dz * dz <= PlayerHitRadius * PlayerHitRadius)
                {
                    Vector3 fromPrev = prevPos - p;
                    fromPrev.y = 0f;
                    Vector3 sourcePos = fromPrev.sqrMagnitude > 0.12f
                        ? prevPos
                        : (_velocity.sqrMagnitude > 0.001f ? p - _velocity.normalized * 2.5f : me);
                    bool dealt = _player.TakeDamage(_damage, sourcePos);
                    if (dealt && _applySlow)
                    {
                        _player.ApplySlow(_slowMultiplier, _slowDuration);
                    }
                    TrySpawnAcidPool(me);
                    ReleaseSelf();
                    return;
                }
            }

            if (hitObstacle)
            {
                TrySpawnAcidPool(transform.position);
                if (_impactPrefab != null && _pools != null)
                {
                    Color fxColor = _spawnAcidOnEnd
                        ? new Color(0.35f, 0.98f, 0.2f)
                        : (_applySlow ? new Color(0.28f, 0.92f, 1f) : new Color(1f, 0.38f, 0.22f));
                    Explosion3D fx = _pools.Get<Explosion3D>(_impactPrefab, transform.position, Quaternion.identity);
                    if (fx != null) fx.Play(_pools, 0.35f, fxColor, 0.12f);
                }
                ReleaseSelf();
                return;
            }

            if (_maxTravelDistance > 0f && _traveledDistance >= _maxTravelDistance)
            {
                TrySpawnAcidPool(transform.position);
                ReleaseSelf();
                return;
            }

            if (_life <= 0f)
            {
                TrySpawnAcidPool(transform.position);
                ReleaseSelf();
            }
        }

        private void TrySpawnAcidPool(Vector3 impactPos)
        {
            if (!_spawnAcidOnEnd || _telegraphPrefab == null || _pools == null) return;
            _spawnAcidOnEnd = false;
            TelegraphZone3D pool = _pools.Get<TelegraphZone3D>(_telegraphPrefab, impactPos, Quaternion.identity);
            if (pool != null)
            {
                pool.ShowAcidPool(
                    _pools,
                    _player,
                    impactPos,
                    _acidRadius,
                    _acidDuration,
                    _acidTickDamage,
                    _acidTickInterval,
                    new Color(0.32f, 0.96f, 0.18f, 1f));
                System.Action<TelegraphZone3D> cb = _onAcidPoolSpawned;
                _onAcidPoolSpawned = null;
                cb?.Invoke(pool);
            }
        }

        private void SetTint(bool custom, Color color)
        {
            if (_renderer == null) return;
            if (!custom)
            {
                _renderer.SetPropertyBlock(null);
                return;
            }
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _mpb.SetColor(BaseColorId, color);
            _mpb.SetColor(EmissionColorId, color * 2.1f);
            _renderer.SetPropertyBlock(_mpb);
        }

        private void ResetModifiers()
        {
            _applySlow = false;
            _slowMultiplier = 1f;
            _slowDuration = 0f;
            _spawnAcidOnEnd = false;
            _telegraphPrefab = null;
            _maxTravelDistance = 0f;
            _traveledDistance = 0f;
            _acidRadius = 0f;
            _acidDuration = 0f;
            _acidTickDamage = 0f;
            _acidTickInterval = 0f;
            _onAcidPoolSpawned = null;
        }

        private void ReleaseSelf()
        {
            UnregisterActive();
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            UnregisterActive();
            ResetModifiers();
            if (_renderer != null)
            {
                _renderer.SetPropertyBlock(null);
            }
        }
    }
}
