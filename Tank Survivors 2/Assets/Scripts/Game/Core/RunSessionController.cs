using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Cosmetics;
using Game.Data;
using Game.Dialogue;
using Game.Enemies;
using Game.Loot;
using Game.Meta;
using Game.Shop;
using Game.Tank;
using Game.World;
using UnityEngine;
using UnityEngine.InputSystem;
using YG;

namespace Game.Core
{
    /// <summary>
    /// Zero-Allocation трекер фактически нанесённого урона по категориям (без словарей/списков/LINQ).
    /// </summary>
    public sealed class RunDamageStats
    {
        public const int CategoryCount = (int)DamageSourceCategory.Count;

        private readonly float[] _totals = new float[CategoryCount];

        public float TotalDamage { get; private set; }

        public void Reset()
        {
            System.Array.Clear(_totals, 0, CategoryCount);
            TotalDamage = 0f;
        }

        public void Add(DamageSourceCategory category, float actualDamage)
        {
            if (actualDamage <= 0f) return;
            int idx = (int)category;
            if (idx < 0 || idx >= CategoryCount) return;
            _totals[idx] += actualDamage;
            TotalDamage += actualDamage;
        }

        public float Get(DamageSourceCategory category)
        {
            int idx = (int)category;
            return (idx >= 0 && idx < CategoryCount) ? _totals[idx] : 0f;
        }

        public float GetByIndex(int index)
        {
            return (index >= 0 && index < CategoryCount) ? _totals[index] : 0f;
        }
    }

    /// <summary>
    /// Главный координатор боевого забега и мета-сервисов Tank Survivors 2.
    /// Связывает Ангар, Скин-лодаут, Магазин за Ян, Диалоги, Биомы, Игрока-танк, Волны и Финальных боссов.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class RunSessionController : MonoBehaviour
    {
        public static RunSessionController Instance { get; private set; }

        [Header("Core Catalog & Combat Prefabs")]
        [SerializeField] private GameCatalogDatabase catalog;
        [SerializeField] private GameObject projectilePlayerPrefab;
        [SerializeField] private GameObject projectileEnemyPrefab;
        [SerializeField] private GameObject explosionPrefab;
        [SerializeField] private GameObject shockwaveRingPrefab;
        [SerializeField] private GameObject enemyDebrisPrefab;
        [SerializeField] private GameObject trackDustPrefab;
        [SerializeField] private GameObject muzzleFlashPrefab;
        [SerializeField] private GameObject railBeamPrefab;
        [SerializeField] private GameObject minePrefab;
        [SerializeField] private GameObject telegraphPrefab;
        [SerializeField] private GameObject lootCratePrefab;
        [SerializeField] private GameObject xpCrystalPrefab;
        [SerializeField] private GameObject medkitPrefab;
        [SerializeField] private GameObject scrapPickupPrefab;

        [Header("Drone Shard Drops")]
        [SerializeField] private int miniBossMinShards = 1;
        [SerializeField] private int miniBossMaxShards = 2;
        [SerializeField] private int finalBossMinShards = 3;
        [SerializeField] private int finalBossMaxShards = 5;

        [Header("Scene Rig References")]
        [SerializeField] private TopDownCameraRig3D cameraRig;
        [SerializeField] private InfiniteBiomeChunkStreamer biomeStreamer;
        [SerializeField] private HangarPodiumController3D hangarPodium;
        [SerializeField] private Transform playerTankRoot;

        public GameCatalogDatabase Catalog => catalog;
        public GameObject EnemyDebrisPrefab => enemyDebrisPrefab;
        public TrackDustPool3D TrackDustPool => _trackDustPool;
        public HitSparkPool3D HitSparkPool => _hitSparkPool;
        public TopDownCameraRig3D CameraRig => cameraRig;
        public HangarPodiumController3D HangarPodium => hangarPodium;
        public HangarUpgradeService HangarUpgrades { get; private set; }
        public LevelProgressionService LevelProgression { get; private set; }
        public FeatureUnlockService FeatureUnlocks { get; private set; }
        public SpecialChallengeService SpecialChallenges { get; private set; }
        public AchievementService Achievements { get; private set; }
        public SkinLoadoutService Skins { get; private set; }
        public DailyRewardService DailyRewards { get; private set; }
        public DailyContractService DailyContracts { get; private set; }
        public CommanderPassService CommanderPass { get; private set; }
        public YandexShopService YandexShop { get; private set; }
        public TestDriveService TestDrive { get; private set; }
        public DialogueDirector Dialogues { get; private set; }
        public DroneService Drones => GameBootstrapper.Instance != null ? GameBootstrapper.Instance.Drones : null;
        public SkillTreeService SkillTree => GameBootstrapper.Instance != null ? GameBootstrapper.Instance.SkillTree : null;
        public RunStatsCalculator Stats { get; } = new RunStatsCalculator();
        public BuildSynergyEvaluator Synergies { get; } = new BuildSynergyEvaluator();
        public RunDamageStats DamageStats { get; } = new RunDamageStats();

        /// <summary>
        /// Текущий источник урона для Zero-Allocation атрибуции внутри ApplyDamage (однопоточный WebGL).
        /// </summary>
        public static DamageSourceCategory ActiveDamageSource = DamageSourceCategory.MainWeapon;

        /// <summary>
        /// Быстрый Zero-Allocation доступ к бонусам активных синергий (обновляется только при смене деталей/дрона).
        /// </summary>
        public static BuildSynergyBonuses ActiveSynergyBonuses { get; private set; }

        public static void RecordDamageDealt(DamageSourceCategory category, float actualDamage)
        {
            RunSessionController inst = Instance;
            if (inst == null || actualDamage <= 0f) return;
            inst.DamageStats.Add(category, actualDamage);
        }

        public ModularTankAssembler TankAssembler { get; private set; }
        public TankMovement3D TankMovement { get; private set; }
        public TankAimAndWeapon3D TankAim { get; private set; }
        public PlayerTankController3D PlayerHealth { get; private set; }
        public PlayerDroneController3D DroneController { get; private set; }
        public MythicAbilityController3D Mythic { get; private set; }
        public HullTacticalAbilityController3D HullAbility { get; private set; }
        public RunMechanicsController3D RunMechanics { get; private set; }
        public MidRunEventController3D MidRunEvents { get; private set; }
        public WaveDirector Waves { get; } = new WaveDirector();

        public bool HasActiveFinalBoss => Waves.ActiveBoss != null && Waves.ActiveBoss.IsTargetAlive;
        public float FinalBossRemainingTime => Waves.ActiveBoss != null ? Waves.ActiveBoss.RemainingTime : 0f;
        public float FinalBossTotalTime => Waves.ActiveBoss != null ? Waves.ActiveBoss.TotalTime : 0f;
        public bool IsFinalBossEnraged => Waves.ActiveBoss != null && Waves.ActiveBoss.IsEnraged;

        public float RunTime { get; private set; }
        public int RunLevel { get; private set; }
        public float CurrentXp { get; private set; }
        public float RequiredXp { get; private set; }
        public int Kills { get; private set; }
        public int Score { get; private set; }
        public int CurrentKillStreak { get; private set; }
        public int MaxKillStreakThisRun { get; private set; }
        public float KillStreakTimer { get; private set; }
        public const float KillStreakDecaySeconds = 2.0f;
        public int CurrentKillStreakTier => ResolveKillStreakTier(CurrentKillStreak);
        public float KillStreakTimerNormalized => CurrentKillStreak > 0 ? Mathf.Clamp01(KillStreakTimer / KillStreakDecaySeconds) : 0f;
        public int RunScrapEarned { get; private set; }
        public int RunDroneShardsEarned { get; private set; }
        public bool IsNewRecord { get; private set; }
        public bool ReviveUsedThisRun { get; private set; }
        public bool BossOvertimeUsedThisRun { get; private set; }
        public bool RerollUsedForCurrentLevelUp { get; private set; }
        public int ClaimAllCardsUsedThisRun { get; private set; }
        public int ClaimAllCardsLimitThisRun => (Waves != null && Waves.IsEndlessMode) ? 2 : 1;
        public int ClaimAllCardsRemainingThisRun => Mathf.Max(0, ClaimAllCardsLimitThisRun - ClaimAllCardsUsedThisRun);
        public bool CanClaimAllCardsThisRun => ClaimAllCardsUsedThisRun < ClaimAllCardsLimitThisRun && _currentCardChoices.Count >= 2;
        public bool PartRarityUpgradeUsedThisRun { get; private set; }
        public bool IsTutorialHintActive { get; private set; }
        public bool DoubleScrapClaimedThisRun { get; private set; }
        public bool LastRunVictory { get; private set; }
        public bool DroneParticipatedThisRun { get; private set; }
        public DroneData RunActiveDroneData { get; private set; }
        public int ActiveRunThreatLevel { get; private set; } = 1;
        public const int CampaignEpilogueScrapReward = 2000;
        public const int CampaignEpilogueShardsReward = 25;

        // Состояние активного испытания (сбрасывается при выходе/обычном запуске)
        public bool HasActiveChallenge => _hasActiveChallenge;
        public string ActiveChallengeId => _hasActiveChallenge ? _activeChallengeDef.Id : null;
        public int ActiveChallengeBossKills { get; private set; }
        public int ActiveChallengeTargetBossKills => _hasActiveChallenge ? _activeChallengeDef.TargetBossKills : 0;
        public string LastRunCompletedChallengeId { get; private set; }
        public bool LastRunChallengeNewlyCompleted { get; private set; }
        public bool IsHealingDisabledByChallenge => _hasActiveChallenge && _activeChallengeDef.DisableHealing;

        public bool TryGetActiveChallenge(out SpecialChallengeDefinition def)
        {
            def = _activeChallengeDef;
            return _hasActiveChallenge;
        }

        private readonly List<UpgradeCardData> _pickedCards = new List<UpgradeCardData>(24);
        private readonly List<int> _pickedCardStacks = new List<int>(24);
        private readonly List<UpgradeCardData> _currentCardChoices = new List<UpgradeCardData>(3);
        private readonly List<UpgradeCardData> _previousCardChoices = new List<UpgradeCardData>(3);
        private readonly List<UpgradeCardData> _eligibleCardPool = new List<UpgradeCardData>(64);
        private readonly List<TankPartData> _partPoolBuffer = new List<TankPartData>(64);
        private readonly List<string> _runUnlockedHullIds = new List<string>(16);
        private readonly List<string> _runUnlockedTurretIds = new List<string>(12);
        private readonly List<string> _runUnlockedWeaponIds = new List<string>(24);
        private readonly List<RuntimeDialogueLine> _dialogueLinesBuffer = new List<RuntimeDialogueLine>(6);
        private readonly HashSet<string> _shownEndlessBossIdsThisRun = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        private readonly int[] _abilityHitBuffer = new int[64];
        private readonly TrackDustPool3D _trackDustPool = new TrackDustPool3D();
        private readonly HitSparkPool3D _hitSparkPool = new HitSparkPool3D();
        private readonly NewWeaponsCombatRig _newWeaponsRig = new NewWeaponsCombatRig();

#if UNITY_EDITOR
        public enum TutorialPlatformOverride
        {
            Auto = 0,
            ForceDesktop = 1,
            ForceMobile = 2
        }

        [Header("Editor Debug")]
        [SerializeField] private TutorialPlatformOverride debugTutorialPlatformOverride = TutorialPlatformOverride.Auto;
#endif

        private TankPartData _pendingPartChoice;
        private int _partChoiceScrapXp;
        private int _partChoiceScrapCoins;
        private int _obstacleMask;
        private bool _servicesInitialized;
        private bool _wasPausedBeforeDialogue;
        private bool _hasCheckedHangarIntroDialogue;
        public bool IsDeployHighlightPending { get; private set; }
        public bool IsIntroDialoguePendingOrPlaying =>
            (Dialogues != null && Dialogues.IsPlaying) ||
            (!_hasCheckedHangarIntroDialogue && Dialogues != null && Dialogues.ShouldPlayIntroDialogue());

        public void ClearDeployHighlightPending()
        {
            IsDeployHighlightPending = false;
        }

        private bool _hasActiveChallenge;
        private SpecialChallengeDefinition _activeChallengeDef;
        private LevelConfigData _activeChallengeLevelOverride;
        private LevelConfigData _currentRunLevel;
        private ThreatLevelModifiers _activeRunThreatMods = LevelProgressionService.GetThreatModifiers(1);
        private bool _pendingCampaignEpilogue;
        private string _lastRunChallengeId;
        private int _runGenerationId;
        private int _endlessBossKillsThisRun;
        private bool _reachedFinalBossPhaseThisRun;
        private bool _defeatConsolationGrantedThisRun;
        private bool _wasPlayingLastFrame;
        private int _lastKillStreakTier;
        private bool _testDriveAppliedThisRun;
        private TestDriveOffer _activeRunTestDrive;
        private bool _runCompletionCountedThisRun;
        private const int MaxActiveRegularCratesOnArena = 2;
        private const float RegularCrateCooldownMin = 12f;
        private const float RegularCrateCooldownMax = 30f;
        private const float StoryDropProgressDurationSec = 450f;
        private const float EndlessDropProgressDurationSec = 660f;
        private float _nextRegularCrateAllowedTime;
        private System.Action<int> _cachedOnDroneShardPickedUp;
        private System.Action<float> _cachedOnXpCrystalPickedUp;
        private System.Action<int> _cachedOnScrapPickedUp;
        private System.Action<Vector3, float> _cachedOnSpawnMine;
        private System.Action<Vector3, Vector3, float> _cachedOnAuxTurretFire;
        private System.Action<Vector3, float, float> _cachedOnThornsPulse;
        private System.Action<Vector3, Vector3, float> _cachedOnMythicRailBeam;
        private System.Action<Vector3, float> _cachedOnOrbitalStrike;
        private System.Action<float> _cachedOnCircularNova;
        private System.Action _cachedOnRequestStatRebuild;

        public event System.Action<IReadOnlyList<UpgradeCardData>> OnShowLevelUpCards;
        public event System.Action<TankPartData, int, int> OnShowPartComparison;
        public event System.Action<bool> OnRunEnded;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (catalog == null) catalog = Resources.Load<GameCatalogDatabase>("Configs/GameCatalogDatabase");
            _cachedOnDroneShardPickedUp = HandleDroneShardPickedUp;
            _cachedOnXpCrystalPickedUp = HandleXpCrystalPickedUp;
            _cachedOnScrapPickedUp = HandleScrapPickedUp;
            _cachedOnSpawnMine = SpawnMine;
            _cachedOnAuxTurretFire = HandleAuxTurretFire;
            _cachedOnThornsPulse = ExecuteThornsPulse;
            _cachedOnMythicRailBeam = FireMythicRailBeam;
            _cachedOnOrbitalStrike = ExecuteOrbitalCannonStrike;
            _cachedOnCircularNova = ExecuteCircularNova;
            _cachedOnRequestStatRebuild = RebuildStats;

            var boot = GameBootstrapper.Instance;
            if (boot != null)
            {
                HangarUpgrades = new HangarUpgradeService(catalog, boot.Platform);
                LevelProgression = new LevelProgressionService(catalog, boot.Platform);
                FeatureUnlocks = new FeatureUnlockService(catalog, boot.Platform);
                LevelProgression.SetFeatureUnlockService(FeatureUnlocks);
                SpecialChallenges = new SpecialChallengeService(catalog, boot.Platform, HangarUpgrades);
                Achievements = new AchievementService(catalog, boot.Platform, HangarUpgrades, FeatureUnlocks, SpecialChallenges);
                Skins = new SkinLoadoutService(catalog, boot.Platform);
                DailyRewards = new DailyRewardService(catalog, boot.Platform, HangarUpgrades, Skins);
                YandexShop = new YandexShopService(catalog, boot.Platform, HangarUpgrades, Skins);
                Dialogues = new DialogueDirector(boot.Platform);
            }
        }

        private void Start()
        {
            if (catalog == null) catalog = Resources.Load<GameCatalogDatabase>("Configs/GameCatalogDatabase");

            var boot = GameBootstrapper.Instance;
            if (boot != null)
            {
                if (boot.Platform != null && boot.Platform.IsInitialized) InitializeAllServices();
                else boot.OnBootServicesReady += InitializeAllServices;
            }
        }

        private void InitializeAllServices()
        {
            if (_servicesInitialized) return;
            _servicesInitialized = true;

            var boot = GameBootstrapper.Instance;
            HangarUpgrades ??= new HangarUpgradeService(catalog, boot.Platform);
            LevelProgression ??= new LevelProgressionService(catalog, boot.Platform);
            FeatureUnlocks ??= new FeatureUnlockService(catalog, boot.Platform);
            LevelProgression.SetFeatureUnlockService(FeatureUnlocks);
            FeatureUnlocks.RefreshFromSaves();
            SpecialChallenges ??= new SpecialChallengeService(catalog, boot.Platform, HangarUpgrades);
            SpecialChallenges.RefreshFromSaves();
            Achievements ??= new AchievementService(catalog, boot.Platform, HangarUpgrades, FeatureUnlocks, SpecialChallenges);
            Achievements.RefreshFromSaves();
            Achievements.PerformRetroSync(saveIfChanged: true, emitToasts: false);
            Skins ??= new SkinLoadoutService(catalog, boot.Platform);
            DailyRewards ??= new DailyRewardService(catalog, boot.Platform, HangarUpgrades, Skins);
            YandexShop ??= new YandexShopService(catalog, boot.Platform, HangarUpgrades, Skins);
            Dialogues ??= new DialogueDirector(boot.Platform);
            boot.EnsureDroneServiceInitialized(catalog);
            Drones?.SyncFromSaves(saveIfChanged: true);
            boot.EnsureSkillTreeServiceInitialized(catalog);
            SkillTree?.SyncFromSaves(saveIfChanged: true);
            LevelProgression.EnsureThreatProgressMigrated(saveIfChanged: true);
            DailyContracts ??= new DailyContractService(boot.Platform, HangarUpgrades, FeatureUnlocks, SkillTree, Drones);
            DailyContracts.EnsureDailyContractsCurrent(saveIfChanged: true);
            CommanderPass ??= new CommanderPassService(boot.Platform, HangarUpgrades, Achievements, DailyContracts, FeatureUnlocks);
            CommanderPass.AttachContracts(DailyContracts);
            CommanderPass.SyncUnlockedTitlesFromClaims(saveIfChanged: true);
            TestDrive ??= new TestDriveService(catalog, boot.Platform, Skins, Drones, SkillTree, FeatureUnlocks);
            Skins.RefreshFromSaves();
            if (boot.YandexPlatform != null)
            {
                boot.YandexPlatform.OnSdkDataUpdated -= HandleSdkDataUpdated;
                boot.YandexPlatform.OnSdkDataUpdated += HandleSdkDataUpdated;
            }

            SetupPlayerComponents();
            PrewarmCorePools();
            RunMechanics?.Init(
                PlayerHealth,
                TankMovement,
                Stats,
                boot.Pools,
                boot.EnemyGrid,
                projectilePlayerPrefab,
                explosionPrefab,
                shockwaveRingPrefab,
                telegraphPrefab,
                _hitSparkPool,
                cameraRig);

            int obsLayer = LayerMask.NameToLayer("EnvironmentObstacle");
            if (obsLayer < 0) obsLayer = 8;
            _obstacleMask = 1 << obsLayer;
            TankMovement?.SetObstacleLayerMask(_obstacleMask);
            TankAim?.SetObstacleLayerMask(_obstacleMask);
            HullAbility?.Init(
                TankAssembler,
                TankMovement,
                PlayerHealth,
                Stats,
                boot.Pools,
                boot.EnemyGrid,
                biomeStreamer,
                cameraRig,
                _hitSparkPool,
                explosionPrefab,
                shockwaveRingPrefab,
                _obstacleMask);
            _newWeaponsRig.Initialize(boot.Pools, boot.EnemyGrid, catalog, projectilePlayerPrefab, explosionPrefab, shockwaveRingPrefab, telegraphPrefab, _hitSparkPool, _obstacleMask);
            TankAim?.SetArchetypeShotHandler(HandleArchetypeWeaponShot);

            if (biomeStreamer != null)
            {
                biomeStreamer.Init(boot.Pools, boot.EnemyGrid, explosionPrefab, obsLayer);
            }

            Waves.Init(boot.Pools, boot.EnemyGrid, PlayerHealth, TankMovement, projectileEnemyPrefab, explosionPrefab, telegraphPrefab, railBeamPrefab, shockwaveRingPrefab, enemyDebrisPrefab, cameraRig, _obstacleMask, minePrefab);
            Waves.OnEnemyKilled += HandleEnemyKilled;
            Waves.OnEnemyProjectileRequested += HandleEnemyProjectileRequested;
            Waves.OnFinalBossTriggered += HandleFinalBossTriggered;
            Waves.OnEndlessBossTriggered += HandleEndlessBossTriggered;
            Waves.OnFinalBossDefeated += HandleFinalBossDefeated;
            Waves.OnFinalBossTimedOut += HandleFinalBossTimedOut;

            MidRunEvents = GetOrAdd<MidRunEventController3D>(gameObject);
            MidRunEvents.Init(
                playerTankRoot,
                PlayerHealth,
                Stats,
                Waves,
                boot.Pools,
                boot.EnemyGrid,
                cameraRig,
                projectilePlayerPrefab,
                explosionPrefab,
                shockwaveRingPrefab,
                telegraphPrefab,
                _obstacleMask);
            MidRunEvents.OnDropZoneCompleted -= HandleDropZoneCompleted;
            MidRunEvents.OnDropZoneCompleted += HandleDropZoneCompleted;
            MidRunEvents.OnLootCourierKilled -= HandleLootCourierKilled;
            MidRunEvents.OnLootCourierKilled += HandleLootCourierKilled;
            MidRunEvents.OnOverloadCompleted -= HandleOverloadCompleted;
            MidRunEvents.OnOverloadCompleted += HandleOverloadCompleted;

            if (hangarPodium != null)
            {
                hangarPodium.Setup(catalog, Skins);
            }
            if (cameraRig != null)
            {
                cameraRig.SetTargets(playerTankRoot, hangarPodium != null ? hangarPodium.transform : null);
                cameraRig.SetHangarMode(true);
            }

            EventBus.Subscribe<SkinChangedEvent>(OnSkinChanged);
            EventBus.Subscribe<CommanderPassStateChangedEvent>(OnCommanderPassStateChanged);
            YandexShop.SyncAndConsumeAtStartup();

            StartHangarDialogueChain();
        }

