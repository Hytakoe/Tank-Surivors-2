using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// Интерфейс целей (обычные враги, мини-боссы, финальные боссы), поддерживающих статусы от дронов.
    /// Zero-Allocation при проверках в рантайме.
    /// </summary>
    public interface IStatusEffectTarget
    {
        bool IsBossTarget { get; }
        bool IsFrozen { get; }
        void ApplyBurn(float dps, float duration);
        void ApplySlow(float speedMultiplier, float duration);
        void ApplyFreeze(float duration);
        void ApplyShockStun(float duration);
    }

    public enum EnemyStatusVisualType : byte
    {
        None = 0,
        Slow = 1,
        Burn = 2,
        ShockStun = 3,
        Freeze = 4
    }

    /// <summary>
    /// Zero-Allocation хранилище статусов Burn / Slow / Freeze / ShockStun для врагов и боссов.
    /// Полностью сбрасывается через Reset() при смерти и возврате объекта в пул.
    /// </summary>
    public struct EnemyStatusState
    {
        public const float BurnTickInterval = 0.5f;
        public const float MiniBossFreezeImmunityDuration = 1.25f;
        public const float ShockStunImmunityAfterEnd = 0.90f;
        public const float BossFreezeSlowMultiplier = 0.50f;
        public const float BossShockSlowMultiplier = 0.72f;

        private static readonly Color FreezeTint = new Color(0.42f, 0.88f, 1.0f, 1.0f);
        private static readonly Color ShockTint = new Color(0.76f, 0.52f, 1.0f, 1.0f);
        private static readonly Color BurnTint = new Color(1.0f, 0.58f, 0.28f, 1.0f);
        private static readonly Color SlowTint = new Color(0.58f, 0.82f, 1.0f, 1.0f);

        private float _burnTimer;
        private float _burnTickTimer;
        private float _burnDps;

        private float _slowTimer;
        private float _slowMultiplier;

        private float _freezeTimer;
        private float _freezeImmunityTimer;

        private float _shockStunTimer;
        private float _shockStunImmunityTimer;
        private float _bossShockTintTimer;

        private float _vulnerabilityTimer;
        private float _vulnerabilityBonus;

        private EnemyStatusVisualType _activeVisual;

        public bool IsBurning => _burnTimer > 0f;
        public bool IsSlowed => _slowTimer > 0f;
        public bool IsFrozen => _freezeTimer > 0f;
        public bool IsShockStunned => _shockStunTimer > 0f;
        public bool IsVulnerable => _vulnerabilityTimer > 0f && _vulnerabilityBonus > 0f;
        public float VulnerabilityMultiplier => _vulnerabilityTimer > 0f ? (1f + _vulnerabilityBonus) : 1f;
        public bool IsHardControlActive => _freezeTimer > 0f || _shockStunTimer > 0f;
        public float EffectiveSpeedMultiplier => IsHardControlActive ? 0f : (_slowTimer > 0f ? _slowMultiplier : 1f);
        public EnemyStatusVisualType ActiveVisual => _activeVisual;

        public void Reset()
        {
            _burnTimer = 0f;
            _burnTickTimer = 0f;
            _burnDps = 0f;

            _slowTimer = 0f;
            _slowMultiplier = 1f;

            _freezeTimer = 0f;
            _freezeImmunityTimer = 0f;

            _shockStunTimer = 0f;
            _shockStunImmunityTimer = 0f;
            _bossShockTintTimer = 0f;

            _vulnerabilityTimer = 0f;
            _vulnerabilityBonus = 0f;

            _activeVisual = EnemyStatusVisualType.None;
        }

        public void ApplyVulnerability(float bonusPercent, float duration)
        {
            if (bonusPercent <= 0f || duration <= 0f) return;
            if (bonusPercent > _vulnerabilityBonus || _vulnerabilityTimer <= 0f)
            {
                _vulnerabilityBonus = bonusPercent;
            }
            if (duration > _vulnerabilityTimer)
            {
                _vulnerabilityTimer = duration;
            }
        }

        public void ApplyBurn(float dps, float duration)
        {
            if (dps <= 0f || duration <= 0f) return;

            bool wasBurning = _burnTimer > 0f;
            if (!wasBurning || dps > _burnDps)
            {
                _burnDps = dps;
            }
            if (duration > _burnTimer)
            {
                _burnTimer = duration;
            }
            if (!wasBurning)
            {
                _burnTickTimer = BurnTickInterval;
            }
        }

        public void ApplySlow(float speedMultiplier, float duration)
        {
            if (duration <= 0f) return;
            float clamped = Mathf.Clamp(speedMultiplier, 0.1f, 1f);
            if (_slowTimer <= 0f)
            {
                _slowMultiplier = clamped;
                _slowTimer = duration;
            }
            else
            {
                if (clamped < _slowMultiplier) _slowMultiplier = clamped;
                if (duration > _slowTimer) _slowTimer = duration;
            }
        }

        public void ApplyFreeze(float duration, bool isBoss, bool isMiniBoss)
        {
            if (duration <= 0f) return;

            if (isBoss)
            {
                // На боссах — сильное замедление без заморозки фаз и таймингов.
                ApplySlow(BossFreezeSlowMultiplier, Mathf.Min(duration * 0.85f, 3.0f));
                return;
            }

            if (isMiniBoss)
            {
                if (_freezeTimer <= 0f && _freezeImmunityTimer > 0f)
                {
                    ApplySlow(0.45f, Mathf.Min(duration, 1.5f));
                    return;
                }
                float capped = Mathf.Min(duration * 0.7f, 1.6f);
                if (capped > _freezeTimer)
                {
                    _freezeTimer = capped;
                    _freezeImmunityTimer = capped + MiniBossFreezeImmunityDuration;
                }
                return;
            }

            if (duration > _freezeTimer)
            {
                _freezeTimer = duration;
            }
        }

        public void ApplyShockStun(float duration, bool isBoss)
        {
            if (duration <= 0f) return;

            if (isBoss)
            {
                // На боссах — микро-замедление без станлока.
                ApplySlow(BossShockSlowMultiplier, Mathf.Max(0.45f, duration));
                _bossShockTintTimer = Mathf.Max(_bossShockTintTimer, 0.22f);
                return;
            }

            if (_shockStunImmunityTimer > 0f) return;

            float clamped = Mathf.Clamp(duration, 0.15f, 0.75f);
            _shockStunTimer = clamped;
            _shockStunImmunityTimer = clamped + ShockStunImmunityAfterEnd;
        }

        public void Tick(float dt, out float burnDamageThisTick, out bool visualChanged)
        {
            burnDamageThisTick = 0f;

            if (_burnTimer > 0f)
            {
                _burnTimer -= dt;
                _burnTickTimer -= dt;
                if (_burnTickTimer <= 0f)
                {
                    _burnTickTimer += BurnTickInterval;
                    burnDamageThisTick = _burnDps * BurnTickInterval;
                }
                if (_burnTimer <= 0f)
                {
                    _burnTimer = 0f;
                    _burnTickTimer = 0f;
                    _burnDps = 0f;
                }
            }

            if (_slowTimer > 0f)
            {
                _slowTimer -= dt;
                if (_slowTimer <= 0f)
                {
                    _slowTimer = 0f;
                    _slowMultiplier = 1f;
                }
            }

            if (_freezeTimer > 0f)
            {
                _freezeTimer -= dt;
                if (_freezeTimer <= 0f)
                {
                    _freezeTimer = 0f;
                }
            }

            if (_freezeImmunityTimer > 0f)
            {
                _freezeImmunityTimer -= dt;
                if (_freezeImmunityTimer < 0f) _freezeImmunityTimer = 0f;
            }

            if (_shockStunTimer > 0f)
            {
                _shockStunTimer -= dt;
                if (_shockStunTimer <= 0f)
                {
                    _shockStunTimer = 0f;
                }
            }

            if (_shockStunImmunityTimer > 0f)
            {
                _shockStunImmunityTimer -= dt;
                if (_shockStunImmunityTimer < 0f) _shockStunImmunityTimer = 0f;
            }

            if (_bossShockTintTimer > 0f)
            {
                _bossShockTintTimer -= dt;
                if (_bossShockTintTimer < 0f) _bossShockTintTimer = 0f;
            }

            if (_vulnerabilityTimer > 0f)
            {
                _vulnerabilityTimer -= dt;
                if (_vulnerabilityTimer <= 0f)
                {
                    _vulnerabilityTimer = 0f;
                    _vulnerabilityBonus = 0f;
                }
            }

            EnemyStatusVisualType nextVisual = ResolveVisualType();
            visualChanged = nextVisual != _activeVisual;
            _activeVisual = nextVisual;
        }

        public EnemyStatusVisualType ForceRefreshVisualType(out bool visualChanged)
        {
            EnemyStatusVisualType nextVisual = ResolveVisualType();
            visualChanged = nextVisual != _activeVisual;
            _activeVisual = nextVisual;
            return _activeVisual;
        }

        public bool TryGetVisualTint(out Color color, out float intensity)
        {
            switch (_activeVisual)
            {
                case EnemyStatusVisualType.Freeze:
                    color = FreezeTint;
                    intensity = 1.35f;
                    return true;
                case EnemyStatusVisualType.ShockStun:
                    color = ShockTint;
                    intensity = 1.85f;
                    return true;
                case EnemyStatusVisualType.Burn:
                    color = BurnTint;
                    intensity = 1.40f;
                    return true;
                case EnemyStatusVisualType.Slow:
                    color = SlowTint;
                    intensity = 0.90f;
                    return true;
                default:
                    color = Color.white;
                    intensity = 0f;
                    return false;
            }
        }

        private EnemyStatusVisualType ResolveVisualType()
        {
            if (_freezeTimer > 0f) return EnemyStatusVisualType.Freeze;
            if (_shockStunTimer > 0f || _bossShockTintTimer > 0f) return EnemyStatusVisualType.ShockStun;
            if (_burnTimer > 0f) return EnemyStatusVisualType.Burn;
            if (_slowTimer > 0f) return EnemyStatusVisualType.Slow;
            return EnemyStatusVisualType.None;
        }
    }
}
