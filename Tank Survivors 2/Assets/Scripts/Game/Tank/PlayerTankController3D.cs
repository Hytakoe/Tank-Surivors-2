using Game.Core;
using UnityEngine;

namespace Game.Tank
{
    /// <summary>
    /// Управляет прочностью, броней, регенерацией, вспышкой урона и событиями смерти танка игрока.
    /// </summary>
    public sealed class PlayerTankController3D : MonoBehaviour
    {
        [SerializeField] private float pitchReturnSpeed = 14f;

        private ModularTankAssembler _assembler;
        private TankMovement3D _movement;
        private PlayerDroneController3D _droneController;
        private float _hp = 100f;
        private float _maxHp = 100f;
        private float _shield;
        private int _lastPublishedShieldInt = -1;
        private float _armor;
        private float _incomingDamageMultiplier = 1f;
        private float _invulnTimer;
        private float _hitFlashTimer;
        private bool _isHitFlashing;
        private float _currentHullPitch;
        private bool _healingDisabled;
        private bool _tacticalIntangible;

        public float Hp => _hp;
        public float MaxHp => _maxHp;
        public float Shield => _shield;
        public bool IsDead { get; private set; }
        public bool IsHealingDisabled => _healingDisabled;
        public bool IsTacticalIntangible => _tacticalIntangible;
        public bool IsInvulnerable => _invulnTimer > 0f;
        public float CurrentRecoilPitch => _currentHullPitch;
        public float HullRadius => _assembler != null && _assembler.HullData != null ? _assembler.HullData.colliderHalfExtent : 1.15f;

        public event System.Action OnTankDestroyed;
        public event System.Action OnTankDamaged;

        private void Awake()
        {
            _movement = GetComponent<TankMovement3D>();
        }

        public void Init(ModularTankAssembler assembler, float maxHp)
        {
            if (_movement == null) _movement = GetComponent<TankMovement3D>();
            _assembler = assembler;
            _maxHp = Mathf.Max(1f, maxHp);
            _hp = _maxHp;
            _shield = 0f;
            _lastPublishedShieldInt = 0;
            _incomingDamageMultiplier = 1f;
            IsDead = false;
            _invulnTimer = 0f;
            _tacticalIntangible = false;
            _currentHullPitch = 0f;
            _movement?.ClearSlow();
            PublishHp();
        }

        public void SetIncomingDamageMultiplier(float multiplier)
        {
            _incomingDamageMultiplier = Mathf.Clamp(multiplier, 0.2f, 2f);
        }

        /// <summary>
        /// «Кинетический контур» (Hull_Hover_Aegis): в движении заряжает поглощающий энергощит
        /// до maxShieldRatio * MaxHP; при простое щит медленно угасает.
        /// </summary>
        public void TickKineticShield(bool enabled, bool isMoving, float maxShieldRatio, float dt)
        {
            if (IsDead || dt <= 0f) return;

            if (!enabled)
            {
                if (_shield > 0f)
                {
                    _shield = 0f;
                    _lastPublishedShieldInt = 0;
                    PublishHp();
                }
                return;
            }

            float maxShield = Mathf.Max(0f, _maxHp * Mathf.Clamp(maxShieldRatio, 0f, 0.5f));
            if (maxShield <= 0f) return;

            if (isMoving)
            {
                _shield = Mathf.Min(maxShield, _shield + maxShield * 0.16f * dt);
            }
            else if (_shield > 0f)
            {
                _shield = Mathf.Max(0f, _shield - maxShield * 0.08f * dt);
            }

            int shieldInt = Mathf.CeilToInt(_shield);
            if (shieldInt != _lastPublishedShieldInt)
            {
                _lastPublishedShieldInt = shieldInt;
                PublishHp();
            }
        }

        public void SetHealingDisabled(bool disabled)
        {
            _healingDisabled = disabled;
        }

        public void SetDroneController(PlayerDroneController3D droneController)
        {
            _droneController = droneController;
        }

        public void ApplySlow(float multiplier, float duration)
        {
            if (IsDead) return;
            if (_movement == null) _movement = GetComponent<TankMovement3D>();
            _movement?.ApplySlow(multiplier, duration);
        }

        public void SyncMaxHpAndArmor(float newMaxHp, float armor)
        {
            _armor = Mathf.Clamp(armor, 0f, 0.8f);
            float prevMax = _maxHp;
            _maxHp = Mathf.Max(1f, newMaxHp);
            if (_maxHp > prevMax)
            {
                _hp += (_maxHp - prevMax);
            }
            _hp = Mathf.Min(_hp, _maxHp);
            PublishHp();
        }

        public void TriggerHullPitchRecoil(float angleDeg)
        {
            float clamped = Mathf.Clamp(angleDeg, 1.5f, 4f);
            if (clamped > _currentHullPitch)
            {
                _currentHullPitch = clamped;
            }
        }

