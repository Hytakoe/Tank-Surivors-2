using System;
using Game.Combat;
using Game.Data;
using Game.Enemies;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Изолированный контроллер 3 динамических событий посреди забега:
    /// - DropZone (удержание точки 8с за 35с, радиус 4.5м)
    /// - LootCourier (убегающий золотой дрон-курьер, 18с)
    /// - OverloadTerminal (добровольная перегрузка: 1.5с активация за 25с -> 25с волн x1.45/+5/<=45 и x2 XP)
    /// Строгий Zero-Allocation в Update/TickEvents, полный сброс при финише/ангаре/рестарте/финальном боссе.
    /// </summary>
    public sealed class MidRunEventController3D : MonoBehaviour
    {
        public const float DropZoneRadius = 4.5f;
        public const float DropZoneHoldSeconds = 8.0f;
        public const float DropZoneLifetimeSeconds = 35.0f;

        public const float CourierLifetimeSeconds = 18.0f;
        public const float CourierSpeedRatio = 0.80f;

        public const float TerminalActivationRadius = 3.0f;
        public const float TerminalArmSeconds = 1.5f;
        public const float TerminalWaitLifetimeSeconds = 25.0f;
        public const float TerminalOverloadDurationSeconds = 25.0f;
        public const float TerminalOverloadXpMultiplier = 2.0f;
        public const float TerminalOverloadSpawnRateMult = 1.45f;
        public const int TerminalOverloadExtraMaxEnemies = 5;
        public const float TerminalOverloadEnemySpeedMult = 1.15f;
        public const float TerminalClearWaveRadius = 9.5f;

        private const float EndlessFirstTriggerSeconds = 70.0f;
        private const float EndlessRepeatIntervalSeconds = 90.0f;
        private const float EndlessPostBossDelaySeconds = 15.0f;
        private const float MaxWorldCoord = 45000f;

        private static readonly float[] StoryTriggerSeconds = { 65.0f, 200.0f, 345.0f };

        private readonly MidRunEventType[] _storyDeck = new MidRunEventType[3];
        private readonly Collider[] _spawnOverlapBuf = new Collider[8];
        private readonly int[] _clearWaveHitBuf = new int[64];
        private readonly MidRunEventVisualRig _visualRig = new MidRunEventVisualRig();

        private Transform _playerTransform;
        private PlayerTankController3D _playerHealth;
        private RunStatsCalculator _stats;
        private WaveDirector _waves;
        private PoolService _pools;
        private SpatialHashGridXZ _enemyGrid;
        private TopDownCameraRig3D _cameraRig;
        private GameObject _explosionPrefab;
        private GameObject _shockwavePrefab;
        private int _obstacleMask;

        private Action<Vector3> _cachedOnCourierKilled;
        private MidRunEventHudSnapshot _snapshot;

        private bool _runActive;
        private bool _isEndless;
        private bool _finalBossBlocked;
        private int _currentLevelIndex;
        private bool _dronesUnlocked;
        private bool _isStockTankChallenge;
        private bool _isNoRepairsChallenge;
        private int _alertSequence;
        private MidRunEventAlertKind _lastAlertKind;
        private int _nextStoryIndex;
        private float _nextEndlessTriggerTime;
        private bool _waitingForEndlessBossDeath;
        private MidRunEventType _lastEndlessType;

        private MidRunEventType _activeType;
        private MidRunEventPhase _activePhase;
        private Vector3 _eventPos;
        private float _phaseTimer;
        private float _holdProgress;
        private float _animTime;
        private bool _playerInsideZone;

        public MidRunEventHudSnapshot CurrentSnapshot => _snapshot;
        public bool IsEventActive => _activeType != MidRunEventType.None && _activePhase != MidRunEventPhase.Inactive;
        public float XpMultiplier => (_activeType == MidRunEventType.OverloadTerminal && _activePhase == MidRunEventPhase.OverloadRunning)
            ? TerminalOverloadXpMultiplier
            : 1.0f;

        /// <summary>Вызывается при 100% захвате DropZone: (позиция, гарантирован ли Epic+).</summary>
        public event Action<Vector3, bool> OnDropZoneCompleted;
        /// <summary>Вызывается при уничтожении LootCourier: (позиция гибели).</summary>
        public event Action<Vector3> OnLootCourierKilled;
        /// <summary>Вызывается при выживании 25с OverloadTerminal: (позиция терминала).</summary>
        public event Action<Vector3> OnOverloadCompleted;

        public void Init(
            Transform playerTransform,
            PlayerTankController3D playerHealth,
            RunStatsCalculator stats,
            WaveDirector waves,
            PoolService pools,
            SpatialHashGridXZ enemyGrid,
            TopDownCameraRig3D cameraRig,
            GameObject projectilePlayerPrefab,
            GameObject explosionPrefab,
            GameObject shockwavePrefab,
            GameObject telegraphPrefab,
            int obstacleMask)
        {
            _playerTransform = playerTransform;
            _playerHealth = playerHealth;
            _stats = stats;
            _waves = waves;
            _pools = pools;
            _enemyGrid = enemyGrid;
            _cameraRig = cameraRig;
            _explosionPrefab = explosionPrefab;
            _shockwavePrefab = shockwavePrefab;
            _obstacleMask = obstacleMask;
            _cachedOnCourierKilled = HandleCourierKilledInternal;

            Transform poolParent = pools != null ? pools.transform : null;
            _visualRig.Initialize(poolParent, projectilePlayerPrefab, explosionPrefab, shockwavePrefab, telegraphPrefab);
            ClearSnapshot();
        }

        public void BeginRun(
            LevelConfigData level,
            bool isEndless,
            bool dronesUnlocked = false,
            bool isStockTankChallenge = false,
            bool isNoRepairsChallenge = false)
        {
            DeactivateAndCleanup();

            _runActive = true;
            _isEndless = isEndless;
            _finalBossBlocked = false;
            _currentLevelIndex = level != null ? Mathf.Max(0, level.levelIndex) : 0;
            _dronesUnlocked = dronesUnlocked;
            _isStockTankChallenge = isStockTankChallenge;
            _isNoRepairsChallenge = isNoRepairsChallenge;
            _lastAlertKind = MidRunEventAlertKind.None;
            _nextStoryIndex = 0;
            _nextEndlessTriggerTime = EndlessFirstTriggerSeconds;
            _waitingForEndlessBossDeath = false;
            _lastEndlessType = MidRunEventType.None;
            _animTime = 0f;

            ShuffleStoryDeck();
        }

        public void SetDronesUnlocked(bool unlocked)
        {
            _dronesUnlocked = unlocked;
            _snapshot.RewardDronesUnlocked = unlocked;
        }

        public void HandleFinalBossSpawned()
        {
            _finalBossBlocked = true;
            CancelActiveEventInternal();
        }

        public void DeactivateAndCleanup()
        {
            _runActive = false;
            _finalBossBlocked = false;
            _waitingForEndlessBossDeath = false;
            CancelActiveEventInternal();
        }

        public void RegisterActiveTargetInGrid()
        {
            if (_activeType == MidRunEventType.LootCourier && _activePhase == MidRunEventPhase.CourierActive)
            {
                _visualRig.CourierTarget?.RegisterInGrid();
            }
        }

        private void ShuffleStoryDeck()
        {
            _storyDeck[0] = MidRunEventType.DropZone;
            _storyDeck[1] = MidRunEventType.LootCourier;
            _storyDeck[2] = MidRunEventType.OverloadTerminal;
            for (int i = _storyDeck.Length - 1; i > 0; i--)
            {
                int swapIdx = UnityEngine.Random.Range(0, i + 1);
                MidRunEventType tmp = _storyDeck[i];
                _storyDeck[i] = _storyDeck[swapIdx];
                _storyDeck[swapIdx] = tmp;
            }
        }

        private MidRunEventType PickNextEndlessType()
        {
            int pick = UnityEngine.Random.Range(0, 3);
            MidRunEventType candidate = pick == 0
                ? MidRunEventType.DropZone
                : (pick == 1 ? MidRunEventType.LootCourier : MidRunEventType.OverloadTerminal);

            if (candidate == _lastEndlessType)
            {
                candidate = candidate == MidRunEventType.DropZone
                    ? MidRunEventType.LootCourier
                    : (candidate == MidRunEventType.LootCourier ? MidRunEventType.OverloadTerminal : MidRunEventType.DropZone);
            }
            _lastEndlessType = candidate;
            return candidate;
        }

        public void TickEvents(float runTime, float dt)
        {
            if (!_runActive || dt <= 0f || _playerTransform == null) return;
            if (_playerHealth != null && _playerHealth.IsDead) return;

            _animTime += dt;

            if (!IsEventActive)
            {
                TickSchedule(runTime);
                return;
            }

            switch (_activeType)
            {
                case MidRunEventType.DropZone:
                    TickDropZone(runTime, dt);
                    break;
                case MidRunEventType.LootCourier:
                    TickLootCourier(dt);
                    break;
                case MidRunEventType.OverloadTerminal:
                    TickOverloadTerminal(dt);
                    break;
            }
        }

        private void TickSchedule(float runTime)
        {
            if (_finalBossBlocked) return;

            if (!_isEndless)
            {
                if (_nextStoryIndex < _storyDeck.Length && runTime >= StoryTriggerSeconds[_nextStoryIndex])
                {
                    MidRunEventType nextType = _storyDeck[_nextStoryIndex++];
                    SpawnEvent(nextType, runTime);
                }
                return;
            }

            bool bossAlive = _waves != null && _waves.IsAnyBossActive;
            if (_waitingForEndlessBossDeath)
            {
                if (!bossAlive)
                {
                    _waitingForEndlessBossDeath = false;
                    _nextEndlessTriggerTime = runTime + EndlessPostBossDelaySeconds;
                }
                return;
            }

            if (runTime >= _nextEndlessTriggerTime)
            {
                if (bossAlive)
                {
                    _waitingForEndlessBossDeath = true;
                    return;
                }

                MidRunEventType nextType = PickNextEndlessType();
                _nextEndlessTriggerTime = runTime + EndlessRepeatIntervalSeconds;
                SpawnEvent(nextType, runTime);
            }
        }

        private void SpawnEvent(MidRunEventType type, float runTime)
        {
            if (IsEventActive || type == MidRunEventType.None) return;

            float clearance = type == MidRunEventType.DropZone ? 2.4f : 1.5f;
            _eventPos = FindSafeSpawnPosition(clearance);
            _activeType = type;
            _holdProgress = 0f;
            _playerInsideZone = false;

            switch (type)
            {
                case MidRunEventType.DropZone:
                    _activePhase = MidRunEventPhase.DropZoneActive;
                    _phaseTimer = DropZoneLifetimeSeconds;
                    _visualRig.ShowDropZone(_eventPos);
                    SpawnRingFlash(_eventPos, 1.2f, DropZoneRadius * 2.6f, MidRunEventPalette.DropZonePrimary, 0.55f);
                    TriggerAlert(MidRunEventAlertKind.DropZoneSpawn);
                    break;

                case MidRunEventType.LootCourier:
                    _activePhase = MidRunEventPhase.CourierActive;
                    _phaseTimer = CourierLifetimeSeconds;
                    _visualRig.HideAll();
                    float courierHp = ComputeCourierMaxHp(runTime);
                    float baseTankSpeed = _stats != null ? _stats.Get(StatType.MoveSpeed) : 5.4f;
                    float courierSpeed = Mathf.Clamp(baseTankSpeed * CourierSpeedRatio, 3.6f, 6.8f);
                    _visualRig.CourierTarget?.Activate(
                        _eventPos,
                        courierHp,
                        courierSpeed,
                        _playerTransform,
                        _enemyGrid,
                        _obstacleMask,
                        _cachedOnCourierKilled);
                    SpawnRingFlash(_eventPos, 0.8f, 6.5f, MidRunEventPalette.CourierGold, 0.48f);
                    TriggerAlert(MidRunEventAlertKind.CourierSpawn);
                    break;

                case MidRunEventType.OverloadTerminal:
                    _activePhase = MidRunEventPhase.OverloadWaiting;
                    _phaseTimer = TerminalWaitLifetimeSeconds;
                    _visualRig.ShowTerminal(_eventPos);
                    SpawnRingFlash(_eventPos, 1.0f, TerminalActivationRadius * 2.8f, MidRunEventPalette.OverloadOrange, 0.52f);
                    TriggerAlert(MidRunEventAlertKind.OverloadSpawn);
                    break;
            }

            _snapshot.RewardIsEpicPlus = runTime >= 180f;
            UpdateSnapshot(0f);
        }

        private float ComputeCourierMaxHp(float runTime)
        {
            float minutes = Mathf.Max(0f, runTime / 60f);
            float levelMult = 1.0f + _currentLevelIndex * 0.25f;
            float endlessMult = _isEndless ? 1.15f : 1.0f;
            return Mathf.Round((120f + 75f * minutes) * levelMult * endlessMult);
        }

        private void TickDropZone(float runTime, float dt)
        {
            _phaseTimer -= dt;
            if (_phaseTimer <= 0f)
            {
                PublishToast("toast_event_dropzone_expired", new Color(0.65f, 0.72f, 0.80f, 1f));
                CancelActiveEventInternal();
                return;
            }

            _playerInsideZone = IsPlayerWithinRadiusXZ(_eventPos, DropZoneRadius);
            if (_playerInsideZone)
            {
                _holdProgress += dt;
            }

            float prog01 = Mathf.Clamp01(_holdProgress / DropZoneHoldSeconds);
            _visualRig.UpdateDropZone(prog01, _playerInsideZone, _animTime);

            if (_holdProgress >= DropZoneHoldSeconds)
            {
                Vector3 rewardPos = _eventPos;
                bool isEpicPlus = runTime >= 180f;
                SpawnRingFlash(rewardPos, 1.0f, DropZoneRadius * 2.2f, MidRunEventPalette.DropZoneHold, 0.42f);
                SpawnExplosionFlash(rewardPos, 2.8f, MidRunEventPalette.DropZoneHold, 0.28f);
                _cameraRig?.AddTrauma(0.22f);
                GameBootstrapper.Instance?.Audio?.PlayExplosion();
                PublishToast("toast_event_dropzone_complete", MidRunEventPalette.DropZoneHold);
                CancelActiveEventInternal();
                OnDropZoneCompleted?.Invoke(rewardPos, isEpicPlus);
                return;
            }

            UpdateSnapshot(prog01);
        }

        private void TickLootCourier(float dt)
        {
            LootCourierTarget3D courier = _visualRig.CourierTarget;
            if (courier == null || !courier.IsTargetAlive)
            {
                CancelActiveEventInternal();
                return;
            }

            _phaseTimer -= dt;
            if (_phaseTimer <= 0f)
            {
                Vector3 warpPos = courier.TargetPosition;
                SpawnRingFlash(warpPos, 0.6f, 4.4f, MidRunEventPalette.CourierGold, 0.34f);
                PublishToast("toast_event_courier_escaped", new Color(0.85f, 0.76f, 0.46f, 1f));
                CancelActiveEventInternal();
                return;
            }

            courier.TickCourier(dt);
            if (!courier.IsTargetAlive)
            {
                // Died from Burn DoT inside TickCourier; callback already invoked
                return;
            }

            _visualRig.UpdateCourierVisual(dt, _animTime);
            _eventPos = courier.TargetPosition;
            UpdateSnapshot(courier.HpRatio01);
        }

        private void HandleCourierKilledInternal(Vector3 deathPos)
        {
            SpawnRingFlash(deathPos, 0.8f, 6.4f, MidRunEventPalette.CourierGold, 0.40f);
            SpawnExplosionFlash(deathPos, 3.0f, MidRunEventPalette.CourierGold, 0.30f);
            _cameraRig?.AddTrauma(0.28f);
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
            PublishToast("toast_event_courier_killed", MidRunEventPalette.CourierGold);
            CancelActiveEventInternal();
            OnLootCourierKilled?.Invoke(deathPos);
        }

        private void TickOverloadTerminal(float dt)
        {
            if (_activePhase == MidRunEventPhase.OverloadWaiting)
            {
                _phaseTimer -= dt;
                if (_phaseTimer <= 0f)
                {
                    PublishToast("toast_event_overload_expired", new Color(0.75f, 0.65f, 0.62f, 1f));
                    CancelActiveEventInternal();
                    return;
                }

                _playerInsideZone = IsPlayerWithinRadiusXZ(_eventPos, TerminalActivationRadius);
                if (_playerInsideZone)
                {
                    _holdProgress += dt;
                }

                float arm01 = Mathf.Clamp01(_holdProgress / TerminalArmSeconds);
                _visualRig.UpdateTerminal(false, arm01, _playerInsideZone, _animTime);

                if (_holdProgress >= TerminalArmSeconds)
                {
                    _activePhase = MidRunEventPhase.OverloadRunning;
                    _phaseTimer = TerminalOverloadDurationSeconds;
                    _holdProgress = 0f;
                    _waves?.SetEventOverloadModifiers(
                        TerminalOverloadSpawnRateMult,
                        TerminalOverloadExtraMaxEnemies,
                        TerminalOverloadEnemySpeedMult);
                    SpawnRingFlash(_eventPos, 0.9f, 8.5f, MidRunEventPalette.OverloadCritical, 0.42f);
                    _cameraRig?.AddTrauma(0.24f);
                    TriggerAlert(MidRunEventAlertKind.OverloadStarted);
                    UpdateSnapshot(1f);
                    return;
                }

                UpdateSnapshot(arm01);
                return;
            }

            // OverloadRunning: 25s survival challenge
            _phaseTimer -= dt;
            float rem01 = Mathf.Clamp01(_phaseTimer / TerminalOverloadDurationSeconds);
            _visualRig.UpdateTerminal(true, rem01, true, _animTime);

            if (_phaseTimer <= 0f)
            {
                Vector3 rewardPos = _eventPos;
                ExecuteFriendlyClearWave(rewardPos, TerminalClearWaveRadius);
                CancelActiveEventInternal();
                PublishToast("toast_event_overload_complete", MidRunEventPalette.OverloadOrange);
                OnOverloadCompleted?.Invoke(rewardPos);
                return;
            }

            UpdateSnapshot(rem01);
        }

        private void ExecuteFriendlyClearWave(Vector3 center, float radius)
        {
            if (_enemyGrid != null)
            {
                int count = _enemyGrid.QueryRadiusNonAlloc(center.x, center.z, radius, _clearWaveHitBuf);
                for (int i = 0; i < count; i++)
                {
                    ICombatTarget t = CombatTargetRegistry.Get(_clearWaveHitBuf[i]);
                    if (t != null && t.IsTargetAlive && t is HoverEnemyController3D enemy)
                    {
                        Vector3 push = enemy.TargetPosition - center;
                        push.y = 0f;
                        if (push.sqrMagnitude < 0.0001f) push = Vector3.forward;
                        enemy.ApplyKnockback(push, 3.5f);
                    }
                }
            }
            SpawnRingFlash(center, 1.0f, radius * 2.05f, MidRunEventPalette.OverloadOrange, 0.45f);
            SpawnExplosionFlash(center, 3.8f, MidRunEventPalette.OverloadOrange, 0.34f);
            _cameraRig?.AddTrauma(0.32f);
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
        }

        private Vector3 FindSafeSpawnPosition(float clearanceRadius)
        {
            Vector3 playerPos = _playerTransform != null ? _playerTransform.position : Vector3.zero;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float ang = UnityEngine.Random.value * (Mathf.PI * 2f);
                float dist = UnityEngine.Random.Range(12f, 20f);
                Vector3 cand = ClampWorldBounds(new Vector3(playerPos.x + Mathf.Cos(ang) * dist, 0f, playerPos.z + Mathf.Sin(ang) * dist));
                if (!IsBlockedByObstacle(cand, clearanceRadius))
                {
                    return cand;
                }
            }

            // Fallback: closer to player (6..9m) with push-out guarantee
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float ang = attempt * (Mathf.PI / 3f);
                float dist = UnityEngine.Random.Range(6f, 9f);
                Vector3 cand = ClampWorldBounds(new Vector3(playerPos.x + Mathf.Cos(ang) * dist, 0f, playerPos.z + Mathf.Sin(ang) * dist));
                if (!IsBlockedByObstacle(cand, clearanceRadius * 0.85f))
                {
                    return cand;
                }
            }

            Vector3 fallback = ClampWorldBounds(playerPos + new Vector3(6.5f, 0f, 0f));
            ObstacleCollisionHelper.PushOutOfObstacles(ref fallback, clearanceRadius, _obstacleMask);
            fallback.y = 0f;
            return fallback;
        }

        private bool IsBlockedByObstacle(Vector3 pos, float radius)
        {
            if (_obstacleMask == 0) return false;
            Vector3 probe = new Vector3(pos.x, 0.7f, pos.z);
            return Physics.OverlapSphereNonAlloc(probe, radius, _spawnOverlapBuf, _obstacleMask, QueryTriggerInteraction.Ignore) > 0;
        }

        private bool IsPlayerWithinRadiusXZ(Vector3 center, float radius)
        {
            if (_playerTransform == null) return false;
            Vector3 p = _playerTransform.position;
            float dx = p.x - center.x;
            float dz = p.z - center.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        private static Vector3 ClampWorldBounds(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, -MaxWorldCoord, MaxWorldCoord);
            pos.z = Mathf.Clamp(pos.z, -MaxWorldCoord, MaxWorldCoord);
            pos.y = 0f;
            return pos;
        }

        private void CancelActiveEventInternal()
        {
            _waves?.ResetEventOverloadModifiers();
            _visualRig.HideAll();
            _activeType = MidRunEventType.None;
            _activePhase = MidRunEventPhase.Inactive;
            _phaseTimer = 0f;
            _holdProgress = 0f;
            _playerInsideZone = false;
            ClearSnapshot();
        }

        private void TriggerAlert(MidRunEventAlertKind kind)
        {
            _lastAlertKind = kind;
            _alertSequence++;
        }

        private void UpdateSnapshot(float progress01)
        {
            _snapshot.IsActive = true;
            _snapshot.EventType = _activeType;
            _snapshot.Phase = _activePhase;
            _snapshot.WorldPosition = _eventPos;
            _snapshot.PlayerInsideZone = _playerInsideZone;
            _snapshot.Progress01 = Mathf.Clamp01(progress01);
            _snapshot.PercentInt = Mathf.Clamp(Mathf.RoundToInt(_snapshot.Progress01 * 100f), 0, 100);
            _snapshot.RemainingSecondsInt = Mathf.Max(0, Mathf.CeilToInt(_phaseTimer));
            _snapshot.AccentColor = MidRunEventPalette.GetAccent(_activeType, _activePhase, _playerInsideZone);
            _snapshot.AlertSequence = _alertSequence;
            _snapshot.AlertKind = _lastAlertKind;
            _snapshot.RewardIsHighTierShards = _isEndless || _currentLevelIndex >= 2;
            _snapshot.RewardDronesUnlocked = _dronesUnlocked;
            _snapshot.RewardIsStockTank = _isStockTankChallenge;
            _snapshot.RewardNoRepairs = _isNoRepairsChallenge;
        }

        private void ClearSnapshot()
        {
            _snapshot.IsActive = false;
            _snapshot.EventType = MidRunEventType.None;
            _snapshot.Phase = MidRunEventPhase.Inactive;
            _snapshot.PlayerInsideZone = false;
            _snapshot.Progress01 = 0f;
            _snapshot.PercentInt = 0;
            _snapshot.RemainingSecondsInt = 0;
            _snapshot.AlertKind = MidRunEventAlertKind.None;
            _snapshot.RewardIsEpicPlus = false;
        }

        private void SpawnRingFlash(Vector3 pos, float startDiam, float endDiam, Color col, float dur)
        {
            if (_pools == null || _shockwavePrefab == null) return;
            ShockwaveRingVfx3D ring = _pools.Get<ShockwaveRingVfx3D>(_shockwavePrefab, new Vector3(pos.x, 0.14f, pos.z), Quaternion.Euler(90f, 0f, 0f));
            if (ring != null) ring.Play(_pools, startDiam, endDiam, col, dur);
        }

        private void SpawnExplosionFlash(Vector3 pos, float radius, Color col, float dur)
        {
            if (_pools == null || _explosionPrefab == null) return;
            Explosion3D fx = _pools.Get<Explosion3D>(_explosionPrefab, new Vector3(pos.x, 0.45f, pos.z), Quaternion.identity);
            if (fx != null) fx.Play(_pools, radius, col, dur);
        }

        private static void PublishToast(string locKey, Color accent)
        {
            EventBus.Publish(new ToastEvent
            {
                Message = LocalizationService.T(locKey),
                AccentColor = accent
            });
        }

        private void OnDestroy()
        {
            DeactivateAndCleanup();
            _visualRig.Dispose();
        }
    }
}
