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
        TechScrap
    }

    /// <summary>
    /// Универсальный безмусорный 3D-подбор из пула: кристаллы опыта, аптечки (+25% HP), техно-лом.
    /// </summary>
    public sealed class SimplePickup3D : MonoBehaviour
    {
        public static int ActiveMedkitCount { get; private set; }

        private SimplePickupKind _kind;
        private PoolService _pools;
        private PlayerTankController3D _player;
        private RunStatsCalculator _stats;
        private float _amount;
        private float _magnetSpeed;
        private float _bobPhase;

        private System.Action<float> _onXpGained;
        private System.Action<int> _onScrapGained;

        public void InitXp(PoolService pools, PlayerTankController3D player, RunStatsCalculator stats, float xpValue, System.Action<float> onXp)
        {
            _kind = SimplePickupKind.XpCrystal;
            _pools = pools;
            _player = player;
            _stats = stats;
            _amount = xpValue;
            _onXpGained = onXp;
            _magnetSpeed = 0f;
            _bobPhase = Random.value * 6.28f;
            transform.localScale = Vector3.one * Mathf.Clamp(0.85f + xpValue * 0.03f, 0.85f, 1.45f);
        }

        public void InitMedkit(PoolService pools, PlayerTankController3D player)
        {
            _kind = SimplePickupKind.Medkit;
            _pools = pools;
            _player = player;
            _amount = 0.25f;
            _magnetSpeed = 0f;
            _bobPhase = Random.value * 6.28f;
            transform.localScale = Vector3.one;
            ActiveMedkitCount++;
        }

        public void InitScrap(PoolService pools, PlayerTankController3D player, RunStatsCalculator stats, int amount, System.Action<int> onScrap)
        {
            _kind = SimplePickupKind.TechScrap;
            _pools = pools;
            _player = player;
            _stats = stats;
            _amount = amount;
            _onScrapGained = onScrap;
            _magnetSpeed = 0f;
            _bobPhase = Random.value * 6.28f;
            transform.localScale = Vector3.one;
        }

        private void OnDisable()
        {
            if (_kind == SimplePickupKind.Medkit)
            {
                ActiveMedkitCount = Mathf.Max(0, ActiveMedkitCount - 1);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _player == null || _player.IsDead) return;

            _bobPhase += dt * 3.5f;
            Vector3 p = transform.position;
            p.y = 0.35f + Mathf.Sin(_bobPhase) * 0.1f;

            Vector3 toPlayer = _player.transform.position - p;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            float magnet = _stats != null ? _stats.Get(StatType.MagnetRadius) : 4.2f;
            if (_kind != SimplePickupKind.Medkit && dist < magnet && dist > 0.01f)
            {
                _magnetSpeed = Mathf.Min(_magnetSpeed + dt * 42f, 24f);
                p += (toPlayer / dist) * (_magnetSpeed * dt);
            }

            transform.position = p;
            transform.Rotate(0f, 80f * dt, 0f, Space.World);

            if (dist < 1.15f)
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
            }

            if (_pools != null) _pools.Release(gameObject);
            else gameObject.SetActive(false);
        }
    }
}
