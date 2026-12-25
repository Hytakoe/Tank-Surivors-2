using System;
using Game.Data;
using Game.Enemies;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Убегающий золотой Дрон-курьер события LootCourier.
    /// Реализует ICombatTarget и IStatusEffectTarget — получает урон и статусы
    /// от всех 16 видов оружия, дронов, механических карточек и рывков корпусов.
    /// </summary>
    public sealed class LootCourierTarget3D : MonoBehaviour, ICombatTarget, IStatusEffectTarget
    {
        private const float DefaultHitRadius = 1.05f;
        private const float HoverBaseY = 0.85f;
        private const float PreferredMaxPlayerDist = 19.5f;
        private const float HardMaxPlayerDist = 23.5f;
        private const float HitFlashDuration = 0.10f;

        private Transform _visualRoot;
        private Transform _hpBarRoot;
        private Transform _hpFillPivot;
        private Transform _playerTransform;
        private SpatialHashGridXZ _grid;
        private Renderer[] _bodyRenderers;
        private MaterialPropertyBlock _mpb;
        private Action<Vector3> _onKilled;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color GoldBase = new Color(1.00f, 0.78f, 0.12f, 1.0f);
        private static readonly Color GoldEmission = new Color(1.00f, 0.74f, 0.10f, 1.0f) * 1.9f;
        private static readonly Color HitFlashColor = new Color(1.00f, 0.96f, 0.80f, 1.0f);
        private static readonly Color HitFlashEmission = new Color(1.00f, 0.96f, 0.75f, 1.0f) * 3.8f;

        private EnemyStatusState _status;
        private int _combatTargetId = -1;
        private float _hp;
        private float _maxHp = 200f;
        private float _moveSpeed = 4.3f;
        private float _hoverPhase;
        private float _weavePhase;
        private float _tangentSign = 1f;
        private float _tangentFlipTimer;
        private float _hitFlashTimer;
        private float _slideSign;
        private float _slideMemoryTimer;
        private int _obstacleMask;
        private bool _isAlive;
        private bool _needsVisualRefresh;

        public int CombatTargetId => _combatTargetId;
        public bool IsTargetAlive => _isAlive && gameObject.activeInHierarchy;
        public Vector3 TargetPosition => transform.position;
        public float TargetHitRadius => DefaultHitRadius;
        public bool IsBossTarget => false;
        public bool IsFrozen => _status.IsFrozen;
        public float Hp => _hp;
        public float MaxHp => _maxHp;
        public float HpRatio01 => _maxHp > 0.01f ? Mathf.Clamp01(_hp / _maxHp) : 0f;

        public void BindVisuals(Transform visualRoot, Transform hpBarRoot, Transform hpFillPivot, Renderer[] bodyRenderers)
        {
            _visualRoot = visualRoot;
            _hpBarRoot = hpBarRoot;
            _hpFillPivot = hpFillPivot;
            _bodyRenderers = bodyRenderers;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
        }

        public void Activate(
            Vector3 spawnPos,
            float maxHp,
            float moveSpeed,
            Transform playerTransform,
            SpatialHashGridXZ grid,
            int obstacleMask,
            Action<Vector3> onKilled)
        {
            _playerTransform = playerTransform;
            _grid = grid;
            _obstacleMask = obstacleMask;
            _onKilled = onKilled;

            _maxHp = Mathf.Max(30f, maxHp);
            _hp = _maxHp;
            _moveSpeed = Mathf.Max(2.2f, moveSpeed);
            _hoverPhase = UnityEngine.Random.Range(0f, 6.283f);
            _weavePhase = UnityEngine.Random.Range(0f, 6.283f);
            _tangentSign = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            _tangentFlipTimer = UnityEngine.Random.Range(2.4f, 4.2f);
            _hitFlashTimer = 0f;
            _slideSign = 0f;
            _slideMemoryTimer = 0f;
            _status.Reset();
            _needsVisualRefresh = true;
            _isAlive = true;

            spawnPos.y = HoverBaseY;
            transform.SetPositionAndRotation(spawnPos, Quaternion.identity);
            gameObject.SetActive(true);

            // Re-register cleanly in case CombatTargetRegistry.ClearAll() ran between runs
            if (_combatTargetId < 0 || !ReferenceEquals(CombatTargetRegistry.Get(_combatTargetId), this))
            {
                _combatTargetId = CombatTargetRegistry.Register(this);
            }

            UpdateHpBarVisual();
            ApplyBodyTint(GoldBase, GoldEmission);
        }

        public void Deactivate()
        {
            _isAlive = false;
            _onKilled = null;
            _status.Reset();
            if (_combatTargetId >= 0)
            {
                if (ReferenceEquals(CombatTargetRegistry.Get(_combatTargetId), this))
                {
                    CombatTargetRegistry.Unregister(_combatTargetId);
                }
                _combatTargetId = -1;
            }
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        public void RegisterInGrid()
        {
            if (!_isAlive || _grid == null) return;
            if (_combatTargetId < 0 || !ReferenceEquals(CombatTargetRegistry.Get(_combatTargetId), this))
            {
                _combatTargetId = CombatTargetRegistry.Register(this);
            }
            if (_combatTargetId >= 0)
            {
                Vector3 p = transform.position;
                _grid.Insert(_combatTargetId, p.x, p.z, DefaultHitRadius);
            }
        }

        public void TickCourier(float dt)
        {
            if (!_isAlive || dt <= 0f) return;

            _status.Tick(dt, out float burnDmg, out bool statusVisualChanged);
            if (statusVisualChanged) _needsVisualRefresh = true;

            if (burnDmg > 0f)
            {
                DamageSourceCategory prevSrc = RunSessionController.ActiveDamageSource;
                RunSessionController.ActiveDamageSource = DamageSourceCategory.Drone;
                ApplyDamage(burnDmg, false);
                RunSessionController.ActiveDamageSource = prevSrc;
                if (!_isAlive) return;
            }

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= dt;
                if (_hitFlashTimer <= 0f)
                {
                    _hitFlashTimer = 0f;
                    _needsVisualRefresh = true;
                }
            }

            if (_needsVisualRefresh)
            {
                _needsVisualRefresh = false;
                RefreshBodyTint();
            }

            _hoverPhase += dt * 4.5f;
            _weavePhase += dt * 2.1f;
            _tangentFlipTimer -= dt;
            if (_tangentFlipTimer <= 0f)
            {
                _tangentFlipTimer = UnityEngine.Random.Range(2.4f, 4.4f);
                _tangentSign = -_tangentSign;
            }

            float speedMult = _status.EffectiveSpeedMultiplier;
            float effSpeed = _moveSpeed * speedMult;

            Vector3 pos = transform.position;
            if (_playerTransform != null && effSpeed > 0.05f)
            {
                Vector3 away = pos - _playerTransform.position;
                away.y = 0f;
                float dist = away.magnitude;
                Vector3 awayDir = dist > 0.05f ? away / dist : Vector3.forward;
                Vector3 tangent = new Vector3(-awayDir.z, 0f, awayDir.x) * _tangentSign;

                float weave = Mathf.Sin(_weavePhase) * 0.35f;
                Vector3 desiredDir;
                if (dist >= HardMaxPlayerDist)
                {
                    // Gently curve inward so the courier stays inside the loaded playable ring
                    desiredDir = (-awayDir * 0.35f + tangent * 0.94f).normalized;
                }
                else if (dist >= PreferredMaxPlayerDist)
                {
                    desiredDir = (awayDir * 0.15f + tangent * 0.98f).normalized;
                }
                else
                {
                    desiredDir = (awayDir * 0.78f + tangent * (0.52f + weave)).normalized;
                }

                Vector3 desiredVel = desiredDir * effSpeed;
                Vector3 nextPos = ObstacleCollisionHelper.MoveAndSlideXZ(
                    pos,
                    desiredVel,
                    effSpeed,
                    DefaultHitRadius * 0.9f,
                    _obstacleMask,
                    dt,
                    ref _slideSign,
                    ref _slideMemoryTimer,
                    777);

                nextPos.y = HoverBaseY + Mathf.Sin(_hoverPhase) * 0.14f;
                transform.position = nextPos;

                Vector3 moveDelta = nextPos - pos;
                moveDelta.y = 0f;
                if (moveDelta.sqrMagnitude > 0.0001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(moveDelta.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 8f);
                }
            }
            else
            {
                pos.y = HoverBaseY + Mathf.Sin(_hoverPhase) * 0.14f;
                transform.position = pos;
            }

            if (_visualRoot != null)
            {
                float pulse = _hitFlashTimer > 0f ? 1.14f : (1.0f + 0.04f * Mathf.Sin(_hoverPhase * 1.6f));
                _visualRoot.localScale = new Vector3(pulse, pulse, pulse);
            }

            if (_hpBarRoot != null)
            {
                _hpBarRoot.rotation = Quaternion.Euler(52f, 0f, 0f);
            }
        }

        public void ApplyDamage(float amount, bool isCrit)
        {
            if (!_isAlive || amount <= 0f) return;
            float finalDmg = amount * _status.VulnerabilityMultiplier;
            BuildSynergyBonuses syn = RunSessionController.ActiveSynergyBonuses;
            if (syn.SlowedEnemyDamagePct > 0f && (_status.IsSlowed || _status.IsFrozen))
            {
                finalDmg *= 1f + syn.SlowedEnemyDamagePct;
            }
            float dealt = Mathf.Clamp(finalDmg, 0f, Mathf.Max(0f, _hp));
            _hp -= finalDmg;
            RunSessionController.RecordDamageDealt(RunSessionController.ActiveDamageSource, dealt);
            _hitFlashTimer = HitFlashDuration;
            _needsVisualRefresh = true;
            UpdateHpBarVisual();

            if (_hp <= 0f)
            {
                _hp = 0f;
                Vector3 deathPos = transform.position;
                Action<Vector3> cb = _onKilled;
                Deactivate();
                cb?.Invoke(deathPos);
            }
        }

        public void ApplyBurn(float dps, float duration)
        {
            if (!_isAlive) return;
            _status.ApplyBurn(dps, duration);
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) _needsVisualRefresh = true;
        }

        public void ApplySlow(float speedMultiplier, float duration)
        {
            if (!_isAlive) return;
            _status.ApplySlow(speedMultiplier, duration);
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) _needsVisualRefresh = true;
        }

        public void ApplyFreeze(float duration)
        {
            if (!_isAlive) return;
            _status.ApplyFreeze(duration, isBoss: false, isMiniBoss: true);
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) _needsVisualRefresh = true;
        }

        public void ApplyShockStun(float duration)
        {
            if (!_isAlive) return;
            _status.ApplyShockStun(duration, isBoss: false);
            _status.ForceRefreshVisualType(out bool changed);
            if (changed) _needsVisualRefresh = true;
        }

        private void UpdateHpBarVisual()
        {
            if (_hpFillPivot == null) return;
            float ratio = HpRatio01;
            _hpFillPivot.localScale = new Vector3(ratio, 1f, 1f);
        }

        private void RefreshBodyTint()
        {
            if (_hitFlashTimer > 0f)
            {
                ApplyBodyTint(HitFlashColor, HitFlashEmission);
                return;
            }
            if (_status.TryGetVisualTint(out Color sCol, out float sInt))
            {
                ApplyBodyTint(Color.Lerp(GoldBase, sCol, 0.55f), Color.Lerp(GoldEmission, sCol * sInt, 0.65f));
                return;
            }
            ApplyBodyTint(GoldBase, GoldEmission);
        }

        private void ApplyBodyTint(Color baseCol, Color emissionCol)
        {
            if (_bodyRenderers == null || _mpb == null) return;
            _mpb.Clear();
            _mpb.SetColor(BaseColorId, baseCol);
            _mpb.SetColor(EmissionColorId, emissionCol);
            for (int i = 0; i < _bodyRenderers.Length; i++)
            {
                if (_bodyRenderers[i] != null)
                {
                    _bodyRenderers[i].SetPropertyBlock(_mpb);
                }
            }
        }
    }
}