        private void StartHangarDialogueChain()
        {
            _hasCheckedHangarIntroDialogue = true;

            if (Dialogues != null && Dialogues.ShouldPlayIntroDialogue())
            {
                Dialogues.TryPlayIntroDialogue(() =>
                {
                    IsDeployHighlightPending = true;
                    EventBus.Publish(new IntroDialogueCompletedEvent());
                    TryStartDroneHangarTutorialIfNeeded();
                });
                return;
            }

            // Защита для старых сохранений: если у игрока уже есть прогресс,
            // тихо помечаем вступление как пройденное без показа диалога и подсветки.
            if (YG2.saves != null && !YG2.saves.hasCompletedIntroDialogue && DialogueDirector.HasExistingProgressForIntroSkip())
            {
                YG2.saves.hasCompletedIntroDialogue = true;
            }

            if (catalog != null && catalog.firstHangarDialogue != null)
            {
                bool playedFirst = Dialogues.TryPlaySequence(catalog.firstHangarDialogue, true, TryStartHangarPostDialogueChain);
                if (!playedFirst)
                {
                    TryStartHangarPostDialogueChain();
                }
            }
            else
            {
                TryStartHangarPostDialogueChain();
            }
        }

        private void SetupPlayerComponents()
        {
            if (playerTankRoot == null)
            {
                var go = new GameObject("PlayerTank3D");
                playerTankRoot = go.transform;
            }

            TankAssembler = GetOrAdd<ModularTankAssembler>(playerTankRoot.gameObject);
            TankAssembler.SetMuzzleFlashPrefab(muzzleFlashPrefab);
            TankMovement = GetOrAdd<TankMovement3D>(playerTankRoot.gameObject);
            TankAim = GetOrAdd<TankAimAndWeapon3D>(playerTankRoot.gameObject);
            PlayerHealth = GetOrAdd<PlayerTankController3D>(playerTankRoot.gameObject);
            DroneController = GetOrAdd<PlayerDroneController3D>(playerTankRoot.gameObject);
            Mythic = GetOrAdd<MythicAbilityController3D>(playerTankRoot.gameObject);
            HullAbility = GetOrAdd<HullTacticalAbilityController3D>(playerTankRoot.gameObject);
            RunMechanics = GetOrAdd<RunMechanicsController3D>(playerTankRoot.gameObject);

            TankAim.Init(TankAssembler, cameraRig != null ? cameraRig.CameraComponent : null, PlayerHealth, cameraRig);
            DroneController.InitReferences(TankAssembler, PlayerHealth, TankAim);
            PlayerHealth.SetDroneController(DroneController);
            PlayerHealth.OnTankDestroyed += HandlePlayerDestroyed;
            PlayerHealth.OnTankDamaged += HandlePlayerTankDamaged;

            // Кинематический Rigidbody и триггер-коллайдер для срабатывания OnTriggerEnter на DestructibleProp
            var rb = GetOrAdd<Rigidbody>(playerTankRoot.gameObject);
            rb.isKinematic = true;
            rb.useGravity = false;

            var propTrigger = GetOrAdd<SphereCollider>(playerTankRoot.gameObject);
            propTrigger.isTrigger = true;
            propTrigger.radius = 1.25f;
            propTrigger.center = new Vector3(0f, 0.6f, 0f);

            playerTankRoot.gameObject.SetActive(false);
        }

        private void PrewarmCorePools()
        {
            PoolService pools = GameBootstrapper.Instance.Pools;
            if (pools == null) return;
            pools.Prewarm(projectilePlayerPrefab, 48);
            pools.Prewarm(projectileEnemyPrefab, 40);
            pools.Prewarm(explosionPrefab, 32);
            pools.Prewarm(shockwaveRingPrefab, 24);
            pools.Prewarm(enemyDebrisPrefab, 64);
            pools.Prewarm(railBeamPrefab, 12);
            pools.Prewarm(minePrefab, 16);
            pools.Prewarm(telegraphPrefab, 36);
            pools.Prewarm(lootCratePrefab, 8);
            pools.Prewarm(xpCrystalPrefab, 64);
            pools.Prewarm(medkitPrefab, 8);
            pools.Prewarm(scrapPickupPrefab, 24);
            _trackDustPool.Prewarm(trackDustPrefab, pools.transform, 32);
            _hitSparkPool.Prewarm(enemyDebrisPrefab, projectilePlayerPrefab, muzzleFlashPrefab, explosionPrefab, pools.transform);
            TankMovement?.SetTrackDustPool(_trackDustPool);
        }

        public static bool HasPlayedAnyRun()
        {
            SavesYG s = YG2.saves;
            if (s == null) return false;
            if (s.runsCompleted > 0 || s.tutorialCompleted || s.bestScore > 0 || s.bestKills > 0 || s.bestSurvivalTime > 0f || s.totalEnemiesKilled > 0)
                return true;
            return s.completedLevelIds != null && s.completedLevelIds.Count > 0;
        }

        /// <summary>
        /// Возвращает число завершённых забегов с обратной совместимостью для старых сохранений,
        /// где счётчик runsCompleted ещё равен 0, но уже есть победы/прогресс.
        /// </summary>
        public static int GetEffectiveRunsCompleted()
        {
            SavesYG s = YG2.saves;
            if (s == null) return 0;
            int effective = Mathf.Max(0, s.runsCompleted);
            if (s.totalMissionVictories > effective) effective = s.totalMissionVictories;
            if (s.completedLevelIds != null && s.completedLevelIds.Count > effective) effective = s.completedLevelIds.Count;
            if (effective == 0 && HasPlayedAnyRun()) effective = 1;
            return effective;
        }

