using Game.Data;
using Game.Meta;
using Game.Platform;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Реестр ключевых сервисов и точка входа жизненного цикла Tank Survivors 2.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        public static GameBootstrapper Instance { get; private set; }

        [Header("Core Services")]
        [SerializeField] private YandexPlatformService platformService;
        [SerializeField] private PoolService poolService;
        [SerializeField] private AudioService audioService;

        public IPlatformService Platform => platformService;
        public YandexPlatformService YandexPlatform => platformService;
        public PoolService Pools => poolService;
        public AudioService Audio => audioService;
        public DroneService Drones { get; private set; }
        public SkillTreeService SkillTree { get; private set; }
        public SpatialHashGridXZ EnemyGrid { get; } = new SpatialHashGridXZ(4f);
        public AppState CurrentState { get; private set; } = AppState.Boot;

        public event System.Action OnBootServicesReady;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (platformService == null) platformService = GetComponentInChildren<YandexPlatformService>();
            if (platformService == null) platformService = gameObject.AddComponent<YandexPlatformService>();

            if (poolService == null) poolService = GetComponentInChildren<PoolService>();
            if (poolService == null) poolService = gameObject.AddComponent<PoolService>();

            if (audioService == null) audioService = GetComponentInChildren<AudioService>();
            if (audioService == null) audioService = gameObject.AddComponent<AudioService>();
        }

        private void Start()
        {
            platformService.OnFocusLostPauseRequested += HandleFocusLostPauseRequested;
            platformService.Initialize(OnPlatformInitialized);
        }

        private void OnDestroy()
        {
            SkillTree?.Dispose();
            SkillTree = null;
            Drones?.Dispose();
            Drones = null;
            if (platformService != null)
            {
                platformService.OnFocusLostPauseRequested -= HandleFocusLostPauseRequested;
            }
        }

        private void HandleFocusLostPauseRequested()
        {
            if (CurrentState == AppState.Playing)
            {
                SetAppState(AppState.Paused);
            }
        }

        private void OnPlatformInitialized()
        {
            LocalizationService.Initialize(platformService);
            audioService.Initialize(platformService);
            EnsureDroneServiceInitialized(null);
            EnsureSkillTreeServiceInitialized(null);
            SetAppState(AppState.HangarHub);
            OnBootServicesReady?.Invoke();
            platformService.NotifyGameReady();
        }

        public void EnsureDroneServiceInitialized(GameCatalogDatabase catalog)
        {
            if (Drones != null) return;
            GameCatalogDatabase resolved = catalog != null
                ? catalog
                : Resources.Load<GameCatalogDatabase>("Configs/GameCatalogDatabase");
            Drones = new DroneService(resolved, platformService);
        }

        public void EnsureSkillTreeServiceInitialized(GameCatalogDatabase catalog)
        {
            if (SkillTree != null) return;
            GameCatalogDatabase resolved = catalog != null
                ? catalog
                : Resources.Load<GameCatalogDatabase>("Configs/GameCatalogDatabase");
            SkillTree = new SkillTreeService(resolved, platformService);
        }

        public void SetAppState(AppState newState)
        {
            if (CurrentState == newState) return;
            AppState prev = CurrentState;
            CurrentState = newState;

            bool isActivePlaying = newState == AppState.Playing;
            bool isBlockingModal = newState == AppState.LevelUpChoice
                                   || newState == AppState.PartCompareChoice
                                   || newState == AppState.Paused
                                   || newState == AppState.ReviveOffer
                                   || newState == AppState.BossOvertimeOffer
                                   || newState == AppState.IntroDialogue
                                   || newState == AppState.BossIntroDialogue;

            platformService.SetGameplayState(isActivePlaying, isBlockingModal);

            EventBus.Publish(new AppStateChangedEvent
            {
                Previous = prev,
                Current = newState
            });
        }
    }
}
