using Game.Core;
using Game.Data;
using Game.Tank;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Пулируемая мина: режим игрока (Hull_Heavy по триггеру врагов) и вражеский режим (Bombardier с задержкой и телеграфом).</summary>
    public sealed class Mine3D : MonoBehaviour
    {
        private readonly int[] _queryBuffer = new int[64];

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private PlayerTankController3D _player;
        private GameObject _explosionPrefab;
        private TelegraphZone3D _linkedTelegraph;
        private int _linkedTelegraphGenId;
        private float _damage;
        private float _blastRadius;
        private float _armTimer;
        private float _lifeTimer;
        private bool _isEnemyMine;

        public void Arm(PoolService pools, SpatialHashGridXZ grid, GameObject explosionPrefab, float damage)
        {
            _pools = pools;
            _grid = grid;
            _player = null;
            _explosionPrefab = explosionPrefab;
            _linkedTelegraph = null;
            _linkedTelegraphGenId = -1;
            _damage = damage;
            _blastRadius = 3.2f;
            _armTimer = 0.5f;
            _lifeTimer = 14f;
            _isEnemyMine = false;
        }

        public void ArmEnemyTimedMine(
            PoolService pools,
            PlayerTankController3D player,
            GameObject explosionPrefab,
            GameObject telegraphPrefab,
            float damage,
            float blastRadius,
            float fuseDuration)
        {
            _pools = pools;
            _grid = null;
            _player = player;
            _explosionPrefab = explosionPrefab;
            _damage = damage;
            _blastRadius = Mathf.Max(0.8f, blastRadius);
            _armTimer = Mathf.Max(0.25f, fuseDuration);
            _lifeTimer = _armTimer + 0.5f;
            _isEnemyMine = true;

            _linkedTelegraph = null;
            _linkedTelegraphGenId = -1;
            if (telegraphPrefab != null && pools != null)
            {
                TelegraphZone3D tz = pools.Get<TelegraphZone3D>(telegraphPrefab, transform.position, Quaternion.identity);
                if (tz != null)
                {
                    tz.Show(pools, transform.position, _blastRadius, _armTimer, new Color(1f, 0.34f, 0.1f, 1f), null);
                    _linkedTelegraph = tz;
                    _linkedTelegraphGenId = tz.GenerationId;
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_isEnemyMine)
            {
                _armTimer -= dt;
                if (_armTimer <= 0f)
                {
                    DetonateEnemyMine();
                }
                return;
            }

            if (_armTimer > 0f) _armTimer -= dt;
            _lifeTimer -= dt;
            if (_lifeTimer <= 0f)
            {
                ReleaseSelf();
                return;
            }

            if (_armTimer > 0f || _grid == null) return;

            Vector3 p = transform.position;
            int hits = _grid.QueryRadiusNonAlloc(p.x, p.z, 1.4f, _queryBuffer);
            bool triggered = false;
            for (int i = 0; i < hits; i++)
            {
                ICombatTarget t = CombatTargetRegistry.Get(_queryBuffer[i]);
                if (t != null && t.IsTargetAlive)
                {
                    triggered = true;
                    break;
                }
            }

            if (!triggered) return;

            DamageSourceCategory prevSrc = RunSessionController.ActiveDamageSource;
            RunSessionController.ActiveDamageSource = DamageSourceCategory.AbilitiesAndMythic;
            int aoe = _grid.QueryRadiusNonAlloc(p.x, p.z, _blastRadius, _queryBuffer);
            for (int i = 0; i < aoe; i++)
            {
                ICombatTarget t = CombatTargetRegistry.Get(_queryBuffer[i]);
                if (t != null && t.IsTargetAlive)
                {
                    t.ApplyDamage(_damage, false);
                    PlayerDroneController3D.NotifyWeaponDamageDealt(t, _damage, false);
                }
            }
            RunSessionController.ActiveDamageSource = prevSrc;

            if (_explosionPrefab != null && _pools != null)
            {
                Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, p + Vector3.up * 0.4f, Quaternion.identity);
                if (fx != null) fx.Play(_pools, 3.0f, new Color(1f, 0.35f, 0.1f));
            }
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
            ReleaseSelf();
        }

        private void DetonateEnemyMine()
        {
            Vector3 p = transform.position;
            _linkedTelegraph = null;
            _linkedTelegraphGenId = -1;

            if (_player != null && !_player.IsDead)
            {
                Vector3 pp = _player.transform.position;
                float dx = pp.x - p.x;
                float dz = pp.z - p.z;
                float hitR = _blastRadius + _player.HullRadius * 0.4f;
                if (dx * dx + dz * dz <= hitR * hitR)
                {
                    _player.TakeDamage(_damage, p);
                }
            }

            if (_explosionPrefab != null && _pools != null)
            {
                Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, p + Vector3.up * 0.35f, Quaternion.identity);
                if (fx != null) fx.Play(_pools, _blastRadius * 0.9f, new Color(1f, 0.38f, 0.12f));
            }
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
            ReleaseSelf();
        }

        private void ReleaseSelf()
        {
            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (_linkedTelegraph != null && _linkedTelegraph.GenerationId == _linkedTelegraphGenId)
            {
                _linkedTelegraph.CancelImmediate();
            }
            _linkedTelegraph = null;
            _linkedTelegraphGenId = -1;
            _isEnemyMine = false;
            _player = null;
        }
    }
}