        private void RecordRunCompletedIfNeeded()
        {
            if (_runCompletionCountedThisRun || YG2.saves == null) return;
            _runCompletionCountedThisRun = true;
            int baseCount = GetEffectiveRunsCompleted();
            YG2.saves.runsCompleted = Mathf.Max(YG2.saves.runsCompleted, baseCount) + 1;
            FeatureUnlocks?.EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: true);
        }

        private void ClearAppliedTestDriveIfNeeded()
        {
            bool hadAny = _testDriveAppliedThisRun || _activeRunTestDrive.IsValid;
            _testDriveAppliedThisRun = false;
            _activeRunTestDrive = default;
            if (hadAny)
            {
                TestDrive?.ClearActiveTestDrive();
            }
        }

        public void StartSelectedOperation()
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null) return;

            ClearActiveChallengeState(clearLastRunChallenge: true);
            boot.SetAppState(AppState.LoadingRun);

            // Защита новичка от Interstitial перед самым первым боем.
            if (!HasPlayedAnyRun())
            {
                BeginOperationInternal();
                return;
            }

            boot.Platform.ShowInterstitialAtLogicalPause(() => BeginOperationInternal());
        }

        public void StartChallenge(string challengeId)
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null || SpecialChallenges == null) return;
            if (FeatureUnlocks != null && !FeatureUnlocks.IsUnlocked(GameFeatureId.SpecialChallenges)) return;
            if (!SpecialChallengeService.TryGetById(challengeId, out SpecialChallengeDefinition def)) return;

            LevelConfigData targetLevel = SpecialChallenges.FindTargetLevel(in def);
            if (targetLevel == null)
            {
                Debug.LogWarning($"[SpecialChallenges] Target level not found for challenge '{challengeId}'.");
                return;
            }

            _hasActiveChallenge = true;
            _activeChallengeDef = def;
            _activeChallengeLevelOverride = targetLevel;
            _lastRunChallengeId = def.Id;
            ActiveChallengeBossKills = 0;
            LastRunCompletedChallengeId = null;
            LastRunChallengeNewlyCompleted = false;

            boot.SetAppState(AppState.LoadingRun);
            boot.Platform.ShowInterstitialAtLogicalPause(() => BeginOperationInternal());
        }

        public void RetryLastOrStartSelectedOperation()
        {
            if (!string.IsNullOrEmpty(_lastRunChallengeId))
            {
                StartChallenge(_lastRunChallengeId);
                return;
            }
            StartSelectedOperation();
        }

        private void ClearActiveChallengeState(bool clearLastRunChallenge)
        {
            _hasActiveChallenge = false;
            _activeChallengeDef = default;
            _activeChallengeLevelOverride = null;
            _currentRunLevel = null;
            ActiveChallengeBossKills = 0;
            LastRunCompletedChallengeId = null;
            LastRunChallengeNewlyCompleted = false;
            if (clearLastRunChallenge)
            {
                _lastRunChallengeId = null;
            }
            Waves.ResetChallengeModifiers();
            Waves.ResetThreatModifiers();
            ActiveRunThreatLevel = 1;
            _activeRunThreatMods = LevelProgressionService.GetThreatModifiers(1);
            PlayerHealth?.SetHealingDisabled(false);
        }

        private void BeginOperationInternal()
        {
            var boot = GameBootstrapper.Instance;
            LevelConfigData lvl = _hasActiveChallenge && _activeChallengeLevelOverride != null
                ? _activeChallengeLevelOverride
                : LevelProgression.GetSelectedLevel();
            if (lvl == null) return;

            _currentRunLevel = lvl;
            bool isEndlessRun = _hasActiveChallenge
                ? _activeChallengeDef.IsEndlessTarget
                : (LevelProgression.SelectedEndlessMode || lvl.isEndlessMode);

            // Всегда сбрасываем боевые модификаторы перед новым забегом (исключает утечку правил между режимами)
            Waves.ResetChallengeModifiers();
            Waves.ResetThreatModifiers();
            PlayerHealth?.SetHealingDisabled(false);
            ActiveChallengeBossKills = 0;
            LastRunCompletedChallengeId = null;
            LastRunChallengeNewlyCompleted = false;

            // Для Endless и Особых испытаний всегда принудительно ThreatLevel = 1
            if (_hasActiveChallenge || isEndlessRun || lvl.isEndlessMode)
            {
                ActiveRunThreatLevel = 1;
            }
            else
            {
                ActiveRunThreatLevel = LevelProgression.GetSelectedThreatForLevel(lvl.levelIndex);
            }
            _activeRunThreatMods = LevelProgressionService.GetThreatModifiers(ActiveRunThreatLevel);
            Waves.SetThreatModifiers(_activeRunThreatMods.EnemyHpMult, _activeRunThreatMods.EnemyDamageMult, _activeRunThreatMods.EnemySpeedMult);
            DailyContracts?.BeginRun();
            CommanderPass?.ResetLastRunStats();

            if (_hasActiveChallenge)
            {
                Waves.SetChallengeModifiers(
                    _activeChallengeDef.EnemyHpMult,
                    _activeChallengeDef.EnemyDamageMult,
                    _activeChallengeDef.EnemySpeedMult,
                    _activeChallengeDef.EnemyAttackRateMult,
                    _activeChallengeDef.BossTimerMult);
                PlayerHealth?.SetHealingDisabled(_activeChallengeDef.DisableHealing);
            }

            _runGenerationId++;
            boot.Pools.ReleaseAllActive();
            _newWeaponsRig.ReleaseAllActive();
            EnemyProjectile3D.ClearActiveRegistry();
            _trackDustPool.ReleaseAll();
            _hitSparkPool.ReleaseAll();
            CombatTargetRegistry.ClearAll();

            if (hangarPodium != null) hangarPodium.SetHangarVisible(false);
            playerTankRoot.gameObject.SetActive(true);
            playerTankRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            TankMovement.ResetMovementState();
            TankAim.ResetTurretInertia(0f);

            _pickedCards.Clear();
            _pickedCardStacks.Clear();
            _shownEndlessBossIdsThisRun.Clear();
            DamageStats.Reset();
            ActiveDamageSource = DamageSourceCategory.MainWeapon;
            Synergies.Reset();
            ActiveSynergyBonuses = default;
            RefreshRunLootPools();
            RunTime = 0f;
            RunLevel = 1;
            CurrentXp = 0f;
            RequiredXp = 10f;
            Kills = 0;
            Score = 0;
            CurrentKillStreak = 0;
            MaxKillStreakThisRun = 0;
            KillStreakTimer = 0f;
            _lastKillStreakTier = 0;
            _wasPlayingLastFrame = false;
            RunScrapEarned = 0;
            RunDroneShardsEarned = 0;
            IsNewRecord = false;
            ReviveUsedThisRun = false;
            BossOvertimeUsedThisRun = false;
            RerollUsedForCurrentLevelUp = false;
            ClaimAllCardsUsedThisRun = 0;
            PartRarityUpgradeUsedThisRun = false;
            _endlessBossKillsThisRun = 0;
            _reachedFinalBossPhaseThisRun = false;
            _defeatConsolationGrantedThisRun = false;
            IsTutorialHintActive = false;
            DoubleScrapClaimedThisRun = false;
            LastRunVictory = false;
            DroneParticipatedThisRun = false;
            RunActiveDroneData = null;
            _runCompletionCountedThisRun = false;
            _nextRegularCrateAllowedTime = 0f;
            _testDriveAppliedThisRun = false;
            _activeRunTestDrive = default;

            TankHullData startHull = ResolveStartingHull();
            TankTurretData startTurret = catalog.defaultTurret;
            TankWeaponData startWeapon = catalog.defaultWeapon;
            TankSkinData runSkin = Skins.ActiveSkin;

            // Бонус стартового набора Командира (инап): начинаем с Эпическим модулем (отключено в испытании «Базовая сборка»)
            bool starterRarityBlocked = _hasActiveChallenge &&
                                        _activeChallengeDef.HasMaxPartRarityLimit &&
                                        _activeChallengeDef.MaxPartRarity < Rarity.Epic;
            if (!starterRarityBlocked &&
                YG2.saves != null && YG2.saves.ownedPermanentProductIds != null &&
                YG2.saves.ownedPermanentProductIds.Contains("bundle_commander"))
            {
                TankWeaponData epicWep = (catalog.FindPartById("Barrel_standard_Epic") as TankWeaponData)
                    ?? FindPartByRarity(catalog.weapons, Rarity.Epic);
                if (epicWep != null) startWeapon = epicWep;
            }

            // Тест-драйв за RV: применяется ТОЛЬКО в обычных миссиях и Endless (НЕ в Особых испытаниях)
            bool testDriveUnlocked = FeatureUnlocks != null && FeatureUnlocks.IsUnlocked(GameFeatureId.TestDrive);
            if (!_hasActiveChallenge && testDriveUnlocked && TestDrive != null && TestDrive.IsActiveForNextRun && TestDrive.ActiveRunOffer.IsValid)
            {
                _testDriveAppliedThisRun = true;
                _activeRunTestDrive = TestDrive.ActiveRunOffer;
                if (_activeRunTestDrive.Kind == TestDriveOfferKind.MythicWeapon && _activeRunTestDrive.MythicWeapon != null)
                {
                    startWeapon = _activeRunTestDrive.MythicWeapon;
                }
                else if (_activeRunTestDrive.Kind == TestDriveOfferKind.Skin3DAndEpicHull)
                {
                    if (_activeRunTestDrive.Skin3D != null) runSkin = _activeRunTestDrive.Skin3D;
                    if (_activeRunTestDrive.EpicHull != null) startHull = _activeRunTestDrive.EpicHull;
                }
            }

            TankAssembler.Assemble(startHull, startTurret, startWeapon, runSkin, Skins.CustomColor);
            TankMovement.SetLocomotionType(TankAssembler.CurrentLocomotionType);
            Mythic.Init(TankAssembler);
            Mythic.ResetCooldowns();
            HullAbility?.ResetForNewRun();
            RunMechanics?.ResetForNewRun();
            SpawnEquippedDroneForRun();
            RefreshSynergies(notifyChanges: false);
            RebuildStats();
            PlayerHealth.Init(TankAssembler, Stats.Get(StatType.MaxHp));

            if (biomeStreamer != null && lvl.biome != null)
            {
                biomeStreamer.SetBiomeAndReset(lvl.biome, Vector3.zero);
            }

            Waves.BeginLevel(lvl, isEndlessRun);
            bool dronesUnlockedForEvents = (FeatureUnlocks != null && FeatureUnlocks.AreDronesUnlocked) ||
                                           (YG2.saves != null && YG2.saves.dronesUnlocked);
            MidRunEvents?.BeginRun(lvl, isEndlessRun, dronesUnlockedForEvents, IsStockTankChallengeActive(), IsHealingDisabledByChallenge);

            if (cameraRig != null)
            {
                cameraRig.SetHangarMode(false);
            }

            PublishHudSnapshot();
            if (_hasActiveChallenge && _activeChallengeDef.TargetBossKills > 0)
            {
                EventBus.Publish(new ChallengeProgressChangedEvent
                {
                    Progress = 0,
                    Target = _activeChallengeDef.TargetBossKills
                });
            }
            bool needsTutorial = YG2.saves != null && !YG2.saves.tutorialCompleted;
            if (needsTutorial)
            {
                // Неблокирующий туториал в 1-м бою: запускаем арену сразу с HUD-плашкой управления.
                IsTutorialHintActive = true;
                boot.SetAppState(AppState.Playing);
            }
            else
            {
                boot.SetAppState(AppState.IntroDialogue);
                if (!Dialogues.TryPlaySequence(lvl.introDialogue, true, () =>
                    {
                        if (boot != null && boot.CurrentState == AppState.IntroDialogue)
                        {
                            boot.SetAppState(AppState.Playing);
                        }
                    }))
                {
                    boot.SetAppState(AppState.Playing);
                }
            }
        }

        public bool ResolveIsMobileForTutorial()
        {
#if UNITY_EDITOR
            if (debugTutorialPlatformOverride == TutorialPlatformOverride.ForceMobile) return true;
            if (debugTutorialPlatformOverride == TutorialPlatformOverride.ForceDesktop) return false;
#endif
            var boot = GameBootstrapper.Instance;
            if (boot != null && boot.Platform != null && boot.Platform.IsMobile) return true;
            return YG2.envir != null && YG2.envir.isMobile;
        }

        public bool TryStartTutorialDialogue()
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null || Dialogues == null || Dialogues.IsPlaying) return false;
            if (YG2.saves != null && YG2.saves.tutorialCompleted) return false;

            boot.SetAppState(AppState.IntroDialogue);
            bool started = TryStartTutorialDialogue(ResolveIsMobileForTutorial(), () =>
            {
                MarkTutorialCompletedAndSave();
                if (boot != null && boot.CurrentState == AppState.IntroDialogue)
                {
                    boot.SetAppState(AppState.Playing);
                }
            });
            if (!started)
            {
                MarkTutorialCompletedAndSave();
                boot.SetAppState(AppState.Playing);
            }
            return started;
        }

        public bool TryStartTutorialDialogue(bool isMobile, System.Action onCompleted = null)
        {
            if (Dialogues == null)
            {
                onCompleted?.Invoke();
                return false;
            }

            bool isTwinStick = YG2.saves != null && YG2.saves.twinStickMode;
            bool twinStickAutoFire = YG2.saves != null && YG2.saves.twinStickAutoFire;

            string line1Key;
            if (isMobile)
            {
                line1Key = isTwinStick ? "tut_line1_mobile_twinstick" : "tut_line1_mobile_autoaim";
            }
            else if (!isTwinStick)
            {
                line1Key = "tut_line1_desktop_autoaim";
            }
            else
            {
                line1Key = twinStickAutoFire ? "tut_line1_desktop_twinstick_autofire" : "tut_line1_desktop_twinstick";
            }

            _dialogueLinesBuffer.Clear();
            _dialogueLinesBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_commander_name",
                SpeakerRoleLocKey = "speaker_commander_role",
                TextLocKey = line1Key,
                PortraitKey = DialoguePortraitProvider.CommanderNeutral,
                AccentColor = new Color(0.055f, 0.647f, 0.914f, 1f)
            });
            _dialogueLinesBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_engineer_name",
                SpeakerRoleLocKey = "speaker_engineer_role",
                TextLocKey = "tut_line2_engineer_loot",
                PortraitKey = DialoguePortraitProvider.EngineerNeutral,
                AccentColor = new Color(0.984f, 0.749f, 0.141f, 1f)
            });
            _dialogueLinesBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_commander_name",
                SpeakerRoleLocKey = "speaker_commander_role",
                TextLocKey = "tut_line3_commander_boss",
                PortraitKey = DialoguePortraitProvider.CommanderAlert,
                AccentColor = new Color(0.961f, 0.620f, 0.043f, 1f)
            });
            _dialogueLinesBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_engineer_name",
                SpeakerRoleLocKey = "speaker_engineer_role",
                TextLocKey = "tut_line4_engineer_ready",
                PortraitKey = DialoguePortraitProvider.EngineerHappy,
                AccentColor = new Color(0.063f, 0.725f, 0.506f, 1f)
            });

            return Dialogues.TryPlayRuntimeSequence(null, _dialogueLinesBuffer, false, onCompleted);
        }

        public void CompleteNonBlockingTutorialHint()
        {
            IsTutorialHintActive = false;
            MarkTutorialCompletedAndSave();
        }

        private void MarkTutorialCompletedAndSave()
        {
            if (YG2.saves != null && !YG2.saves.tutorialCompleted)
            {
                YG2.saves.tutorialCompleted = true;
            }
            GameBootstrapper.Instance?.Platform?.SaveProgress(true);
        }

        public void ReturnToHangar(bool withInterstitialPause = true)
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null) return;

            void GoHangar()
            {
                if (!_runCompletionCountedThisRun && RunTime > 0f)
                {
                    // Досрочный выход через паузу: финализируем забег (XP пропуска, рекорды) до очистки челлендж-состояния.
                    RecordRunCompletedIfNeeded();
                    DailyContracts?.FlushRunProgress(RunTime, GetRunDroneDamage(), isRunEnd: true, saveImmediately: false);
                    CommanderPass?.AwardXpForRunEnd(isVictory: false, isEndless: Waves != null && Waves.IsEndlessMode, isChallenge: _hasActiveChallenge, threatLevel: ActiveRunThreatLevel, survivalSeconds: RunTime, endlessBossKills: _endlessBossKillsThisRun, saveImmediately: false);
                    SaveRunRecords();
                }
                Achievements?.FlushCombatCounters(saveIfDirty: true);
                DailyContracts?.FlushRunProgress(RunTime, GetRunDroneDamage(), isRunEnd: false, saveImmediately: true);
                CleanupRunEntities();
                TestDrive?.RollNewOfferForHangarVisit();
                if (hangarPodium != null)
                {
                    hangarPodium.SetHangarVisible(true);
                    hangarPodium.RefreshSkin(Skins.DisplayedSkin, Skins.DisplayedCustomColor);
                }
                if (cameraRig != null) cameraRig.SetHangarMode(true);
                boot.SetAppState(AppState.HangarHub);
                Drones?.SyncFromSaves(saveIfChanged: true);
                TryStartHangarPostDialogueChain();
            }

            if (withInterstitialPause)
            {
                boot.Platform.ShowInterstitialAtLogicalPause(GoHangar);
            }
            else
            {
                GoHangar();
            }
        }

        private void CleanupRunEntities()
        {
            _runGenerationId++;
            ClearAppliedTestDriveIfNeeded();
            ClearActiveChallengeState(clearLastRunChallenge: true);
            Dialogues?.Cancel();
            Waves.ClearAllEnemies();
            Waves.ResetAllBossesAndTimers();
            Waves.ResetChallengeModifiers();
            Waves.ResetThreatModifiers();
            PlayerHealth?.SetHealingDisabled(false);
            MidRunEvents?.DeactivateAndCleanup();
            if (biomeStreamer != null) biomeStreamer.ClearWorld();
            GameBootstrapper.Instance?.Pools?.ReleaseAllActive();
            _newWeaponsRig.ReleaseAllActive();
            EnemyProjectile3D.ClearActiveRegistry();
            Mythic?.ResetTacticalTurretState();
            _trackDustPool.ReleaseAll();
            _hitSparkPool.ReleaseAll();
            CombatTargetRegistry.ClearAll();
            DroneController?.Deactivate();
            HullAbility?.Deactivate();
            RunMechanics?.Deactivate();
            CurrentKillStreak = 0;
            KillStreakTimer = 0f;
            _lastKillStreakTier = 0;
            _wasPlayingLastFrame = false;
            DroneParticipatedThisRun = false;
            RunActiveDroneData = null;
            IsTutorialHintActive = false;
            EventBus.Publish(new BossStateEvent { IsActive = false });
            if (playerTankRoot != null) playerTankRoot.gameObject.SetActive(false);
        }

        private void Update()
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null) return;

            AppState state = boot.CurrentState;
            Keyboard kb = Keyboard.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (state == AppState.Playing) boot.SetAppState(AppState.Paused);
                else if (state == AppState.Paused) boot.SetAppState(AppState.Playing);
            }

            if (state != AppState.Playing)
            {
                _wasPlayingLastFrame = false;
                return;
            }

            if (!_wasPlayingLastFrame)
            {
                _wasPlayingLastFrame = true;
                HullAbility?.SetInputGrace(0.18f);
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            RunTime += dt;
            TickKillStreakTimer(dt);

            // 1. Заполняем пространственную сетку (0 аллокаций)
            boot.EnemyGrid.Clear();
            Waves.PopulateGrid();
            MidRunEvents?.RegisterActiveTargetInGrid();
            biomeStreamer?.RegisterExplosivesInSpatialGrid();

            // 2. Обновляем движение и мир
            TankHullData activeHull = TankAssembler.HullData;
            HullLocomotionType loco = activeHull != null ? activeHull.locomotionType : HullLocomotionType.Tracked;
            float hullTurn = activeHull != null ? activeHull.turnSpeedDegPerSec : 420f;
            float hullRadius = activeHull != null ? activeHull.colliderHalfExtent : 1.15f;

            bool isMobile = boot.Platform != null && boot.Platform.IsMobile;
            bool wasMoving = TankMovement.IsMoving;
            HullAbility?.TickAbility(dt, isMobile);

            if (HullAbility == null || !HullAbility.IsMovementOverridden)
            {
                TankMovement.TickMovement(
                    Stats.Get(StatType.MoveSpeed),
                    hullTurn,
                    hullRadius,
                    dt,
                    loco,
                    TankAssembler.WalkerAnimator,
                    Mythic.SiegeCrouchOffsetY);
            }

            Mythic.TickHullPassives(
                TankMovement.IsMoving,
                TankMovement.MoveDirection,
                TankMovement.CurrentSpeedRatio,
                boot.EnemyGrid,
                dt,
                out bool hullStatDirty,
                out bool triggerSeismic,
                out bool triggerIonTrail,
                out bool triggerRepulsor);

            if (hullStatDirty || (wasMoving != TankMovement.IsMoving && activeHull != null && activeHull.mythicAbility == MythicAbilityId.HullLightMomentum))
            {
                RebuildStats();
            }

            if (triggerSeismic)
            {
                TankAssembler.WalkerAnimator?.TriggerStompDip(0.14f);
                ExecuteKnockbackWavePulse(
                    playerTankRoot.position,
                    5.2f,
                    Stats.Get(StatType.Damage) * 2.2f,
                    2.8f,
                    new Color(1f, 0.62f, 0.18f, 1f),
                    0.34f,
                    0.22f);
            }

            if (triggerIonTrail)
            {
                Vector3 trailDir = TankMovement.MoveDirection.sqrMagnitude > 0.01f
                    ? TankMovement.MoveDirection
                    : playerTankRoot.forward;
                SpawnPlayerIonZone(
                    playerTankRoot.position - trailDir * (hullRadius * 0.85f),
                    1.65f,
                    2.75f,
                    Stats.Get(StatType.Damage) * 0.65f,
                    0.45f);
            }

            if (triggerRepulsor)
            {
                ExecuteKnockbackWavePulse(
                    playerTankRoot.position,
                    5.5f,
                    Stats.Get(StatType.Damage) * 1.8f,
                    3.8f,
                    new Color(0.22f, 0.85f, 1f, 1f),
                    0.30f,
                    0.18f);
            }

            bool isAegisShieldHull = activeHull != null && activeHull.mythicAbility == MythicAbilityId.HullHoverAegisKineticShield;
            PlayerHealth.SetIncomingDamageMultiplier(Mythic.IsSiegeAnchorActive ? 0.75f : 1f);
            PlayerHealth.TickKineticShield(isAegisShieldHull, TankMovement.IsMoving, 0.25f, dt);

            biomeStreamer?.UpdateChunksAround(playerTankRoot.position);

            // 3. Башня, стрельба, здоровье, визуальная подвеска и мифики
            TankAim.TickAimAndFire(Stats, Mythic, boot.EnemyGrid, isMobile, SpawnPlayerProjectileFromTurret, FirePlayerRailBeam, dt);
            TankWeaponData activeWeapon = TankAssembler.WeaponData;
            WeaponFireArchetype activeArch = activeWeapon != null ? activeWeapon.fireArchetype : WeaponFireArchetype.Kinetic;
            bool weaponHasMythic = activeWeapon != null && activeWeapon.rarity == Rarity.Mythic && activeWeapon.mythicAbility != MythicAbilityId.None;
            _newWeaponsRig.Tick(
                activeArch,
                TankAim.IsFiringActive,
                TankAim.LastMuzzleWorldPos,
                TankAim.AimForward,
                Stats.Get(StatType.Damage),
                Stats.Get(StatType.CritChance),
                Stats.Get(StatType.CritDamage),
                weaponHasMythic,
                TankAssembler.TurretData,
                dt);
            PlayerHealth.TickHealth(Stats.Get(StatType.Regen), dt);
            float hullLiftY = HullAbility != null ? HullAbility.VisualLiftOffsetY : 0f;
            TankMovement.TickVisualSuspension(TankAssembler.HullRoot, PlayerHealth.CurrentRecoilPitch, dt, loco, TankAssembler.WalkerAnimator, hullLiftY);
            Mythic.TickMythics(
                Stats,
                boot.EnemyGrid,
                _cachedOnSpawnMine,
                _cachedOnAuxTurretFire,
                _cachedOnThornsPulse,
                _cachedOnMythicRailBeam,
                _cachedOnOrbitalStrike,
                _cachedOnCircularNova,
                _cachedOnRequestStatRebuild,
                dt);
            Mythic.TickTacticalTurrets(
                boot.EnemyGrid,
                Waves.ActiveBoss,
                dt,
                out bool turretStatDirty,
                out bool triggerPulseDischarge,
                out bool triggerOrbitalStrike,
                out bool orbitalIsFollowUp,
                out Vector3 orbitalTargetPos);

            if (turretStatDirty)
            {
                RebuildStats();
            }

            if (triggerPulseDischarge)
            {
                ExecutePulseCoreDischarge(TankAssembler.TurretData);
            }

            if (triggerOrbitalStrike)
            {
                ExecuteTacticalOrbitalBeacon(TankAssembler.TurretData, orbitalTargetPos, orbitalIsFollowUp);
            }

            DroneController?.TickDrone(dt);
            if (RunMechanics != null)
            {
                RunMechanics.TickMechanics(dt, out bool mechStatDirty);
                if (mechStatDirty)
                {
                    RebuildStats();
                }
            }

            // 4. Враги, Босс и динамические события
            if (boot.CurrentState == AppState.Playing && PlayerHealth != null && !PlayerHealth.IsDead)
            {
                Waves.TickDirector(RunTime, dt);
                if (boot.CurrentState == AppState.Playing && PlayerHealth != null && !PlayerHealth.IsDead)
                {
                    MidRunEvents?.TickEvents(RunTime, dt);
                }
            }
            _hitSparkPool.Tick(dt);
        }

        public void TriggerActiveMythicButton()
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.CurrentState != AppState.Playing) return;
            Mythic.ActivateWeaponMythic(
                Stats,
                boot.EnemyGrid,
                FireMythicRailBeam,
                ExecuteOrbitalCannonStrike,
                ExecuteCircularNova,
                RebuildStats);
        }

        public void TriggerHullTacticalAbilityButton()
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.CurrentState != AppState.Playing) return;
            HullAbility?.TryActivate();
        }

        public static int ResolveKillStreakTier(int streak)
        {
            if (streak >= 100) return 4;
            if (streak >= 50) return 3;
            if (streak >= 25) return 2;
            if (streak >= 10) return 1;
            return 0;
        }

        public float GetKillStreakScoreMultiplier()
        {
            return ResolveKillStreakTier(CurrentKillStreak) switch
            {
                4 => 2.00f,
                3 => 1.60f,
                2 => 1.35f,
                1 => 1.15f,
                _ => 1.00f
            };
        }

        public float GetKillStreakFireRateBonus()
        {
            return ResolveKillStreakTier(CurrentKillStreak) switch
            {
                4 => 0.20f,
                3 => 0.15f,
                2 => 0.10f,
                1 => 0.05f,
                _ => 0f
            };
        }

        private void RegisterKillForStreak()
        {
            CurrentKillStreak++;
            if (CurrentKillStreak > MaxKillStreakThisRun)
            {
                MaxKillStreakThisRun = CurrentKillStreak;
            }
            KillStreakTimer = KillStreakDecaySeconds;

            int tier = ResolveKillStreakTier(CurrentKillStreak);
            DailyContracts?.RecordKillStreak(CurrentKillStreak);
            if (tier != _lastKillStreakTier)
            {
                _lastKillStreakTier = tier;
                RebuildStats();
            }
        }

        private void TickKillStreakTimer(float dt)
        {
            if (CurrentKillStreak <= 0) return;
            KillStreakTimer -= dt;
            if (KillStreakTimer <= 0f)
            {
                KillStreakTimer = 0f;
                CurrentKillStreak = 0;
                if (_lastKillStreakTier != 0)
                {
                    _lastKillStreakTier = 0;
                    RebuildStats();
                }
            }
        }

        public void RefreshSynergies(bool notifyChanges)
        {
            TankHullData h = TankAssembler != null ? TankAssembler.HullData : null;
            TankTurretData t = TankAssembler != null ? TankAssembler.TurretData : null;
            TankWeaponData w = TankAssembler != null ? TankAssembler.WeaponData : null;
            DroneData d = RunActiveDroneData;
            if (d == null && DroneController != null && DroneController.IsDroneActive)
            {
                d = DroneController.ActiveDroneData;
            }
            Synergies.Evaluate(h, t, w, d, notifyChanges);
            ActiveSynergyBonuses = Synergies.Bonuses;
            if (Synergies.ActiveCount > 0)
            {
                DailyContracts?.RecordSynergyActivated();
            }
            HullAbility?.SetCooldownMultiplier(1f - ActiveSynergyBonuses.HullAbilityCooldownReductionPct);
        }

        public void RebuildStats()
        {
            ChallengePassiveBonuses passiveBonuses = SpecialChallenges != null
                ? SpecialChallenges.GetPassiveBonuses()
                : default;
            float challengeHpMult = _hasActiveChallenge ? _activeChallengeDef.PlayerMaxHpMult : 1f;
            float challengeDmgMult = _hasActiveChallenge ? _activeChallengeDef.PlayerDamageMult : 1f;
            bool challengeDisableHeal = _hasActiveChallenge && _activeChallengeDef.DisableHealing;

            Stats.Rebuild(
                TankAssembler.HullData,
                TankAssembler.TurretData,
                TankAssembler.WeaponData,
                _pickedCards,
                _pickedCardStacks,
                catalog != null ? catalog.metaUpgrades : null,
                HangarUpgrades?.GetAlignedLevelsForCatalog(),
                YG2.saves != null && YG2.saves.hasDoubleScrapMultiplier,
                TankAssembler.HullData != null && TankAssembler.HullData.mythicAbility == MythicAbilityId.HullLightMomentum && TankMovement.IsMoving,
                Mythic != null && Mythic.IsBuffActive,
                Mythic != null ? Mythic.ActiveWeaponMythic : MythicAbilityId.None,
                passiveBonuses,
                challengeHpMult,
                challengeDmgMult,
                challengeDisableHeal,
                Mythic != null ? Mythic.StriderFireRateCharge01 : 0f,
                Mythic != null && Mythic.IsSiegeAnchorActive,
                Mythic != null ? Mythic.PulseDefuseFireRateBonus : 0f,
                RunMechanics != null ? RunMechanics.KillAdrenalineFireRateBonus : 0f,
                GetKillStreakFireRateBonus(),
                Synergies.Bonuses,
                _activeRunThreatMods.ScrapMult);

            PlayerHealth?.SyncMaxHpAndArmor(Stats.Get(StatType.MaxHp), Stats.Get(StatType.Armor));
        }

        private void HandleArchetypeWeaponShot(
            WeaponFireArchetype arch,
            Vector3 muzzlePos,
            Vector3 baseDir,
            int count,
            float projSpeed,
            float damage,
            bool isCrit,
            float critChance,
            float critDmgBonus,
            bool forceCrit,
            float blastBonus,
            bool hasMythic,
            bool isEcho)
        {
            _newWeaponsRig.FireArchetypeShot(arch, muzzlePos, baseDir, count, projSpeed, damage, isCrit, critChance, critDmgBonus, forceCrit, blastBonus, hasMythic, isEcho);
        }

        private void SpawnPlayerProjectileFromTurret(Vector3 pos, Vector3 velocity, float dmg, bool crit, int pierce, float blast, float scaleMult, Vector3 turretCenter)
        {
            SpawnPlayerProjectile(pos, velocity, dmg, crit, pierce, blast, scaleMult, turretCenter);
        }

        private void SpawnPlayerProjectile(Vector3 pos, Vector3 velocity, float dmg, bool crit, int pierce, float blast, float scaleMult, Vector3? muzzleCheckOrigin = null)
        {
            var pools = GameBootstrapper.Instance.Pools;
            var grid = GameBootstrapper.Instance.EnemyGrid;
            if (projectilePlayerPrefab == null || pools == null) return;
            var p = pools.Get<Projectile3D>(projectilePlayerPrefab, pos, Quaternion.identity);
            int ricochets = RunMechanics != null ? RunMechanics.GetRicochetCount() : 0;
            if (p != null) p.Launch(pools, grid, explosionPrefab, velocity, dmg, crit, pierce, blast, scaleMult, _obstacleMask, muzzleCheckOrigin, _hitSparkPool, ricochets);
        }

        private void FirePlayerRailBeam(Vector3 origin, Vector3 dir, float dmg, bool isCrit)
        {
            var pools = GameBootstrapper.Instance.Pools;
            var grid = GameBootstrapper.Instance.EnemyGrid;
            dir.y = 0f;
            dir.Normalize();

            HitTargetsAlongRay(grid, origin - dir * 1.5f, dir, 29.5f, 0.9f, dmg, isCrit, false);

            if (railBeamPrefab != null && pools != null)
            {
                var beam = pools.Get<RailBeam3D>(railBeamPrefab, origin, Quaternion.identity);
                if (beam != null) beam.Fire(pools, origin, origin + dir * 28f, new Color(0.25f, 0.95f, 1f), 0.25f, 0.16f);
            }
        }

        private void FireMythicRailBeam(Vector3 origin, Vector3 dir, float dmg)
        {
            var pools = GameBootstrapper.Instance.Pools;
            var grid = GameBootstrapper.Instance.EnemyGrid;
            dir.y = 0f;
            dir.Normalize();

            HitTargetsAlongRay(grid, origin, dir, 30f, 1.4f, dmg, true, true, DamageSourceCategory.AbilitiesAndMythic);
            if (railBeamPrefab != null && pools != null)
            {
                var beam = pools.Get<RailBeam3D>(railBeamPrefab, origin, Quaternion.identity);
                if (beam != null) beam.Fire(pools, origin, origin + dir * 30f, new Color(1f, 0.25f, 0.35f), 0.52f, 0.28f);
            }
            cameraRig?.AddTrauma(0.35f);
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
        }

        private void HitTargetsAlongRay(SpatialHashGridXZ grid, Vector3 start, Vector3 dir, float length, float halfWidth, float dmg, bool isCrit, bool isMythicBeam = false, DamageSourceCategory damageSource = DamageSourceCategory.MainWeapon)
        {
            if (grid == null) return;
            Color sparkPrimary = isMythicBeam ? new Color(1f, 0.35f, 0.42f, 1f) : new Color(0.45f, 0.98f, 1f, 1f);
            Color sparkSecondary = isMythicBeam ? new Color(1f, 0.85f, 0.35f, 1f) : new Color(1f, 1f, 1f, 1f);
            int sparkCount = isMythicBeam ? 7 : 5;
            float sparkIntensity = isMythicBeam ? 1.35f : 1.15f;

            DamageSourceCategory prevSrc = ActiveDamageSource;
            ActiveDamageSource = damageSource;
            Vector3 mid = start + dir * (length * 0.5f);
            int count = grid.QueryRadiusNonAlloc(mid.x, mid.z, length * 0.55f, _abilityHitBuffer);
            for (int i = 0; i < count; i++)
            {
                ICombatTarget t = CombatTargetRegistry.Get(_abilityHitBuffer[i]);
                if (t == null || !t.IsTargetAlive) continue;
                Vector3 to = t.TargetPosition - start;
                to.y = 0f;
                float proj = Vector3.Dot(to, dir);
                if (proj < -0.5f || proj > length) continue;
                Vector3 perp = to - dir * proj;
                float hitW = halfWidth + t.TargetHitRadius;
                if (perp.sqrMagnitude <= hitW * hitW)
                {
                    Vector3 hitPos = start + dir * Mathf.Max(0f, proj);
                    hitPos.y = Mathf.Max(0.75f, t.TargetPosition.y + 0.6f);
                    t.ApplyDamage(dmg, isCrit);
                    PlayerDroneController3D.NotifyWeaponDamageDealt(t, dmg, isCrit);
                    _hitSparkPool.SpawnColoredHit(hitPos, dir, sparkPrimary, sparkSecondary, sparkCount, sparkIntensity);
                }
            }
            ActiveDamageSource = prevSrc;
        }

        private void SpawnMine(Vector3 pos, float dmg)
        {
            var pools = GameBootstrapper.Instance.Pools;
            var grid = GameBootstrapper.Instance.EnemyGrid;
            if (minePrefab == null || pools == null) return;
            pos.y = 0.08f;
            var mine = pools.Get<Mine3D>(minePrefab, pos, Quaternion.identity);
            if (mine != null) mine.Arm(pools, grid, explosionPrefab, dmg);
        }

        private void ExecuteThornsPulse(Vector3 center, float radius, float dmg)
        {
            var grid = GameBootstrapper.Instance.EnemyGrid;
            if (grid == null) return;
            DamageSourceCategory prevSrc = ActiveDamageSource;
            ActiveDamageSource = DamageSourceCategory.AbilitiesAndMythic;
            int count = grid.QueryRadiusNonAlloc(center.x, center.z, radius, _abilityHitBuffer);
            for (int i = 0; i < count; i++)
            {
                ICombatTarget t = CombatTargetRegistry.Get(_abilityHitBuffer[i]);
                if (t != null && t.IsTargetAlive)
                {
                    t.ApplyDamage(dmg, false);
                    PlayerDroneController3D.NotifyWeaponDamageDealt(t, dmg, false);
                }
            }
            ActiveDamageSource = prevSrc;
        }

        private void ExecuteKnockbackWavePulse(
            Vector3 center,
            float radius,
            float dmg,
            float knockbackDist,
            Color ringColor,
            float ringDuration,
            float cameraTrauma,
            DamageSourceCategory damageSource = DamageSourceCategory.AbilitiesAndMythic)
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null) return;
            var grid = boot.EnemyGrid;
            if (grid != null)
            {
                DamageSourceCategory prevSrc = ActiveDamageSource;
                ActiveDamageSource = damageSource;
                int count = grid.QueryRadiusNonAlloc(center.x, center.z, radius, _abilityHitBuffer);
                for (int i = 0; i < count; i++)
                {
                    ICombatTarget t = CombatTargetRegistry.Get(_abilityHitBuffer[i]);
                    if (t == null || !t.IsTargetAlive) continue;

                    t.ApplyDamage(dmg, false);
                    PlayerDroneController3D.NotifyWeaponDamageDealt(t, dmg, false);

                    if (knockbackDist > 0.01f && t is HoverEnemyController3D enemy)
                    {
                        Vector3 push = enemy.TargetPosition - center;
                        push.y = 0f;
                        if (push.sqrMagnitude < 0.0001f) push = Vector3.forward;
                        enemy.ApplyKnockback(push, knockbackDist);
                    }
                }
                ActiveDamageSource = prevSrc;
            }

            if (shockwaveRingPrefab != null && boot.Pools != null)
            {
                Vector3 ringPos = new Vector3(center.x, 0.14f, center.z);
                ShockwaveRingVfx3D ring = boot.Pools.Get<ShockwaveRingVfx3D>(shockwaveRingPrefab, ringPos, Quaternion.Euler(90f, 0f, 0f));
                if (ring != null)
                {
                    ring.Play(boot.Pools, 1.0f, radius * 2.05f, ringColor, ringDuration);
                }
            }

            if (cameraTrauma > 0f) cameraRig?.AddTrauma(cameraTrauma);
            boot.Audio?.PlayExplosion();
        }

        private void SpawnPlayerIonZone(Vector3 worldPos, float radius, float duration, float tickDamage, float tickInterval)
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.Pools == null || telegraphPrefab == null) return;
            worldPos.y = 0.045f;
            TelegraphZone3D zone = boot.Pools.Get<TelegraphZone3D>(telegraphPrefab, worldPos, Quaternion.identity);
            if (zone != null)
            {
                zone.ShowPlayerIonZone(
                    boot.Pools,
                    boot.EnemyGrid,
                    worldPos,
                    radius,
                    duration,
                    tickDamage,
                    tickInterval,
                    new Color(0.18f, 0.90f, 1.0f, 1f));
            }
        }

        private TankHullData ResolveStartingHull()
        {
            if (catalog == null) return null;
            string savedHullId = YG2.saves != null ? YG2.saves.equippedHullId : null;
            if (!string.IsNullOrEmpty(savedHullId))
            {
                TankHullData found = catalog.FindHullByIdOrArchetype(savedHullId);
                if (found != null) return found;
            }
            return catalog.defaultHull;
        }

        private void HandlePlayerTankDamaged()
        {
            Mythic?.NotifyPlayerTookDamage();
            RunMechanics?.NotifyPlayerTookHpDamage();
        }

        private void ExecutePulseCoreDischarge(TankTurretData turret)
        {
            if (turret == null || playerTankRoot == null) return;
            var boot = GameBootstrapper.Instance;
            if (boot == null) return;

            Vector3 center = playerTankRoot.position;
            float radius = Mathf.Max(2.5f, turret.pulseRadius);
            float dmg = Stats.Get(StatType.Damage) * Mathf.Max(0.5f, turret.pulseDamageMultiplier);
            float knockback = Mathf.Max(0f, turret.pulseKnockbackDistance);

            ExecuteKnockbackWavePulse(
                center,
                radius,
                dmg,
                knockback,
                new Color(0.20f, 0.92f, 1.0f, 1f),
                0.34f,
                0.24f,
                DamageSourceCategory.TacticalTurret);

            TankAssembler?.TacticalTurretAnimator?.TriggerPulseDischargeFlash();

            // Мифический бонус PulseCore («Защитный сброс»): уничтожает вражеские снаряды в радиусе и ускоряет стрельбу
            if (turret.mythicAbility == MythicAbilityId.TurretPulseCoreDefuse)
            {
                EnemyProjectile3D.DestroyInRadius(center, radius, boot.Pools, explosionPrefab);
                if (Mythic != null)
                {
                    Mythic.ActivatePulseDefuseBuff(Mathf.Max(0.5f, turret.mythicDefuseBuffDuration));
                    RebuildStats();
                }
            }
        }

        private void ExecuteTacticalOrbitalBeacon(TankTurretData turret, Vector3 targetPos, bool isFollowUp)
        {
            if (turret == null) return;
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.Pools == null || telegraphPrefab == null) return;

            int runGen = _runGenerationId;
            float radius = Mathf.Max(1.8f, turret.orbitalRadius);
            float telegraphDur = isFollowUp
                ? Mathf.Clamp(turret.orbitalTelegraphDuration * 0.5f, 0.25f, 0.5f)
                : Mathf.Max(0.25f, turret.orbitalTelegraphDuration);
            float dmg = Stats.Get(StatType.Damage) * Mathf.Max(1f, turret.orbitalDamageMultiplier);
            bool isMythicDouble = turret.mythicAbility == MythicAbilityId.TurretOrbitalDoubleStrike;
            float secondDelay = Mathf.Max(0.2f, turret.mythicSecondStrikeDelay);
            float scorchDur = Mathf.Max(1.0f, turret.mythicScorchDuration);
            float scorchTick = Mathf.Max(0.2f, turret.mythicScorchTickInterval);
            float scorchDmg = Stats.Get(StatType.Damage) * Mathf.Max(0.1f, turret.mythicScorchDamageMultiplier);

            // Дружественный циан/янтарный телеграф (явно отличается от красного вражеского телеграфа)
            Color beaconColor = isFollowUp
                ? new Color(1.0f, 0.68f, 0.16f, 1f)
                : new Color(0.18f, 0.88f, 1.0f, 1f);

            TelegraphZone3D tz = boot.Pools.Get<TelegraphZone3D>(telegraphPrefab, targetPos, Quaternion.identity);
            tz?.Show(boot.Pools, targetPos, radius, telegraphDur, beaconColor, pos =>
            {
                var curBoot = GameBootstrapper.Instance;
                if (curBoot == null || runGen != _runGenerationId || curBoot.CurrentState != AppState.Playing) return;

                PoolService pools = curBoot.Pools;
                SpatialHashGridXZ grid = curBoot.EnemyGrid;
                if (grid != null)
                {
                    DamageSourceCategory prevSrc = ActiveDamageSource;
                    ActiveDamageSource = DamageSourceCategory.TacticalTurret;
                    int count = grid.QueryRadiusNonAlloc(pos.x, pos.z, radius, _abilityHitBuffer);
                    for (int i = 0; i < count; i++)
                    {
                        ICombatTarget t = CombatTargetRegistry.Get(_abilityHitBuffer[i]);
                        if (t != null && t.IsTargetAlive)
                        {
                            t.ApplyDamage(dmg, true);
                            PlayerDroneController3D.NotifyWeaponDamageDealt(t, dmg, true);
                        }
                    }
                    ActiveDamageSource = prevSrc;
                }

                // Вертикальный орбитальный луч с неба (пулированный RailBeam3D)
                if (railBeamPrefab != null && pools != null)
                {
                    RailBeam3D beam = pools.Get<RailBeam3D>(railBeamPrefab, pos, Quaternion.identity);
                    if (beam != null)
                    {
                        Vector3 skyStart = new Vector3(pos.x, 26f, pos.z);
                        Vector3 groundEnd = new Vector3(pos.x, 0.05f, pos.z);
                        beam.Fire(pools, skyStart, groundEnd, beaconColor, radius * 0.42f, 0.38f);
                    }
                }

                if (explosionPrefab != null && pools != null)
                {
                    Explosion3D fx = pools.Get<Explosion3D>(explosionPrefab, new Vector3(pos.x, 0.45f, pos.z), Quaternion.identity);
                    if (fx != null) fx.Play(pools, radius * 1.15f, beaconColor, 0.32f);
                }

                if (shockwaveRingPrefab != null && pools != null)
                {
                    ShockwaveRingVfx3D ring = pools.Get<ShockwaveRingVfx3D>(shockwaveRingPrefab, new Vector3(pos.x, 0.14f, pos.z), Quaternion.Euler(90f, 0f, 0f));
                    if (ring != null) ring.Play(pools, 0.8f, radius * 2.1f, beaconColor, 0.36f);
                }

                // Мифический бонус Orbital («Двойная калибровка»): второй залп + выжженная DoT-зона
                if (isMythicDouble)
                {
                    if (!isFollowUp)
                    {
                        Mythic?.ScheduleOrbitalFollowUp(pos, secondDelay);
                    }

                    if (pools != null && telegraphPrefab != null)
                    {
                        Vector3 scorchPos = new Vector3(pos.x, 0.045f, pos.z);
                        TelegraphZone3D scorch = pools.Get<TelegraphZone3D>(telegraphPrefab, scorchPos, Quaternion.identity);
                        if (scorch != null)
                        {
                            scorch.ShowPlayerIonZone(
                                pools,
                                grid,
                                scorchPos,
                                radius * 0.92f,
                                scorchDur,
                                scorchDmg,
                                scorchTick,
                                new Color(1.0f, 0.50f, 0.12f, 1f),
                                DamageSourceCategory.TacticalTurret);
                        }
                    }
                }

                cameraRig?.AddTrauma(isFollowUp ? 0.36f : 0.42f);
                curBoot.Audio?.PlayExplosion();
            });
        }

        private void ExecuteOrbitalCannonStrike(Vector3 targetPos, float dmg)
        {
            var pools = GameBootstrapper.Instance.Pools;
            var grid = GameBootstrapper.Instance.EnemyGrid;
            if (telegraphPrefab == null || pools == null) return;

            var tz = pools.Get<TelegraphZone3D>(telegraphPrefab, targetPos, Quaternion.identity);
            tz?.Show(pools, targetPos, 4.5f, 0.45f, new Color(1f, 0.35f, 0.15f), pos =>
            {
                DamageSourceCategory prevSrc = ActiveDamageSource;
                ActiveDamageSource = DamageSourceCategory.AbilitiesAndMythic;
                int count = grid.QueryRadiusNonAlloc(pos.x, pos.z, 4.8f, _abilityHitBuffer);
                for (int i = 0; i < count; i++)
                {
                    ICombatTarget t = CombatTargetRegistry.Get(_abilityHitBuffer[i]);
                    if (t != null && t.IsTargetAlive)
                    {
                        t.ApplyDamage(dmg, true);
                        PlayerDroneController3D.NotifyWeaponDamageDealt(t, dmg, true);
                    }
                }
                ActiveDamageSource = prevSrc;
                if (explosionPrefab != null)
                {
                    var fx = pools.Get<Explosion3D>(explosionPrefab, pos + Vector3.up * 0.5f, Quaternion.identity);
                    if (fx != null) fx.Play(pools, 4.8f, new Color(1f, 0.4f, 0.15f), 0.35f);
                }
                cameraRig?.AddTrauma(0.45f);
                GameBootstrapper.Instance?.Audio?.PlayExplosion();
            });
        }

        private void ExecuteCircularNova(float baseDmg)
        {
            Vector3 origin = playerTankRoot.position + Vector3.up * 0.85f;
            float speed = Stats.Get(StatType.ProjectileSpeed);
            int pierce = Stats.GetInt(StatType.Pierce);
            float blast = Stats.Get(StatType.BlastRadius);
            for (int a = 0; a < 360; a += 15)
            {
                Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward;
                SpawnPlayerProjectile(origin, dir * speed, baseDmg * 1.4f, true, pierce, blast, 1.15f);
            }
            GameBootstrapper.Instance?.Audio?.PlayExplosion();
        }

        private void HandleEnemyProjectileRequested(Vector3 muzzle, Vector3 dir, float speed, float dmg)
        {
            var pools = GameBootstrapper.Instance.Pools;
            if (projectileEnemyPrefab == null || pools == null) return;
            var shot = pools.Get<EnemyProjectile3D>(projectileEnemyPrefab, muzzle, Quaternion.identity);
            if (shot != null) shot.Launch(pools, PlayerHealth, dir, speed, dmg, _obstacleMask, explosionPrefab);
        }

        private void HandleEnemyKilled(HoverEnemyController3D enemy, EnemyArchetypeData data, Vector3 pos)
        {
            Kills++;
            RegisterKillForStreak();
            int baseKillScore = Mathf.RoundToInt(10 + data.xpReward * 5f + (data.isMiniBoss ? 250f : 0f));
            Score += Mathf.RoundToInt(baseKillScore * GetKillStreakScoreMultiplier());
            Achievements?.NotifyEnemyKilled();
            if (DailyContracts != null)
            {
                TankWeaponData curWep = TankAssembler != null ? TankAssembler.WeaponData : null;
                bool isExpWeapon = curWep != null && (curWep.branch == PartBranch.Laser || curWep.branch == PartBranch.Plasma || curWep.branch == PartBranch.Rocket);
                HullLocomotionType curLoco = TankAssembler != null ? TankAssembler.CurrentLocomotionType : HullLocomotionType.Tracked;
                bool isWalkerOrHover = curLoco == HullLocomotionType.Walker || curLoco == HullLocomotionType.Hover;
                DailyContracts.RecordEnemyKill(data != null && data.isMiniBoss, isExpWeapon, isWalkerOrHover);
            }
            RunMechanics?.NotifyEnemyKilled(pos);

            if (data != null && data.isMiniBoss)
            {
                FeatureUnlocks?.NotifyFirstBossOrMiniBossDefeated();
                Achievements?.NotifyBossKilled();
                SpawnDroneShardsBurst(pos, RollMiniBossShardCount());
                if (_hasActiveChallenge && _activeChallengeDef.TargetBossKills > 0 && !HasEndlessBossCycle(_currentRunLevel))
                {
                    ActiveChallengeBossKills++;
                    EventBus.Publish(new ChallengeProgressChangedEvent
                    {
                        Progress = ActiveChallengeBossKills,
                        Target = _activeChallengeDef.TargetBossKills
                    });
                    if (ActiveChallengeBossKills >= _activeChallengeDef.TargetBossKills)
                    {
                        CompleteEndlessChallengeVictory();
                        return;
                    }
                }
            }

            var pools = GameBootstrapper.Instance.Pools;
            if (xpCrystalPrefab != null && pools != null)
            {
                GameObject go = pools.Get(xpCrystalPrefab, pos + Vector3.up * 0.35f, Quaternion.identity);
                GetOrAdd<SimplePickup3D>(go).InitXp(pools, PlayerHealth, Stats, data.xpReward, _cachedOnXpCrystalPickedUp);
            }

            if (scrapPickupPrefab != null && pools != null && Random.value <= data.scrapDropChance)
            {
                GameObject go = pools.Get(scrapPickupPrefab, pos + new Vector3(0.4f, 0.35f, 0f), Quaternion.identity);
                GetOrAdd<SimplePickup3D>(go).InitScrap(pools, PlayerHealth, Stats, data.scrapAmount, amt =>
                {
                    RunScrapEarned += amt;
                    HangarUpgrades?.AddScrap(amt);
                    Achievements?.NotifyScrapCollected(amt);
                    PublishKillsScore();
                });
            }

            if (!IsHealingDisabledByChallenge && medkitPrefab != null && pools != null && SimplePickup3D.ActiveMedkitCount < 10 && Random.value <= data.medkitDropChance)
            {
                GameObject go = pools.Get(medkitPrefab, pos + new Vector3(-0.4f, 0.35f, 0.2f), Quaternion.identity);
                GetOrAdd<SimplePickup3D>(go).InitMedkit(pools, PlayerHealth);
            }

            if (lootCratePrefab != null && pools != null)
            {
                bool isMiniBoss = data != null && data.isMiniBoss;
                bool shouldDrop = false;
                float dropProgressT = 0f;

                if (isMiniBoss)
                {
                    shouldDrop = true;
                }
                else if (LootPartCrate3D.ActiveRegularCrateCount < MaxActiveRegularCratesOnArena
                         && RunTime >= _nextRegularCrateAllowedTime)
                {
                    dropProgressT = GetNormalizedRunProgress();
                    float chanceMult = Mathf.Lerp(1.0f, 0.35f, dropProgressT);
                    float partChance = data != null ? data.partDropChance * chanceMult : 0f;
                    if (partChance > 0f && Random.value <= partChance)
                    {
                        shouldDrop = true;
                    }
                }

                if (shouldDrop)
                {
                    TankPartData rolled = RollPartForDrop(isMiniBoss);
                    if (rolled != null)
                    {
                        GameObject go = pools.Get(lootCratePrefab, pos + Vector3.up * 0.2f, Quaternion.identity);
                        GetOrAdd<LootPartCrate3D>(go).Init(pools, rolled, PlayerHealth, OpenPartComparison, isRegularEnemyDrop: !isMiniBoss);
                        if (!isMiniBoss)
                        {
                            _nextRegularCrateAllowedTime = RunTime + Mathf.Lerp(RegularCrateCooldownMin, RegularCrateCooldownMax, dropProgressT);
                        }
                    }
                }
            }

            PublishKillsScore();
        }

        private void HandleFinalBossTriggered(BossEncounterData bossData)
        {
            _reachedFinalBossPhaseThisRun = true;
            MidRunEvents?.HandleFinalBossSpawned();
            ShowBossIntroDialogue(bossData, isEndlessCyclicBoss: false);
        }

        private void HandleEndlessBossTriggered(BossEncounterData bossData)
        {
            if (bossData == null) return;
            string bossKey = !string.IsNullOrEmpty(bossData.bossId) ? bossData.bossId : bossData.name;
            if (!_shownEndlessBossIdsThisRun.Add(bossKey)) return;
            ShowBossIntroDialogue(bossData, isEndlessCyclicBoss: true);
        }

        private void BuildBossIntroLines(BossEncounterData bossData, bool isEndlessCyclicBoss)
        {
            float baseDurationSec = bossData.encounterDurationSeconds > 0f ? bossData.encounterDurationSeconds : 105f;
            float durationSec = baseDurationSec * (_hasActiveChallenge ? _activeChallengeDef.BossTimerMult : 1f);
            int totalSec = Mathf.Max(1, Mathf.CeilToInt(durationSec));
            string timerStr = $"{totalSec / 60:00}:{totalSec % 60:00}";

            bool deadlyEnrageTimeout = isEndlessCyclicBoss || bossData.timeoutBehavior == FinalBossTimeoutBehavior.DeadlyEnrage;
            string alertLocKey = deadlyEnrageTimeout ? "boss_timer_alert_endless" : "boss_timer_alert_mission";
            string bossPortraitKey = DialoguePortraitProvider.ResolveBossPortraitKey(bossData);
            string bossTauntKey = DialoguePortraitProvider.ResolveBossTauntLocKey(bossData);
            string bossDossierKey = DialoguePortraitProvider.ResolveBossTacticalLocKey(bossData);

            Color dangerAccent = new Color(0.937f, 0.267f, 0.267f, 1f);
            Color engineerAccent = new Color(0.984f, 0.749f, 0.141f, 1f);

            _dialogueLinesBuffer.Clear();
            // 1. Командир (тревога + предупреждение о таймере босса)
            _dialogueLinesBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_commander_name",
                SpeakerRoleLocKey = "speaker_commander_role",
                TextLocKey = alertLocKey,
                TextFormatArg0 = timerStr,
                PortraitKey = DialoguePortraitProvider.CommanderAlert,
                AccentColor = dangerAccent
            });
            // 2. Босс (собственная угрожающая реплика)
            _dialogueLinesBuffer.Add(new RuntimeDialogueLine
            {
                DirectSpeakerName = bossData.bossTitle.Get(),
                SpeakerRoleLocKey = "speaker_role_boss",
                TextLocKey = bossTauntKey,
                PortraitKey = bossPortraitKey,
                AccentColor = dangerAccent
            });
            // 3. Инженер (разбор параметров и механик босса по сканеру)
            _dialogueLinesBuffer.Add(new RuntimeDialogueLine
            {
                SpeakerNameLocKey = "speaker_engineer_name",
                SpeakerRoleLocKey = "speaker_engineer_role",
                TextLocKey = bossDossierKey,
                PortraitKey = DialoguePortraitProvider.EngineerNeutral,
                AccentColor = engineerAccent
            });
        }

        private void ShowBossIntroDialogue(BossEncounterData bossData, bool isEndlessCyclicBoss)
        {
            if (bossData == null || Dialogues == null) return;
            var boot = GameBootstrapper.Instance;
            if (boot == null) return;

            BuildBossIntroLines(bossData, isEndlessCyclicBoss);

            boot.SetAppState(AppState.BossIntroDialogue);
            if (!Dialogues.TryPlayRuntimeSequence(null, _dialogueLinesBuffer, false, () =>
                {
                    if (boot != null && boot.CurrentState == AppState.BossIntroDialogue)
                    {
                        boot.SetAppState(AppState.Playing);
                    }
                }))
            {
                if (boot.CurrentState == AppState.BossIntroDialogue)
                {
                    boot.SetAppState(AppState.Playing);
                }
            }
        }

        private void HandleFinalBossDefeated(BossEncounterData bossData, Vector3 deathPos)
        {
            RegisterKillForStreak();
            FeatureUnlocks?.NotifyFirstBossOrMiniBossDefeated();
            Achievements?.NotifyBossKilled();
            DailyContracts?.RecordFinalBossKill();
            RunMechanics?.NotifyEnemyKilled(deathPos);

            if (Waves.IsEndlessMode)
            {
                Score += Mathf.RoundToInt(2500 * GetKillStreakScoreMultiplier());
                int endlessScrap = Mathf.RoundToInt(bossData.rewardScrap * Stats.Get(StatType.ScrapGain));
                RunScrapEarned += endlessScrap;
                HangarUpgrades?.AddScrap(endlessScrap);
                Achievements?.NotifyScrapCollected(endlessScrap);

                if (_hasActiveChallenge && _activeChallengeDef.TargetBossKills > 0)
                {
                    ActiveChallengeBossKills++;
                    EventBus.Publish(new ChallengeProgressChangedEvent
                    {
                        Progress = ActiveChallengeBossKills,
                        Target = _activeChallengeDef.TargetBossKills
                    });
                    if (ActiveChallengeBossKills >= _activeChallengeDef.TargetBossKills)
                    {
                        PublishKillsScore();
                        CompleteEndlessChallengeVictory();
                        return;
                    }
                }

                var pools = GameBootstrapper.Instance != null ? GameBootstrapper.Instance.Pools : null;
                if (pools != null)
                {
                    if (lootCratePrefab != null)
                    {
                        TankPartData rolled = RollPartForDrop(true);
                        if (rolled != null)
                        {
                            GameObject crateGo = pools.Get(lootCratePrefab, deathPos + Vector3.up * 0.2f, Quaternion.identity);
                            GetOrAdd<LootPartCrate3D>(crateGo).Init(pools, rolled, PlayerHealth, OpenPartComparison);
                        }
                    }

                    if (!IsHealingDisabledByChallenge && medkitPrefab != null && SimplePickup3D.ActiveMedkitCount < 10)
                    {
                        GameObject medGo = pools.Get(medkitPrefab, deathPos + new Vector3(-0.8f, 0.35f, 0.4f), Quaternion.identity);
                        GetOrAdd<SimplePickup3D>(medGo).InitMedkit(pools, PlayerHealth);
                    }
                }

                _endlessBossKillsThisRun++;
                SpawnDroneShardsBurst(deathPos, RollFinalBossShardCount());
                PublishKillsScore();
                float bonusXp = Mathf.Max(35f, 25f + RunLevel * 8f);
                AddXp(bonusXp);
                return;
            }

            Waves.ResetAllBossesAndTimers();
            Waves.ResetChallengeModifiers();
            MidRunEvents?.DeactivateAndCleanup();
            PlayerHealth?.SetHealingDisabled(false);
            Score += Mathf.RoundToInt(2500 * GetKillStreakScoreMultiplier());
            int bonusScrap = Mathf.RoundToInt(bossData.rewardScrap * Stats.Get(StatType.ScrapGain));
            LevelConfigData lvl = _currentRunLevel != null ? _currentRunLevel : LevelProgression.GetSelectedLevel();
            if (lvl != null)
            {
                bonusScrap += Mathf.RoundToInt(lvl.completionScrapReward * Stats.Get(StatType.ScrapGain));
                if (!_hasActiveChallenge)
                {
                    LevelProgression.MarkLevelCompleted(lvl, ActiveRunThreatLevel);
                    if (!lvl.isEndlessMode && lvl.levelIndex == 4 && YG2.saves != null && !YG2.saves.hasSeenCampaignEpilogue)
                    {
                        _pendingCampaignEpilogue = true;
                    }
                }
            }

            if (_hasActiveChallenge && SpecialChallenges != null)
            {
                SpecialChallenges.MarkCompleted(_activeChallengeDef.Id, out bool isFirstCompletion);
                LastRunCompletedChallengeId = _activeChallengeDef.Id;
                LastRunChallengeNewlyCompleted = isFirstCompletion;
            }

            RunScrapEarned += bonusScrap;
            HangarUpgrades.AddScrap(bonusScrap);
            Achievements?.NotifyScrapCollected(bonusScrap);
            Achievements?.NotifyMissionVictory();
            int finalBossShards = RollFinalBossShardCount();
            if (finalBossShards > 0)
            {
                HandleDroneShardPickedUp(finalBossShards, allowDialogueImmediately: false);
            }
            RecordRunCompletedIfNeeded();
            ClearAppliedTestDriveIfNeeded();
            DailyContracts?.FlushRunProgress(RunTime, GetRunDroneDamage(), isRunEnd: true, saveImmediately: false);
            CommanderPass?.AwardXpForRunEnd(isVictory: true, isEndless: false, isChallenge: _hasActiveChallenge, threatLevel: ActiveRunThreatLevel, survivalSeconds: RunTime, endlessBossKills: _endlessBossKillsThisRun, saveImmediately: false);
            SaveRunRecords();

            LastRunVictory = true;
            bool needsShardDialogue = YG2.saves != null && !YG2.saves.hasSeenDroneShardDialogue && Dialogues != null;
            if (bossData.defeatDialogue != null)
            {
                GameBootstrapper.Instance.SetAppState(AppState.BossIntroDialogue);
                Dialogues.TryPlaySequence(bossData.defeatDialogue, false, () =>
                {
                    if (needsShardDialogue && Dialogues.TryPlayFirstDroneShardDialogue(FeatureUnlocks, () =>
                        {
                            GameBootstrapper.Instance.SetAppState(AppState.VictoryResult);
                            OnRunEnded?.Invoke(true);
                        }))
                    {
                        return;
                    }
                    GameBootstrapper.Instance.SetAppState(AppState.VictoryResult);
                    OnRunEnded?.Invoke(true);
                });
            }
            else if (needsShardDialogue)
            {
                GameBootstrapper.Instance.SetAppState(AppState.BossIntroDialogue);
                if (!Dialogues.TryPlayFirstDroneShardDialogue(FeatureUnlocks, () =>
                    {
                        GameBootstrapper.Instance.SetAppState(AppState.VictoryResult);
                        OnRunEnded?.Invoke(true);
                    }))
                {
                    GameBootstrapper.Instance.SetAppState(AppState.VictoryResult);
                    OnRunEnded?.Invoke(true);
                }
            }
            else
            {
                GameBootstrapper.Instance.SetAppState(AppState.VictoryResult);
                OnRunEnded?.Invoke(true);
            }
        }

        private void CompleteEndlessChallengeVictory()
        {
            Waves.ResetAllBossesAndTimers();
            Waves.ResetChallengeModifiers();
            MidRunEvents?.DeactivateAndCleanup();
            PlayerHealth?.SetHealingDisabled(false);

            if (_hasActiveChallenge && SpecialChallenges != null)
            {
                SpecialChallenges.MarkCompleted(_activeChallengeDef.Id, out bool isFirstCompletion);
                LastRunCompletedChallengeId = _activeChallengeDef.Id;
                LastRunChallengeNewlyCompleted = isFirstCompletion;
            }

            RecordRunCompletedIfNeeded();
            ClearAppliedTestDriveIfNeeded();
            DailyContracts?.FlushRunProgress(RunTime, GetRunDroneDamage(), isRunEnd: true, saveImmediately: false);
            CommanderPass?.AwardXpForRunEnd(isVictory: true, isEndless: true, isChallenge: _hasActiveChallenge, threatLevel: ActiveRunThreatLevel, survivalSeconds: RunTime, endlessBossKills: _endlessBossKillsThisRun, saveImmediately: false);
            SaveRunRecords();
            LastRunVictory = true;
            GameBootstrapper.Instance.SetAppState(AppState.VictoryResult);
            OnRunEnded?.Invoke(true);
        }

        private static bool HasEndlessBossCycle(LevelConfigData level)
        {
            return level != null &&
                   level.waveConfig != null &&
                   level.waveConfig.endlessBossCycle != null &&
                   level.waveConfig.endlessBossCycle.Length > 0;
        }

        private void HandleFinalBossTimedOut(BossEncounterData bossData)
        {
            if (Waves.IsEndlessMode) return;
            if (!BossOvertimeUsedThisRun && Waves.ActiveBoss != null && Waves.ActiveBoss.IsTargetAlive)
            {
                GameBootstrapper.Instance.SetAppState(AppState.BossOvertimeOffer);
                return;
            }
            FinalizeBossTimeoutDefeat();
        }

        private void FinalizeBossTimeoutDefeat()
        {
            GrantDefeatConsolationIfEligible();
            Waves.ResetAllBossesAndTimers();
            Waves.ResetChallengeModifiers();
            MidRunEvents?.DeactivateAndCleanup();
            PlayerHealth?.SetHealingDisabled(false);
            RecordRunCompletedIfNeeded();
            ClearAppliedTestDriveIfNeeded();
            DailyContracts?.FlushRunProgress(RunTime, GetRunDroneDamage(), isRunEnd: true, saveImmediately: false);
            CommanderPass?.AwardXpForRunEnd(isVictory: false, isEndless: Waves != null && Waves.IsEndlessMode, isChallenge: _hasActiveChallenge, threatLevel: ActiveRunThreatLevel, survivalSeconds: RunTime, endlessBossKills: _endlessBossKillsThisRun, saveImmediately: false);
            SaveRunRecords();
            LastRunVictory = false;
            GameBootstrapper.Instance.SetAppState(AppState.DefeatResult);
            OnRunEnded?.Invoke(false);
        }

        public void TryBossOvertimeViaRewardedAd()
        {
            if (BossOvertimeUsedThisRun) return;
            GameBootstrapper.Instance.Platform.ShowRewarded("boss_overtime", () =>
            {
                BossOvertimeUsedThisRun = true;
                var boss = Waves.ActiveBoss;
                if (boss != null && boss.IsTargetAlive)
                {
                    boss.ExtendTimer(30f, HandleFinalBossTimedOut);
                }
                PlayerHealth?.GrantInvulnerability(2.0f);
                if (playerTankRoot != null)
                {
                    EnemyProjectile3D.DestroyInRadius(
                        playerTankRoot.position,
                        10f,
                        GameBootstrapper.Instance.Pools,
                        explosionPrefab);
                }
                GameBootstrapper.Instance.SetAppState(AppState.Playing);
            });
        }

        public void DeclineBossOvertimeAndFinish()
        {
            FinalizeBossTimeoutDefeat();
        }

        private void HandlePlayerDestroyed()
        {
            if (!ReviveUsedThisRun)
            {
                SaveRunRecords();
                GameBootstrapper.Instance.SetAppState(AppState.ReviveOffer);
            }
            else
            {
                GrantDefeatConsolationIfEligible();
                RecordRunCompletedIfNeeded();
                ClearAppliedTestDriveIfNeeded();
                DailyContracts?.FlushRunProgress(RunTime, GetRunDroneDamage(), isRunEnd: true, saveImmediately: false);
                CommanderPass?.AwardXpForRunEnd(isVictory: false, isEndless: Waves != null && Waves.IsEndlessMode, isChallenge: _hasActiveChallenge, threatLevel: ActiveRunThreatLevel, survivalSeconds: RunTime, endlessBossKills: _endlessBossKillsThisRun, saveImmediately: false);
                SaveRunRecords();
                Waves.ResetAllBossesAndTimers();
                Waves.ResetChallengeModifiers();
                MidRunEvents?.DeactivateAndCleanup();
                PlayerHealth?.SetHealingDisabled(false);
                LastRunVictory = false;
                GameBootstrapper.Instance.SetAppState(AppState.DefeatResult);
                OnRunEnded?.Invoke(false);
            }
        }

        public void TryReviveViaRewardedAd()
        {
            if (ReviveUsedThisRun) return;
            GameBootstrapper.Instance.Platform.ShowRewarded("revive_tank", () =>
            {
                ReviveUsedThisRun = true;
                PlayerHealth.ReviveFull();
                // Ударная волна расчищает врагов вокруг танка при возрождении
                ExecuteThornsPulse(playerTankRoot.position, 9f, Stats.Get(StatType.Damage) * 10f);
                if (explosionPrefab != null)
                {
                    var fx = GameBootstrapper.Instance.Pools.Get<Explosion3D>(explosionPrefab, playerTankRoot.position + Vector3.up * 0.5f, Quaternion.identity);
                    fx?.Play(GameBootstrapper.Instance.Pools, 8.5f, new Color(0.2f, 1f, 0.55f));
                }
                GameBootstrapper.Instance.SetAppState(AppState.Playing);
            });
        }

        public void DeclineReviveAndFinish()
        {
            GrantDefeatConsolationIfEligible();
            RecordRunCompletedIfNeeded();
            ClearAppliedTestDriveIfNeeded();
            DailyContracts?.FlushRunProgress(RunTime, GetRunDroneDamage(), isRunEnd: true, saveImmediately: false);
            CommanderPass?.AwardXpForRunEnd(isVictory: false, isEndless: Waves != null && Waves.IsEndlessMode, isChallenge: _hasActiveChallenge, threatLevel: ActiveRunThreatLevel, survivalSeconds: RunTime, endlessBossKills: _endlessBossKillsThisRun, saveImmediately: false);
            SaveRunRecords();
            Waves.ResetAllBossesAndTimers();
            Waves.ResetChallengeModifiers();
            MidRunEvents?.DeactivateAndCleanup();
            PlayerHealth?.SetHealingDisabled(false);
            LastRunVictory = false;
            GameBootstrapper.Instance.SetAppState(AppState.DefeatResult);
            OnRunEnded?.Invoke(false);
        }

        public void TryDoubleRunScrapViaRewardedAd(System.Action onDoubled = null)
        {
            TryDoubleRunRewardsViaRewardedAd(onDoubled);
        }

        public void TryDoubleRunRewardsViaRewardedAd(System.Action onDoubled = null)
        {
            if (DoubleScrapClaimedThisRun || (RunScrapEarned <= 0 && RunDroneShardsEarned <= 0)) return;
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.Platform == null || boot.Platform.IsAdShowing) return;

            boot.Platform.ShowRewarded("double_rewards", () =>
            {
                if (DoubleScrapClaimedThisRun) return;
                DoubleScrapClaimedThisRun = true;

                int bonusScrap = RunScrapEarned;
                int bonusShards = RunDroneShardsEarned;

                if (bonusScrap > 0)
                {
                    RunScrapEarned += bonusScrap;
                    HangarUpgrades?.AddScrap(bonusScrap, saveImmediately: false);
                    Achievements?.NotifyScrapCollected(bonusScrap);
                }

                if (bonusShards > 0)
                {
                    RunDroneShardsEarned += bonusShards;
                    HangarUpgrades?.AddDroneShards(bonusShards, saveImmediately: false);
                }

                boot.Platform.SaveProgress(true);
                onDoubled?.Invoke();
            });
        }

        private void HandleXpCrystalPickedUp(float rawXp)
        {
            RunMechanics?.NotifyXpCrystalPickedUp();
            AddXp(rawXp);
        }

        private void AddXp(float rawXp)
        {
            float eventXpMult = MidRunEvents != null ? MidRunEvents.XpMultiplier : 1f;
            CurrentXp += rawXp * Stats.Get(StatType.XpGain) * eventXpMult;
            if (CurrentXp >= RequiredXp)
            {
                CurrentXp -= RequiredXp;
                RunLevel++;
                RequiredXp = Mathf.Round(10f + RunLevel * 7f + RunLevel * RunLevel * 0.8f);
                PublishXp();
                OpenLevelUpCards();
                return;
            }
            PublishXp();
        }

        public void OpenLevelUpCards()
        {
            RerollUsedForCurrentLevelUp = false;
            GenerateCardChoices(isReroll: false);
            if (_currentCardChoices.Count == 0)
            {
                // Все совместимые карты достигли maxStacks: не блокируем игрока пустой модалкой.
                if (PlayerHealth != null && !PlayerHealth.IsDead && !IsHealingDisabledByChallenge)
                {
                    PlayerHealth.Heal(PlayerHealth.MaxHp * 0.15f);
                }
                return;
            }
            GameBootstrapper.Instance.SetAppState(AppState.LevelUpChoice);
            OnShowLevelUpCards?.Invoke(_currentCardChoices);
        }

        public void TryRerollCardsViaRewardedAd()
        {
            if (RerollUsedForCurrentLevelUp) return;
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.Platform == null || boot.Platform.IsAdShowing) return;

            boot.Platform.ShowRewarded("reroll_cards", () =>
            {
                RerollUsedForCurrentLevelUp = true;
                GenerateCardChoices(isReroll: true);
                OnShowLevelUpCards?.Invoke(_currentCardChoices);
            });
        }

        public int GetPickedCardStacks(UpgradeCardData card)
        {
            if (card == null) return 0;
            int idx = _pickedCards.IndexOf(card);
            return idx >= 0 ? _pickedCardStacks[idx] : 0;
        }

        public void TryClaimAllCardsViaRewardedAd()
        {
            if (!CanClaimAllCardsThisRun) return;
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.Platform == null || boot.Platform.IsAdShowing) return;

            boot.Platform.ShowRewarded("claim_all_cards", () =>
            {
                if (ClaimAllCardsUsedThisRun >= ClaimAllCardsLimitThisRun) return;
                ClaimAllCardsUsedThisRun++;

                for (int i = 0; i < _currentCardChoices.Count; i++)
                {
                    UpgradeCardData chosen = _currentCardChoices[i];
                    if (chosen == null) continue;
                    int found = _pickedCards.IndexOf(chosen);
                    if (found >= 0)
                    {
                        if (_pickedCardStacks[found] < chosen.maxStacks)
                        {
                            _pickedCardStacks[found]++;
                        }
                    }
                    else if (chosen.maxStacks > 0)
                    {
                        _pickedCards.Add(chosen);
                        _pickedCardStacks.Add(1);
                    }
                }

                RunMechanics?.SyncPickedCards(_pickedCards, _pickedCardStacks);
                RebuildStats();
                boot.Audio?.PlayUiClick();
                boot.SetAppState(AppState.Playing);
            });
        }

        public void SelectUpgradeCard(int index)
        {
            if (index < 0 || index >= _currentCardChoices.Count) return;
            UpgradeCardData chosen = _currentCardChoices[index];
            if (chosen != null)
            {
                int found = _pickedCards.IndexOf(chosen);
                if (found >= 0) _pickedCardStacks[found]++;
                else
                {
                    _pickedCards.Add(chosen);
                    _pickedCardStacks.Add(1);
                }
                RunMechanics?.SyncPickedCards(_pickedCards, _pickedCardStacks);
                RebuildStats();
            }
            GameBootstrapper.Instance.SetAppState(AppState.Playing);
        }

        private void OpenPartComparison(TankPartData part)
        {
            if (part != null) Achievements?.NotifyPartPickedUp(part.rarity);
            _pendingPartChoice = part;
            _partChoiceScrapXp = 10 + RunLevel * 2 + (int)part.rarity * 5;
            _partChoiceScrapCoins = (4 + (int)part.rarity * 4);
            GameBootstrapper.Instance.SetAppState(AppState.PartCompareChoice);
            OnShowPartComparison?.Invoke(part, _partChoiceScrapXp, _partChoiceScrapCoins);
        }

        public bool CanUpgradePendingPartRarity(out TankPartData upgradedPart)
        {
            upgradedPart = null;
            if (PartRarityUpgradeUsedThisRun || _pendingPartChoice == null) return false;
            if (_pendingPartChoice.rarity >= Rarity.Mythic) return false;

            Rarity nextRarity = (Rarity)((int)_pendingPartChoice.rarity + 1);
            if (_hasActiveChallenge && _activeChallengeDef.HasMaxPartRarityLimit && nextRarity > _activeChallengeDef.MaxPartRarity)
            {
                return false;
            }

            upgradedPart = FindNextRarityVariant(_pendingPartChoice, nextRarity);
            return upgradedPart != null;
        }

        public void TryUpgradePendingPartRarityViaRewardedAd()
        {
            if (!CanUpgradePendingPartRarity(out TankPartData upgradedPart) || upgradedPart == null) return;
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.Platform == null || boot.Platform.IsAdShowing) return;

            boot.Platform.ShowRewarded("upgrade_part_rarity", () =>
            {
                if (PartRarityUpgradeUsedThisRun || _pendingPartChoice == null) return;
                if (!CanUpgradePendingPartRarity(out TankPartData target) || target == null) return;

                PartRarityUpgradeUsedThisRun = true;
                _pendingPartChoice = target;
                _partChoiceScrapXp = 10 + RunLevel * 2 + (int)target.rarity * 5;
                _partChoiceScrapCoins = (4 + (int)target.rarity * 4);

                Achievements?.NotifyPartPickedUp(target.rarity);
                boot.Audio?.PlayUiClick();
                EventBus.Publish(new ToastEvent
                {
                    Message = LocalizationService.Format("toast_part_rarity_upgraded", LocalizationService.T("rarity_" + target.rarity)),
                    AccentColor = new Color(0.984f, 0.749f, 0.141f, 1f)
                });
                OnShowPartComparison?.Invoke(target, _partChoiceScrapXp, _partChoiceScrapCoins);
            });
        }

        private TankPartData FindNextRarityVariant(TankPartData current, Rarity nextRarity)
        {
            if (current == null) return null;

            SkillTreeService tree = SkillTree;
            if (tree != null)
            {
                TankPartData exact = tree.GetExactPartForRarity(current.partId, nextRarity);
                if (exact != null) return exact;
            }

            if (catalog == null) return null;
            string archKey = !string.IsNullOrEmpty(current.archetypeId) ? current.archetypeId.Trim() : string.Empty;
            if (string.IsNullOrEmpty(archKey)) return null;

            return current.SlotType switch
            {
                PartSlotType.Hull => FindPartVariantByArchetype(catalog.hulls, archKey, nextRarity),
                PartSlotType.Turret => FindPartVariantByArchetype(catalog.turrets, archKey, nextRarity),
                _ => FindPartVariantByArchetype(catalog.weapons, archKey, nextRarity)
            };
        }

        private static TankPartData FindPartVariantByArchetype<T>(List<T> list, string archetypeId, Rarity targetRarity) where T : TankPartData
        {
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
            {
                T part = list[i];
                if (part != null && part.rarity == targetRarity &&
                    string.Equals(part.archetypeId, archetypeId, System.StringComparison.OrdinalIgnoreCase))
                {
                    return part;
                }
            }
            return null;
        }

        public void EquipPendingPart()
        {
            if (_pendingPartChoice == null) return;
            if (_hasActiveChallenge &&
                _activeChallengeDef.HasMaxPartRarityLimit &&
                _pendingPartChoice.rarity > _activeChallengeDef.MaxPartRarity)
            {
                EventBus.Publish(new ToastEvent
                {
                    Message = LocalizationService.T("ch_stock_tank_equip_blocked"),
                    AccentColor = new Color(0.961f, 0.620f, 0.043f, 1f)
                });
                return;
            }
            TankHullData h = _pendingPartChoice as TankHullData ?? TankAssembler.HullData;
            TankTurretData t = _pendingPartChoice as TankTurretData ?? TankAssembler.TurretData;
            TankWeaponData w = _pendingPartChoice as TankWeaponData ?? TankAssembler.WeaponData;

            TankAssembler.Assemble(h, t, w, Skins.ActiveSkin, Skins.CustomColor);
            TankMovement.SetLocomotionType(TankAssembler.CurrentLocomotionType);
            if (h != null && t != null && w != null)
            {
                Achievements?.NotifyLoadoutUpdated(h.rarity, t.rarity, w.rarity);
            }
            Mythic.RefreshEquippedMythics();
            HullAbility?.SyncHullClass(resetCooldown: true);
            _newWeaponsRig.ResetWeaponState();
            RefreshSynergies(notifyChanges: true);
            RebuildStats();
            PlayerHealth?.SetIncomingDamageMultiplier(Mythic.IsSiegeAnchorActive ? 0.75f : 1f);
            _pendingPartChoice = null;

            EventBus.Publish(new PartsUpdatedEvent());
            GameBootstrapper.Instance.SetAppState(AppState.Playing);
        }

        public void ScrapPendingPart()
        {
            _pendingPartChoice = null;
            int coins = Mathf.RoundToInt(_partChoiceScrapCoins * Stats.Get(StatType.ScrapGain));
            RunScrapEarned += coins;
            HangarUpgrades.AddScrap(coins);
            Achievements?.NotifyScrapCollected(coins);
            GameBootstrapper.Instance.SetAppState(AppState.Playing);
            AddXp(_partChoiceScrapXp);
        }

        private void GenerateCardChoices(bool isReroll = false)
        {
            _previousCardChoices.Clear();
            if (isReroll)
            {
                for (int i = 0; i < _currentCardChoices.Count; i++)
                {
                    if (_currentCardChoices[i] != null) _previousCardChoices.Add(_currentCardChoices[i]);
                }
            }

            _currentCardChoices.Clear();
            _eligibleCardPool.Clear();
            if (catalog == null || catalog.runUpgrades == null || catalog.runUpgrades.Count == 0) return;

            TankWeaponData currentWeapon = TankAssembler != null ? TankAssembler.WeaponData : null;
            for (int i = 0; i < catalog.runUpgrades.Count; i++)
            {
                UpgradeCardData cand = catalog.runUpgrades[i];
                if (cand == null || cand.maxStacks <= 0) continue;
                int pickedIdx = _pickedCards.IndexOf(cand);
                if (pickedIdx >= 0 && _pickedCardStacks[pickedIdx] >= cand.maxStacks) continue;
                if (!IsCardCompatibleWithWeapon(cand, currentWeapon)) continue;
                _eligibleCardPool.Add(cand);
            }

            if (_eligibleCardPool.Count == 0) return;

            // При реролле избегаем повторов предыдущей тройки, если в отфильтрованном пуле достаточно альтернатив
            bool avoidPrevious = isReroll && _previousCardChoices.Count > 0 && (_eligibleCardPool.Count - _previousCardChoices.Count) >= 3;
            if (avoidPrevious)
            {
                for (int i = _eligibleCardPool.Count - 1; i >= 0; i--)
                {
                    if (_previousCardChoices.Contains(_eligibleCardPool[i]))
                    {
                        int last = _eligibleCardPool.Count - 1;
                        _eligibleCardPool[i] = _eligibleCardPool[last];
                        _eligibleCardPool.RemoveAt(last);
                    }
                }
            }

            int slotsToFill = Mathf.Min(3, _eligibleCardPool.Count);
            for (int c = 0; c < slotsToFill && _eligibleCardPool.Count > 0; c++)
            {
                Rarity targetRarity = RollRarity(false);
                int chosenPoolIdx = -1;
                int maxAttempts = Mathf.Min(25, _eligibleCardPool.Count * 3);
                for (int attempt = 0; attempt < maxAttempts; attempt++)
                {
                    int randIdx = Random.Range(0, _eligibleCardPool.Count);
                    UpgradeCardData cand = _eligibleCardPool[randIdx];
                    if (cand.rarity <= targetRarity || attempt > 14)
                    {
                        chosenPoolIdx = randIdx;
                        break;
                    }
                }

                if (chosenPoolIdx < 0)
                {
                    chosenPoolIdx = Random.Range(0, _eligibleCardPool.Count);
                }

                _currentCardChoices.Add(_eligibleCardPool[chosenPoolIdx]);

                // Swap-remove исключает дубликаты и гарантирует отсутствие бесконечного цикла
                int lastIdx = _eligibleCardPool.Count - 1;
                _eligibleCardPool[chosenPoolIdx] = _eligibleCardPool[lastIdx];
                _eligibleCardPool.RemoveAt(lastIdx);
            }
        }

        private static bool IsCardCompatibleWithWeapon(UpgradeCardData card, TankWeaponData weapon)
        {
            if (card == null) return false;
            if (weapon == null) return true;

            WeaponFireArchetype arch = weapon.fireArchetype;
            bool isLaser = arch == WeaponFireArchetype.LaserBeam
                           || arch == WeaponFireArchetype.LaserBurst
                           || arch == WeaponFireArchetype.LaserPrism;
            bool isRail = arch == WeaponFireArchetype.Kinetic && weapon.fireMode == WeaponFireMode.HitscanRailBeam;

            if (isLaser || isRail)
            {
                if (card.mechanicId == RunMechanicId.Ricochet) return false;
                if (CardHasStat(card, StatType.Projectiles)
                    || CardHasStat(card, StatType.Pierce)
                    || CardHasStat(card, StatType.BlastRadius)
                    || CardHasStat(card, StatType.ProjectileSpeed))
                {
                    return false;
                }
                return true;
            }

            switch (arch)
            {
                case WeaponFireArchetype.PlasmaArc:
                    // PlasmaArc масштабирует ширину дуги от BlastRadius (NewWeaponsPlasmaRig.cs),
                    // но всегда выпускает 1 бесконечно пробивающую волну без рикошета.
                    if (card.mechanicId == RunMechanicId.Ricochet) return false;
                    if (CardHasStat(card, StatType.Projectiles) || CardHasStat(card, StatType.Pierce)) return false;
                    return true;

                case WeaponFireArchetype.PlasmaPulse:
                    // PlasmaPulse поддерживает BlastRadius, ProjectileSpeed и Рикошет, но не использует +Projectiles и +Pierce.
                    if (CardHasStat(card, StatType.Projectiles) || CardHasStat(card, StatType.Pierce)) return false;
                    return true;

                case WeaponFireArchetype.PlasmaMortar:
                    // Мортира детонирует по цели/дистанции, без +Projectiles, +Pierce и Рикошета.
                    if (card.mechanicId == RunMechanicId.Ricochet) return false;
                    if (CardHasStat(card, StatType.Projectiles) || CardHasStat(card, StatType.Pierce)) return false;
                    return true;

                case WeaponFireArchetype.RocketSwarm:
                case WeaponFireArchetype.RocketHunter:
                case WeaponFireArchetype.RocketSalvo:
                    // Ракеты взрываются при первом контакте: +Pierce и Рикошет на них не работают.
                    if (card.mechanicId == RunMechanicId.Ricochet) return false;
                    if (CardHasStat(card, StatType.Pierce)) return false;
                    return true;

                default:
                    // 6 классических кинетических стволов (Standard, AP, Cannon, Duplex, MG, Shotgun): совместимы со всеми картами.
                    return true;
            }
        }

        private static bool CardHasStat(UpgradeCardData card, StatType statType)
        {
            if (card == null || card.mods == null) return false;
            for (int i = 0; i < card.mods.Count; i++)
            {
                if (card.mods[i].type == statType) return true;
            }
            return false;
        }

        private void RefreshRunLootPools()
        {
            SkillTreeService tree = SkillTree;
            if (tree == null)
            {
                _runUnlockedHullIds.Clear();
                _runUnlockedTurretIds.Clear();
                _runUnlockedWeaponIds.Clear();
                return;
            }
            tree.SyncFromSaves(saveIfChanged: false);
            tree.FillUnlockedArchetypesNonAlloc(PartSlotType.Hull, _runUnlockedHullIds);
            tree.FillUnlockedArchetypesNonAlloc(PartSlotType.Turret, _runUnlockedTurretIds);
            tree.FillUnlockedArchetypesNonAlloc(PartSlotType.Weapon, _runUnlockedWeaponIds);
        }

        private TankPartData RollPartForDrop(bool guaranteeHigh)
        {
            if (catalog == null) return null;

            bool hasRarityCap = _hasActiveChallenge && _activeChallengeDef.HasMaxPartRarityLimit;
            Rarity maxAllowed = hasRarityCap ? _activeChallengeDef.MaxPartRarity : Rarity.Mythic;

            SkillTreeService tree = SkillTree;
            int slotRoll = Random.Range(0, 3);

            if (tree != null)
            {
                List<string> unlockedArchs = slotRoll switch
                {
                    0 => _runUnlockedHullIds,
                    1 => _runUnlockedTurretIds,
                    _ => _runUnlockedWeaponIds
                };

                if (unlockedArchs.Count == 0)
                {
                    RefreshRunLootPools();
                }

                if (unlockedArchs.Count > 0)
                {
                    string chosenArch = unlockedArchs[Random.Range(0, unlockedArchs.Count)];
                    Rarity rolledRarity = RollRarityForPart(chosenArch, guaranteeHigh);
                    if (rolledRarity > maxAllowed) rolledRarity = maxAllowed;

                    TankPartData exact = tree.GetExactPartForRarity(chosenArch, rolledRarity);
                    if (exact != null && tree.IsPartUnlocked(exact.partId))
                    {
                        return exact;
                    }

                    // Если у выбранного архетипа нет ассета этой редкости (напр., новые корпуса имеют только Mythic),
                    // не выдаём бесплатный Mythic на низком ролле: берём ближайший <= rolledRarity или другую открытую деталь этой редкости.
                    TankPartData lower = tree.GetBestAvailablePartAtOrBelow(chosenArch, rolledRarity);
                    if (lower != null && tree.IsPartUnlocked(lower.partId))
                    {
                        return lower;
                    }

                    _partPoolBuffer.Clear();
                    if (slotRoll == 0) CollectUnlockedPartsOfRarity(catalog.hulls, rolledRarity, tree);
                    else if (slotRoll == 1) CollectUnlockedPartsOfRarity(catalog.turrets, rolledRarity, tree);
                    else CollectUnlockedPartsOfRarity(catalog.weapons, rolledRarity, tree);

                    if (_partPoolBuffer.Count > 0)
                    {
                        return _partPoolBuffer[Random.Range(0, _partPoolBuffer.Count)];
                    }

                    // Безопасный fallback: любая открытая деталь слота не выше maxAllowed
                    _partPoolBuffer.Clear();
                    if (slotRoll == 0) CollectUnlockedPartsUpToRarity(catalog.hulls, maxAllowed, tree);
                    else if (slotRoll == 1) CollectUnlockedPartsUpToRarity(catalog.turrets, maxAllowed, tree);
                    else CollectUnlockedPartsUpToRarity(catalog.weapons, maxAllowed, tree);

                    if (_partPoolBuffer.Count > 0)
                    {
                        return _partPoolBuffer[Random.Range(0, _partPoolBuffer.Count)];
                    }
                }

                // Крайний fallback на базовые детали (Tracked / StandardTurret / Kinetic)
                _partPoolBuffer.Clear();
                CollectBaseBranchPartsUpToRarity(catalog.weapons, maxAllowed);
                if (_partPoolBuffer.Count > 0) return _partPoolBuffer[Random.Range(0, _partPoolBuffer.Count)];
                return catalog.defaultWeapon;
            }

            // Fallback если SkillTreeService отсутствует
            Rarity r = RollRarity(guaranteeHigh);
            if (r > maxAllowed) r = maxAllowed;
            _partPoolBuffer.Clear();
            if (slotRoll == 0) CollectPartsOfRarity(catalog.hulls, r);
            else if (slotRoll == 1) CollectPartsOfRarity(catalog.turrets, r);
            else CollectPartsOfRarity(catalog.weapons, r);
            if (_partPoolBuffer.Count == 0) CollectPartsOfRarity(catalog.weapons, Rarity.Common);
            return _partPoolBuffer.Count > 0 ? _partPoolBuffer[Random.Range(0, _partPoolBuffer.Count)] : catalog.defaultWeapon;
        }

        private void CollectUnlockedPartsOfRarity<T>(List<T> source, Rarity r, SkillTreeService tree) where T : TankPartData
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                T part = source[i];
                if (part != null && part.rarity == r && tree.IsPartUnlocked(part.partId))
                {
                    _partPoolBuffer.Add(part);
                }
            }
        }

        private void CollectUnlockedPartsUpToRarity<T>(List<T> source, Rarity maxAllowed, SkillTreeService tree) where T : TankPartData
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                T part = source[i];
                if (part != null && part.rarity <= maxAllowed && tree.IsPartUnlocked(part.partId))
                {
                    _partPoolBuffer.Add(part);
                }
            }
        }

        private void CollectBaseBranchPartsUpToRarity<T>(List<T> source, Rarity maxAllowed) where T : TankPartData
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                T part = source[i];
                if (part != null && part.rarity <= maxAllowed && SkillTreeService.IsBaseBranch(part.branch))
                {
                    _partPoolBuffer.Add(part);
                }
            }
        }

        private void CollectPartsOfRarity<T>(List<T> source, Rarity r) where T : TankPartData
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
            {
                if (source[i] != null && source[i].rarity == r) _partPoolBuffer.Add(source[i]);
            }
        }

        private float GetNormalizedRunProgress()
        {
            bool isEndless = (Waves != null && Waves.IsEndlessMode)
                             || (_currentRunLevel != null && _currentRunLevel.isEndlessMode);
            float duration = isEndless ? EndlessDropProgressDurationSec : StoryDropProgressDurationSec;
            return Mathf.Clamp01(RunTime / duration);
        }

        private Rarity RollRarityForPart(string partId, bool guaranteedHigh)
        {
            SkillTreeService tree = SkillTree;
            float highMult = tree != null ? tree.GetHighRarityWeightMultiplier(partId) : 1f;
            float threatCrateMult = 1f + _activeRunThreatMods.HighRarityCrateBonus;

            if (guaranteedHigh)
            {
                if (highMult <= 1.0001f && threatCrateMult <= 1.0001f)
                {
                    return RollRarity(guaranteedHigh: true);
                }

                // На гарантированно высоком дропе (босс/мини-босс) бонус повышает веса Legendary и Mythic без 100% гарантии Mythic.
                float legMult = (1f + (highMult - 1f) * 0.5f) * threatCrateMult;
                float wE = 0.55f;
                float wL = 0.29f * legMult;
                float wM = 0.16f * highMult * threatCrateMult;
                float total = wE + wL + wM;
                float roll = Random.value * total;
                if (roll < wM) return Rarity.Mythic;
                if (roll < wM + wL) return Rarity.Legendary;
                return Rarity.Epic;
            }

            return RollRegularRarityByProgress(GetNormalizedRunProgress(), highMult, threatCrateMult);
        }

        private Rarity RollRarity(bool guaranteedHigh)
        {
            if (guaranteedHigh)
            {
                float r = Random.value;
                if (r < 0.16f) return Rarity.Mythic;
                if (r < 0.45f) return Rarity.Legendary;
                return Rarity.Epic;
            }

            return RollRegularRarityByProgress(GetNormalizedRunProgress(), 1f, 1f);
        }

        private static Rarity RollRegularRarityByProgress(float t, float highMult, float threatCrateMult)
        {
            float baseC;
            float baseU;
            float baseR;
            float baseE;
            float baseL;
            float baseM;

            if (t < 0.25f)
            {
                // Ранняя стадия (0:00–1:50 сюжет / 0:00–2:45 Endless)
                baseC = 46f;
                baseU = 32f;
                baseR = 16f;
                baseE = 5f;
                baseL = 1f;
                baseM = 0f;
            }
            else if (t < 0.60f)
            {
                // Средняя стадия (1:50–4:30 сюжет / 2:45–6:36 Endless)
                baseC = 12f;
                baseU = 24f;
                baseR = 34f;
                baseE = 20f;
                baseL = 8f;
                baseM = 2f;
            }
            else
            {
                // Поздняя стадия (4:30–7:30 сюжет / 6:36+ Endless)
                baseC = 0f;
                baseU = 8f;
                baseR = 28f;
                baseE = 32f;
                baseL = 22f;
                baseM = 10f;
            }

            float wC = baseC;
            float wU = baseU;
            float wR = baseR * highMult;
            float wE = baseE * highMult * threatCrateMult;
            float wL = baseL * highMult * threatCrateMult;
            float wM = baseM * highMult * threatCrateMult;
            float sum = wC + wU + wR + wE + wL + wM;

            float roll = Random.value * sum;
            if (roll < wM) return Rarity.Mythic;
            roll -= wM;
            if (roll < wL) return Rarity.Legendary;
            roll -= wL;
            if (roll < wE) return Rarity.Epic;
            roll -= wE;
            if (roll < wR) return Rarity.Rare;
            roll -= wR;
            if (roll < wU) return Rarity.Uncommon;
            return Rarity.Common;
        }

        private static T FindPartByRarity<T>(List<T> list, Rarity rarity) where T : TankPartData
        {
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].rarity == rarity) return list[i];
            }
            return null;
        }

        private void SaveRunRecords()
        {
            if (YG2.saves == null) return;
            Achievements?.FlushCombatCounters(saveIfDirty: false);
            if (Score > YG2.saves.bestScore)
            {
                IsNewRecord = true;
                YG2.saves.bestScore = Score;

                var build = CaptureCurrentRunLeaderboardBuild();
                string extraData = Game.Platform.LeaderboardExtraDataHelper.Encode(in build);
                GameBootstrapper.Instance?.Platform?.SubmitLeaderboardScore(Game.Platform.LeaderboardExtraDataHelper.MainLeaderboardName, Score, extraData);
            }
            if (RunTime > YG2.saves.bestSurvivalTime) YG2.saves.bestSurvivalTime = RunTime;
            if (Kills > YG2.saves.bestKills) YG2.saves.bestKills = Kills;
            if (RunLevel > YG2.saves.bestRunLevel) YG2.saves.bestRunLevel = RunLevel;
            GameBootstrapper.Instance?.Platform?.SaveProgress(true);
        }

        private Game.Platform.LeaderboardBuildData CaptureCurrentRunLeaderboardBuild()
        {
            TankHullData hull = TankAssembler != null ? TankAssembler.HullData : null;
            TankTurretData turret = TankAssembler != null ? TankAssembler.TurretData : null;
            TankWeaponData weapon = TankAssembler != null ? TankAssembler.WeaponData : null;
            TankSkinData activeSkin = Skins != null ? Skins.ActiveSkin : null;

            string customHex = string.Empty;
            if (activeSkin != null && activeSkin.isCustomColor && Skins != null)
            {
                customHex = ColorUtility.ToHtmlStringRGB(Skins.CustomColor);
            }

            string droneId = string.Empty;
            if (DroneController != null && DroneController.IsDroneActive && DroneController.ActiveDroneData != null)
            {
                droneId = DroneController.ActiveDroneData.id;
            }
            else if (Drones != null)
            {
                bool dronesAllowed = FeatureUnlocks == null || FeatureUnlocks.AreDronesUnlocked;
                if (dronesAllowed)
                {
                    DroneData eq = Drones.GetEquippedDrone();
                    if (eq != null) droneId = eq.id;
                }
            }

            string rawFrameId = YG2.saves != null ? YG2.saves.selectedLeaderboardFrameId : string.Empty;
            bool hasPassFrame = CommanderPass != null ? CommanderPass.HasUnlockedFrame : CommanderPassService.HasUnlockedPassFrameInSaves();
            string effectiveFrameId = Skins != null
                ? Skins.GetEffectiveLeaderboardFrameId(rawFrameId, hasPassFrame)
                : (!string.IsNullOrEmpty(rawFrameId) ? rawFrameId : (hasPassFrame ? CommanderPassService.CommanderPassFrameId : string.Empty));

            return new Game.Platform.LeaderboardBuildData
            {
                Version = Game.Platform.LeaderboardExtraDataHelper.CurrentVersion,
                HasBuild = hull != null || turret != null || weapon != null,
                TitleId = YG2.saves != null ? YG2.saves.equippedTitleId : string.Empty,
                FrameId = effectiveFrameId,
                SkinId = activeSkin != null ? activeSkin.skinId : string.Empty,
                CustomColorHex = customHex,
                DroneId = droneId,
                HullId = hull != null ? hull.partId : string.Empty,
                HullRarity = hull != null ? (int)hull.rarity : 0,
                TurretId = turret != null ? turret.partId : string.Empty,
                TurretRarity = turret != null ? (int)turret.rarity : 0,
                WeaponId = weapon != null ? weapon.partId : string.Empty,
                WeaponRarity = weapon != null ? (int)weapon.rarity : 0
            };
        }

        private void OnSkinChanged(SkinChangedEvent evt)
        {
            if (Skins == null) return;
            hangarPodium?.RefreshSkin(Skins.DisplayedSkin, Skins.DisplayedCustomColor);
            if (TankAssembler != null && playerTankRoot.gameObject.activeSelf)
            {
                TankAssembler.ApplySkin(Skins.ActiveSkin, Skins.CustomColor);
            }
        }

        private void OnCommanderPassStateChanged(CommanderPassStateChangedEvent evt)
        {
            if (FeatureUnlocks != null &&
                YG2.saves != null &&
                YG2.saves.hasCommanderPassPremium &&
                !FeatureUnlocks.IsUnlocked(GameFeatureId.CommanderPass))
            {
                FeatureUnlocks.EvaluateUnlocks(saveIfPersistedFlagsChanged: true, emitEventsOnNewUnlocks: true);
            }
        }

        private void PublishHudSnapshot()
        {
            PublishXp();
            PublishKillsScore();
            EventBus.Publish(new PartsUpdatedEvent());
            LevelConfigData activeLvl = _currentRunLevel != null ? _currentRunLevel : (LevelProgression != null ? LevelProgression.GetSelectedLevel() : null);
            bool isEndlessHud = _hasActiveChallenge ? _activeChallengeDef.IsEndlessTarget : (LevelProgression != null && LevelProgression.SelectedEndlessMode);
            float opDuration = activeLvl != null ? activeLvl.GetOperationDurationSeconds() : 450f;
            EventBus.Publish(new RunTimerSecondEvent { Minutes = 0, Seconds = 0, TotalSeconds = 0f, OperationDuration = isEndlessHud ? -1f : opDuration });
        }

        private void PublishXp()
        {
            EventBus.Publish(new XpChangedEvent
            {
                CurrentXp = CurrentXp,
                RequiredXp = RequiredXp,
                Level = RunLevel
            });
        }

        private void PublishKillsScore()
        {
            EventBus.Publish(new KillsScoreChangedEvent
            {
                Kills = Kills,
                Score = Score,
                RunScrap = RunScrapEarned
            });
        }

        private void HandleSdkDataUpdated()
        {
            FeatureUnlocks?.RefreshFromSaves();
            LevelProgression?.EnsureThreatProgressMigrated(saveIfChanged: false);
            DailyContracts?.EnsureDailyContractsCurrent(saveIfChanged: false);
            CommanderPass?.SyncUnlockedTitlesFromClaims(saveIfChanged: false);
            Drones?.SyncFromSaves(saveIfChanged: false);
            SkillTree?.SyncFromSaves(saveIfChanged: false);
            SpecialChallenges?.RefreshFromSaves();
            Achievements?.RefreshFromSaves();
            Achievements?.PerformRetroSync(saveIfChanged: false, emitToasts: false);
            YandexShop?.SyncLegacyOwnershipWithSaves();
            TestDrive?.EnsureOfferReady();
            EventBus.Publish(new ChallengeStateChangedEvent());
            EventBus.Publish(new AchievementStateChangedEvent());
            EventBus.Publish(new SkillTreeStateChangedEvent());
            EventBus.Publish(new DailyContractStateChangedEvent());
            EventBus.Publish(new CommanderPassStateChangedEvent());
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                Achievements?.FlushCombatCounters(saveIfDirty: true);
                DailyContracts?.FlushRunProgress(RunTime, GetRunDroneDamage(), isRunEnd: false, saveImmediately: true);
            }
        }

        private void HandleAuxTurretFire(Vector3 pos, Vector3 vel, float dmg)
        {
            SpawnPlayerProjectile(pos, vel, dmg, false, Stats.GetInt(StatType.Pierce), Stats.Get(StatType.BlastRadius), 0.9f);
        }

        private void OnDestroy()
        {
            CommanderPass?.Dispose();
            Achievements?.FlushCombatCounters(saveIfDirty: false);
            Achievements?.Dispose();
            _newWeaponsRig.Dispose();
            var boot = GameBootstrapper.Instance;
            if (boot != null && boot.YandexPlatform != null)
            {
                boot.YandexPlatform.OnSdkDataUpdated -= HandleSdkDataUpdated;
            }
            EventBus.Unsubscribe<SkinChangedEvent>(OnSkinChanged);
            EventBus.Unsubscribe<CommanderPassStateChangedEvent>(OnCommanderPassStateChanged);
            Waves.OnEnemyKilled -= HandleEnemyKilled;
            Waves.OnEnemyProjectileRequested -= HandleEnemyProjectileRequested;
            Waves.OnFinalBossTriggered -= HandleFinalBossTriggered;
            Waves.OnEndlessBossTriggered -= HandleEndlessBossTriggered;
            Waves.OnFinalBossDefeated -= HandleFinalBossDefeated;
            Waves.OnFinalBossTimedOut -= HandleFinalBossTimedOut;
            if (MidRunEvents != null)
            {
                MidRunEvents.OnDropZoneCompleted -= HandleDropZoneCompleted;
                MidRunEvents.OnLootCourierKilled -= HandleLootCourierKilled;
                MidRunEvents.OnOverloadCompleted -= HandleOverloadCompleted;
            }
            if (PlayerHealth != null)
            {
                PlayerHealth.OnTankDestroyed -= HandlePlayerDestroyed;
                PlayerHealth.OnTankDamaged -= HandlePlayerTankDamaged;
            }
        }

        private void SpawnEquippedDroneForRun()
        {
            if (DroneController == null) return;
            var boot = GameBootstrapper.Instance;

            // Тест-драйв дрона на 5-м уровне (строго в RAM, не затрагивает сейв)
            if (_testDriveAppliedThisRun &&
                _activeRunTestDrive.Kind == TestDriveOfferKind.Level5Drone &&
                _activeRunTestDrive.Drone != null)
            {
                DroneData tdDrone = _activeRunTestDrive.Drone;
                int tdLevel = Mathf.Max(5, tdDrone.maxLevel);
                DroneController.ActivateForRun(
                    catalog,
                    tdDrone,
                    tdLevel,
                    0,
                    boot != null ? boot.Pools : null,
                    boot != null ? boot.EnemyGrid : null,
                    explosionPrefab,
                    projectilePlayerPrefab,
                    _hitSparkPool,
                    shockwaveRingPrefab);
                DroneParticipatedThisRun = DroneController.IsDroneActive && DroneController.ActiveDroneData != null;
                RunActiveDroneData = DroneParticipatedThisRun ? DroneController.ActiveDroneData : null;
                return;
            }

            bool dronesUnlocked = (FeatureUnlocks != null && FeatureUnlocks.AreDronesUnlocked) ||
                                  (YG2.saves != null && YG2.saves.dronesUnlocked);
            DroneService droneService = Drones;
            if (!dronesUnlocked || droneService == null)
            {
                DroneController.Deactivate();
                DroneParticipatedThisRun = false;
                RunActiveDroneData = null;
                return;
            }

            droneService.SyncFromSaves(saveIfChanged: false);
            DroneData equipped = droneService.GetEquippedDrone();
            if (equipped == null)
            {
                DroneController.Deactivate();
                DroneParticipatedThisRun = false;
                RunActiveDroneData = null;
                return;
            }

            DroneProgressEntry progress = droneService.GetProgress(equipped.id);
            int level = progress != null ? progress.level : 1;
            int mastery = progress != null ? progress.masteryLevel : 0;
            DroneController.ActivateForRun(
                catalog,
                equipped,
                level,
                mastery,
                boot != null ? boot.Pools : null,
                boot != null ? boot.EnemyGrid : null,
                explosionPrefab,
                projectilePlayerPrefab,
                _hitSparkPool,
                shockwaveRingPrefab);
            DroneParticipatedThisRun = DroneController.IsDroneActive && DroneController.ActiveDroneData != null;
            RunActiveDroneData = DroneParticipatedThisRun ? DroneController.ActiveDroneData : null;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            return comp != null ? comp : go.AddComponent<T>();
        }

        private float GetCurrentShardDropMultiplier()
        {
            if (Waves != null && Waves.IsEndlessMode)
            {
                return Mathf.Min(2.5f, 1.0f + 0.15f * Mathf.Max(0, _endlessBossKillsThisRun - 1));
            }

            LevelConfigData lvl = _currentRunLevel != null ? _currentRunLevel : LevelProgression?.GetSelectedLevel();
            int levelIndex = lvl != null ? Mathf.Clamp(lvl.levelIndex, 0, 4) : 0;
            return (1.0f + 0.2f * levelIndex) * _activeRunThreatMods.ShardsMult;
        }

        private float GetRunDroneDamage()
        {
            return DamageStats != null ? DamageStats.Get(DamageSourceCategory.Drone) : 0f;
        }

        private void GrantDefeatConsolationIfEligible()
        {
            if (_defeatConsolationGrantedThisRun) return;
            if ((Waves != null && Waves.IsEndlessMode) || _hasActiveChallenge) return;

            LevelConfigData lvl = _currentRunLevel != null ? _currentRunLevel : LevelProgression?.GetSelectedLevel();
            if (lvl == null || lvl.isEndlessMode) return;

            _defeatConsolationGrantedThisRun = true;

            float scrapPercent = 0f;
            if (RunTime >= 360f) scrapPercent = 0.35f;
            else if (RunTime >= 240f) scrapPercent = 0.20f;
            else if (RunTime >= 120f) scrapPercent = 0.10f;

            if (scrapPercent > 0f && lvl.completionScrapReward > 0)
            {
                int scrapBonus = Mathf.RoundToInt(lvl.completionScrapReward * scrapPercent * Stats.Get(StatType.ScrapGain));
                if (scrapBonus > 0)
                {
                    RunScrapEarned += scrapBonus;
                    HangarUpgrades?.AddScrap(scrapBonus, saveImmediately: false);
                    Achievements?.NotifyScrapCollected(scrapBonus);
                }
            }

            float bossTriggerSeconds = lvl.waveConfig != null
                ? lvl.waveConfig.GetFinalBossTriggerSeconds()
                : lvl.operationDurationSeconds;
            if (bossTriggerSeconds <= 0f) bossTriggerSeconds = 450f;

            if (_reachedFinalBossPhaseThisRun || RunTime >= bossTriggerSeconds)
            {
                int shardBonus = lvl.levelIndex <= 1 ? 2 : 3;
                RunDroneShardsEarned += shardBonus;
                HangarUpgrades?.AddDroneShards(shardBonus, saveImmediately: false);
            }
        }

        private int RollMiniBossShardCount()
        {
            int min = Mathf.Max(0, miniBossMinShards);
            int max = Mathf.Max(min, miniBossMaxShards);
            int baseRoll = Random.Range(min, max + 1);
            return baseRoll > 0 ? Mathf.CeilToInt(baseRoll * GetCurrentShardDropMultiplier()) : 0;
        }

        private int RollFinalBossShardCount()
        {
            int min = Mathf.Max(0, finalBossMinShards);
            int max = Mathf.Max(min, finalBossMaxShards);
            int baseRoll = Random.Range(min, max + 1);
            return baseRoll > 0 ? Mathf.CeilToInt(baseRoll * GetCurrentShardDropMultiplier()) : 0;
        }

        private void SpawnDroneShardsBurst(Vector3 centerPos, int count)
        {
            var pools = GameBootstrapper.Instance != null ? GameBootstrapper.Instance.Pools : null;
            if (count <= 0 || pools == null || xpCrystalPrefab == null) return;

            float stepAngle = (Mathf.PI * 2f) / Mathf.Max(1, count);
            float baseAngle = Random.value * Mathf.PI * 2f;
            float spreadRadius = count == 1 ? 0.45f : 1.15f;

            for (int i = 0; i < count; i++)
            {
                float ang = baseAngle + i * stepAngle;
                Vector3 spawnPos = new Vector3(
                    centerPos.x + Mathf.Cos(ang) * spreadRadius,
                    0.55f,
                    centerPos.z + Mathf.Sin(ang) * spreadRadius);

                GameObject go = pools.Get(xpCrystalPrefab, spawnPos, Quaternion.identity);
                if (go == null) continue;
                GetOrAdd<SimplePickup3D>(go).InitDroneShard(
                    pools,
                    PlayerHealth,
                    Stats,
                    1,
                    _cachedOnDroneShardPickedUp);
            }
        }

        private void HandleDroneShardPickedUp(int amount)
        {
            HandleDroneShardPickedUp(amount, allowDialogueImmediately: true);
        }

        private void HandleDroneShardPickedUp(int amount, bool allowDialogueImmediately)
        {
            if (amount <= 0) return;

            RunDroneShardsEarned += amount;
            HangarUpgrades?.AddDroneShards(amount, saveImmediately: true);

            EventBus.Publish(new ToastEvent
            {
                Message = LocalizationService.Format("toast_drone_shard_picked", amount),
                AccentColor = new Color(0.68f, 0.36f, 1.0f, 1f)
            });

            if (YG2.saves != null && !YG2.saves.hasPickedUpFirstDroneShard)
            {
                FeatureUnlocks?.NotifyFirstDroneShardPickedUp();
                Drones?.SyncFromSaves(saveIfChanged: true);
                if ((FeatureUnlocks != null && FeatureUnlocks.AreDronesUnlocked) || YG2.saves.dronesUnlocked)
                {
                    MidRunEvents?.SetDronesUnlocked(true);
                }
            }

            if (allowDialogueImmediately &&
                YG2.saves != null &&
                !YG2.saves.hasSeenDroneShardDialogue &&
                Dialogues != null &&
                !Dialogues.IsPlaying)
            {
                var boot = GameBootstrapper.Instance;
                if (boot != null && boot.CurrentState == AppState.Playing)
                {
                    boot.SetAppState(AppState.IntroDialogue);
                    if (!Dialogues.TryPlayFirstDroneShardDialogue(FeatureUnlocks, () =>
                        {
                            if (boot != null && boot.CurrentState == AppState.IntroDialogue)
                            {
                                boot.SetAppState(AppState.Playing);
                            }
                        }))
                    {
                        if (boot.CurrentState == AppState.IntroDialogue)
                        {
                            boot.SetAppState(AppState.Playing);
                        }
                    }
                }
            }
        }

        private void HandleScrapPickedUp(int amount)
        {
            if (amount <= 0) return;
            RunScrapEarned += amount;
            HangarUpgrades?.AddScrap(amount);
            Achievements?.NotifyScrapCollected(amount);
            PublishKillsScore();
        }

        private bool IsStockTankChallengeActive()
        {
            return _hasActiveChallenge &&
                   string.Equals(_activeChallengeDef.Id, SpecialChallengeService.IdStockTank, System.StringComparison.Ordinal);
        }

        private void HandleDropZoneCompleted(Vector3 pos, bool isEpicPlus)
        {
            DailyContracts?.RecordDynamicEventCompleted();
            int scrapTotal = Random.Range(25, 46);
            SpawnScrapBurst(pos, scrapTotal, 4);

            if (IsStockTankChallengeActive())
            {
                int bonusScrap = Random.Range(45, 66);
                SpawnScrapBurst(pos, bonusScrap, 5);
                AddXp(40f + RunLevel * 8f);
                EventBus.Publish(new ToastEvent
                {
                    Message = LocalizationService.T("toast_event_stock_tank_bonus"),
                    AccentColor = new Color(0.98f, 0.75f, 0.14f, 1f)
                });
                return;
            }

            Rarity minRarity = isEpicPlus ? Rarity.Epic : Rarity.Rare;
            SpawnGuaranteedEventCrate(pos, minRarity, boostLegendary: false);
        }

        private void HandleLootCourierKilled(Vector3 pos)
        {
            DailyContracts?.RecordDynamicEventCompleted();
            int scrapTotal = Random.Range(40, 81);
            SpawnScrapBurst(pos, scrapTotal, 6);

            var pools = GameBootstrapper.Instance != null ? GameBootstrapper.Instance.Pools : null;
            if (!IsHealingDisabledByChallenge && medkitPrefab != null && pools != null && SimplePickup3D.ActiveMedkitCount < 10)
            {
                GameObject medGo = pools.Get(medkitPrefab, pos + new Vector3(-0.7f, 0.35f, 0.4f), Quaternion.identity);
                if (medGo != null) GetOrAdd<SimplePickup3D>(medGo).InitMedkit(pools, PlayerHealth);
            }

            bool dronesUnlocked = (FeatureUnlocks != null && FeatureUnlocks.AreDronesUnlocked) ||
                                  (YG2.saves != null && YG2.saves.dronesUnlocked);
            if (dronesUnlocked)
            {
                LevelConfigData lvl = _currentRunLevel != null ? _currentRunLevel : LevelProgression?.GetSelectedLevel();
                int levelIndex = lvl != null ? lvl.levelIndex : 0;
                bool highTier = (Waves != null && Waves.IsEndlessMode) || levelIndex >= 2;
                int shardCount = highTier ? Random.Range(2, 4) : Random.Range(1, 3);
                SpawnDroneShardsBurst(pos, shardCount);
            }
            else
            {
                // Защита новичка до открытия Дронов: вместо Осколков выдаём дополнительный Лом и XP
                SpawnScrapBurst(pos, Random.Range(35, 56), 4);
                AddXp(30f + RunLevel * 6f);
            }
        }

        private void HandleOverloadCompleted(Vector3 pos)
        {
            DailyContracts?.RecordDynamicEventCompleted();
            int scrapTotal = Random.Range(40, 71);
            SpawnScrapBurst(pos, scrapTotal, 5);

            if (IsStockTankChallengeActive())
            {
                int bonusScrap = Random.Range(60, 86);
                SpawnScrapBurst(pos, bonusScrap, 6);
                AddXp(55f + RunLevel * 10f);
                EventBus.Publish(new ToastEvent
                {
                    Message = LocalizationService.T("toast_event_stock_tank_bonus"),
                    AccentColor = new Color(0.98f, 0.75f, 0.14f, 1f)
                });
                return;
            }

            SpawnGuaranteedEventCrate(pos, Rarity.Epic, boostLegendary: true);
        }

        private void SpawnScrapBurst(Vector3 centerPos, int totalAmount, int pickupCount)
        {
            var pools = GameBootstrapper.Instance != null ? GameBootstrapper.Instance.Pools : null;
            if (totalAmount <= 0 || pools == null || scrapPickupPrefab == null) return;

            int count = Mathf.Clamp(pickupCount, 1, totalAmount);
            int baseChunk = totalAmount / count;
            int remainder = totalAmount - baseChunk * count;
            float baseAngle = Random.value * Mathf.PI * 2f;
            float stepAngle = (Mathf.PI * 2f) / count;

            for (int i = 0; i < count; i++)
            {
                int chunk = baseChunk + (i < remainder ? 1 : 0);
                float ang = baseAngle + i * stepAngle;
                float r = count == 1 ? 0.35f : Random.Range(0.9f, 2.0f);
                Vector3 spawnPos = new Vector3(centerPos.x + Mathf.Cos(ang) * r, 0.35f, centerPos.z + Mathf.Sin(ang) * r);
                GameObject go = pools.Get(scrapPickupPrefab, spawnPos, Quaternion.identity);
                if (go == null) continue;
                GetOrAdd<SimplePickup3D>(go).InitScrap(pools, PlayerHealth, Stats, chunk, _cachedOnScrapPickedUp);
            }
        }

        private void SpawnGuaranteedEventCrate(Vector3 pos, Rarity minRarity, bool boostLegendary)
        {
            var pools = GameBootstrapper.Instance != null ? GameBootstrapper.Instance.Pools : null;
            if (lootCratePrefab == null || pools == null) return;

            TankPartData rolled = RollPartWithMinRarity(minRarity, boostLegendary);
            if (rolled == null) return;

            Vector3 spawnPos = new Vector3(pos.x, 0.22f, pos.z);
            GameObject go = pools.Get(lootCratePrefab, spawnPos, Quaternion.identity);
            if (go != null)
            {
                GetOrAdd<LootPartCrate3D>(go).Init(pools, rolled, PlayerHealth, OpenPartComparison);
            }
        }

        private TankPartData RollPartWithMinRarity(Rarity minRarity, bool boostLegendary)
        {
            if (catalog == null) return null;

            bool hasRarityCap = _hasActiveChallenge && _activeChallengeDef.HasMaxPartRarityLimit;
            Rarity maxAllowed = hasRarityCap ? _activeChallengeDef.MaxPartRarity : Rarity.Mythic;
            if (minRarity > maxAllowed) minRarity = maxAllowed;

            SkillTreeService tree = SkillTree;
            int slotRoll = Random.Range(0, 3);

            if (tree != null)
            {
                List<string> unlockedArchs = slotRoll switch
                {
                    0 => _runUnlockedHullIds,
                    1 => _runUnlockedTurretIds,
                    _ => _runUnlockedWeaponIds
                };
                if (unlockedArchs.Count == 0) RefreshRunLootPools();

                if (unlockedArchs.Count > 0)
                {
                    string chosenArch = unlockedArchs[Random.Range(0, unlockedArchs.Count)];
                    float highMult = tree.GetHighRarityWeightMultiplier(chosenArch);
                    Rarity rolledRarity = RollRarityFromFloor(minRarity, boostLegendary, highMult, _activeRunThreatMods.HighRarityCrateBonus);
                    if (rolledRarity > maxAllowed) rolledRarity = maxAllowed;

                    TankPartData exact = tree.GetExactPartForRarity(chosenArch, rolledRarity);
                    if (exact != null && tree.IsPartUnlocked(exact.partId)) return exact;

                    TankPartData below = tree.GetBestAvailablePartAtOrBelow(chosenArch, rolledRarity);
                    if (below != null && below.rarity >= minRarity && tree.IsPartUnlocked(below.partId)) return below;

                    _partPoolBuffer.Clear();
                    if (slotRoll == 0) CollectUnlockedPartsOfRarity(catalog.hulls, rolledRarity, tree);
                    else if (slotRoll == 1) CollectUnlockedPartsOfRarity(catalog.turrets, rolledRarity, tree);
                    else CollectUnlockedPartsOfRarity(catalog.weapons, rolledRarity, tree);
                    if (_partPoolBuffer.Count > 0) return _partPoolBuffer[Random.Range(0, _partPoolBuffer.Count)];

                    _partPoolBuffer.Clear();
                    if (slotRoll == 0) CollectUnlockedPartsUpToRarity(catalog.hulls, maxAllowed, tree);
                    else if (slotRoll == 1) CollectUnlockedPartsUpToRarity(catalog.turrets, maxAllowed, tree);
                    else CollectUnlockedPartsUpToRarity(catalog.weapons, maxAllowed, tree);
                    for (int i = _partPoolBuffer.Count - 1; i >= 0; i--)
                    {
                        if (_partPoolBuffer[i] == null || _partPoolBuffer[i].rarity < minRarity)
                            _partPoolBuffer.RemoveAt(i);
                    }
                    if (_partPoolBuffer.Count > 0) return _partPoolBuffer[Random.Range(0, _partPoolBuffer.Count)];
                }
            }

            return RollPartForDrop(minRarity >= Rarity.Epic);
        }

        private static Rarity RollRarityFromFloor(Rarity minRarity, bool boostLegendary, float highMult, float threatCrateBonus = 0f)
        {
            float mBoost = Mathf.Max(1f, highMult) * (1f + Mathf.Max(0f, threatCrateBonus));
            float lBoost = (1f + (Mathf.Max(1f, highMult) - 1f) * 0.55f) * (1f + Mathf.Max(0f, threatCrateBonus));
            float eBoost = 1f + Mathf.Max(0f, threatCrateBonus);

            float wR = minRarity <= Rarity.Rare ? 58f : 0f;
            float wE = minRarity <= Rarity.Epic ? (boostLegendary ? 38f : (minRarity == Rarity.Rare ? 30f : 55f)) * eBoost : 0f;
            float wL = (boostLegendary ? 44f : (minRarity == Rarity.Rare ? 10f : 31f)) * lBoost;
            float wM = (boostLegendary ? 18f : (minRarity == Rarity.Rare ? 2f : 14f)) * mBoost;

            float total = wR + wE + wL + wM;
            float r = Random.value * total;
            if (r < wM) return Rarity.Mythic;
            r -= wM;
            if (r < wL) return Rarity.Legendary;
            r -= wL;
            if (r < wE) return Rarity.Epic;
            return Rarity.Rare;
        }

        private void TryStartHangarPostDialogueChain()
        {
            if (TryStartCampaignEpilogueIfNeeded(TryStartDroneHangarTutorialIfNeeded))
            {
                return;
            }
            TryStartDroneHangarTutorialIfNeeded();
        }

        public bool TryStartCampaignEpilogueIfNeeded(System.Action onCompleted = null)
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.CurrentState != AppState.HangarHub)
            {
                onCompleted?.Invoke();
                return false;
            }
            if (Dialogues == null || Dialogues.IsPlaying)
            {
                onCompleted?.Invoke();
                return false;
            }
            if (YG2.saves == null || YG2.saves.hasSeenCampaignEpilogue)
            {
                onCompleted?.Invoke();
                return false;
            }

            bool clearedMission5 = _pendingCampaignEpilogue || (FeatureUnlocks != null && FeatureUnlocks.IsStoryMissionCompleted(5));
            if (!clearedMission5)
            {
                onCompleted?.Invoke();
                return false;
            }

            _pendingCampaignEpilogue = false;
            return Dialogues.TryPlayCampaignEpilogueDialogue(
                onBeforePlayGranted: () =>
                {
                    HangarUpgrades?.AddScrap(CampaignEpilogueScrapReward, saveImmediately: false);
                    HangarUpgrades?.AddDroneShards(CampaignEpilogueShardsReward, saveImmediately: false);
                    EventBus.Publish(new ToastEvent
                    {
                        Message = LocalizationService.T("toast_campaign_epilogue_reward"),
                        AccentColor = new Color(0.984f, 0.749f, 0.141f, 1f)
                    });
                },
                onCompleted: onCompleted);
        }

        private void TryStartDroneHangarTutorialIfNeeded()
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.CurrentState != AppState.HangarHub) return;
            if (Dialogues == null || Dialogues.IsPlaying) return;

            if (YG2.saves != null && YG2.saves.dronesUnlocked && !YG2.saves.hasCompletedDroneHangarTutorial)
            {
                Drones?.SyncFromSaves(saveIfChanged: true);
                Dialogues.TryPlayDroneHangarTutorialDialogue(FeatureUnlocks, () => TryStartSkillTreeTutorialIfNeeded());
                return;
            }

            TryStartSkillTreeTutorialIfNeeded();
        }

        public bool TryStartSkillTreeTutorialIfNeeded(System.Action onCompleted = null)
        {
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.CurrentState != AppState.HangarHub)
            {
                onCompleted?.Invoke();
                return false;
            }
            if (Dialogues == null || Dialogues.IsPlaying)
            {
                onCompleted?.Invoke();
                return false;
            }
            if (FeatureUnlocks == null || !FeatureUnlocks.IsUnlocked(GameFeatureId.SkillTree))
            {
                onCompleted?.Invoke();
                return false;
            }
            if (YG2.saves == null || YG2.saves.hasSeenSkillTreeTutorial)
            {
                onCompleted?.Invoke();
                return false;
            }

            return Dialogues.TryPlaySkillTreeTutorialDialogue(FeatureUnlocks, onCompleted);
        }

