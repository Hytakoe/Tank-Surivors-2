using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Data;
using Game.Enemies.Bosses;
using Game.Tank;
using Game.World;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// Управляет спавном волн врагов (20-минутная операция + мини-боссы 6:30 / 13:00 + Финальный босс 20:00,
    /// а также режим Бесконечного боя) и обновлением орды без аллокаций.
    /// </summary>
    public sealed class WaveDirector
    {
        private readonly List<HoverEnemyController3D> _activeEnemies = new List<HoverEnemyController3D>(128);
        private readonly List<HoverEnemyController3D> _dyingEnemies = new List<HoverEnemyController3D>(64);
        private readonly List<EnemyArchetypeData> _eligibleCache = new List<EnemyArchetypeData>(16);
        private readonly List<WaveEnemyEntry> _phaseEligibleCache = new List<WaveEnemyEntry>(16);
        private readonly List<bool> _miniBossSpawnedFlags = new List<bool>(8);
        private readonly List<BossInfo> _activeBosses = new List<BossInfo>(4);

        private PoolService _pools;
        private SpatialHashGridXZ _grid;
        private PlayerTankController3D _player;
        private TankMovement3D _playerMovement;
        private TopDownCameraRig3D _cameraRig;
        private LevelConfigData _level;
        private bool _isEndless;

        private GameObject _enemyShotPrefab;
        private GameObject _explosionPrefab;
        private GameObject _telegraphPrefab;
        private GameObject _railBeamPrefab;
        private GameObject _minePrefab;
        private GameObject _shockwaveRingPrefab;
        private GameObject _enemyDebrisPrefab;
        private EnemyCombatPrefabs _combatPrefabs;

        private System.Action<HoverEnemyController3D, EnemyArchetypeData, Vector3> _cachedOnEnemyKilled;
        private System.Action<Vector3, Vector3, float, float> _cachedOnEnemyShot;
        private System.Action<Vector3, float, int, bool> _cachedOnSpawnDeathBurst;

        private float _spawnTimer;
        private float _endlessBossCooldownTimer;
        private int _endlessBossCycleIndex;
        private float _waveBreatherTimer;
        private bool _miniBoss1Spawned;
        private bool _miniBoss2Spawned;
        private bool _finalBossSpawned;
        private int _lastEndlessBossStep;
        private int _lastPublishedSecond = -1;
        private int _obstacleMask;
        private int _nextBossTrackerId = 1;
        private int _stateVersion;

        private const int WebGLHardEnemyCap = 45;

        // Модификаторы активного испытания (чисто сбрасываются вне испытания)
        private float _challengeEnemyHpMult = 1f;
        private float _challengeEnemyDamageMult = 1f;
        private float _challengeEnemySpeedMult = 1f;
        private float _challengeEnemyAttackRateMult = 1f;
        private float _challengeBossTimerMult = 1f;

        // Модификаторы Уровня угрозы I-III (применяются только в рантайме, ScriptableObject не мутируются)
        private float _threatEnemyHpMult = 1f;
        private float _threatEnemyDamageMult = 1f;
        private float _threatEnemySpeedMult = 1f;

        // Временные модификаторы динамического события (Терминал перегрузки)
        private float _eventSpawnRateMult = 1f;
        private int _eventExtraMaxConcurrent;
        private float _eventEnemySpeedMult = 1f;

        public void SetThreatModifiers(float enemyHpMult, float enemyDamageMult, float enemySpeedMult)
        {
            _threatEnemyHpMult = Mathf.Max(0.1f, enemyHpMult);
            _threatEnemyDamageMult = Mathf.Max(0.1f, enemyDamageMult);
            _threatEnemySpeedMult = Mathf.Max(0.1f, enemySpeedMult);
        }

        public void ResetThreatModifiers()
        {
            _threatEnemyHpMult = 1f;
            _threatEnemyDamageMult = 1f;
            _threatEnemySpeedMult = 1f;
        }

        public void SetEventOverloadModifiers(float spawnRateMult, int extraMaxConcurrent, float enemySpeedMult)
        {
            _eventSpawnRateMult = Mathf.Clamp(spawnRateMult, 0.5f, 3.0f);
            _eventExtraMaxConcurrent = Mathf.Clamp(extraMaxConcurrent, 0, 20);
            _eventEnemySpeedMult = Mathf.Clamp(enemySpeedMult, 0.5f, 2.0f);
        }

        public void ResetEventOverloadModifiers()
        {
            _eventSpawnRateMult = 1f;
            _eventExtraMaxConcurrent = 0;
            _eventEnemySpeedMult = 1f;
        }

        public void SetChallengeModifiers(
            float enemyHpMult,
            float enemyDamageMult,
            float enemySpeedMult,
            float enemyAttackRateMult,
            float bossTimerMult)
        {
            _challengeEnemyHpMult = Mathf.Max(0.1f, enemyHpMult);
            _challengeEnemyDamageMult = Mathf.Max(0.1f, enemyDamageMult);
            _challengeEnemySpeedMult = Mathf.Max(0.1f, enemySpeedMult);
            _challengeEnemyAttackRateMult = Mathf.Max(0.1f, enemyAttackRateMult);
            _challengeBossTimerMult = Mathf.Clamp(bossTimerMult, 0.25f, 3f);
        }

        public void ResetChallengeModifiers()
        {
            _challengeEnemyHpMult = 1f;
            _challengeEnemyDamageMult = 1f;
            _challengeEnemySpeedMult = 1f;
            _challengeEnemyAttackRateMult = 1f;
            _challengeBossTimerMult = 1f;
        }

        public BossController3D ActiveBoss { get; private set; }
        public bool IsAnyBossActive => ActiveBoss != null && (ActiveBoss.IsTargetAlive || ActiveBoss.IsDying);
        public int ActiveEnemyCount => _activeEnemies.Count;
        public bool IsEndlessMode => _isEndless;
        public IReadOnlyList<BossInfo> ActiveBosses => _activeBosses;

        public event System.Action<HoverEnemyController3D, EnemyArchetypeData, Vector3> OnEnemyKilled;
        public event System.Action<Vector3, Vector3, float, float> OnEnemyProjectileRequested;
        public event System.Action<BossEncounterData> OnFinalBossTriggered;
        public event System.Action<BossEncounterData> OnEndlessBossTriggered;
        public event System.Action<BossEncounterData, Vector3> OnFinalBossDefeated;
        public event System.Action<BossEncounterData> OnFinalBossTimedOut;
        public event System.Action<BossInfo> OnBossSpawned;
        public event System.Action<BossInfo> OnBossUpdated;
        public event System.Action<BossInfo> OnBossDespawned;

        public void Init(
            PoolService pools,
            SpatialHashGridXZ grid,
            PlayerTankController3D player,
            TankMovement3D playerMovement,
            GameObject enemyShotPrefab,
            GameObject explosionPrefab,
            GameObject telegraphPrefab,
            GameObject railBeamPrefab,
            GameObject shockwaveRingPrefab = null,
            GameObject enemyDebrisPrefab = null,
            TopDownCameraRig3D cameraRig = null,
            int obstacleMask = 0,
            GameObject minePrefab = null)
        {
            _pools = pools;
            _grid = grid;
            _player = player;
            _playerMovement = playerMovement;
            _enemyShotPrefab = enemyShotPrefab;
            _explosionPrefab = explosionPrefab;
            _telegraphPrefab = telegraphPrefab;
            _railBeamPrefab = railBeamPrefab;
            _minePrefab = minePrefab;
            _shockwaveRingPrefab = shockwaveRingPrefab;
            _enemyDebrisPrefab = enemyDebrisPrefab;
            _cameraRig = cameraRig;
            _obstacleMask = obstacleMask;

            _combatPrefabs = new EnemyCombatPrefabs
            {
                enemyShotPrefab = enemyShotPrefab,
                explosionPrefab = explosionPrefab,
                telegraphPrefab = telegraphPrefab,
                railBeamPrefab = railBeamPrefab,
                minePrefab = minePrefab
            };

            _cachedOnEnemyKilled = HandleEnemyKilledInternal;
            _cachedOnEnemyShot = HandleEnemyShotInternal;
            _cachedOnSpawnDeathBurst = SpawnDeathBurst;
        }

        public void BeginLevel(LevelConfigData level, bool endless)
        {
            ResetEventOverloadModifiers();
            ClearAllEnemies();
            _level = level;
            _isEndless = endless;
            _spawnTimer = 0.6f;
            _endlessBossCooldownTimer = (endless && level != null && level.waveConfig != null)
                ? Mathf.Max(30f, level.waveConfig.endlessBossIntervalSeconds)
                : 180f;
            _endlessBossCycleIndex = 0;
            _waveBreatherTimer = 0f;
            _miniBoss1Spawned = false;
            _miniBoss2Spawned = false;
            _finalBossSpawned = false;
            _lastEndlessBossStep = 0;
            _lastPublishedSecond = -1;
            _nextBossTrackerId = 1;

            _miniBossSpawnedFlags.Clear();
            if (level != null && level.waveConfig != null && level.waveConfig.miniBossTimings != null)
            {
                for (int i = 0; i < level.waveConfig.miniBossTimings.Length; i++)
                {
                    _miniBossSpawnedFlags.Add(false);
                }
            }

            if (level != null && level.biome != null)
            {
                PrewarmEnemies(level);
            }
        }

        public void ClearAllEnemies()
        {
            _stateVersion++;

            for (int i = _activeEnemies.Count - 1; i >= 0; i--)
            {
                if (i >= _activeEnemies.Count) continue;
                if (_activeEnemies[i] != null) _activeEnemies[i].ForceReleaseToPool();
            }
            _activeEnemies.Clear();

            for (int i = _dyingEnemies.Count - 1; i >= 0; i--)
            {
                if (i >= _dyingEnemies.Count) continue;
                if (_dyingEnemies[i] != null) _dyingEnemies[i].ForceReleaseToPool();
            }
            _dyingEnemies.Clear();

            if (ActiveBoss != null)
            {
                BossController3D bossToDeactivate = ActiveBoss;
                ActiveBoss = null;
                bossToDeactivate.DeactivateBossOnly();
            }

            for (int i = _activeBosses.Count - 1; i >= 0; i--)
            {
                if (i >= _activeBosses.Count) continue;
                BossInfo info = _activeBosses[i];
                OnBossDespawned?.Invoke(info);
                EventBus.Publish(new BossDespawnedEvent { Boss = info, WasDefeated = false });
            }
            _activeBosses.Clear();
        }

        public void ResetAllBossesAndTimers()
        {
            ResetEventOverloadModifiers();
            _level = null;
            _spawnTimer = 0f;
            _endlessBossCooldownTimer = 0f;
            _endlessBossCycleIndex = 0;
            _waveBreatherTimer = 0f;
            _miniBoss1Spawned = false;
            _miniBoss2Spawned = false;
            _finalBossSpawned = false;
            _lastEndlessBossStep = 0;
            _lastPublishedSecond = -1;
            _miniBossSpawnedFlags.Clear();
            ClearAllEnemies();
        }

        public void PopulateGrid()
        {
            if (_level == null || _player == null || _player.IsDead) return;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                if (_activeEnemies[i] != null && _activeEnemies[i].IsTargetAlive)
                {
                    _activeEnemies[i].RegisterInGrid();
                }
            }

            if (ActiveBoss != null && ActiveBoss.IsTargetAlive)
            {
                ActiveBoss.RegisterInGrid();
            }
        }

        public void TickDirector(float runTime, float dt)
        {
            if (_level == null || _player == null || _player.IsDead) return;

            int runVersion = _stateVersion;

            int secInt = Mathf.FloorToInt(runTime);
            float opDuration = _level.GetOperationDurationSeconds();
            if (secInt != _lastPublishedSecond)
            {
                _lastPublishedSecond = secInt;
                EventBus.Publish(new RunTimerSecondEvent
                {
                    Minutes = secInt / 60,
                    Seconds = secInt % 60,
                    TotalSeconds = runTime,
                    OperationDuration = _isEndless ? -1f : opDuration
                });
            }

            // 1. Обновление активных врагов, анимаций смерти и босса
            for (int i = _activeEnemies.Count - 1; i >= 0; i--)
            {
                if (_stateVersion != runVersion || _level == null || _player == null || _player.IsDead) return;
                if (i >= _activeEnemies.Count) continue;

                HoverEnemyController3D e = _activeEnemies[i];
                if (e == null || !e.IsTargetAlive)
                {
                    _activeEnemies.RemoveAt(i);
                    continue;
                }
                e.TickEnemy(dt);
                if (_stateVersion != runVersion || _level == null || _player == null || _player.IsDead) return;
            }

            for (int i = _dyingEnemies.Count - 1; i >= 0; i--)
            {
                if (_stateVersion != runVersion || _level == null || _player == null || _player.IsDead) return;
                if (i >= _dyingEnemies.Count) continue;

                HoverEnemyController3D dying = _dyingEnemies[i];
                if (dying == null || !dying.TickDeathAnimation(dt))
                {
                    if (_stateVersion != runVersion) return;
                    if (i < _dyingEnemies.Count && ReferenceEquals(_dyingEnemies[i], dying))
                    {
                        _dyingEnemies.RemoveAt(i);
                    }
                    else
                    {
                        _dyingEnemies.Remove(dying);
                    }
                }
            }

            if (_stateVersion != runVersion || _level == null || _player == null || _player.IsDead) return;

            if (ActiveBoss != null && (ActiveBoss.IsTargetAlive || ActiveBoss.IsDying))
            {
                ActiveBoss.TickBoss(dt);
                if (_stateVersion != runVersion || _level == null || _player == null || _player.IsDead) return;
            }

            UpdateActiveBossesTracker();
            if (_stateVersion != runVersion || _level == null || _player == null || _player.IsDead) return;

            LevelWaveConfig cfg = _level.waveConfig;
            float scalingPerMin = cfg != null ? cfg.enemyScalingPerMinute : _level.enemyScalingPerMinute;

            // 2. Мини-боссы
            if (!_isEndless)
            {
                if (cfg != null && cfg.miniBossTimings != null && cfg.miniBossTimings.Length > 0)
                {
                    for (int i = 0; i < cfg.miniBossTimings.Length; i++)
                    {
                        if (i >= _miniBossSpawnedFlags.Count || _miniBossSpawnedFlags[i]) continue;
                        MiniBossSpawnTiming mb = cfg.miniBossTimings[i];
                        if (runTime >= mb.triggerSeconds)
                        {
                            _miniBossSpawnedFlags[i] = true;
                            EnemyArchetypeData mbArch = mb.miniBossArchetype != null ? mb.miniBossArchetype : _level.miniBossArchetype;
                            if (mbArch != null)
                            {
                                float minFactor = runTime / 60f;
                                float hpMult = Mathf.Max(0.1f, mb.hpMultiplier) * (1f + minFactor * scalingPerMin);
                                float dmgMult = Mathf.Max(0.1f, mb.damageMultiplier) * (1f + minFactor * scalingPerMin * 0.75f);
                                float spdMult = Mathf.Max(0.1f, mb.speedMultiplier);
                                SpawnSingleEnemy(mbArch, hpMult, dmgMult, spdMult);
                                if (mb.showToastWarning)
                                {
                                    EventBus.Publish(new ToastEvent
                                    {
                                        Message = LocalizationService.T("toast_miniboss_incoming"),
                                        AccentColor = new Color(1f, 0.65f, 0.15f)
                                    });
                                }
                            }
                        }
                    }
                }
                else if (_level.miniBossArchetype != null)
                {
                    if (!_miniBoss1Spawned && runTime >= _level.firstMiniBossSeconds)
                    {
                        _miniBoss1Spawned = true;
                        SpawnSingleEnemy(_level.miniBossArchetype, 1f + runTime / 60f * scalingPerMin, 1.15f);
                    }
                    if (!_miniBoss2Spawned && runTime >= _level.secondMiniBossSeconds)
                    {
                        _miniBoss2Spawned = true;
                        SpawnSingleEnemy(_level.miniBossArchetype, 1.5f + runTime / 60f * scalingPerMin, 1.35f);
                    }
                }
            }
            else if (cfg != null && cfg.endlessBossCycle != null && cfg.endlessBossCycle.Length > 0)
            {
                // Циклические боссы бесконечного режима: не спавним второго, пока предыдущий жив
                bool bossActive = ActiveBoss != null && (ActiveBoss.IsTargetAlive || ActiveBoss.IsDying);
                if (!bossActive)
                {
                    _endlessBossCooldownTimer -= dt;
                    if (_endlessBossCooldownTimer <= 0f)
                    {
                        BossEncounterData nextBoss = GetNextEndlessBoss(cfg);
                        if (nextBoss != null)
                        {
                            float bossInterval = Mathf.Max(30f, cfg.endlessBossIntervalSeconds);
                            _endlessBossCooldownTimer = bossInterval;
                            GetEndlessScalingMultipliers(cfg, runTime, scalingPerMin, out float bossHpScale, out float bossDmgScale, out _, out _);
                            SpawnFinalBoss(nextBoss, bossHpScale, bossDmgScale, true);
                            if (GameBootstrapper.Instance != null && GameBootstrapper.Instance.CurrentState != AppState.Playing) return;
                        }
                        else
                        {
                            _endlessBossCooldownTimer = Mathf.Max(30f, cfg.endlessBossIntervalSeconds);
                        }
                    }
                }
            }
            else if (_level.miniBossArchetype != null)
            {
                float interval = cfg != null ? Mathf.Max(30f, cfg.endlessMiniBossIntervalSeconds) : 240f;
                int step = Mathf.FloorToInt(runTime / interval);
                if (step >= 1 && step != _lastEndlessBossStep)
                {
                    _lastEndlessBossStep = step;
                    float min = runTime / 60f;
                    SpawnSingleEnemy(_level.miniBossArchetype, 1f + min * scalingPerMin * 1.3f, 1.2f + min * 0.05f);
                }
            }

            // 3. Финальный Босс
            BossEncounterData finalBossData = cfg != null && cfg.finalBoss != null ? cfg.finalBoss : _level.finalBoss;
            float bossTriggerTime = cfg != null ? cfg.GetFinalBossTriggerSeconds() : _level.operationDurationSeconds;
            if (!_isEndless && !_finalBossSpawned && runTime >= bossTriggerTime && finalBossData != null)
            {
                _finalBossSpawned = true;
                SpawnFinalBoss(finalBossData);
                if (GameBootstrapper.Instance != null && GameBootstrapper.Instance.CurrentState != AppState.Playing) return;
            }

            // 4. Регулярные волны (с учётом передышки после убийства циклического босса в бесконечном режиме)
            if (_waveBreatherTimer > 0f)
            {
                _waveBreatherTimer = Mathf.Max(0f, _waveBreatherTimer - dt);
                return;
            }

            if (cfg != null && cfg.phases != null && cfg.phases.Length > 0)
            {
                WavePhaseEntry phase = ResolvePhase(cfg, runTime);
                int maxConcurrent = Mathf.Max(1, phase.maxConcurrentEnemies);
                float spawnInterval = Mathf.Max(0.15f, phase.spawnInterval);
                float endlessHpMult = 1f;
                float endlessDmgMult = 1f;

                if (_isEndless)
                {
                    maxConcurrent = Mathf.Min(maxConcurrent, Mathf.Max(1, cfg.endlessMaxConcurrentEnemies));
                    GetEndlessScalingMultipliers(cfg, runTime, scalingPerMin, out endlessHpMult, out endlessDmgMult, out float extraMin, out bool inPostPhase);
                    if (inPostPhase)
                    {
                        float decayedInterval = phase.spawnInterval - extraMin * cfg.endlessSpawnIntervalDecayPerMinute;
                        spawnInterval = Mathf.Max(Mathf.Max(0.15f, cfg.endlessMinSpawnInterval), decayedInterval);
                    }
                }

                if (_eventExtraMaxConcurrent > 0)
                {
                    maxConcurrent = maxConcurrent + _eventExtraMaxConcurrent;
                }
                maxConcurrent = Mathf.Min(WebGLHardEnemyCap, maxConcurrent);
                if (_eventSpawnRateMult > 1.001f)
                {
                    spawnInterval = Mathf.Max(0.15f, spawnInterval / _eventSpawnRateMult);
                }

                if (_activeEnemies.Count < maxConcurrent)
                {
                    _spawnTimer -= dt;
                    if (_spawnTimer <= 0f)
                    {
                        _spawnTimer = spawnInterval;
                        int batch = Mathf.Clamp(phase.spawnBatchCount, 1, maxConcurrent - _activeEnemies.Count);
                        for (int b = 0; b < batch; b++)
                        {
                            if (_isEndless)
                            {
                                SpawnFromPhaseWithMultipliers(phase, endlessHpMult, endlessDmgMult);
                            }
                            else
                            {
                                SpawnFromPhase(phase, runTime, scalingPerMin);
                            }
                        }
                    }
                }
            }
            else
            {
                WaveScheduleEntry wave = ResolveWave(runTime);
                int maxConcurrent = _eventExtraMaxConcurrent > 0
                    ? wave.maxConcurrent + _eventExtraMaxConcurrent
                    : wave.maxConcurrent;
                maxConcurrent = Mathf.Min(WebGLHardEnemyCap, Mathf.Max(1, maxConcurrent));
                float spawnInterval = Mathf.Max(0.25f, wave.spawnInterval);
                if (_eventSpawnRateMult > 1.001f)
                {
                    spawnInterval = Mathf.Max(0.15f, spawnInterval / _eventSpawnRateMult);
                }
                if (_activeEnemies.Count < maxConcurrent)
                {
                    _spawnTimer -= dt;
                    if (_spawnTimer <= 0f)
                    {
                        _spawnTimer = spawnInterval;
                        SpawnFromWave(wave, runTime);
                    }
                }
            }
        }

        private void SpawnFromPhase(WavePhaseEntry phase, float runTime, float scalingPerMin)
        {
            float minFactor = runTime / 60f;
            float hpScale = 1f + minFactor * scalingPerMin;
            float dmgScale = 1f + minFactor * scalingPerMin * 0.85f;
            SpawnFromPhaseWithMultipliers(phase, hpScale, dmgScale);
        }

        private void SpawnFromPhaseWithMultipliers(WavePhaseEntry phase, float hpScale, float dmgScale)
        {
            if (phase.enemies == null || phase.enemies.Length == 0) return;

            _phaseEligibleCache.Clear();
            float totalWeight = 0f;
            for (int i = 0; i < phase.enemies.Length; i++)
            {
                WaveEnemyEntry entry = phase.enemies[i];
                if (entry.enemy == null || entry.enemy.isMiniBoss) continue;
                _phaseEligibleCache.Add(entry);
                totalWeight += Mathf.Max(0.1f, entry.weight);
            }

            if (_phaseEligibleCache.Count == 0) return;

            float pick = Random.value * totalWeight;
            EnemyArchetypeData chosen = _phaseEligibleCache[0].enemy;
            for (int i = 0; i < _phaseEligibleCache.Count; i++)
            {
                pick -= Mathf.Max(0.1f, _phaseEligibleCache[i].weight);
                if (pick <= 0f)
                {
                    chosen = _phaseEligibleCache[i].enemy;
                    break;
                }
            }

            float hpMult = Mathf.Max(0.1f, phase.hpMultiplier) * hpScale;
            float dmgMult = Mathf.Max(0.1f, phase.damageMultiplier) * dmgScale;
            float spdMult = Mathf.Max(0.1f, phase.speedMultiplier) * _eventEnemySpeedMult;
            SpawnSingleEnemy(chosen, hpMult, dmgMult, spdMult);
        }

        private static void GetEndlessScalingMultipliers(
            LevelWaveConfig cfg,
            float runTime,
            float baseScalingPerMin,
            out float hpScale,
            out float dmgScale,
            out float extraMinutes,
            out bool inPostPhase)
        {
            if (cfg == null || cfg.phases == null || cfg.phases.Length == 0)
            {
                float min = Mathf.Max(0f, runTime / 60f);
                hpScale = 1f + min * (cfg != null ? cfg.endlessHpScalingPerMinute : 0.11f);
                dmgScale = 1f + min * (cfg != null ? cfg.endlessDamageScalingPerMinute : 0.14f);
                extraMinutes = min;
                inPostPhase = true;
                return;
            }

            float lastPhaseStart = cfg.phases[cfg.phases.Length - 1].startSeconds;
            if (runTime <= lastPhaseStart)
            {
                float min = Mathf.Max(0f, runTime / 60f);
                hpScale = 1f + min * baseScalingPerMin;
                dmgScale = 1f + min * baseScalingPerMin * 0.85f;
                extraMinutes = 0f;
                inPostPhase = false;
                return;
            }

            float baseMinutes = Mathf.Max(0f, lastPhaseStart / 60f);
            extraMinutes = (runTime - lastPhaseStart) / 60f;
            float baseHp = 1f + baseMinutes * baseScalingPerMin;
            float baseDmg = 1f + baseMinutes * baseScalingPerMin * 0.85f;
            hpScale = baseHp * (1f + extraMinutes * cfg.endlessHpScalingPerMinute);
            dmgScale = baseDmg * (1f + extraMinutes * cfg.endlessDamageScalingPerMinute);
            inPostPhase = true;
        }

        private BossEncounterData GetNextEndlessBoss(LevelWaveConfig cfg)
        {
            if (cfg == null || cfg.endlessBossCycle == null || cfg.endlessBossCycle.Length == 0) return null;
            int len = cfg.endlessBossCycle.Length;
            for (int attempt = 0; attempt < len; attempt++)
            {
                int idx = (_endlessBossCycleIndex + attempt) % len;
                BossEncounterData candidate = cfg.endlessBossCycle[idx];
                if (candidate != null && candidate.bossPrefab3D != null)
                {
                    _endlessBossCycleIndex = (idx + 1) % len;
                    return candidate;
                }
            }
            return null;
        }

        private void SpawnFromWave(WaveScheduleEntry wave, float runTime)
        {
            if (wave.allowedEnemies == null || wave.allowedEnemies.Length == 0) return;

            _eligibleCache.Clear();
            float totalWeight = 0f;
            for (int i = 0; i < wave.allowedEnemies.Length; i++)
            {
                EnemyArchetypeData a = wave.allowedEnemies[i];
                if (a == null || a.isMiniBoss || runTime < a.startTimeSeconds) continue;
                _eligibleCache.Add(a);
                totalWeight += Mathf.Max(0.1f, a.spawnWeight);
            }

            if (_eligibleCache.Count == 0) return;

            float pick = Random.value * totalWeight;
            EnemyArchetypeData chosen = _eligibleCache[0];
            for (int i = 0; i < _eligibleCache.Count; i++)
            {
                pick -= Mathf.Max(0.1f, _eligibleCache[i].spawnWeight);
                if (pick <= 0f)
                {
                    chosen = _eligibleCache[i];
                    break;
                }
            }

            float minFactor = runTime / 60f;
            float hpMult = wave.enemyHpMultiplier * (1f + minFactor * _level.enemyScalingPerMinute);
            float dmgMult = wave.enemyDamageMultiplier * (1f + minFactor * _level.enemyScalingPerMinute * 0.85f);
            SpawnSingleEnemy(chosen, hpMult, dmgMult, _eventEnemySpeedMult);
        }

        public void SpawnSingleEnemy(EnemyArchetypeData archetype, float hpMult, float dmgMult, float speedMult = 1f)
        {
            if (archetype == null || archetype.prefab3D == null || _pools == null || _player == null) return;

            float ang = Random.value * Mathf.PI * 2f;
            float radius = Random.Range(24f, 32f);
            Vector3 pos = _player.transform.position + new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
            ObstacleCollisionHelper.PushOutOfObstacles(ref pos, archetype.hitRadius * 0.85f, _obstacleMask);
            pos.y = archetype.hoverMinY;

            GameObject go = _pools.Get(archetype.prefab3D, pos, Quaternion.identity);
            var ctrl = go.GetComponent<HoverEnemyController3D>();
            if (ctrl == null) ctrl = go.AddComponent<HoverEnemyController3D>();

            ctrl.Activate(
                _pools,
                _grid,
                _player,
                archetype,
                hpMult * _challengeEnemyHpMult * _threatEnemyHpMult,
                dmgMult * _challengeEnemyDamageMult * _threatEnemyDamageMult,
                _cachedOnEnemyKilled,
                _cachedOnEnemyShot,
                _cachedOnSpawnDeathBurst,
                _obstacleMask,
                speedMult * _challengeEnemySpeedMult * _threatEnemySpeedMult,
                _combatPrefabs,
                _challengeEnemyAttackRateMult);

            _activeEnemies.Add(ctrl);

            if (archetype.isMiniBoss)
            {
                int trackerId = _nextBossTrackerId++;
                ctrl.BossTrackerId = trackerId;
                string title = archetype.displayName.Get();
                BossInfo info = new BossInfo
                {
                    BossId = trackerId,
                    Hp = ctrl.Hp,
                    MaxHp = ctrl.MaxHp,
                    RemainingTime = 0f,
                    TotalTime = 0f,
                    BossName = title,
                    LocalizationKey = !string.IsNullOrEmpty(archetype.enemyId) ? archetype.enemyId : title,
                    IsFinalBoss = false,
                    IsEnraged = false
                };
                _activeBosses.Add(info);
                OnBossSpawned?.Invoke(info);
                EventBus.Publish(new BossSpawnedEvent { Boss = info });
            }
        }

        private void SpawnFinalBoss(BossEncounterData bossData, float hpMultiplier = 1f, float damageMultiplier = 1f, bool isEndlessCyclicBoss = false)
        {
            if (bossData == null || bossData.bossPrefab3D == null || _pools == null || _player == null) return;

            Vector3 spawnPos = _player.transform.position + new Vector3(0f, bossData.hoverMinY, 22f);
            ObstacleCollisionHelper.PushOutOfObstacles(ref spawnPos, bossData.hitRadius * 0.85f, _obstacleMask);
            spawnPos.y = bossData.hoverMinY;
            GameObject go = _pools.Get(bossData.bossPrefab3D, spawnPos, Quaternion.identity);
            var boss = go.GetComponent<BossController3D>();
            if (boss == null) boss = go.AddComponent<BossController3D>();

            boss.Activate(
                _pools,
                _grid,
                _player,
                _playerMovement,
                bossData,
                _enemyShotPrefab,
                _explosionPrefab,
                _telegraphPrefab,
                _railBeamPrefab,
                (data, pos) =>
                {
                    if (boss != null)
                    {
                        DespawnTrackedBoss(boss.BossTrackerId, true);
                    }
                    ActiveBoss = null;
                    if (isEndlessCyclicBoss && _level != null && _level.waveConfig != null)
                    {
                        _endlessBossCooldownTimer = Mathf.Max(30f, _level.waveConfig.endlessBossIntervalSeconds);
                        _waveBreatherTimer = Mathf.Max(0f, _level.waveConfig.endlessBossBreatherSeconds);
                    }
                    OnFinalBossDefeated?.Invoke(data, pos);
                },
                count =>
                {
                    if (_level == null) return;
                    if (_level.waveConfig != null && _level.waveConfig.phases != null && _level.waveConfig.phases.Length > 0)
                    {
                        var phase = ResolvePhase(_level.waveConfig, _level.waveConfig.GetFinalBossTriggerSeconds());
                        if (phase.enemies != null && phase.enemies.Length > 0)
                        {
                            for (int i = 0; i < count; i++)
                            {
                                var e = phase.enemies[i % phase.enemies.Length].enemy;
                                if (e != null) SpawnSingleEnemy(e, 1.5f, 1.2f, 1.1f);
                            }
                            return;
                        }
                    }
                    if (_level.waves == null || _level.waves.Length == 0) return;
                    var list = _level.waves[0].allowedEnemies;
                    if (list == null || list.Length == 0) return;
                    for (int i = 0; i < count; i++)
                    {
                        SpawnSingleEnemy(list[i % list.Length], 1.5f, 1.2f);
                    }
                },
                _cachedOnSpawnDeathBurst,
                _obstacleMask,
                data =>
                {
                    if (isEndlessCyclicBoss && _level != null && _level.waveConfig != null)
                    {
                        if (boss != null)
                        {
                            DespawnTrackedBoss(boss.BossTrackerId, false);
                        }
                        ActiveBoss = null;
                        _endlessBossCooldownTimer = Mathf.Max(30f, _level.waveConfig.endlessBossIntervalSeconds);
                        return;
                    }
                    // Не очищаем ActiveBoss и трекер до ответа игрока на BossOvertimeOffer:
                    // при принятии RV таймер босса продлится на +30с, а при отказе/повторном таймауте
                    // FinalizeBossTimeoutDefeat() вызовет ResetAllBossesAndTimers() и корректно уберёт босса.
                    OnFinalBossTimedOut?.Invoke(data);
                },
                _shockwaveRingPrefab,
                SpawnKamikazeMinionsForBoss,
                SpawnHoverSkiffMinionsForBoss,
                hpMultiplier * _challengeEnemyHpMult * _threatEnemyHpMult,
                damageMultiplier * _challengeEnemyDamageMult * _threatEnemyDamageMult,
                isEndlessCyclicBoss,
                _challengeEnemySpeedMult * _threatEnemySpeedMult,
                _challengeEnemyAttackRateMult,
                _challengeBossTimerMult);

            ActiveBoss = boss;
            int trackerId = _nextBossTrackerId++;
            boss.BossTrackerId = trackerId;
            string bossTitle = bossData.bossTitle.Get();
            BossInfo finalInfo = new BossInfo
            {
                BossId = trackerId,
                Hp = boss.Hp,
                MaxHp = boss.MaxHp,
                RemainingTime = boss.RemainingTime,
                TotalTime = boss.TotalTime,
                BossName = bossTitle,
                LocalizationKey = !string.IsNullOrEmpty(bossData.bossId) ? bossData.bossId : bossTitle,
                IsFinalBoss = true,
                IsEnraged = boss.IsEnraged
            };
            _activeBosses.Add(finalInfo);
            OnBossSpawned?.Invoke(finalInfo);
            EventBus.Publish(new BossSpawnedEvent { Boss = finalInfo });

            string bossToastMsg = boss.TotalTime > 0f
                ? LocalizationService.T("toast_boss_timer_warning")
                : LocalizationService.T("toast_boss_incoming");
            EventBus.Publish(new ToastEvent
            {
                Message = bossToastMsg,
                AccentColor = new Color(1f, 0.25f, 0.3f)
            });
            if (!isEndlessCyclicBoss)
            {
                OnFinalBossTriggered?.Invoke(bossData);
            }
            else
            {
                OnEndlessBossTriggered?.Invoke(bossData);
            }
        }

        private const int WebGLMaxBossMinionCap = 42;

        private void SpawnKamikazeMinionsForBoss(int count)
        {
            SpawnTypedMinionsForBoss("Kamikaze", count, 1.35f, 1.15f, 1.12f);
        }

        private void SpawnHoverSkiffMinionsForBoss(int count)
        {
            SpawnTypedMinionsForBoss("HoverSkiff", count, 1.30f, 1.10f, 1.08f);
        }

        private void SpawnTypedMinionsForBoss(string prefabSubstring, int count, float hpMult, float dmgMult, float spdMult)
        {
            if (_level == null || count <= 0) return;
            int maxAllowed = WebGLMaxBossMinionCap;
            if (_level.waveConfig != null && _level.waveConfig.phases != null && _level.waveConfig.phases.Length > 0)
            {
                WavePhaseEntry phase = ResolvePhase(_level.waveConfig, _level.waveConfig.GetFinalBossTriggerSeconds());
                maxAllowed = Mathf.Min(WebGLMaxBossMinionCap, Mathf.Max(8, phase.maxConcurrentEnemies));
            }
            int room = maxAllowed - _activeEnemies.Count;
            if (room <= 0) return;
            int spawnCount = Mathf.Min(count, room);

            EnemyArchetypeData arch = FindArchetypeByPrefabSubstring(_level, prefabSubstring);
            if (arch == null) return;

            for (int i = 0; i < spawnCount; i++)
            {
                SpawnSingleEnemy(arch, hpMult, dmgMult, spdMult);
            }
        }

        private static EnemyArchetypeData FindArchetypeByPrefabSubstring(LevelConfigData level, string prefabSubstring)
        {
            if (level == null || string.IsNullOrEmpty(prefabSubstring)) return null;
            if (level.waveConfig != null && level.waveConfig.phases != null)
            {
                for (int p = 0; p < level.waveConfig.phases.Length; p++)
                {
                    WaveEnemyEntry[] arr = level.waveConfig.phases[p].enemies;
                    if (arr == null) continue;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        EnemyArchetypeData e = arr[i].enemy;
                        if (e != null && !e.isMiniBoss && e.prefab3D != null && e.prefab3D.name.IndexOf(prefabSubstring, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return e;
                        }
                    }
                }
            }
            if (level.waves != null)
            {
                for (int w = 0; w < level.waves.Length; w++)
                {
                    EnemyArchetypeData[] arr = level.waves[w].allowedEnemies;
                    if (arr == null) continue;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        EnemyArchetypeData e = arr[i];
                        if (e != null && !e.isMiniBoss && e.prefab3D != null && e.prefab3D.name.IndexOf(prefabSubstring, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return e;
                        }
                    }
                }
            }
            return null;
        }

        private void HandleEnemyKilledInternal(HoverEnemyController3D enemy, EnemyArchetypeData data, Vector3 pos)
        {
            _activeEnemies.Remove(enemy);
            if (enemy != null && enemy.BossTrackerId >= 0)
            {
                DespawnTrackedBoss(enemy.BossTrackerId, true);
            }
            if (enemy != null && enemy.IsDying)
            {
                _dyingEnemies.Add(enemy);
            }
            OnEnemyKilled?.Invoke(enemy, data, pos);
        }

        private void UpdateActiveBossesTracker()
        {
            if (_activeBosses.Count == 0) return;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                HoverEnemyController3D e = _activeEnemies[i];
                if (e == null || !e.IsTargetAlive || e.BossTrackerId < 0) continue;
                int idx = FindTrackedBossIndex(e.BossTrackerId);
                if (idx < 0 || idx >= _activeBosses.Count) continue;

                BossInfo info = _activeBosses[idx];
                info.Hp = Mathf.Max(0f, e.Hp);
                info.MaxHp = e.MaxHp;
                info.RemainingTime = 0f;
                info.TotalTime = 0f;
                info.IsEnraged = false;
                _activeBosses[idx] = info;
                OnBossUpdated?.Invoke(info);
                EventBus.Publish(new BossUpdatedEvent { Boss = info });
            }

            if (ActiveBoss != null && ActiveBoss.IsTargetAlive && ActiveBoss.BossTrackerId >= 0)
            {
                int idx = FindTrackedBossIndex(ActiveBoss.BossTrackerId);
                if (idx >= 0 && idx < _activeBosses.Count)
                {
                    BossInfo info = _activeBosses[idx];
                    info.Hp = Mathf.Max(0f, ActiveBoss.Hp);
                    info.MaxHp = ActiveBoss.MaxHp;
                    info.RemainingTime = ActiveBoss.RemainingTime;
                    info.TotalTime = ActiveBoss.TotalTime;
                    info.IsEnraged = ActiveBoss.IsEnraged;
                    _activeBosses[idx] = info;
                    OnBossUpdated?.Invoke(info);
                    EventBus.Publish(new BossUpdatedEvent { Boss = info });
                }
            }
        }

        private int FindTrackedBossIndex(int bossId)
        {
            for (int i = 0; i < _activeBosses.Count; i++)
            {
                if (_activeBosses[i].BossId == bossId) return i;
            }
            return -1;
        }

        private void DespawnTrackedBoss(int bossId, bool wasDefeated)
        {
            int idx = FindTrackedBossIndex(bossId);
            if (idx < 0) return;

            BossInfo info = _activeBosses[idx];
            _activeBosses.RemoveAt(idx);
            OnBossDespawned?.Invoke(info);
            EventBus.Publish(new BossDespawnedEvent { Boss = info, WasDefeated = wasDefeated });
        }

        private void HandleEnemyShotInternal(Vector3 muzzle, Vector3 dir, float speed, float dmg)
        {
            OnEnemyProjectileRequested?.Invoke(muzzle, dir, speed, dmg);
        }

        private void SpawnDeathBurst(Vector3 pos, float ringDiameter, int debrisCount, bool triggerCameraImpulse)
        {
            if (_pools == null) return;

            if (_shockwaveRingPrefab != null)
            {
                Vector3 ringPos = new Vector3(pos.x, 0.06f, pos.z);
                ShockwaveRingVfx3D ring = _pools.Get<ShockwaveRingVfx3D>(_shockwaveRingPrefab, ringPos, Quaternion.Euler(90f, 0f, 0f));
                if (ring != null)
                {
                    Color ringColor = triggerCameraImpulse
                        ? new Color(1f, 0.55f, 0.14f, 1f)
                        : new Color(1f, 0.78f, 0.28f, 1f);
                    ring.Play(_pools, ringDiameter * 0.22f, ringDiameter, ringColor, 0.20f);
                }
            }

            if (_enemyDebrisPrefab != null && debrisCount > 0)
            {
                Vector3 origin = new Vector3(pos.x, Mathf.Max(0.28f, pos.y), pos.z);
                float baseShardScale = Mathf.Clamp(ringDiameter * 0.085f, 0.16f, 0.42f);
                for (int i = 0; i < debrisCount; i++)
                {
                    EnemyDebrisVfx3D shard = _pools.Get<EnemyDebrisVfx3D>(_enemyDebrisPrefab, origin, Random.rotation);
                    if (shard == null) continue;

                    float angle = (i / (float)debrisCount) * Mathf.PI * 2f + Random.Range(-0.45f, 0.45f);
                    float horizSpeed = Random.Range(3.2f, 6.8f);
                    Vector3 vel = new Vector3(
                        Mathf.Cos(angle) * horizSpeed,
                        Random.Range(4.0f, 7.2f),
                        Mathf.Sin(angle) * horizSpeed);
                    Vector3 angVel = new Vector3(
                        Random.Range(-540f, 540f),
                        Random.Range(-540f, 540f),
                        Random.Range(-540f, 540f));
                    Color shardColor = (i & 1) == 0
                        ? new Color(0.95f, 0.48f, 0.14f, 1f)
                        : new Color(0.28f, 0.34f, 0.42f, 1f);
                    shard.Launch(_pools, vel, angVel, baseShardScale * Random.Range(0.75f, 1.25f), shardColor, 0.35f);
                }
            }

            if (triggerCameraImpulse && _cameraRig != null)
            {
                _cameraRig.AddTrauma(0.26f);
            }
        }

        private WavePhaseEntry ResolvePhase(LevelWaveConfig cfg, float runTime)
        {
            if (cfg == null || cfg.phases == null || cfg.phases.Length == 0)
            {
                return new WavePhaseEntry { spawnInterval = 1.5f, maxConcurrentEnemies = 16, spawnBatchCount = 1, hpMultiplier = 1f, damageMultiplier = 1f, speedMultiplier = 1f };
            }

            WavePhaseEntry best = cfg.phases[0];
            for (int i = 0; i < cfg.phases.Length; i++)
            {
                if (runTime >= cfg.phases[i].startSeconds) best = cfg.phases[i];
            }
            return best;
        }

        private WaveScheduleEntry ResolveWave(float runTime)
        {
            if (_level.waves == null || _level.waves.Length == 0)
                return new WaveScheduleEntry { spawnInterval = 1.5f, maxConcurrent = 16, enemyHpMultiplier = 1f, enemyDamageMultiplier = 1f };

            WaveScheduleEntry best = _level.waves[0];
            for (int i = 0; i < _level.waves.Length; i++)
            {
                if (runTime >= _level.waves[i].startSeconds) best = _level.waves[i];
            }
            return best;
        }

        private void PrewarmEnemies(LevelConfigData level)
        {
            if (level.waveConfig != null)
            {
                var cfg = level.waveConfig;
                if (cfg.phases != null)
                {
                    for (int p = 0; p < cfg.phases.Length; p++)
                    {
                        var arr = cfg.phases[p].enemies;
                        if (arr == null) continue;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            if (arr[i].enemy != null && arr[i].enemy.prefab3D != null)
                            {
                                _pools.Prewarm(arr[i].enemy.prefab3D, 15);
                            }
                        }
                    }
                }
                if (cfg.miniBossTimings != null)
                {
                    for (int m = 0; m < cfg.miniBossTimings.Length; m++)
                    {
                        var mb = cfg.miniBossTimings[m].miniBossArchetype;
                        if (mb != null && mb.prefab3D != null) _pools.Prewarm(mb.prefab3D, 2);
                    }
                }
                if (cfg.finalBoss != null && cfg.finalBoss.bossPrefab3D != null)
                {
                    _pools.Prewarm(cfg.finalBoss.bossPrefab3D, 1);
                }
                if (cfg.endlessBossCycle != null)
                {
                    for (int b = 0; b < cfg.endlessBossCycle.Length; b++)
                    {
                        BossEncounterData eb = cfg.endlessBossCycle[b];
                        if (eb != null && eb.bossPrefab3D != null)
                        {
                            _pools.Prewarm(eb.bossPrefab3D, 1);
                        }
                    }
                }
            }
            if (level.waves != null)
            {
                for (int w = 0; w < level.waves.Length; w++)
                {
                    var arr = level.waves[w].allowedEnemies;
                    if (arr == null) continue;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        if (arr[i] != null && arr[i].prefab3D != null) _pools.Prewarm(arr[i].prefab3D, 15);
                    }
                }
            }
            if (level.finalBoss != null && level.finalBoss.bossPrefab3D != null)
            {
                _pools.Prewarm(level.finalBoss.bossPrefab3D, 1);
            }
        }
    }
}