        public void TickHealth(float regenPerSec, float dt)
        {
            TickHullPitchRecoil(dt);
            if (IsDead) return;

            if (_invulnTimer > 0f) _invulnTimer -= dt;
            if (_isHitFlashing)
            {
                _hitFlashTimer -= dt;
                if (_hitFlashTimer <= 0f)
                {
                    _isHitFlashing = false;
                    _assembler?.SetHitFlash(false);
                }
            }

            if (regenPerSec > 0f && _hp < _maxHp)
            {
                float before = _hp;
                _hp = Mathf.Min(_maxHp, _hp + regenPerSec * dt);
                if (Mathf.FloorToInt(before) != Mathf.FloorToInt(_hp))
                {
                    PublishHp();
                }
            }
        }

        public void TakeDamage(float rawDamage)
        {
            TakeDamageInternal(rawDamage, hasSourcePos: false, sourceWorldPos: Vector3.zero);
        }

        /// <summary>
        /// Наносит урон с учётом позиции источника (сначала фронтальный щит Новы ур. 5, затем круговая сфера Новы).
        /// Возвращает true, если урон прошёл по HP танка; false — если полностью поглощён щитом или проигнорирован.
        /// </summary>
        public bool TakeDamage(float rawDamage, Vector3? damageSourceWorldPos)
        {
            return TakeDamageInternal(
                rawDamage,
                hasSourcePos: damageSourceWorldPos.HasValue,
                sourceWorldPos: damageSourceWorldPos.GetValueOrDefault());
        }

        private bool TakeDamageInternal(float rawDamage, bool hasSourcePos, Vector3 sourceWorldPos)
        {
            if (IsDead || _invulnTimer > 0f || rawDamage <= 0f) return false;

            if (_droneController == null) _droneController = PlayerDroneController3D.ActiveInstance;
            if (_droneController != null && _droneController.TryBlockIncomingDamage(hasSourcePos, sourceWorldPos, out bool grantPostHitInvuln))
            {
                if (grantPostHitInvuln) _invulnTimer = 0.22f;
                return false;
            }

            float reduced = rawDamage * (1f - _armor) * _incomingDamageMultiplier;
            if (_shield > 0f && reduced > 0f)
            {
                float absorbed = Mathf.Min(_shield, reduced);
                _shield -= absorbed;
                reduced -= absorbed;
                _lastPublishedShieldInt = Mathf.CeilToInt(_shield);

                if (reduced <= 0.001f)
                {
                    _invulnTimer = 0.22f;
                    PublishHp();
                    GameBootstrapper.Instance?.Audio?.PlayHit();
                    return false;
                }
            }

            _hp = Mathf.Max(0f, _hp - reduced);
            _invulnTimer = 0.22f;
            _isHitFlashing = true;
            _hitFlashTimer = 0.08f;
            _assembler?.SetHitFlash(true);

            PublishHp();
            GameBootstrapper.Instance?.Audio?.PlayHit();
            OnTankDamaged?.Invoke();

            if (_hp <= 0f)
            {
                IsDead = true;
                OnTankDestroyed?.Invoke();
            }
            return true;
        }

        public float Heal(float amount)
        {
            if (_healingDisabled || IsDead || amount <= 0f) return 0f;
            float prev = _hp;
            _hp = Mathf.Min(_maxHp, _hp + amount);
            float gained = _hp - prev;
            if (gained > 0.01f) PublishHp();
            return gained;
        }

        public void GrantInvulnerability(float seconds)
        {
            if (seconds > _invulnTimer) _invulnTimer = seconds;
        }

        public void SetTacticalIntangible(bool intangible)
        {
            _tacticalIntangible = intangible;
        }

        public void ReviveFull()
        {
            IsDead = false;
            _hp = _maxHp;
            _shield = 0f;
            _lastPublishedShieldInt = 0;
            _invulnTimer = 2.5f;
            _tacticalIntangible = false;
            _isHitFlashing = false;
            _currentHullPitch = 0f;
            _movement?.ClearSlow();
            _assembler?.SetHitFlash(false);
            _droneController?.NotifyPlayerRevived();
            PublishHp();
        }

        private void TickHullPitchRecoil(float dt)
        {
            if (_currentHullPitch <= 0f) return;

            _currentHullPitch = Mathf.Lerp(_currentHullPitch, 0f, 1f - Mathf.Exp(-pitchReturnSpeed * dt));
            if (_currentHullPitch < 0.01f)
            {
                _currentHullPitch = 0f;
            }
        }

        private void PublishHp()
        {
            EventBus.Publish(new PlayerHpChangedEvent
            {
                Hp = _hp,
                MaxHp = _maxHp,
                Shield = _shield
            });
        }
    }
}