#if UNITY_EDITOR
        [ContextMenu("Daily Rewards/Reset Claim Timer (Test)")]
        private void ContextResetDailyClaimTimer()
        {
            DailyRewards?.ResetDailyClaimTimerForTest();
            Debug.Log("[DailyRewards] Claim timer reset for test. Next reward is claimable now.");
        }

        [ContextMenu("Daily Rewards/Reset All Progress (Test)")]
        private void ContextResetAllDailyProgress()
        {
            DailyRewards?.ResetAllDailyProgressForTest();
            Debug.Log("[DailyRewards] All daily reward progress reset for test (Week 1, Day 1).");
        }

        [ContextMenu("Feature Unlocks/Reset All Unlocks (Test)")]
        private void ContextResetAllFeatureUnlocks()
        {
            FeatureUnlocks?.DebugResetAllUnlocks();
            Debug.Log("[FeatureUnlocks] All feature unlocks, notifications and drone flags reset.");
        }

        [ContextMenu("Feature Unlocks/Unlock All Features (Test)")]
        private void ContextUnlockAllFeatures()
        {
            FeatureUnlocks?.DebugUnlockAllFeatures();
            Debug.Log("[FeatureUnlocks] All features force-unlocked.");
        }

        [ContextMenu("Feature Unlocks/Simulate Mission 1 Completed (Test)")]
        private void ContextSimulateMission1Completed()
        {
            FeatureUnlocks?.DebugSimulateMission1Completed();
            Debug.Log("[FeatureUnlocks] Mission 1 completion simulated. EndlessMode, SpecialChallenges, DailyContracts & CommanderPass unlocked.");
        }

        [ContextMenu("Skill Tree/Simulate Mission 2 Completed (Test)")]
        private void ContextSimulateMission2Completed()
        {
            if (YG2.saves == null) return;
            if (YG2.saves.completedLevelIds == null) YG2.saves.completedLevelIds = new List<string>();
            if (catalog != null && catalog.levels != null)
            {
                for (int i = 0; i < catalog.levels.Count; i++)
                {
                    LevelConfigData lvl = catalog.levels[i];
                    if (lvl != null && !lvl.isEndlessMode && lvl.levelIndex <= 1 && !string.IsNullOrEmpty(lvl.levelId))
                    {
                        if (!YG2.saves.completedLevelIds.Contains(lvl.levelId))
                            YG2.saves.completedLevelIds.Add(lvl.levelId);
                    }
                }
            }
            if (YG2.saves.highestUnlockedLevelIndex < 2) YG2.saves.highestUnlockedLevelIndex = 2;
            YG2.saves.endlessModeUnlocked = true;
            FeatureUnlocks?.EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: true);
            GameBootstrapper.Instance?.Platform?.SaveProgress(true);
            Debug.Log("[SkillTree] Mission 2 completion simulated. SkillTree unlocked = " + (FeatureUnlocks?.IsSkillTreeUnlocked ?? false));
        }

        [ContextMenu("Skill Tree/Unlock All Nodes (Test)")]
        private void ContextSkillTreeUnlockAll()
        {
            SkillTree?.DebugUnlockAllNodes();
            Debug.Log("[SkillTree] All experimental nodes unlocked for test.");
        }

        [ContextMenu("Skill Tree/Reset All Nodes & Tutorial (Test)")]
        private void ContextSkillTreeResetAll()
        {
            SkillTree?.DebugResetAllNodes();
            Debug.Log("[SkillTree] All nodes and tutorial flag reset.");
        }

        [ContextMenu("Feature Unlocks/Reset Unlock Notifications (Test)")]
        private void ContextResetUnlockNotifications()
        {
            FeatureUnlocks?.DebugResetUnlockNotifications();
            Debug.Log("[FeatureUnlocks] Unlock notification mask reset. Re-enter hangar to test banner.");
        }

        [ContextMenu("Feature Unlocks/Simulate First Drone Shard Pickup (Test)")]
        private void ContextSimulateFirstDroneShardPickup()
        {
            FeatureUnlocks?.NotifyFirstDroneShardPickedUp();
            Debug.Log("[FeatureUnlocks] First drone shard pickup simulated. Drones unlocked = " + (FeatureUnlocks?.AreDronesUnlocked ?? false));
        }

        [ContextMenu("Special Challenges/Complete Next Challenge (Test)")]
        private void ContextCompleteNextChallenge()
        {
            string completedId = SpecialChallenges?.DebugCompleteNextChallenge();
            Debug.Log(string.IsNullOrEmpty(completedId)
                ? "[SpecialChallenges] All challenges are already completed."
                : $"[SpecialChallenges] Challenge force-completed: {completedId}. Open Challenges in Hangar to claim reward.");
        }

        [ContextMenu("Special Challenges/Complete Glass Cannon (Test)")]
        private void ContextCompleteGlassCannon()
        {
            SpecialChallenges?.MarkCompleted(SpecialChallengeService.IdGlassCannon, out _);
            Debug.Log("[SpecialChallenges] Glass Cannon force-completed and saved.");
        }

        [ContextMenu("Special Challenges/Complete Titan Slayer (Test)")]
        private void ContextCompleteTitanSlayer()
        {
            SpecialChallenges?.MarkCompleted(SpecialChallengeService.IdTitanSlayer, out _);
            Debug.Log("[SpecialChallenges] Titan Slayer force-completed and saved.");
        }

        [ContextMenu("Special Challenges/Claim All Completed Rewards (Test)")]
        private void ContextClaimAllChallengeRewards()
        {
            int count = SpecialChallenges != null ? SpecialChallenges.DebugClaimAllCompletedRewards() : 0;
            Debug.Log($"[SpecialChallenges] Claimed {count} challenge rewards and saved.");
        }

        [ContextMenu("Special Challenges/Reset All Challenge Progress (Test)")]
        private void ContextResetAllChallenges()
        {
            SpecialChallenges?.DebugResetAllChallenges();
            Debug.Log("[SpecialChallenges] All challenge progress, claimed rewards and visit flag reset.");
        }

        [ContextMenu("Achievements/Simulate +100 Kills (Test)")]
        private void ContextAchSimulate100Kills()
        {
            Achievements?.DebugSimulateKills(100);
            Debug.Log("[Achievements] Simulated +100 kills.");
        }

        [ContextMenu("Achievements/Simulate +1 Boss Kill (Test)")]
        private void ContextAchSimulateBossKill()
        {
            Achievements?.DebugSimulateBossKill();
            Debug.Log("[Achievements] Simulated +1 boss kill.");
        }

        [ContextMenu("Achievements/Unlock Next Achievement Tier (Test)")]
        private void ContextAchUnlockNext()
        {
            string id = Achievements?.DebugUnlockNextAchievement();
            Debug.Log(string.IsNullOrEmpty(id)
                ? "[Achievements] All main achievements are already at max tier."
                : $"[Achievements] Unlocked next tier for: {id}");
        }

        [ContextMenu("Achievements/Unlock Secret RuslanMartin (Test)")]
        private void ContextAchUnlockSecretRuslan()
        {
            Achievements?.DebugUnlockSecretByCode(AchievementCatalog.CodeRuslan);
            Debug.Log("[Achievements] Unlocked secret achievement: RuslanMartin.");
        }

        [ContextMenu("Achievements/Unlock All 14 Main (Test 100% Legend)")]
        private void ContextAchUnlockAllMain()
        {
            Achievements?.DebugUnlockAllMainAchievements();
            Debug.Log("[Achievements] Unlocked all 14 main achievements. Master title Arena Legend should be unlocked.");
        }

        [ContextMenu("Achievements/Reset All Achievements & Titles (Test)")]
        private void ContextAchResetAll()
        {
            Achievements?.DebugResetAllAchievements();
            Debug.Log("[Achievements] Reset all achievement progress, counters and titles.");
        }

        public void ResetTutorialForTest()
        {
            if (YG2.saves != null)
            {
                YG2.saves.tutorialCompleted = false;
            }
            GameBootstrapper.Instance?.Platform?.SaveProgress(true);
            Debug.Log("[Tutorial] tutorialCompleted reset to false and saved immediately.");
        }

        [ContextMenu("Tutorial & Dialogues/Reset Tutorial Flag (Test)")]
        private void ContextResetTutorialForTest()
        {
            ResetTutorialForTest();
        }

        [ContextMenu("Tutorial & Dialogues/Preview Hangar Intro Dialogue (Test)")]
        private void ContextPreviewHangarIntroDialogue()
        {
            if (Dialogues == null) return;
            if (Dialogues.IsPlaying)
            {
                Debug.LogWarning("[IntroDialogue] Another dialogue is already playing.");
                return;
            }
            Dialogues.DebugPlayIntroDialogue(() =>
            {
                IsDeployHighlightPending = true;
                EventBus.Publish(new IntroDialogueCompletedEvent());
            });
            Debug.Log("[IntroDialogue] Previewing hangar intro dialogue. Highlight on DEPLOY button will activate on close.");
        }

        [ContextMenu("Tutorial & Dialogues/Reset Intro Dialogue Flag (Test)")]
        private void ContextResetIntroDialogueFlag()
        {
            if (YG2.saves != null)
            {
                YG2.saves.hasCompletedIntroDialogue = false;
            }
            IsDeployHighlightPending = false;
            GameBootstrapper.Instance?.Platform?.SaveProgress(true);
            Debug.Log("[IntroDialogue] hasCompletedIntroDialogue reset to false and saved immediately.");
        }

        [ContextMenu("Tutorial & Dialogues/Platform Override: Auto")]
        private void ContextTutorialOverrideAuto()
        {
            debugTutorialPlatformOverride = TutorialPlatformOverride.Auto;
            Debug.Log("[Tutorial] Platform override set to Auto.");
        }

        [ContextMenu("Tutorial & Dialogues/Platform Override: Force Desktop")]
        private void ContextTutorialOverrideDesktop()
        {
            debugTutorialPlatformOverride = TutorialPlatformOverride.ForceDesktop;
            Debug.Log("[Tutorial] Platform override set to ForceDesktop.");
        }

        [ContextMenu("Tutorial & Dialogues/Platform Override: Force Mobile")]
        private void ContextTutorialOverrideMobile()
        {
            debugTutorialPlatformOverride = TutorialPlatformOverride.ForceMobile;
            Debug.Log("[Tutorial] Platform override set to ForceMobile.");
        }

        [ContextMenu("Tutorial & Dialogues/Preview Tutorial - Desktop (Test)")]
        private void ContextPreviewTutorialDesktop()
        {
            PreviewTutorialBranch(false);
        }

        [ContextMenu("Tutorial & Dialogues/Preview Tutorial - Mobile (Test)")]
        private void ContextPreviewTutorialMobile()
        {
            PreviewTutorialBranch(true);
        }

        [ContextMenu("Tutorial & Dialogues/Preview Selected Boss Intro (Test)")]
        private void ContextPreviewSelectedBossIntro()
        {
            PreviewSelectedBossIntro();
        }

        private void PreviewTutorialBranch(bool forceMobile)
        {
            if (Dialogues == null) return;
            var boot = GameBootstrapper.Instance;
            bool restorePlaying = boot != null && boot.CurrentState == AppState.Playing;
            if (restorePlaying)
            {
                boot.SetAppState(AppState.IntroDialogue);
            }

            TryStartTutorialDialogue(forceMobile, () =>
            {
                if (restorePlaying && boot != null && boot.CurrentState == AppState.IntroDialogue)
                {
                    boot.SetAppState(AppState.Playing);
                }
            });
            Debug.Log($"[Tutorial] Previewing tutorial (isMobile={forceMobile}, twinStick={(YG2.saves != null && YG2.saves.twinStickMode)}).");
        }

        private void PreviewSelectedBossIntro()
        {
            BossEncounterData targetBoss = null;
            LevelConfigData lvl = LevelProgression != null ? LevelProgression.GetSelectedLevel() : null;
            if (lvl != null)
            {
                targetBoss = lvl.waveConfig != null && lvl.waveConfig.finalBoss != null ? lvl.waveConfig.finalBoss : lvl.finalBoss;
                if (targetBoss == null && lvl.waveConfig != null && lvl.waveConfig.endlessBossCycle != null && lvl.waveConfig.endlessBossCycle.Length > 0)
                {
                    targetBoss = lvl.waveConfig.endlessBossCycle[0];
                }
            }
            if (targetBoss == null && catalog != null && catalog.levels != null)
            {
                for (int i = 0; i < catalog.levels.Count; i++)
                {
                    LevelConfigData cand = catalog.levels[i];
                    if (cand == null) continue;
                    targetBoss = cand.waveConfig != null && cand.waveConfig.finalBoss != null ? cand.waveConfig.finalBoss : cand.finalBoss;
                    if (targetBoss != null) break;
                }
            }
            if (targetBoss == null)
            {
                Debug.LogWarning("[BossDialogue] No BossEncounterData found to preview.");
                return;
            }

            var boot = GameBootstrapper.Instance;
            if (boot != null && boot.CurrentState == AppState.Playing)
            {
                ShowBossIntroDialogue(targetBoss, Waves.IsEndlessMode);
            }
            else
            {
                BuildBossIntroLines(targetBoss, Waves.IsEndlessMode);
                Dialogues?.TryPlayRuntimeSequence(null, _dialogueLinesBuffer, false);
            }
            Debug.Log($"[BossDialogue] Previewing {targetBoss.bossId} -> portrait {DialoguePortraitProvider.ResolveBossPortraitKey(targetBoss)}.");
        }
        [ContextMenu("Debug/Add +1000 Scrap & Shards")]
        private void ContextAddScrapAndShards1000()
        {
            if (HangarUpgrades != null)
            {
                HangarUpgrades.AddScrap(1000);
                HangarUpgrades.AddDroneShards(1000);
            }
            else if (YG2.saves != null)
            {
                YG2.saves.scrapBalance += 1000;
                YG2.saves.droneShards += 1000;
                EventBus.Publish(new ScrapChangedEvent { TotalScrap = YG2.saves.scrapBalance });
                EventBus.Publish(new DroneShardsChangedEvent { TotalShards = YG2.saves.droneShards });
                GameBootstrapper.Instance?.Platform?.SaveProgress(true);
            }
            Debug.Log($"[Debug] Added +1000 Scrap & +1000 Shards. Balance: scrap={(YG2.saves != null ? YG2.saves.scrapBalance : 0)}, shards={(YG2.saves != null ? YG2.saves.droneShards : 0)}.");
        }

        [ContextMenu("Debug/Unlock All Drones (incl. Daily)")]
        private void ContextUnlockAllDrones()
        {
            if (YG2.saves == null) return;
            YG2.saves.hasDefeatedFirstBossOrMiniBoss = true;
            YG2.saves.hasPickedUpFirstDroneShard = true;
            YG2.saves.dronesUnlocked = true;
            YG2.saves.hasDailyUniqueDroneReward = true;

            FeatureUnlocks?.EvaluateUnlocks(saveIfPersistedFlagsChanged: false, emitEventsOnNewUnlocks: true);

            if (YG2.saves.droneProgress == null)
            {
                YG2.saves.droneProgress = new List<DroneProgressEntry>(5);
            }

            if (catalog != null && catalog.drones != null)
            {
                for (int i = 0; i < catalog.drones.Count; i++)
                {
                    DroneData d = catalog.drones[i];
                    if (d == null || string.IsNullOrEmpty(d.id)) continue;

                    DroneProgressEntry entry = null;
                    for (int j = 0; j < YG2.saves.droneProgress.Count; j++)
                    {
                        var e = YG2.saves.droneProgress[j];
                        if (e != null && e.id == d.id)
                        {
                            entry = e;
                            break;
                        }
                    }

                    if (entry == null)
                    {
                        entry = new DroneProgressEntry { id = d.id, unlocked = true, level = 1, masteryLevel = 0 };
                        YG2.saves.droneProgress.Add(entry);
                    }
                    else
                    {
                        entry.unlocked = true;
                        if (entry.level < 1) entry.level = 1;
                    }
                    EventBus.Publish(new DroneUnlockedEvent { DroneId = d.id });
                }
            }

            if (string.IsNullOrEmpty(YG2.saves.equippedDroneId))
            {
                YG2.saves.equippedDroneId = DroneService.StarterDroneId;
                EventBus.Publish(new DroneEquippedChangedEvent { DroneId = YG2.saves.equippedDroneId });
            }

            Drones?.SyncFromSaves(saveIfChanged: false);
            GameBootstrapper.Instance?.Platform?.SaveProgress(true);
            EventBus.Publish(new DroneStateChangedEvent { DroneId = YG2.saves.equippedDroneId });
            Debug.Log("[Debug] Unlocked all drones (including Daily Reward drone Volta).");
        }

        [ContextMenu("Hulls/Equip Hull_Walker_Strider (Test)")]
        private void ContextEquipStrider() => DebugEquipHullById("Hull_Walker_Strider_Mythic");

        [ContextMenu("Hulls/Equip Hull_Walker_Arachnid (Test)")]
        private void ContextEquipArachnid() => DebugEquipHullById("Hull_Walker_Arachnid_Mythic");

        [ContextMenu("Hulls/Equip Hull_Walker_Colossus (Test)")]
        private void ContextEquipColossus() => DebugEquipHullById("Hull_Walker_Colossus_Mythic");

        [ContextMenu("Hulls/Equip Hull_Hover_Dart (Test)")]
        private void ContextEquipDart() => DebugEquipHullById("Hull_Hover_Dart_Mythic");

        [ContextMenu("Hulls/Equip Hull_Hover_Manta (Test)")]
        private void ContextEquipManta() => DebugEquipHullById("Hull_Hover_Manta_Mythic");

        [ContextMenu("Hulls/Equip Hull_Hover_Aegis (Test)")]
        private void ContextEquipAegis() => DebugEquipHullById("Hull_Hover_Aegis_Mythic");

        [ContextMenu("Hulls/Reset Equipped Hull to Default (Test)")]
        private void ContextResetHullToDefault()
        {
            if (YG2.saves != null)
            {
                YG2.saves.equippedHullId = "";
                GameBootstrapper.Instance?.Platform?.SaveProgress(true);
            }
            DebugEquipHullById(catalog != null && catalog.defaultHull != null ? catalog.defaultHull.partId : "");
        }

        [ContextMenu("Turrets/Equip Turret_TwinSync (Mythic Test)")]
        private void ContextEquipTwinSyncMythic() => DebugEquipTurretById("Turret_TwinSync_Mythic");

        [ContextMenu("Turrets/Equip Turret_TwinSync (Rare Test)")]
        private void ContextEquipTwinSyncRare() => DebugEquipTurretById("Turret_TwinSync_Rare");

        [ContextMenu("Turrets/Equip Turret_PulseCore (Mythic Test)")]
        private void ContextEquipPulseCoreMythic() => DebugEquipTurretById("Turret_PulseCore_Mythic");

        [ContextMenu("Turrets/Equip Turret_PulseCore (Rare Test)")]
        private void ContextEquipPulseCoreRare() => DebugEquipTurretById("Turret_PulseCore_Rare");

        [ContextMenu("Turrets/Equip Turret_Orbital (Mythic Test)")]
        private void ContextEquipOrbitalMythic() => DebugEquipTurretById("Turret_Orbital_Mythic");

        [ContextMenu("Turrets/Equip Turret_Orbital (Rare Test)")]
        private void ContextEquipOrbitalRare() => DebugEquipTurretById("Turret_Orbital_Rare");

        [ContextMenu("Turrets/Reset Equipped Turret to Default (Test)")]
        private void ContextResetTurretToDefault() => DebugEquipTurretById(catalog != null && catalog.defaultTurret != null ? catalog.defaultTurret.partId : "");

        [ContextMenu("Weapons/Equip Barrel_Plasma_Pulse (Mythic Test)")]
        private void ContextEquipPlasmaPulseMythic() => DebugEquipWeaponById("Barrel_Plasma_Pulse_Mythic");
        [ContextMenu("Weapons/Equip Barrel_Plasma_Mortar (Mythic Test)")]
        private void ContextEquipPlasmaMortarMythic() => DebugEquipWeaponById("Barrel_Plasma_Mortar_Mythic");
        [ContextMenu("Weapons/Equip Barrel_Plasma_Arc (Mythic Test)")]
        private void ContextEquipPlasmaArcMythic() => DebugEquipWeaponById("Barrel_Plasma_Arc_Mythic");

        [ContextMenu("Weapons/Equip Barrel_Rocket_Swarm (Mythic Test)")]
        private void ContextEquipRocketSwarmMythic() => DebugEquipWeaponById("Barrel_Rocket_Swarm_Mythic");
        [ContextMenu("Weapons/Equip Barrel_Rocket_Hunter (Mythic Test)")]
        private void ContextEquipRocketHunterMythic() => DebugEquipWeaponById("Barrel_Rocket_Hunter_Mythic");
        [ContextMenu("Weapons/Equip Barrel_Rocket_Salvo (Mythic Test)")]
        private void ContextEquipRocketSalvoMythic() => DebugEquipWeaponById("Barrel_Rocket_Salvo_Mythic");

        [ContextMenu("Weapons/Equip Barrel_Laser_Beam (Mythic Test)")]
        private void ContextEquipLaserBeamMythic() => DebugEquipWeaponById("Barrel_Laser_Beam_Mythic");
        [ContextMenu("Weapons/Equip Barrel_Laser_Burst (Mythic Test)")]
        private void ContextEquipLaserBurstMythic() => DebugEquipWeaponById("Barrel_Laser_Burst_Mythic");
        [ContextMenu("Weapons/Equip Barrel_Laser_Prism (Mythic Test)")]
        private void ContextEquipLaserPrismMythic() => DebugEquipWeaponById("Barrel_Laser_Prism_Mythic");

        [ContextMenu("Weapons/Reset Equipped Weapon to Default (Test)")]
        private void ContextResetWeaponToDefault() => DebugEquipWeaponById(catalog != null && catalog.defaultWeapon != null ? catalog.defaultWeapon.partId : "");

        private void DebugEquipWeaponById(string weaponId)
        {
            if (catalog == null) return;
            TankWeaponData weapon = string.IsNullOrEmpty(weaponId)
                ? catalog.defaultWeapon
                : catalog.FindWeaponByIdOrArchetype(weaponId);
            if (weapon == null)
            {
                Debug.LogWarning($"[Debug] Weapon '{weaponId}' not found in catalog. Run Tools/TS2/Setup New Weapons Catalog first.");
                return;
            }

            if (TankAssembler != null && playerTankRoot != null && playerTankRoot.gameObject.activeSelf)
            {
                TankAssembler.Assemble(TankAssembler.HullData ?? catalog.defaultHull, TankAssembler.TurretData ?? catalog.defaultTurret, weapon, Skins.ActiveSkin, Skins.CustomColor);
                Mythic?.RefreshEquippedMythics();
                _newWeaponsRig.ResetWeaponState();
                RefreshSynergies(notifyChanges: true);
                RebuildStats();
                EventBus.Publish(new PartsUpdatedEvent());
            }
            Debug.Log($"[Debug] Equipped weapon: {weapon.partId} ({weapon.branch} / {weapon.fireArchetype}, mythic={weapon.mythicAbility})");
        }

        private void DebugEquipTurretById(string turretId)
        {
            if (catalog == null) return;
            TankTurretData turret = string.IsNullOrEmpty(turretId)
                ? catalog.defaultTurret
                : catalog.FindTurretByIdOrArchetype(turretId);
            if (turret == null)
            {
                Debug.LogWarning($"[Debug] Turret '{turretId}' not found in catalog. Run Tools/TS2/Setup New Turrets Catalog first.");
                return;
            }

            if (hangarPodium != null)
            {
                hangarPodium.PreviewEquippedTurret(turret, Skins);
            }

            if (TankAssembler != null && playerTankRoot != null && playerTankRoot.gameObject.activeSelf)
            {
                TankAssembler.Assemble(TankAssembler.HullData ?? catalog.defaultHull, turret, TankAssembler.WeaponData ?? catalog.defaultWeapon, Skins.ActiveSkin, Skins.CustomColor);
                Mythic?.RefreshEquippedMythics();
                RefreshSynergies(notifyChanges: true);
                RebuildStats();
                EventBus.Publish(new PartsUpdatedEvent());
            }
            Debug.Log($"[Debug] Equipped turret: {turret.partId} ({turret.branch} / {turret.tacticalBehavior}, mythic={turret.mythicAbility})");
        }

        private void DebugEquipHullById(string hullId)
        {
            if (catalog == null) return;
            TankHullData hull = string.IsNullOrEmpty(hullId)
                ? catalog.defaultHull
                : catalog.FindHullByIdOrArchetype(hullId);
            if (hull == null)
            {
                Debug.LogWarning($"[Debug] Hull '{hullId}' not found in catalog. Run Tools/TS2/Setup New Hulls Catalog first.");
                return;
            }

            if (YG2.saves != null)
            {
                YG2.saves.equippedHullId = hull.partId;
                GameBootstrapper.Instance?.Platform?.SaveProgress(true);
            }

            if (hangarPodium != null)
            {
                hangarPodium.RefreshEquippedHullFromSaves(Skins);
            }

            if (TankAssembler != null && playerTankRoot != null && playerTankRoot.gameObject.activeSelf)
            {
                TankAssembler.Assemble(hull, TankAssembler.TurretData ?? catalog.defaultTurret, TankAssembler.WeaponData ?? catalog.defaultWeapon, Skins.ActiveSkin, Skins.CustomColor);
                TankMovement?.SetLocomotionType(TankAssembler.CurrentLocomotionType);
                Mythic?.RefreshEquippedMythics();
                HullAbility?.SyncHullClass(resetCooldown: true);
                RefreshSynergies(notifyChanges: true);
                RebuildStats();
                PlayerHealth?.SetIncomingDamageMultiplier(1f);
                EventBus.Publish(new PartsUpdatedEvent());
            }
            Debug.Log($"[Debug] Equipped hull: {hull.partId} ({hull.locomotionType})");
        }
#endif
    }
}
