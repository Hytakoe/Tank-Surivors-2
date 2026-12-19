using Game.Core;
using Game.Data;
using Game.Tank;
using UnityEngine;

namespace Game.Loot
{
    public enum SimplePickupKind
    {
        XpCrystal,
        Medkit,
        TechScrap,
        DroneShard
    }

    /// <summary>
    /// Универсальный безмусорный 3D-подбор из пула: кристаллы опыта, аптечки (+25% HP), техно-лом и Осколки дронов.
    /// </summary>
    public sealed class SimplePickup3D : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private static readonly Color ShardColorA = new Color(0.68f, 0.24f, 1.00f, 1f); // Яркий фиолетовый
        private static readonly Color ShardColorB = new Color(0.18f, 0.94f, 1.00f, 1f); // Яркий циан

        public static int ActiveMedkitCount { get; private set; }

        private SimplePickupKind _kind;
        private PoolService _pools;
        private PlayerTankController3D _player;
        private RunStatsCalculator _stats;
        private float _amount;
        private float _magnetSpeed;
        private float _bobPhase;
        private bool _hasCustomTint;
        private Vector3 _baseScale = Vector3.one;

        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;

        private System.Action<float> _onXpGained;
        private System.Action<int> _onScrapGained;
        private System.Action<int> _onDroneShardGained;

        private void Awake()
        {
            EnsureVisualCache();
        }

        private void EnsureVisualCache()
        {
            if (_renderers == null)
            {
                _renderers = GetComponentsInChildren<Renderer>(true);
            }
            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }
        }

        private void ApplyTint(Color color, float emissionMult)
        {
            EnsureVisualCache();
            Color emission = color * emissionMult;
            for (int i = 0; i < _renderers.Length; i++)
            {
                Renderer r = _renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, color);
                _mpb.SetColor(ColorId, color);
                _mpb.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_mpb);
            }
            _hasCustomTint = true;
        }

        private void ClearTint()
        {
            if (!_hasCustomTint || _renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].SetPropertyBlock(null);
                }
            }
            _hasCustomTint = false;
        }

        public void InitXp(PoolService pools, PlayerTankController3D player, RunStatsCalculator stats, float xpValue, System.Action<float> onXp)
        {
            ClearTint();
            _kind = SimplePickupKind.XpCrystal;
            _pools = pools;
            _player = player;
            _stats = stats;
            _amount = xpValue;
            _onXpGained = onXp;
            _onDroneShardGained = null;
            _magnetSpeed = 0f;
            _bobPhase = Random.value * 6.28f;
            _baseScale = Vector3.one * Mathf.Clamp(0.85f + xpValue * 0.03f, 0.85f, 1.45f);
            transform.localScale = _baseScale;
        }

        public void InitMedkit(PoolService pools, PlayerTankController3D player)
        {
            ClearTint();
            _kind = SimplePickupKind.Medkit;
            _pools = pools;
            _player = player;
            _amount = 0.25f;
            _onDroneShardGained = null;
            _magnetSpeed = 0f;
            _bobPhase = Random.value * 6.28f;
            _baseScale = Vector3.one;
            transform.localScale = _baseScale;
            ActiveMedkitCount++;
        }

        public void InitScrap(PoolService pools, PlayerTankController3D player, RunStatsCalculator stats, int amount, System.Action<int> onScrap)
        {
            ClearTint();
            _kind = SimplePickupKind.TechScrap;
            _pools = pools;
            _player = player;
            _stats = stats;
            _amount = amount;
            _onScrapGained = onScrap;
            _onDroneShardGained = null;
            _magnetSpeed = 0f;
            _bobPhase = Random.value * 6.28f;
            _baseScale = Vector3.one;
            transform.localScale = _baseScale;
        }

        public void InitDroneShard(PoolService pools, PlayerTankController3D player, RunStatsCalculator stats, int amount, System.Action<int> onShard)
        {
            _kind = SimplePickupKind.DroneShard;
            _pools = pools;
            _player = player;
            _stats = stats;
            _amount = Mathf.Max(1, amount);
            _onDroneShardGained = onShard;
            _onXpGained = null;
            _onScrapGained = null;
            _magnetSpeed = 0f;
            _bobPhase = Random.value * 6.28f;
            _baseScale = new Vector3(1.25f, 1.85f, 1.25f);
            transform.localScale = _baseScale;
            ApplyTint(Color.Lerp(ShardColorA, ShardColorB, 0.35f), 2.1f);
        }

        private void OnDisable()
        {
            if (_kind == SimplePickupKind.Medkit)
            {
                ActiveMedkitCount = Mathf.Max(0, ActiveMedkitCount - 1);
            }
            ClearTint();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _player == null || _player.IsDead) return;

            bool isShard = _kind == SimplePickupKind.DroneShard;
            _bobPhase += dt * (isShard ? 4.4f : 3.5f);
            Vector3 p = transform.position;
            p.y = (isShard ? 0.55f : 0.35f) + Mathf.Sin(_bobPhase) * (isShard ? 0.16f : 0.1f);

            if (isShard)
            {
                float t = 0.5f + 0.5f * Mathf.Sin(_bobPhase * 1.4f);
                ApplyTint(Color.Lerp(ShardColorA, ShardColorB, t), 1.9f + 0.55f * t);
                float pulse = 1f + 0.08f * Mathf.Sin(_bobPhase * 1.8f);
                transform.localScale = _baseScale * pulse;
            }

            Vector3 toPlayer = _player.transform.position - p;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            float magnet = _stats != null ? _stats.Get(StatType.MagnetRadius) : 4.2f;
            if (isShard) magnet *= 1.35f;
            if (_kind != SimplePickupKind.Medkit && dist < magnet && dist > 0.01f)
            {
                _magnetSpeed = Mathf.Min(_magnetSpeed + dt * 42f, 24f);
                p += (toPlayer / dist) * (_magnetSpeed * dt);
            }

            transform.position = p;
            transform.Rotate(0f, (isShard ? 140f : 80f) * dt, 0f, Space.World);

            if (dist < (isShard ? 1.35f : 1.15f))
            {
                Collect();
            }
        }

        private void Collect()
        {
            GameBootstrapper.Instance?.Audio?.PlayPickup();

            switch (_kind)
            {
                case SimplePickupKind.XpCrystal:
                    _onXpGained?.Invoke(_amount);
                    break;
                case SimplePickupKind.Medkit:
                    float healed = _player.Heal(_player.MaxHp * _amount);
                    EventBus.Publish(new ToastEvent
                    {
                        Message = LocalizationService.Format("toast_medkit", Mathf.RoundToInt(healed)),
                        AccentColor = new Color(0.25f, 0.92f, 0.45f)
                    });
                    break;
                case SimplePickupKind.TechScrap:
                    int gained = Mathf.Max(1, Mathf.RoundToInt(_amount * (_stats != null ? _stats.Get(StatType.ScrapGain) : 1f)));
                    _onScrapGained?.Invoke(gained);
                    break;
                case SimplePickupKind.DroneShard:
                    _onDroneShardGained?.Invoke(Mathf.Max(1, Mathf.RoundToInt(_amount)));
                    break;
            }

            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
