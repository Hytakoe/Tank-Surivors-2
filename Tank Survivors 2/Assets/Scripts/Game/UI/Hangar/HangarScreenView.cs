using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Meta;
using Game.Shop;
using Game.UI.Common;
using Game.UI.Modals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YG;

namespace Game.UI.Hangar
{
    /// <summary>
    /// Дружелюбный светлый экран Ангара:
    /// - Объёмные скруглённые карточки и кнопки
    /// - Текст везде в Bulatov, цифры/цены/таймеры/проценты в AtariFont
    /// - Векторные спрайты галочки и замка вместо текстовых спецсимволов
    /// - Окно Настроек с двумя ползунками громкости («Музыка» и «Звуки», по умолчанию 15%) и динамическими иконками звука.
    /// </summary>
    public sealed class HangarScreenView : MonoBehaviour
    {
        private enum HangarTab { Operations = 0, Workshop = 1, Skins = 2, Shop = 3, Leaderboard = 4 }

        private HangarTab _activeTab = HangarTab.Operations;
        private RectTransform _dockPanel;
        private RectTransform _scrollAreaRt;
        private RectTransform _contentParent;
        private ScrollRect _scrollRect;

        private TMP_Text _titleText;
        private TMP_Text _scrapText;
        private UnityEngine.UI.Button _scrapBoxBtn;
        private GameObject _scrapPlusBadge;
        private GameObject _shardsBox;
        private TMP_Text _shardsText;
        private UnityEngine.UI.Button _shardsBoxBtn;
        private GameObject _shardsPlusBadge;

        // Компактное промо-окно Стартового набора (показывается ровно 1 раз после >= 2 забегов + по бейджу)
        private GameObject _starterOfferModal;
        private TMP_Text _starterOfferTitle;
        private TMP_Text _starterOfferBadge;
        private TMP_Text _starterOfferSubtitle;
        private TMP_Text _starterOfferShardsLine;
        private TMP_Text _starterOfferScrapLine;
        private UnityEngine.UI.Button _starterOfferBuyBtn;
        private TMP_Text _starterOfferBuyLabel;
        private Image _starterOfferYanIcon;
        private TMP_Text _starterOfferLaterLabel;

        // Якоря секций вкладки Магазин для контекстной прокрутки OpenShopSection
        private readonly RectTransform[] _shopSectionHeaderRts = new RectTransform[4];
        private ShopFocusSection? _pendingShopFocusSection;
        private ShopFocusSection? _deferredShopScrollTarget;
        private int _deferredShopScrollFrames;
        private UnityEngine.UI.Button _dailyRewardsBtn;
        private UnityEngine.UI.Image _dailyRewardsBtnBg;
        private TMP_Text _dailyRewardsBtnLabel;
        private GameObject _dailyRewardsBadgeDot;
        private DailyRewardsModalView _dailyRewardsModal;
        private DailyContractsModalView _dailyContractsModal;
        private CommanderPassModalView _commanderPassModal;
        private UnityEngine.UI.Button _contractsBtn;
        private UnityEngine.UI.Image _contractsBtnBg;
        private TMP_Text _contractsBtnLabel;
        private GameObject _contractsBadgeDot;
        private UnityEngine.UI.Button _passBtn;
        private UnityEngine.UI.Image _passBtnBg;
        private TMP_Text _passBtnLabel;
        private GameObject _passBadgeDot;
        private int _unlockBannerBatchIndex;
        private int _unlockBannerBatchTotal;
        private ChallengesModalView _challengesModal;
        private AchievementsModalView _achievementsModal;
        private DronesModalView _dronesModal;
        private SkillTreeModalView _skillTreeModal;
        private FeatureUnlockBannerView _featureUnlockBanner;
        private LeaderboardPreviewPanelView _lbPreviewPanel;
        private UnityEngine.UI.Button _freeSupplyBtn;
        private TMP_Text _freeSupplyBtnLabel;
        private UnityEngine.UI.Button _authTopBtn;
        private TMP_Text _authTopBtnLabel;
        private TMP_Text _langTopLabel;

        private readonly UnityEngine.UI.Button[] _tabButtons = new UnityEngine.UI.Button[5];
        private readonly UnityEngine.UI.Image[] _tabBgs = new UnityEngine.UI.Image[5];
        private readonly TMP_Text[] _tabLabels = new TMP_Text[5];
        private readonly string[] _tabKeys = { "tab_operations", "tab_workshop", "tab_skins", "tab_shop", "tab_leaderboard" };

        private UnityEngine.UI.Button _deployBtn;
        private TMP_Text _deployBtnLabel;
        private Image _deployHighlightFrame;
        private RectTransform _deployPointerArrowRt;
        private Image _deployPointerArrowImg;
        private bool _isDeployHighlighted;
        private static readonly Color DeployHighlightBase = new Color(1f, 0.78f, 0.12f, 0.92f);
        private static readonly Color DeployHighlightPulse = new Color(1f, 0.96f, 0.55f, 1f);
        private static readonly Vector2 DeployArrowBasePos = new Vector2(0f, 10f);
        private Vector2 _deployArrowAnimPos;
        private UnityEngine.UI.Button _challengesBtn;
        private UnityEngine.UI.Image _challengesBtnBg;
        private TMP_Text _challengesBtnLabel;
        private GameObject _challengesBadgeDot;
        private TMP_Text _challengesBadgeCountText;
        private UnityEngine.UI.Button _achievementsBtn;
        private UnityEngine.UI.Image _achievementsBtnBg;
        private TMP_Text _achievementsBtnLabel;
        private GameObject _achievementsBadgeDot;
        private TMP_Text _achievementsBadgeCountText;
        private UnityEngine.UI.Button _dronesBtn;
        private UnityEngine.UI.Image _dronesBtnBg;
        private TMP_Text _dronesBtnLabel;
        private GameObject _dronesBadgeDot;
        private UnityEngine.UI.Button _skillTreeBtn;
        private UnityEngine.UI.Image _skillTreeBtnBg;
        private TMP_Text _skillTreeBtnLabel;
        private GameObject _skillTreeBadgeDot;

        private struct LocalLbTitleTagRef
        {
            public GameObject PillObj;
            public Image PillBg;
            public BeveledBorder PillBorder;
            public TMP_Text PillLabel;
        }
        private readonly List<LocalLbTitleTagRef> _localLbTitleRefs = new List<LocalLbTitleTagRef>(2);

        private struct LbRowVisualRef
        {
            public Game.Platform.LeaderboardEntryInfo Entry;
            public Image Bg;
            public BeveledBorder Border;
            public TMP_Text NameText;
            public bool IsTopRank;
            public int RowIndex;
        }

        private struct LbFramePillRef
        {
            public string FrameId;
            public Image Bg;
            public BeveledBorder Border;
            public TMP_Text Label;
            public Color AccentColor;
        }

        private readonly List<LbRowVisualRef> _lbRowVisualRefs = new List<LbRowVisualRef>(12);
        private readonly List<LbFramePillRef> _lbFramePillRefs = new List<LbFramePillRef>(8);
        private readonly List<TankSkinData> _lbSecretFramesScratch = new List<TankSkinData>(8);
        private readonly List<TankSkinData> _lbAllSecretFramesScratch = new List<TankSkinData>(8);
        private Image _lbStatusCardBg;
        private BeveledBorder _lbStatusCardBorder;
        private int _selectedLbRowIndex = -1;
        private string _selectedLbUniqueId = string.Empty;

        private GameObject _settingsModal;
        private TMP_Text _settingsTitle;
        private Slider _musicSlider;
        private TMP_Text _musicTitleLabel;
        private TMP_Text _musicPctLabel;
        private Image _musicIcon;
        private Slider _sfxSlider;
        private TMP_Text _sfxTitleLabel;
        private TMP_Text _sfxPctLabel;
        private Image _sfxIcon;
        private TMP_Text _settingsAimLabel;
        private Image _settingsAimBg;
        private BeveledBorder _settingsAimBorder;
        private UnityEngine.UI.Button _settingsAutoFireBtn;
        private TMP_Text _settingsAutoFireLabel;
        private Image _settingsAutoFireBg;
        private TMP_Text _settingsSupportLabel;
        private TMP_Text _settingsAuthHint;
        private UnityEngine.UI.Button _settingsAuthBtn;
        private TMP_Text _settingsAuthBtnLabel;
        private TMP_Text _settingsCloseLabel;
        private TMP_Text _secretCodeTitleLabel;
        private TMP_InputField _secretCodeInput;
        private TMP_Text _secretCodePlaceholder;
        private TMP_Text _secretCodeApplyLabel;
        private TMP_Text _secretCodeStatusLabel;

        private GameObject _customColorPanel;
        private TMP_Text _customColorTitleLabel;
        private TMP_Text _customColorValLabel;
        private TMP_Text _customColorHexLabel;
        private TMP_Text _customColorHintLabel;
        private Image _customColorSwatch;
        private Slider _customColorValSlider;
        private HsvColorWheelWidget _colorWheelWidget;
        private Image _activeCustomSkinRowSwatch;

        // Закреплённая карточка «Тест-драйв» перед боем (над кнопкой «В бой!»)
        private GameObject _testDriveDockPanel;
        private Image _testDriveDockBg;
        private BeveledBorder _testDriveDockBorder;
        private TMP_Text _testDriveDockTitle;
        private TMP_Text _testDriveDockDesc;
        private UnityEngine.UI.Button _testDriveDockBtn;
        private Image _testDriveDockBtnBg;
        private BeveledBorder _testDriveDockBtnBorder;
        private TMP_Text _testDriveDockBtnLabel;
        private float _customColorH = 0.54f;
        private float _customColorS = 1f;
        private float _customColorV = 1f;
        private bool _updatingColorWheelUi;
        private bool _suppressSkinListRebuild;

        private struct WorkshopUpgradeCardRef
        {
            public MetaUpgradeData Data;
            public BeveledBorder CardBorder;
            public TMP_Text TitleText;
            public TMP_Text DescText;
            public UnityEngine.UI.Button ActionBtn;
            public Image BtnBg;
            public BeveledBorder BtnBorder;
            public TMP_Text BtnLabel;
        }

        private struct ShardSynthesisCardRef
        {
            public bool IsValid;
            public BeveledBorder CardBorder;
            public TMP_Text TitleText;
            public TMP_Text DescText;
            public TMP_Text DescRightText;
            public UnityEngine.UI.Button ActionBtn;
            public Image BtnBg;
            public BeveledBorder BtnBorder;
            public TMP_Text BtnLabel;
        }

        private readonly List<WorkshopUpgradeCardRef> _workshopCardRefs = new List<WorkshopUpgradeCardRef>(16);
        private ShardSynthesisCardRef _shardSynthCardRef;
        private bool _hasDeferredWorkshopScrollRestore;
        private float _deferredWorkshopScrollAnchoredY;
        private float _deferredWorkshopScrollNormY;

        private readonly List<GameObject> _spawnedRows = new List<GameObject>(24);
        private bool _isBuilt;
        private bool _platformSubscribed;
        private bool _waitingDialogueForAutoDaily;
        private bool _waitingDialogueForUnlockBanner;
        private static bool _autoOpenedDailyThisSession;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSessionStatics()
        {
            _autoOpenedDailyThisSession = false;
        }

        public void Build(Transform parent)
        {
            BuildTopBar();
            BuildMainDock();
            BuildSettingsModal();
            BuildDailyRewardsModal();
            BuildDailyContractsModal();
            BuildCommanderPassModal();
            BuildChallengesModal();
            BuildAchievementsModal();
            BuildDronesModal();
            BuildSkillTreeModal();
            BuildStarterOfferModal();
            BuildFeatureUnlockBanner();
            BuildLeaderboardPreviewPanel();

            _isBuilt = true;
            EventBus.Subscribe<ScrapChangedEvent>(OnScrapChanged);
            EventBus.Subscribe<DroneShardsChangedEvent>(OnDroneShardsChanged);
            EventBus.Subscribe<DroneStateChangedEvent>(OnDroneStateChanged);
            EventBus.Subscribe<SkillTreeStateChangedEvent>(OnSkillTreeStateChanged);
            EventBus.Subscribe<DailyRewardStateChangedEvent>(OnDailyRewardStateChanged);
            EventBus.Subscribe<DailyContractStateChangedEvent>(OnDailyContractStateChanged);
            EventBus.Subscribe<CommanderPassStateChangedEvent>(OnCommanderPassStateChanged);
            EventBus.Subscribe<ThreatLevelChangedEvent>(OnThreatLevelChanged);
            EventBus.Subscribe<ChallengeStateChangedEvent>(OnChallengeStateChanged);
            EventBus.Subscribe<AchievementStateChangedEvent>(OnAchievementStateChanged);
            EventBus.Subscribe<EquippedTitleChangedEvent>(OnEquippedTitleChanged);
            EventBus.Subscribe<LeaderboardFrameChangedEvent>(OnLeaderboardFrameChanged);
            EventBus.Subscribe<FeatureUnlockedEvent>(OnFeatureUnlocked);
            EventBus.Subscribe<SkinChangedEvent>(OnSkinChanged);
            EventBus.Subscribe<IntroDialogueCompletedEvent>(OnIntroDialogueCompleted);
            EventBus.Subscribe<TestDriveStateChangedEvent>(OnTestDriveStateChanged);

            var run = RunSessionController.Instance;
            if (run != null && run.YandexShop != null)
            {
                run.YandexShop.OnShopCatalogRefreshed += HandleShopCatalogRefreshed;
            }
            SubscribePlatformEvents();

            ApplyResponsiveLayout(Screen.width < Screen.height);
        }

        private void OnEnable()
        {
            if (_isBuilt)
            {
                SubscribePlatformEvents();
                RefreshAuthUiState();
            }
        }

        private void Update()
        {
            if (!_isBuilt) return;
            if (_hasDeferredWorkshopScrollRestore)
            {
                _hasDeferredWorkshopScrollRestore = false;
                if (_activeTab == HangarTab.Workshop && _scrollRect != null && _contentParent != null)
                {
                    RestoreWorkshopScrollPosition(_deferredWorkshopScrollAnchoredY, _deferredWorkshopScrollNormY);
                }
            }
            if (_deferredShopScrollFrames > 0)
            {
                _deferredShopScrollFrames--;
                if (_deferredShopScrollFrames == 0 && _deferredShopScrollTarget.HasValue)
                {
                    ShopFocusSection target = _deferredShopScrollTarget.Value;
                    _deferredShopScrollTarget = null;
                    ApplyScrollToShopSection(target);
                }
            }
            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.CurrentState != AppState.HangarHub) return;

            if (_isDeployHighlighted)
            {
                float t = Time.unscaledTime;
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 4.2f);
                if (_deployHighlightFrame != null)
                {
                    _deployHighlightFrame.color = Color.Lerp(DeployHighlightBase, DeployHighlightPulse, pulse);
                }
                if (_deployPointerArrowRt != null)
                {
                    _deployArrowAnimPos.x = DeployArrowBasePos.x;
                    _deployArrowAnimPos.y = DeployArrowBasePos.y + Mathf.Sin(t * 5.0f) * 8f;
                    _deployPointerArrowRt.anchoredPosition = _deployArrowAnimPos;
                }
                if (_deployPointerArrowImg != null)
                {
                    _deployPointerArrowImg.color = Color.Lerp(DeployHighlightBase, DeployHighlightPulse, pulse);
                }
            }

            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;

            // Не закрываем окна поверх активного диалога обучения, баннера разблокировки или ежедневных наград
            var run = RunSessionController.Instance;
            if (run != null && run.Dialogues != null && run.Dialogues.IsPlaying) return;
            if (_featureUnlockBanner != null && _featureUnlockBanner.IsShowing) return;
            if (_dailyRewardsModal != null && _dailyRewardsModal.gameObject.activeSelf) return;

            // Закрытие полноэкранных модалок по Esc
            if (_commanderPassModal != null && _commanderPassModal.gameObject.activeSelf)
            {
                _commanderPassModal.Hide();
            }
            else if (_dailyContractsModal != null && _dailyContractsModal.gameObject.activeSelf)
            {
                _dailyContractsModal.Hide();
            }
            else if (_skillTreeModal != null && _skillTreeModal.gameObject.activeSelf)
            {
                boot.Audio?.PlayUiClick();
                _skillTreeModal.Hide();
            }
            else if (_dronesModal != null && _dronesModal.gameObject.activeSelf)
            {
                _dronesModal.Hide();
            }
            else if (_challengesModal != null && _challengesModal.gameObject.activeSelf)
            {
                _challengesModal.Hide();
            }
            else if (_achievementsModal != null && _achievementsModal.gameObject.activeSelf)
            {
                if (!_achievementsModal.TryCloseChildOverlay()) _achievementsModal.Hide();
            }
            else if (_lbPreviewPanel != null && _lbPreviewPanel.IsShowing)
            {
                _lbPreviewPanel.Hide();
            }
            else if (_starterOfferModal != null && _starterOfferModal.activeSelf)
            {
                CloseStarterOfferModal();
            }
            else if (_settingsModal != null && _settingsModal.activeSelf)
            {
                CloseSettingsModal();
            }
        }

        private void CloseSettingsModal()
        {
            if (_settingsModal != null && _settingsModal.activeSelf)
            {
                _settingsModal.SetActive(false);
            }
        }

        private void OnDisable()
        {
            UnsubscribePlatformEvents();
            RunSessionController.Instance?.Skins?.ClearPreview();
            _lbPreviewPanel?.Hide();
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<ScrapChangedEvent>(OnScrapChanged);
            EventBus.Unsubscribe<DroneShardsChangedEvent>(OnDroneShardsChanged);
            EventBus.Unsubscribe<DroneStateChangedEvent>(OnDroneStateChanged);
            EventBus.Unsubscribe<SkillTreeStateChangedEvent>(OnSkillTreeStateChanged);
            EventBus.Unsubscribe<DailyRewardStateChangedEvent>(OnDailyRewardStateChanged);
            EventBus.Unsubscribe<DailyContractStateChangedEvent>(OnDailyContractStateChanged);
            EventBus.Unsubscribe<CommanderPassStateChangedEvent>(OnCommanderPassStateChanged);
            EventBus.Unsubscribe<ThreatLevelChangedEvent>(OnThreatLevelChanged);
            EventBus.Unsubscribe<ChallengeStateChangedEvent>(OnChallengeStateChanged);
            EventBus.Unsubscribe<AchievementStateChangedEvent>(OnAchievementStateChanged);
            EventBus.Unsubscribe<EquippedTitleChangedEvent>(OnEquippedTitleChanged);
            EventBus.Unsubscribe<LeaderboardFrameChangedEvent>(OnLeaderboardFrameChanged);
            EventBus.Unsubscribe<FeatureUnlockedEvent>(OnFeatureUnlocked);
            EventBus.Unsubscribe<SkinChangedEvent>(OnSkinChanged);
            EventBus.Unsubscribe<IntroDialogueCompletedEvent>(OnIntroDialogueCompleted);
            EventBus.Unsubscribe<TestDriveStateChangedEvent>(OnTestDriveStateChanged);
            UnsubscribeDialogueAutoDaily();
            UnsubscribeDialogueUnlockBanner();

            var run = RunSessionController.Instance;
            if (run != null && run.YandexShop != null)
            {
                run.YandexShop.OnShopCatalogRefreshed -= HandleShopCatalogRefreshed;
            }
            UnsubscribePlatformEvents();
        }

        private void SubscribePlatformEvents()
        {
            if (_platformSubscribed) return;
            var platform = GameBootstrapper.Instance != null ? GameBootstrapper.Instance.YandexPlatform : null;
            if (platform == null) return;
            platform.OnSdkDataUpdated -= HandleSdkDataUpdated;
            platform.OnSdkDataUpdated += HandleSdkDataUpdated;
            platform.OnAuthStateChanged -= HandleAuthStateChanged;
            platform.OnAuthStateChanged += HandleAuthStateChanged;
            _platformSubscribed = true;
        }

        private void UnsubscribePlatformEvents()
        {
            if (!_platformSubscribed) return;
            var platform = GameBootstrapper.Instance != null ? GameBootstrapper.Instance.YandexPlatform : null;
            if (platform != null)
            {
                platform.OnSdkDataUpdated -= HandleSdkDataUpdated;
                platform.OnAuthStateChanged -= HandleAuthStateChanged;
            }
            _platformSubscribed = false;
        }

        private void HandleSdkDataUpdated()
        {
            RefreshHeaderAndTabs();
            RefreshAuthUiState();
            TryShowPendingFeatureUnlockBanner();
            TryAutoOpenDailyRewards();
            TryShowStarterOfferPopupIfEligible();
        }

        private void HandleAuthStateChanged(bool isAuthorized)
        {
            RefreshAuthUiState(isAuthorized);
            if (_activeTab == HangarTab.Leaderboard) RebuildActiveTabContent();
        }

        private void RefreshAuthUiState()
        {
            bool auth = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsAuthorized;
            RefreshAuthUiState(auth);
        }

        private void RefreshAuthUiState(bool isAuthorized)
        {
            if (_authTopBtn != null)
            {
                _authTopBtn.gameObject.SetActive(!isAuthorized);
                if (!isAuthorized) UIThemeConfig.SetDualText(_authTopBtnLabel, LocalizationService.T("login_btn"));
            }
            if (_settingsAuthBtn != null)
            {
                _settingsAuthBtn.gameObject.SetActive(!isAuthorized);
                if (!isAuthorized) UIThemeConfig.SetDualText(_settingsAuthBtnLabel, LocalizationService.T("login_btn"));
            }
            if (_settingsAuthHint != null)
            {
                _settingsAuthHint.gameObject.SetActive(!isAuthorized);
                if (!isAuthorized) UIThemeConfig.SetDualText(_settingsAuthHint, LocalizationService.T("login_benefit"));
            }
        }

        private void BuildTopBar()
        {
            var bar = UIThemeConfig.CreatePanel(transform, "TopBar", UITheme.BgPanel, UITheme.BorderNeutral, true);
            var bRt = bar.rectTransform;
            bRt.anchorMin = new Vector2(0.015f, 1f);
            bRt.anchorMax = new Vector2(0.985f, 1f);
            bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = new Vector2(0f, -10f);
            bRt.sizeDelta = new Vector2(0f, UITheme.TopBarHeight);

            _titleText = UIThemeConfig.CreateText(bRt, "GameTitle", LocalizationService.T("game_title"), UITypography.Title, UITheme.AccentCyanLight, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _titleText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleText.overflowMode = TextOverflowModes.Ellipsis;
            UITypography.ApplyAutoSize(_titleText, UITypography.Title, UITypography.Body);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _titleText.rectTransform.anchorMax = new Vector2(0.20f, 1f);
            _titleText.rectTransform.offsetMin = new Vector2(18f, 6f);
            _titleText.rectTransform.offsetMax = new Vector2(0f, -6f);

            var rightRow = UIThemeConfig.CreateRect(bRt, "TopActionsRow");
            rightRow.anchorMin = new Vector2(0.20f, 0f);
            rightRow.anchorMax = new Vector2(1f, 1f);
            rightRow.offsetMin = new Vector2(6f, 12f);
            rightRow.offsetMax = new Vector2(-14f, -12f);
            var hl = rightRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 6f;
            hl.childAlignment = TextAnchor.MiddleRight;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;

            // Спокойная тёмно-янтарная капсула баланса техно-лома (кликабельна с «+» -> Магазин / Пакеты лома)
            var scrapBox = UIThemeConfig.CreatePanel(rightRow, "ScrapBox", UITheme.AccentAmberBg, UITheme.AccentAmberBorder, false, true);
            var scrapLe = scrapBox.gameObject.AddComponent<LayoutElement>();
            scrapLe.preferredWidth = 238f;
            scrapLe.minWidth = 156f;
            scrapLe.flexibleWidth = 0f;
            _scrapText = UIThemeConfig.CreateText(scrapBox.transform, "ScrapVal", "0", UITypography.Body, UITheme.AccentAmberSoft, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_scrapText, UITypography.Body, UITypography.Caption);
            _scrapText.textWrappingMode = TextWrappingModes.NoWrap;
            _scrapText.overflowMode = TextOverflowModes.Ellipsis;
            UIThemeConfig.StretchFull(_scrapText.rectTransform, 14f, 4f, 42f, 4f);
            _scrapPlusBadge = CreateTopBarPlusBadge(scrapBox.transform, UITheme.AccentAmber, UITheme.TextOnLight);
            scrapBox.raycastTarget = true;
            _scrapBoxBtn = scrapBox.gameObject.AddComponent<UnityEngine.UI.Button>();
            _scrapBoxBtn.targetGraphic = scrapBox;
            _scrapBoxBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                OpenShopSection(ShopFocusSection.Scrap);
            });

            // Капсула валюты «Осколки» (строго фиолетовая семантика, без конфликтующей жёлтой рамки)
            var shardsBox = UIThemeConfig.CreatePanel(rightRow, "ShardsBox", UITheme.AccentShardBg, UITheme.AccentShardBorder, false, true);
            _shardsBox = shardsBox.gameObject;
            var shardsLe = shardsBox.gameObject.AddComponent<LayoutElement>();
            shardsLe.preferredWidth = 190f;
            shardsLe.minWidth = 136f;
            shardsLe.flexibleWidth = 0f;
            _shardsText = UIThemeConfig.CreateText(shardsBox.transform, "ShardsVal", "0", UITypography.Body, UITheme.AccentShardLight, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_shardsText, UITypography.Body, UITypography.Caption);
            _shardsText.textWrappingMode = TextWrappingModes.NoWrap;
            _shardsText.overflowMode = TextOverflowModes.Ellipsis;
            UIThemeConfig.StretchFull(_shardsText.rectTransform, 14f, 4f, 42f, 4f);
            _shardsPlusBadge = CreateTopBarPlusBadge(shardsBox.transform, UITheme.AccentShard, UITheme.TextOnAccent);
            shardsBox.raycastTarget = true;
            _shardsBoxBtn = shardsBox.gameObject.AddComponent<UnityEngine.UI.Button>();
            _shardsBoxBtn.targetGraphic = shardsBox;
            _shardsBoxBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                OpenShopSection(ShopFocusSection.Shards);
            });

            // Унифицированные тёмно-стальные кнопки навигации: НАГРАДЫ, КОНТРАКТЫ, ПРОПУСК
            var dailyBtn = UIThemeConfig.CreateButton(rightRow, "DailyRewardsBtn", "", UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var drTopLe = dailyBtn.button.gameObject.AddComponent<LayoutElement>();
            drTopLe.preferredWidth = 134f;
            drTopLe.minWidth = 96f;
            _dailyRewardsBtn = dailyBtn.button;
            _dailyRewardsBtnBg = dailyBtn.bg;
            _dailyRewardsBtnLabel = dailyBtn.label;
            UITypography.ApplyAutoSize(_dailyRewardsBtnLabel, UITypography.Body, UITypography.Caption);
            _dailyRewardsBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _dailyRewardsBadgeDot = CreateTopNavBadgeDot(dailyBtn.button.transform, "DailyBadgeDot", UITheme.AccentEmeraldLight);
            _dailyRewardsBadgeDot.SetActive(false);
            _dailyRewardsBtn.onClick.AddListener(OpenDailyRewardsModal);

            // Кнопка ежедневных контрактов (показывается после 1-го боя с замком, открывается после Миссии 1)
            var contractsBtn = UIThemeConfig.CreateButton(rightRow, "DailyContractsBtn", "", UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var ctLe = contractsBtn.button.gameObject.AddComponent<LayoutElement>();
            ctLe.preferredWidth = 148f;
            ctLe.minWidth = 104f;
            _contractsBtn = contractsBtn.button;
            _contractsBtnBg = contractsBtn.bg;
            _contractsBtnLabel = contractsBtn.label;
            UITypography.ApplyAutoSize(_contractsBtnLabel, UITypography.Body, UITypography.Caption);
            _contractsBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _contractsBadgeDot = CreateTopNavBadgeDot(contractsBtn.button.transform, "ContractsBadgeDot", UITheme.AccentEmeraldLight);
            _contractsBadgeDot.SetActive(false);
            _contractsBtn.onClick.AddListener(OpenDailyContractsModal);
            _contractsBtn.gameObject.SetActive(false);

            // Кнопка Пропуска Командира (показывается после 1-го боя с замком, открывается после Миссии 1 или покупки)
            var passBtn = UIThemeConfig.CreateButton(rightRow, "CommanderPassBtn", "", UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var pLe = passBtn.button.gameObject.AddComponent<LayoutElement>();
            pLe.preferredWidth = 132f;
            pLe.minWidth = 94f;
            _passBtn = passBtn.button;
            _passBtnBg = passBtn.bg;
            _passBtnLabel = passBtn.label;
            UITypography.ApplyAutoSize(_passBtnLabel, UITypography.Body, UITypography.Caption);
            _passBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _passBadgeDot = CreateTopNavBadgeDot(passBtn.button.transform, "PassBadgeDot", UITheme.AccentEmeraldLight);
            _passBadgeDot.SetActive(false);
            _passBtn.onClick.AddListener(OpenCommanderPassModal);
            _passBtn.gameObject.SetActive(false);

            // Сдержанная изумрудная RV-кнопка +X ЛОМА (5/5) без визуального шума
            var freeBtn = UIThemeConfig.CreateButton(rightRow, "FreeSupplyAdBtn", "", UITheme.AccentEmeraldBg, UITheme.AccentEmeraldLight, UITypography.Body, UITheme.AccentEmeraldBorder);
            var freeLe = freeBtn.button.gameObject.AddComponent<LayoutElement>();
            freeLe.preferredWidth = 186f;
            freeLe.minWidth = 132f;
            _freeSupplyBtn = freeBtn.button;
            _freeSupplyBtnLabel = freeBtn.label;
            _freeSupplyBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_freeSupplyBtnLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_freeSupplyBtnLabel.rectTransform, 10f, 4f, 10f, 4f);
            freeBtn.button.onClick.AddListener(() =>
            {
                var upgrades = RunSessionController.Instance?.HangarUpgrades;
                if (upgrades == null || !upgrades.CanClaimFreeSupplyAd()) return;
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                GameBootstrapper.Instance?.Platform?.ShowRewarded("hangar_free_supply", () =>
                {
                    int granted = upgrades.ClaimFreeSupplyAdReward();
                    if (granted > 0)
                    {
                        EventBus.Publish(new ToastEvent { Message = $"+{granted}", AccentColor = UITheme.AccentAmber });
                    }
                    RefreshHeaderAndTabs();
                });
            });

            // Вход с Яндекс ID (только для гостя) — спокойный циан
            var authBtn = UIThemeConfig.CreateButton(rightRow, "AuthBtn", "", UITheme.AccentCyanBg, UITheme.AccentCyanLight, UITypography.Body, UITheme.AccentCyanBorder);
            var authLe = authBtn.button.gameObject.AddComponent<LayoutElement>();
            authLe.preferredWidth = 148f;
            authLe.minWidth = 104f;
            _authTopBtn = authBtn.button;
            _authTopBtnLabel = authBtn.label;
            _authTopBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_authTopBtnLabel, UITypography.Body, UITypography.Caption);
            _authTopBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                GameBootstrapper.Instance?.Platform?.OpenAuthDialog();
            });

            // Универсальная кнопка языка с глобусом + самоназванием (п. 6.9)
            var langBtn = UIThemeConfig.CreateButton(rightRow, "LangBtn", "", UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var langLe = langBtn.button.gameObject.AddComponent<LayoutElement>();
            langLe.preferredWidth = 136f;
            langLe.minWidth = 98f;
            _langTopLabel = langBtn.label;
            _langTopLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_langTopLabel, UITypography.Body, UITypography.Caption);
            if (UIThemeConfig.WorldIcon != null)
            {
                var icon = UIThemeConfig.CreateIconImage(langBtn.button.transform, "Globe", UIThemeConfig.WorldIcon, UITheme.AccentCyanLight, new Vector2(22f, 22f));
                icon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                icon.rectTransform.pivot = new Vector2(0f, 0.5f);
                icon.rectTransform.anchoredPosition = new Vector2(10f, 0f);
                _langTopLabel.rectTransform.offsetMin = new Vector2(36f, 6f);
            }
            langBtn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                LocalizationService.CycleLanguage(GameBootstrapper.Instance?.Platform);
            });

            // Кнопка настроек с векторной иконкой шестерёнки (п. 6.9)
            var setBtn = UIThemeConfig.CreateButton(rightRow, "SettingsBtn", string.Empty, UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Subtitle, UITheme.NavBtnBorder);
            setBtn.button.gameObject.AddComponent<LayoutElement>().preferredWidth = 54f;
            if (UIThemeConfig.SettingsIcon != null)
            {
                var gIcon = UIThemeConfig.CreateIconImage(setBtn.button.transform, "GearIcon", UIThemeConfig.SettingsIcon, UITheme.TextSecondary, new Vector2(26f, 26f));
                gIcon.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                gIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                gIcon.rectTransform.anchoredPosition = new Vector2(0f, 1f);
            }
            setBtn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                if (_secretCodeStatusLabel != null) _secretCodeStatusLabel.text = string.Empty;
                RefreshSettingsModal();
                _settingsModal.SetActive(true);
            });
        }

        private static GameObject CreateTopNavBadgeDot(Transform parent, string name, Color dotColor)
        {
            var badgeGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            badgeGo.transform.SetParent(parent, false);
            badgeGo.GetComponent<LayoutElement>().ignoreLayout = true;
            var badgeImg = badgeGo.GetComponent<Image>();
            badgeImg.color = dotColor;
            badgeImg.raycastTarget = false;
            if (UIThemeConfig.Assets.CircleSprite != null) badgeImg.sprite = UIThemeConfig.Assets.CircleSprite;
            var badgeOutline = badgeGo.AddComponent<Outline>();
            badgeOutline.effectColor = UITheme.BgPanel;
            badgeOutline.effectDistance = new Vector2(1.5f, -1.5f);
            var badgeRt = badgeImg.rectTransform;
            badgeRt.anchorMin = new Vector2(1f, 1f);
            badgeRt.anchorMax = new Vector2(1f, 1f);
            badgeRt.pivot = new Vector2(0.5f, 0.5f);
            badgeRt.anchoredPosition = new Vector2(-7f, -7f);
            badgeRt.sizeDelta = new Vector2(12f, 12f);
            return badgeGo;
        }

        private static GameObject CreateTopBarPlusBadge(Transform parent, Color bgColor, Color glyphColor)
        {
            var badge = UIThemeConfig.CreatePanel(parent, "PlusBadge", bgColor, null, false, true);
            badge.raycastTarget = false;
            var rt = badge.rectTransform;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-7f, 0f);
            rt.sizeDelta = new Vector2(24f, 24f);
            var txt = UIThemeConfig.CreateDigitsText(rt, "PlusTxt", "+", UITypography.Body, glyphColor, TextAlignmentOptions.Center);
            txt.raycastTarget = false;
            UIThemeConfig.StretchFull(txt.rectTransform);
            return badge.gameObject;
        }

        private void BuildMainDock()
        {
            var dock = UIThemeConfig.CreatePanel(transform, "HangarDockPanel", UITheme.BgPanel, UITheme.BorderStrong, true);
            _dockPanel = dock.rectTransform;

            var tabsRow = UIThemeConfig.CreateRect(_dockPanel, "TabsRow");
            tabsRow.anchorMin = new Vector2(0f, 1f);
            tabsRow.anchorMax = new Vector2(1f, 1f);
            tabsRow.pivot = new Vector2(0.5f, 1f);
            tabsRow.anchoredPosition = new Vector2(0f, -UITheme.PanelInset);
            tabsRow.sizeDelta = new Vector2(-UITheme.PanelInset * 2f, UITheme.TabRowHeight);
            var hl = tabsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 6f;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            for (int i = 0; i < 5; i++)
            {
                int tabIdx = i;
                var tab = UIThemeConfig.CreateButton(tabsRow, "Tab_" + i, LocalizationService.T(_tabKeys[i]), UITheme.NavBtnBg, UITheme.TextSecondary, UITypography.Body, UITheme.NavBtnBorder);
                _tabButtons[i] = tab.button;
                _tabBgs[i] = tab.bg;
                _tabLabels[i] = tab.label;
                _tabLabels[i].textWrappingMode = TextWrappingModes.NoWrap;
                UITypography.ApplyAutoSize(_tabLabels[i], UITypography.Body, UITypography.Caption);
                tab.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    SelectTab((HangarTab)tabIdx);
                });
            }

            // Область списка с отдельным Viewport (RectMask2D) и видимым вертикальным скроллбаром
            var scrollGo = new GameObject("ScrollArea", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_dockPanel, false);
            var sImg = scrollGo.GetComponent<UnityEngine.UI.Image>();
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                sImg.type = UnityEngine.UI.Image.Type.Sliced;
            }
            sImg.color = UITheme.BgInset;
            sImg.raycastTarget = true;

            var sRt = scrollGo.GetComponent<RectTransform>();
            _scrollAreaRt = sRt;
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.offsetMin = new Vector2(UITheme.PanelInset, 148f);
            sRt.offsetMax = new Vector2(-UITheme.PanelInset, -78f);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var vpImg = viewportGo.GetComponent<UnityEngine.UI.Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.001f);
            vpImg.raycastTarget = true;
            var vpRt = viewportGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt, 0f, 0f, 14f, 0f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
            var cRt = contentGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;

            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = UITheme.ListSpacing;
            vl.padding = new RectOffset(10, 10, 10, 10);
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = cRt;
            UIThemeConfig.ConfigureScrollRect(sr, ScrollRect.MovementType.Elastic);
            UIThemeConfig.AttachVerticalScrollbar(sr, scrollGo.transform, 8f, 4f, 8f, 8f, autoHide: true);
            _scrollRect = sr;
            _contentParent = cRt;

            // Компактная встроенная панель HSV-цветового круга для Skin_Color_Custom (над кнопкой В БОЙ)
            BuildInlineCustomColorPanel();
            BuildInlineTestDriveDockPanel();

            // Нижняя панель кнопок:
            // Верхний ряд (y=82..138): 4 униформные тёмно-стальные мета-кнопки (ДРОНЫ, ТЕХНОЛОГИИ, ИСПЫТАНИЯ, ДОСТИЖЕНИЯ)
            // Нижний ряд (y=14..76): янтарная кнопка-доминанта В БОЙ!
            var dronesBtn = UIThemeConfig.CreateButton(_dockPanel, "DronesBtn", LocalizationService.T("drones_btn"), UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var drRt = dronesBtn.button.GetComponent<RectTransform>();
            drRt.anchorMin = new Vector2(0f, 0f);
            drRt.anchorMax = new Vector2(0.25f, 0f);
            drRt.pivot = new Vector2(0.5f, 0f);
            drRt.offsetMin = new Vector2(UITheme.PanelInset, 82f);
            drRt.offsetMax = new Vector2(-3f, 138f);
            _dronesBtn = dronesBtn.button;
            _dronesBtnBg = dronesBtn.bg;
            _dronesBtnLabel = dronesBtn.label;
            UITypography.ApplyAutoSize(_dronesBtnLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_dronesBtnLabel.rectTransform, 6f, 6f, 6f, 4f);
            _dronesBadgeDot = CreateTopNavBadgeDot(dronesBtn.button.transform, "DronesBadgeDot", UITheme.AccentEmeraldLight);
            _dronesBadgeDot.SetActive(false);
            _dronesBtn.onClick.AddListener(OpenDronesModal);

            var skillTreeBtn = UIThemeConfig.CreateButton(_dockPanel, "SkillTreeBtn", LocalizationService.T("skill_tree_btn"), UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var stRt = skillTreeBtn.button.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.25f, 0f);
            stRt.anchorMax = new Vector2(0.50f, 0f);
            stRt.pivot = new Vector2(0.5f, 0f);
            stRt.offsetMin = new Vector2(3f, 82f);
            stRt.offsetMax = new Vector2(-3f, 138f);
            _skillTreeBtn = skillTreeBtn.button;
            _skillTreeBtnBg = skillTreeBtn.bg;
            _skillTreeBtnLabel = skillTreeBtn.label;
            UITypography.ApplyAutoSize(_skillTreeBtnLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_skillTreeBtnLabel.rectTransform, 6f, 6f, 6f, 4f);
            _skillTreeBadgeDot = CreateTopNavBadgeDot(skillTreeBtn.button.transform, "SkillTreeBadgeDot", UITheme.AccentEmeraldLight);
            _skillTreeBadgeDot.SetActive(false);
            _skillTreeBtn.onClick.AddListener(OpenSkillTreeModal);

            var challenges = UIThemeConfig.CreateButton(_dockPanel, "ChallengesBtn", LocalizationService.T("challenges_btn"), UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var chRt = challenges.button.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0.50f, 0f);
            chRt.anchorMax = new Vector2(0.75f, 0f);
            chRt.pivot = new Vector2(0.5f, 0f);
            chRt.offsetMin = new Vector2(3f, 82f);
            chRt.offsetMax = new Vector2(-3f, 138f);
            _challengesBtn = challenges.button;
            _challengesBtnBg = challenges.bg;
            _challengesBtnLabel = challenges.label;
            UITypography.ApplyAutoSize(_challengesBtnLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_challengesBtnLabel.rectTransform, 6f, 6f, 6f, 4f);
            _challengesBadgeDot = CreateCounterBadge(challenges.button.transform, "ChallengesBadgeDot", out _challengesBadgeCountText);
            _challengesBadgeDot.SetActive(false);
            _challengesBtn.onClick.AddListener(OpenChallengesModal);

            var ach = UIThemeConfig.CreateButton(_dockPanel, "AchievementsBtn", LocalizationService.T("achievements_btn"), UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var achRt = ach.button.GetComponent<RectTransform>();
            achRt.anchorMin = new Vector2(0.75f, 0f);
            achRt.anchorMax = new Vector2(1f, 0f);
            achRt.pivot = new Vector2(0.5f, 0f);
            achRt.offsetMin = new Vector2(3f, 82f);
            achRt.offsetMax = new Vector2(-UITheme.PanelInset, 138f);
            _achievementsBtn = ach.button;
            _achievementsBtnBg = ach.bg;
            _achievementsBtnLabel = ach.label;
            UITypography.ApplyAutoSize(_achievementsBtnLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_achievementsBtnLabel.rectTransform, 6f, 6f, 6f, 4f);
            _achievementsBadgeDot = CreateCounterBadge(ach.button.transform, "AchievementsBadgeDot", out _achievementsBadgeCountText);
            _achievementsBadgeDot.SetActive(false);
            _achievementsBtn.onClick.AddListener(OpenAchievementsModal);

            var deploy = UIThemeConfig.CreateButton(_dockPanel, "DeployBtn", LocalizationService.T("deploy_btn"), UITheme.AccentAmber, UITheme.TextOnLight, UITypography.Subtitle);
            var dRt = deploy.button.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(1f, 0f);
            dRt.pivot = new Vector2(0.5f, 0f);
            dRt.offsetMin = new Vector2(UITheme.PanelInset, 14f);
            dRt.offsetMax = new Vector2(-UITheme.PanelInset, 76f);
            _deployBtn = deploy.button;
            _deployBtnLabel = deploy.label;
            UITypography.ApplyAutoSize(_deployBtnLabel, UITypography.Subtitle, UITypography.Body);
            BuildDeployHighlightVisuals(_deployBtn.transform);
            _deployBtn.onClick.AddListener(() =>
            {
                ClearDeployHighlight();
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                RunSessionController.Instance?.Skins?.ClearPreview();
                RunSessionController.Instance?.StartSelectedOperation();
            });
        }

        private void BuildDeployHighlightVisuals(Transform deployBtnTransform)
        {
            // Пульсирующая рамка вокруг кнопки «В бой» (не перехватывает клики)
            var frameGo = new GameObject("DeployHighlightFrame", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            frameGo.transform.SetParent(deployBtnTransform, false);
            frameGo.GetComponent<LayoutElement>().ignoreLayout = true;
            _deployHighlightFrame = frameGo.GetComponent<Image>();
            _deployHighlightFrame.raycastTarget = false;
            _deployHighlightFrame.color = DeployHighlightBase;
            if (UIThemeConfig.Assets.BevelBorderSprite != null)
            {
                _deployHighlightFrame.sprite = UIThemeConfig.Assets.BevelBorderSprite;
                _deployHighlightFrame.type = Image.Type.Sliced;
            }
            else if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                _deployHighlightFrame.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                _deployHighlightFrame.type = Image.Type.Sliced;
                _deployHighlightFrame.fillCenter = false;
                var outline = frameGo.AddComponent<Outline>();
                outline.effectColor = DeployHighlightPulse;
                outline.effectDistance = new Vector2(3f, -3f);
            }
            var fRt = _deployHighlightFrame.rectTransform;
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(-6f, -6f);
            fRt.offsetMax = new Vector2(6f, 6f);
            frameGo.SetActive(false);

            // Стрелка-указатель сверху кнопки «В бой» (не перехватывает клики)
            if (UIThemeConfig.Assets.ArrowDownIcon != null)
            {
                var arrowGo = new GameObject("DeployPointerArrow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                arrowGo.transform.SetParent(deployBtnTransform, false);
                arrowGo.GetComponent<LayoutElement>().ignoreLayout = true;
                _deployPointerArrowImg = arrowGo.GetComponent<Image>();
                _deployPointerArrowImg.sprite = UIThemeConfig.Assets.ArrowDownIcon;
                _deployPointerArrowImg.preserveAspect = true;
                _deployPointerArrowImg.raycastTarget = false;
                _deployPointerArrowImg.color = DeployHighlightPulse;
                var outline = arrowGo.AddComponent<Outline>();
                outline.effectColor = UIThemeConfig.TextOnLight;
                outline.effectDistance = new Vector2(2f, -2f);
                _deployPointerArrowRt = _deployPointerArrowImg.rectTransform;
                _deployPointerArrowRt.anchorMin = new Vector2(0.5f, 1f);
                _deployPointerArrowRt.anchorMax = new Vector2(0.5f, 1f);
                _deployPointerArrowRt.pivot = new Vector2(0.5f, 0f);
                _deployPointerArrowRt.anchoredPosition = DeployArrowBasePos;
                _deployPointerArrowRt.sizeDelta = new Vector2(44f, 44f);
                arrowGo.SetActive(false);
            }
        }

        private void OnIntroDialogueCompleted(IntroDialogueCompletedEvent evt)
        {
            SetDeployHighlightActive(true);
        }

        private void SetDeployHighlightActive(bool active)
        {
            _isDeployHighlighted = active;
            if (_deployHighlightFrame != null) _deployHighlightFrame.gameObject.SetActive(active);
            if (_deployPointerArrowRt != null) _deployPointerArrowRt.gameObject.SetActive(active);
            if (active && _deployPointerArrowRt != null)
            {
                _deployPointerArrowRt.anchoredPosition = DeployArrowBasePos;
            }
        }

        private void ClearDeployHighlight()
        {
            SetDeployHighlightActive(false);
            RunSessionController.Instance?.ClearDeployHighlightPending();
        }

        private static GameObject CreateCounterBadge(Transform parent, string name, out TMP_Text countText)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var img = go.GetComponent<Image>();
            img.color = UITheme.AccentDanger;
            img.raycastTarget = false;
            if (UIThemeConfig.Assets.CircleSprite != null) img.sprite = UIThemeConfig.Assets.CircleSprite;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = UITheme.BgPanel;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(-8f, -8f);
            rt.sizeDelta = new Vector2(24f, 24f);
            countText = UIThemeConfig.CreateDigitsText(go.transform, "Count", "1", UITypography.Caption, Color.white, TextAlignmentOptions.Center);
            UIThemeConfig.StretchFull(countText.rectTransform);
            return go;
        }

        private void BuildSettingsModal()
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "SettingsModal", UITheme.BgBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);
            _settingsModal = backdrop.gameObject;

            var panel = UIThemeConfig.CreatePanel(backdrop.transform, "Panel", UITheme.BgPanel, UITheme.BorderStrong, true);
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(640f, 796f);

            _settingsTitle = UIThemeConfig.CreateText(rt, "Title", "", UITypography.Title, UITheme.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _settingsTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            _settingsTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _settingsTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            _settingsTitle.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            _settingsTitle.rectTransform.sizeDelta = new Vector2(0f, 46f);

            // Ползунок 1: Музыка (по умолчанию 15%)
            float initMusic = YG2.saves != null ? YG2.saves.musicVolume : 0.15f;
            var mRow = UIThemeConfig.CreateVolumeSliderRow(rt, "MusicSliderRow", LocalizationService.T("music_vol"), initMusic, UIThemeConfig.TacticalCyan, v =>
            {
                if (YG2.saves != null)
                {
                    YG2.saves.musicVolume = v;
                    if (v > 0.005f) YG2.saves.isMuted = false;
                }
                GameBootstrapper.Instance?.Audio?.ApplyVolumes();
                GameBootstrapper.Instance?.YandexPlatform?.RefreshAudioSettings();
                GameBootstrapper.Instance?.Platform?.SaveProgress(false);
            });
            PlaceModalRow((RectTransform)mRow.slider.transform.parent, -82f, 58f);
            _musicSlider = mRow.slider;
            _musicTitleLabel = mRow.titleLabel;
            _musicPctLabel = mRow.percentLabel;
            _musicIcon = mRow.soundIcon;

            // Ползунок 2: Звуки (по умолчанию 15%)
            float initSfx = YG2.saves != null ? YG2.saves.sfxVolume : 0.15f;
            var sRow = UIThemeConfig.CreateVolumeSliderRow(rt, "SfxSliderRow", LocalizationService.T("sfx_vol"), initSfx, UIThemeConfig.HpGreen, v =>
            {
                if (YG2.saves != null)
                {
                    YG2.saves.sfxVolume = v;
                    if (v > 0.005f) YG2.saves.isMuted = false;
                }
                GameBootstrapper.Instance?.Audio?.ApplyVolumes();
                GameBootstrapper.Instance?.YandexPlatform?.RefreshAudioSettings();
                GameBootstrapper.Instance?.Platform?.SaveProgress(false);
            });
            PlaceModalRow((RectTransform)sRow.slider.transform.parent, -152f, 58f);
            _sfxSlider = sRow.slider;
            _sfxTitleLabel = sRow.titleLabel;
            _sfxPctLabel = sRow.percentLabel;
            _sfxIcon = sRow.soundIcon;

            // Переключатель режима управления (Автоприцел / Твин-стик)
            var aim = UIThemeConfig.CreateButton(rt, "AimBtn", "", UITheme.BgCard, UITheme.TextPrimary, UITypography.Body, UITheme.BorderNeutral);
            PlaceModalRow(aim.button.GetComponent<RectTransform>(), -222f, 54f);
            _settingsAimLabel = aim.label;
            _settingsAimBg = aim.bg;
            _settingsAimBorder = aim.button.GetComponent<BeveledBorder>();
            aim.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                if (YG2.saves != null) YG2.saves.twinStickMode = !YG2.saves.twinStickMode;
                GameBootstrapper.Instance?.Platform?.SaveProgress(true);
                RefreshSettingsModal();
            });

            // Опция автострельбы для ПК-твин-стика
            var autoFire = UIThemeConfig.CreateButton(rt, "TwinStickAutoFireBtn", "", UITheme.BgCard, UITheme.TextPrimary, UITypography.Body, UITheme.BorderNeutral);
            PlaceModalRow(autoFire.button.GetComponent<RectTransform>(), -286f, 54f);
            _settingsAutoFireBtn = autoFire.button;
            _settingsAutoFireLabel = autoFire.label;
            _settingsAutoFireBg = autoFire.bg;
            autoFire.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                if (YG2.saves != null) YG2.saves.twinStickAutoFire = !YG2.saves.twinStickAutoFire;
                GameBootstrapper.Instance?.Platform?.SaveProgress(true);
                RefreshSettingsModal();
            });

            // 3 прямые кнопки выбора языка самоназваниями (п. 6.9)
            var langRow = UIThemeConfig.CreateRect(rt, "LangButtons");
            PlaceModalRow(langRow, -354f, 58f);
            var hl = langRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10f;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            GameLanguage[] langs = { GameLanguage.Ru, GameLanguage.En, GameLanguage.Tr };
            for (int i = 0; i < langs.Length; i++)
            {
                GameLanguage l = langs[i];
                var lb = UIThemeConfig.CreateButton(langRow, "Lang_" + l, LocalizationService.GetNativeName(l), UITheme.NavBtnBg, UITheme.AccentCyanLight, UITypography.Body, UITheme.NavBtnBorder);
                lb.button.onClick.AddListener(() =>
                {
                    LocalizationService.SetLanguage(l, GameBootstrapper.Instance?.Platform);
                    RefreshSettingsModal();
                });
            }

            // Блок ввода секретных кодов для разблокировки скинов
            _secretCodeTitleLabel = UIThemeConfig.CreateText(rt, "SecretCodeTitle", "", UITypography.Body, UITheme.AccentCyanLight, TextAlignmentOptions.Left, true, FontStyles.Bold);
            PlaceModalRow(_secretCodeTitleLabel.rectTransform, -420f, 24f);

            var codeRow = UIThemeConfig.CreateRect(rt, "SecretCodeRow");
            PlaceModalRow(codeRow, -448f, 52f);

            var inputPanel = UIThemeConfig.CreatePanel(codeRow, "CodeInputBg", UITheme.BgInset, UITheme.BorderNeutral, true);
            var ipRt = inputPanel.rectTransform;
            ipRt.anchorMin = new Vector2(0f, 0f);
            ipRt.anchorMax = new Vector2(0.68f, 1f);
            ipRt.offsetMin = Vector2.zero;
            ipRt.offsetMax = new Vector2(-8f, 0f);

            var textArea = UIThemeConfig.CreateRect(inputPanel.transform, "Text Area");
            UIThemeConfig.StretchFull(textArea, 14f, 6f, 14f, 6f);
            textArea.gameObject.AddComponent<RectMask2D>();

            _secretCodePlaceholder = UIThemeConfig.CreateText(textArea, "Placeholder", "", UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.MidlineLeft, false);
            UIThemeConfig.StretchFull(_secretCodePlaceholder.rectTransform);
            _secretCodePlaceholder.fontStyle = FontStyles.Italic;

            var inputText = UIThemeConfig.CreateText(textArea, "Text", "", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIThemeConfig.StretchFull(inputText.rectTransform);

            _secretCodeInput = inputPanel.gameObject.AddComponent<TMP_InputField>();
            _secretCodeInput.textViewport = textArea;
            _secretCodeInput.textComponent = inputText;
            _secretCodeInput.placeholder = _secretCodePlaceholder;
            _secretCodeInput.lineType = TMP_InputField.LineType.SingleLine;
            _secretCodeInput.characterLimit = 40;
            _secretCodeInput.targetGraphic = inputPanel;
            _secretCodeInput.onSubmit.AddListener(_ => OnSubmitSecretCode());

            var applyBtn = UIThemeConfig.CreateButton(codeRow, "ApplySecretCodeBtn", "", UIThemeConfig.TacticalCyan, Color.white, UITypography.Body);
            var abRt = applyBtn.button.GetComponent<RectTransform>();
            abRt.anchorMin = new Vector2(0.68f, 0f);
            abRt.anchorMax = new Vector2(1f, 1f);
            abRt.offsetMin = Vector2.zero;
            abRt.offsetMax = Vector2.zero;
            _secretCodeApplyLabel = applyBtn.label;
            applyBtn.button.onClick.AddListener(OnSubmitSecretCode);

            _secretCodeStatusLabel = UIThemeConfig.CreateText(rt, "SecretCodeStatus", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, false);
            PlaceModalRow(_secretCodeStatusLabel.rectTransform, -504f, 26f);

            // Блок авторизации Яндекс ID с пояснением преимуществ (п. 1.2.1)
            _settingsAuthHint = UIThemeConfig.CreateText(rt, "AuthHint", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center);
            PlaceModalRow(_settingsAuthHint.rectTransform, -534f, 60f);

            var auth = UIThemeConfig.CreateButton(rt, "SettingsAuthBtn", "", UIThemeConfig.TacticalCyan, Color.white, UITypography.Body);
            PlaceModalRow(auth.button.GetComponent<RectTransform>(), -600f, 58f);
            _settingsAuthBtn = auth.button;
            _settingsAuthBtnLabel = auth.label;
            _settingsAuthBtn.onClick.AddListener(() => GameBootstrapper.Instance?.Platform?.OpenAuthDialog());

            // Почта поддержки разработчика обычным текстом (пп. 6.1, 8.4.4)
            _settingsSupportLabel = UIThemeConfig.CreateText(rt, "SupportEmail", "", UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center);
            PlaceModalRow(_settingsSupportLabel.rectTransform, -668f, 36f);

            var close = UIThemeConfig.CreateButton(rt, "CloseBtn", LocalizationService.T("close_btn"), UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var cRt = close.button.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0f);
            cRt.anchorMax = new Vector2(0.5f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.anchoredPosition = new Vector2(0f, 18f);
            cRt.sizeDelta = new Vector2(260f, 60f);
            _settingsCloseLabel = close.label;
            close.button.onClick.AddListener(CloseSettingsModal);

            _settingsModal.SetActive(false);
        }

        private void BuildInlineCustomColorPanel()
        {
            var panel = UIThemeConfig.CreatePanel(_dockPanel, "CustomColorWheelPanel", UITheme.BgCard, UITheme.AccentCyanBorder, true);
            _customColorPanel = panel.gameObject;
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 144f);
            rt.sizeDelta = new Vector2(-UITheme.PanelInset * 2f, 156f);

            // Слева: процедурный HSV-цветовой круг 128x128 (крупная тач-зона 132x132)
            var wheelGo = new GameObject("HsvColorWheel", typeof(RectTransform), typeof(RawImage), typeof(HsvColorWheelWidget));
            wheelGo.transform.SetParent(rt, false);
            var wRt = wheelGo.GetComponent<RectTransform>();
            wRt.anchorMin = new Vector2(0f, 0.5f);
            wRt.anchorMax = new Vector2(0f, 0.5f);
            wRt.pivot = new Vector2(0f, 0.5f);
            wRt.anchoredPosition = new Vector2(14f, 0f);
            wRt.sizeDelta = new Vector2(132f, 132f);

            var wheelRaw = wheelGo.GetComponent<RawImage>();
            wheelRaw.texture = HsvColorWheelWidget.GetOrCreateWheelTexture();
            wheelRaw.raycastTarget = true;

            var cursorGo = new GameObject("WheelCursor", typeof(RectTransform), typeof(Image));
            cursorGo.transform.SetParent(wRt, false);
            var cursorImg = cursorGo.GetComponent<Image>();
            cursorImg.raycastTarget = false;
            cursorImg.color = Color.white;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                cursorImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                cursorImg.type = Image.Type.Sliced;
            }
            var cursorBorder = cursorGo.AddComponent<Outline>();
            cursorBorder.effectColor = new Color(0.05f, 0.08f, 0.14f, 0.95f);
            cursorBorder.effectDistance = new Vector2(2f, -2f);
            var cRt = cursorImg.rectTransform;
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(16f, 16f);

            _colorWheelWidget = wheelGo.GetComponent<HsvColorWheelWidget>();
            _colorWheelWidget.Configure(wRt, cRt, OnColorWheelDragChanged, OnCustomColorPointerReleased);

            // Справа: заголовок + индикатор цвета + HEX + ползунок яркости (Value) + подсказка
            var rightCol = UIThemeConfig.CreateRect(rt, "ColorControls");
            rightCol.anchorMin = new Vector2(0f, 0f);
            rightCol.anchorMax = new Vector2(1f, 1f);
            rightCol.offsetMin = new Vector2(162f, 10f);
            rightCol.offsetMax = new Vector2(-14f, -10f);

            _customColorTitleLabel = UIThemeConfig.CreateText(rightCol, "Title", "", UITypography.Body, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _customColorTitleLabel.rectTransform.anchorMin = new Vector2(0f, 0.72f);
            _customColorTitleLabel.rectTransform.anchorMax = new Vector2(0.58f, 1f);
            _customColorTitleLabel.rectTransform.offsetMin = Vector2.zero;
            _customColorTitleLabel.rectTransform.offsetMax = Vector2.zero;

            _customColorSwatch = UIThemeConfig.CreatePanel(rightCol, "CurrentColorSwatch", Color.cyan, UIThemeConfig.BorderSubtle, false);
            var swRt = _customColorSwatch.rectTransform;
            swRt.anchorMin = new Vector2(0.60f, 0.72f);
            swRt.anchorMax = new Vector2(0.76f, 1f);
            swRt.offsetMin = new Vector2(0f, 2f);
            swRt.offsetMax = new Vector2(0f, -2f);

            _customColorHexLabel = UIThemeConfig.CreateDigitsText(rightCol, "HexCode", "#00D8FF", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Right);
            _customColorHexLabel.rectTransform.anchorMin = new Vector2(0.76f, 0.72f);
            _customColorHexLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _customColorHexLabel.rectTransform.offsetMin = Vector2.zero;
            _customColorHexLabel.rectTransform.offsetMax = Vector2.zero;

            _customColorValLabel = UIThemeConfig.CreateText(rightCol, "ValLabel", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, false);
            _customColorValLabel.rectTransform.anchorMin = new Vector2(0f, 0.46f);
            _customColorValLabel.rectTransform.anchorMax = new Vector2(1f, 0.68f);
            _customColorValLabel.rectTransform.offsetMin = Vector2.zero;
            _customColorValLabel.rectTransform.offsetMax = Vector2.zero;

            BuildBrightnessSlider(rightCol);

            _customColorHintLabel = UIThemeConfig.CreateText(rightCol, "PreviewHint", "", UITypography.Caption, UIThemeConfig.ActionAmber, TextAlignmentOptions.Left, false);
            _customColorHintLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _customColorHintLabel.rectTransform.anchorMax = new Vector2(1f, 0.20f);
            _customColorHintLabel.rectTransform.offsetMin = Vector2.zero;
            _customColorHintLabel.rectTransform.offsetMax = Vector2.zero;

            _customColorPanel.SetActive(false);
        }

        private void BuildBrightnessSlider(RectTransform parent)
        {
            var sliderGo = new GameObject("ValueSlider", typeof(RectTransform), typeof(Slider), typeof(PointerUpRelay));
            sliderGo.transform.SetParent(parent, false);
            var sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0.20f);
            sRt.anchorMax = new Vector2(1f, 0.44f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;

            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.color = UIThemeConfig.SliderTrack;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                bgImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                bgImg.type = Image.Type.Sliced;
            }
            UIThemeConfig.StretchFull(bgImg.rectTransform, 0f, 6f, 0f, 6f);

            var fillArea = UIThemeConfig.CreateRect(sliderGo.transform, "Fill Area");
            UIThemeConfig.StretchFull(fillArea, 0f, 6f, 0f, 6f);
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillArea, false);
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.color = UIThemeConfig.TacticalCyan;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                fillImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                fillImg.type = Image.Type.Sliced;
            }
            UIThemeConfig.StretchFull(fillImg.rectTransform);

            var handleArea = UIThemeConfig.CreateRect(sliderGo.transform, "Handle Slide Area");
            UIThemeConfig.StretchFull(handleArea, 14f, 0f, 14f, 0f);
            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleArea, false);
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.color = Color.white;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                handleImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                handleImg.type = Image.Type.Sliced;
            }
            var hRt = handleImg.rectTransform;
            hRt.sizeDelta = new Vector2(26f, 0f);

            _customColorValSlider = sliderGo.GetComponent<Slider>();
            _customColorValSlider.minValue = 0.08f;
            _customColorValSlider.maxValue = 1f;
            _customColorValSlider.fillRect = fillImg.rectTransform;
            _customColorValSlider.handleRect = hRt;
            _customColorValSlider.targetGraphic = handleImg;
            _customColorValSlider.direction = Slider.Direction.LeftToRight;
            _customColorValSlider.onValueChanged.AddListener(OnBrightnessSliderChanged);
            sliderGo.GetComponent<PointerUpRelay>().OnReleased = OnCustomColorPointerReleased;
        }

        private void BuildInlineTestDriveDockPanel()
        {
            var panel = UIThemeConfig.CreatePanel(_dockPanel, "TestDriveDockPanel", UITheme.BgCard, UITheme.BorderStrong, true);
            _testDriveDockPanel = panel.gameObject;
            _testDriveDockBg = panel;
            _testDriveDockBorder = panel.GetComponent<BeveledBorder>();

            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 144f);
            rt.sizeDelta = new Vector2(-UITheme.PanelInset * 2f, 76f);

            _testDriveDockTitle = UIThemeConfig.CreateText(rt, "TdTitle", "", UITypography.Body, UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _testDriveDockTitle.textWrappingMode = TextWrappingModes.NoWrap;
            _testDriveDockTitle.overflowMode = TextOverflowModes.Ellipsis;
            UITypography.ApplyAutoSize(_testDriveDockTitle, UITypography.Body, UITypography.Caption);
            _testDriveDockTitle.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            _testDriveDockTitle.rectTransform.anchorMax = new Vector2(0.71f, 0.92f);
            _testDriveDockTitle.rectTransform.offsetMin = new Vector2(16f, 0f);
            _testDriveDockTitle.rectTransform.offsetMax = Vector2.zero;

            _testDriveDockDesc = UIThemeConfig.CreateText(rt, "TdDesc", "", UITypography.Caption, UITheme.TextSecondary);
            _testDriveDockDesc.rectTransform.anchorMin = new Vector2(0f, 0.10f);
            _testDriveDockDesc.rectTransform.anchorMax = new Vector2(0.71f, 0.50f);
            _testDriveDockDesc.rectTransform.offsetMin = new Vector2(16f, 0f);
            _testDriveDockDesc.rectTransform.offsetMax = Vector2.zero;

            var btn = UIThemeConfig.CreateButton(rt, "TdVideoBtn", "", UITheme.AccentEmeraldBg, UITheme.AccentEmeraldLight, UITypography.Body, UITheme.AccentEmeraldBorder);
            _testDriveDockBtn = btn.button;
            _testDriveDockBtnBg = btn.bg;
            _testDriveDockBtnBorder = btn.button.GetComponent<BeveledBorder>();
            _testDriveDockBtnLabel = btn.label;
            UITypography.ApplyAutoSize(_testDriveDockBtnLabel, UITypography.Body, UITypography.Caption);
            PlaceRowActionButton(btn.button.GetComponent<RectTransform>());
            _testDriveDockBtn.onClick.AddListener(OnTestDriveDockClicked);

            _testDriveDockPanel.SetActive(false);
        }

        private void OnTestDriveDockClicked()
        {
            var run = RunSessionController.Instance;
            if (run == null || run.FeatureUnlocks == null || !run.FeatureUnlocks.IsUnlocked(GameFeatureId.TestDrive)) return;
            var td = run.TestDrive;
            var platform = GameBootstrapper.Instance?.Platform;
            if (td == null || platform == null || platform.IsAdShowing) return;
            if (!td.CanActivateOffer()) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            platform.ShowRewarded(TestDriveService.RewardedPlacementId, () =>
            {
                if (td.ActivateCurrentOfferFromAd())
                {
                    TestDriveOffer active = td.ActiveRunOffer;
                    string activatedName = TestDriveService.GetOfferDisplayName(in active);
                    EventBus.Publish(new ToastEvent
                    {
                        Message = LocalizationService.Format("toast_test_drive_activated", activatedName),
                        AccentColor = UIThemeConfig.HpGreen
                    });
                }
                SyncBottomDockPanels();
            });
        }

        private void SyncCustomColorPanelVisibility()
        {
            SyncBottomDockPanels();
        }

        private void SyncBottomDockPanels()
        {
            if (_scrollAreaRt == null) return;
            var run = RunSessionController.Instance;

            // 1. Встроенный HSV-круг для кастомного скина (вкладка СКИНЫ)
            TankSkinData displayed = run != null && run.Skins != null ? run.Skins.DisplayedSkin : null;
            bool showCustomColor = _customColorPanel != null && _activeTab == HangarTab.Skins && displayed != null && displayed.isCustomColor;
            if (_customColorPanel != null) _customColorPanel.SetActive(showCustomColor);

            // 2. Закреплённая карточка «Тест-драйв» (вкладка ВЫСАДКА, над кнопкой «В бой!»)
            bool testDriveUnlocked = run != null && run.FeatureUnlocks != null && run.FeatureUnlocks.IsUnlocked(GameFeatureId.TestDrive);
            bool showTestDrive = false;
            if (_testDriveDockPanel != null && _activeTab == HangarTab.Operations && run != null && run.TestDrive != null && testDriveUnlocked)
            {
                run.TestDrive.EnsureOfferReady();
                showTestDrive = run.TestDrive.IsActiveForNextRun || run.TestDrive.HasCurrentOffer;
            }
            if (_testDriveDockPanel != null) _testDriveDockPanel.SetActive(showTestDrive);

            float bottomOffset = showCustomColor ? 310f : (showTestDrive ? 230f : 148f);
            _scrollAreaRt.offsetMin = new Vector2(UITheme.PanelInset, bottomOffset);

            if (showTestDrive)
            {
                RefreshTestDriveDockPanel(run.TestDrive);
            }

            if (!showCustomColor) return;

            bool owned = run.Skins.IsSkinOwned(displayed);
            UIThemeConfig.SetDualText(_customColorTitleLabel, LocalizationService.T("custom_color_title"));
            UIThemeConfig.SetDualText(_customColorValLabel, LocalizationService.T("color_brightness"));
            if (_customColorHintLabel != null)
            {
                _customColorHintLabel.gameObject.SetActive(!owned);
                if (!owned) UIThemeConfig.SetDualText(_customColorHintLabel, LocalizationService.T("custom_color_preview_hint"));
            }

            Color col = run.Skins.DisplayedCustomColor;
            Color.RGBToHSV(col, out _customColorH, out _customColorS, out _customColorV);
            _customColorV = Mathf.Clamp(_customColorV, 0.08f, 1f);
            RefreshColorWheelVisuals(col);
        }

        private void RefreshColorWheelVisuals(Color color)
        {
            _updatingColorWheelUi = true;
            if (_customColorValSlider != null) _customColorValSlider.SetValueWithoutNotify(_customColorV);
            if (_colorWheelWidget != null) _colorWheelWidget.SetCursor(_customColorH, _customColorS);
            if (_customColorSwatch != null) _customColorSwatch.color = color;
            if (_activeCustomSkinRowSwatch != null) _activeCustomSkinRowSwatch.color = color;
            if (_customColorHexLabel != null) _customColorHexLabel.text = "#" + ColorUtility.ToHtmlStringRGB(color);
            _updatingColorWheelUi = false;
        }

        private void OnColorWheelDragChanged(float hue, float sat)
        {
            _customColorH = hue;
            _customColorS = sat;
            ApplyCustomColorLive();
        }

        private void OnBrightnessSliderChanged(float val)
        {
            if (_updatingColorWheelUi) return;
            _customColorV = Mathf.Clamp(val, 0.08f, 1f);
            ApplyCustomColorLive();
        }

        private void ApplyCustomColorLive()
        {
            var run = RunSessionController.Instance;
            if (run == null || run.Skins == null) return;
            TankSkinData displayed = run.Skins.DisplayedSkin;
            if (displayed == null || !displayed.isCustomColor) return;

            Color c = Color.HSVToRGB(_customColorH, _customColorS, _customColorV);
            c.a = 1f;
            RefreshColorWheelVisuals(c);

            _suppressSkinListRebuild = true;
            run.Skins.SetPreviewSkin(displayed.skinId, c);
            _suppressSkinListRebuild = false;
        }

        private void OnCustomColorPointerReleased()
        {
            var run = RunSessionController.Instance;
            if (run == null || run.Skins == null) return;
            TankSkinData displayed = run.Skins.DisplayedSkin;
            if (displayed == null || !displayed.isCustomColor) return;

            Color c = Color.HSVToRGB(_customColorH, _customColorS, _customColorV);
            c.a = 1f;

            if (run.Skins.IsSkinOwned(displayed))
            {
                _suppressSkinListRebuild = true;
                run.Skins.SetCustomColor(c, true);
                if (run.Skins.ActiveSkin == displayed)
                {
                    run.Skins.ClearPreview();
                }
                _suppressSkinListRebuild = false;
                RefreshColorWheelVisuals(c);
            }
        }

        private static void PlaceModalRow(RectTransform rt, float topY, float height)
        {
            rt.anchorMin = new Vector2(0.08f, 1f);
            rt.anchorMax = new Vector2(0.92f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topY);
            rt.sizeDelta = new Vector2(0f, height);
        }

        public void SetVisible(bool visible)
        {
            if (!visible)
            {
                RunSessionController.Instance?.Skins?.ClearPreview();
            }
            gameObject.SetActive(visible);
            if (visible)
            {
                var run = RunSessionController.Instance;
                if (run != null && run.FeatureUnlocks != null && run.FeatureUnlocks.IsUnlocked(GameFeatureId.TestDrive))
                {
                    run.TestDrive?.EnsureOfferReady();
                }
                RefreshHeaderAndTabs();
                RebuildActiveTabContent();
                if (run != null && run.IsDeployHighlightPending)
                {
                    SetDeployHighlightActive(true);
                }
                run?.TryStartCampaignEpilogueIfNeeded();
                TryShowPendingFeatureUnlockBanner();
                TryAutoOpenDailyRewards();
                TryShowStarterOfferPopupIfEligible();
            }
        }

        private void BuildDailyRewardsModal()
        {
            var go = new GameObject("DailyRewardsModal", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _dailyRewardsModal = go.AddComponent<DailyRewardsModalView>();
            _dailyRewardsModal.Build(transform);
        }

        private void BuildDailyContractsModal()
        {
            var go = new GameObject("DailyContractsModal", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _dailyContractsModal = go.AddComponent<DailyContractsModalView>();
            _dailyContractsModal.Build(transform);
        }

        private void BuildCommanderPassModal()
        {
            var go = new GameObject("CommanderPassModal", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _commanderPassModal = go.AddComponent<CommanderPassModalView>();
            _commanderPassModal.Build(transform);
        }

        private void BuildChallengesModal()
        {
            var go = new GameObject("ChallengesModal", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _challengesModal = go.AddComponent<ChallengesModalView>();
            _challengesModal.Build(transform);
        }

        private void BuildAchievementsModal()
        {
            var go = new GameObject("AchievementsModal", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _achievementsModal = go.AddComponent<AchievementsModalView>();
            _achievementsModal.Build(transform);
        }

        private void BuildDronesModal()
        {
            var go = new GameObject("DronesModal", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _dronesModal = go.AddComponent<DronesModalView>();
            _dronesModal.Build(transform, OpenDailyRewardsModal, OpenShopSection);
        }

        private void BuildSkillTreeModal()
        {
            var go = new GameObject("SkillTreeModal", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _skillTreeModal = go.AddComponent<SkillTreeModalView>();
            _skillTreeModal.Build(transform, OpenShopSection);
        }

        private void BuildStarterOfferModal()
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "StarterOfferModal", UITheme.BgBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);
            _starterOfferModal = backdrop.gameObject;

            var panel = UIThemeConfig.CreatePanel(backdrop.transform, "Panel", UITheme.BgPanel, UITheme.BorderStrong, true);
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(560f, 410f);

            var badgePill = UIThemeConfig.CreatePanel(rt, "ValueBadge", UITheme.AccentAmber, UITheme.AccentAmberBorder, false, true);
            var bpRt = badgePill.rectTransform;
            bpRt.anchorMin = new Vector2(0.5f, 1f);
            bpRt.anchorMax = new Vector2(0.5f, 1f);
            bpRt.pivot = new Vector2(0.5f, 1f);
            bpRt.anchoredPosition = new Vector2(0f, -16f);
            bpRt.sizeDelta = new Vector2(180f, 34f);
            _starterOfferBadge = UIThemeConfig.CreateText(bpRt, "Label", "", UITypography.Body, UITheme.TextOnLight, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_starterOfferBadge.rectTransform, 8f, 2f, 8f, 2f);

            _starterOfferTitle = UIThemeConfig.CreateText(rt, "Title", "", UITypography.Title, UITheme.AccentAmberSoft, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_starterOfferTitle, UITypography.Title, UITypography.Subtitle);
            PlaceModalRow(_starterOfferTitle.rectTransform, -58f, 44f);

            _starterOfferSubtitle = UIThemeConfig.CreateText(rt, "Subtitle", "", UITypography.Body, UITheme.TextSecondary, TextAlignmentOptions.Center, false);
            UITypography.ApplyAutoSize(_starterOfferSubtitle, UITypography.Body, UITypography.Caption);
            PlaceModalRow(_starterOfferSubtitle.rectTransform, -106f, 44f);

            var rewardsBox = UIThemeConfig.CreatePanel(rt, "RewardsBox", UITheme.BgCard, UITheme.BorderNeutral, false);
            PlaceModalRow(rewardsBox.rectTransform, -160f, 108f);

            _starterOfferShardsLine = UIThemeConfig.CreateText(rewardsBox.transform, "ShardsLine", "", UITypography.Subtitle, UITheme.AccentShardLight, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_starterOfferShardsLine, UITypography.Subtitle, UITypography.Body);
            _starterOfferShardsLine.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            _starterOfferShardsLine.rectTransform.anchorMax = new Vector2(1f, 0.94f);
            _starterOfferShardsLine.rectTransform.offsetMin = new Vector2(14f, 0f);
            _starterOfferShardsLine.rectTransform.offsetMax = new Vector2(-14f, 0f);

            _starterOfferScrapLine = UIThemeConfig.CreateText(rewardsBox.transform, "ScrapLine", "", UITypography.Subtitle, UITheme.AccentAmberSoft, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_starterOfferScrapLine, UITypography.Subtitle, UITypography.Body);
            _starterOfferScrapLine.rectTransform.anchorMin = new Vector2(0f, 0.06f);
            _starterOfferScrapLine.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            _starterOfferScrapLine.rectTransform.offsetMin = new Vector2(14f, 0f);
            _starterOfferScrapLine.rectTransform.offsetMax = new Vector2(-14f, 0f);

            var buyBtn = UIThemeConfig.CreateButton(rt, "BuyStarterBtn", "", UITheme.AccentAmber, UITheme.TextOnLight, UITypography.Subtitle, UITheme.AccentAmberBorder);
            PlaceModalRow(buyBtn.button.GetComponent<RectTransform>(), -284f, 58f);
            _starterOfferBuyBtn = buyBtn.button;
            _starterOfferBuyLabel = buyBtn.label;
            UITypography.ApplyAutoSize(_starterOfferBuyLabel, UITypography.Subtitle, UITypography.Body);
            _starterOfferYanIcon = UIThemeConfig.CreateIconImage(buyBtn.button.transform, "YanIcon", null, Color.white, new Vector2(26f, 26f));
            _starterOfferYanIcon.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            _starterOfferYanIcon.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _starterOfferYanIcon.rectTransform.pivot = new Vector2(1f, 0.5f);
            _starterOfferYanIcon.rectTransform.anchoredPosition = new Vector2(-14f, 2f);
            _starterOfferYanIcon.gameObject.SetActive(false);
            _starterOfferBuyBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                var shop = RunSessionController.Instance?.YandexShop;
                if (shop != null)
                {
                    shop.Purchase(YandexShopService.StarterPackId);
                    RefreshStarterOfferModal();
                }
            });

            var laterBtn = UIThemeConfig.CreateButton(rt, "LaterBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextSecondary, UITypography.Body, UIThemeConfig.BorderSubtle);
            var lRt = laterBtn.button.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0.5f, 0f);
            lRt.anchorMax = new Vector2(0.5f, 0f);
            lRt.pivot = new Vector2(0.5f, 0f);
            lRt.anchoredPosition = new Vector2(0f, 16f);
            lRt.sizeDelta = new Vector2(220f, 44f);
            _starterOfferLaterLabel = laterBtn.label;
            laterBtn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                CloseStarterOfferModal();
            });

            _starterOfferModal.SetActive(false);
        }

        private void ShowStarterOfferModal(bool markAsSeen)
        {
            if (_starterOfferModal == null) return;
            var run = RunSessionController.Instance;
            var shop = run != null ? run.YandexShop : null;
            if (shop == null || !shop.TryGetShopItem(YandexShopService.StarterPackId, out _)) return;
            if (YG2.saves != null && YG2.saves.hasStarterPackPurchased) return;

            if (markAsSeen && YG2.saves != null && !YG2.saves.hasSeenStarterOfferPopup)
            {
                YG2.saves.hasSeenStarterOfferPopup = true;
                GameBootstrapper.Instance?.Platform?.SaveProgress(true);
            }

            RefreshStarterOfferModal();
            _starterOfferModal.transform.SetAsLastSibling();
            _starterOfferModal.SetActive(true);
        }

        private void RefreshStarterOfferModal()
        {
            if (_starterOfferModal == null) return;
            var shop = RunSessionController.Instance?.YandexShop;
            bool owned = YG2.saves != null && YG2.saves.hasStarterPackPurchased;
            if (owned)
            {
                CloseStarterOfferModal();
                return;
            }

            UIThemeConfig.SetDualText(_starterOfferBadge, LocalizationService.T("shop_starter_badge"));
            UIThemeConfig.SetDualText(_starterOfferTitle, LocalizationService.T("starter_popup_title"));
            UIThemeConfig.SetDualText(_starterOfferSubtitle, LocalizationService.T("starter_popup_subtitle"));
            UIThemeConfig.SetDualText(_starterOfferShardsLine, LocalizationService.T("starter_popup_reward_shards"));
            UIThemeConfig.SetDualText(_starterOfferScrapLine, LocalizationService.T("starter_popup_reward_scrap"));
            UIThemeConfig.SetDualText(_starterOfferLaterLabel, LocalizationService.T("starter_popup_later_btn"));

            bool busy = shop != null && shop.IsPurchaseInProgress;
            ShopItemViewModel item = default;
            bool hasItem = shop != null && shop.TryGetShopItem(YandexShopService.StarterPackId, out item);
            if (_starterOfferBuyBtn != null) _starterOfferBuyBtn.interactable = !busy && hasItem;

            if (busy)
            {
                UIThemeConfig.SetDualText(_starterOfferBuyLabel, LocalizationService.T("shop_waiting_short"));
                if (_starterOfferYanIcon != null) _starterOfferYanIcon.gameObject.SetActive(false);
            }
            else if (hasItem)
            {
                string price = YandexShopService.FormatPriceLabel(in item);
                UIThemeConfig.SetDualText(_starterOfferBuyLabel, LocalizationService.Format("starter_popup_buy_btn", price));
                bool hasSprite = item.CurrencySprite != null;
                if (_starterOfferYanIcon != null)
                {
                    _starterOfferYanIcon.sprite = item.CurrencySprite;
                    _starterOfferYanIcon.gameObject.SetActive(hasSprite);
                }
                if (_starterOfferBuyLabel != null)
                {
                    _starterOfferBuyLabel.rectTransform.offsetMax = hasSprite ? new Vector2(-46f, -4f) : new Vector2(-12f, -4f);
                }
            }
            else
            {
                UIThemeConfig.SetDualText(_starterOfferBuyLabel, LocalizationService.T("shop_unavailable_short"));
                if (_starterOfferYanIcon != null) _starterOfferYanIcon.gameObject.SetActive(false);
            }
        }

        private void CloseStarterOfferModal()
        {
            if (_starterOfferModal != null && _starterOfferModal.activeSelf)
            {
                _starterOfferModal.SetActive(false);
            }
        }

        private void TryShowStarterOfferPopupIfEligible()
        {
            if (_starterOfferModal == null || _starterOfferModal.activeSelf) return;
            if (GameBootstrapper.Instance == null || GameBootstrapper.Instance.CurrentState != AppState.HangarHub) return;
            if (GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV) return;
            if (_settingsModal != null && _settingsModal.activeSelf) return;
            if (_featureUnlockBanner != null && _featureUnlockBanner.IsShowing) return;
            if (_dailyRewardsModal != null && _dailyRewardsModal.gameObject.activeSelf) return;
            if (_dronesModal != null && _dronesModal.gameObject.activeSelf) return;
            if (_skillTreeModal != null && _skillTreeModal.gameObject.activeSelf) return;
            if (_challengesModal != null && _challengesModal.gameObject.activeSelf) return;
            if (_achievementsModal != null && _achievementsModal.gameObject.activeSelf) return;
            if (_dailyContractsModal != null && _dailyContractsModal.gameObject.activeSelf) return;
            if (_commanderPassModal != null && _commanderPassModal.gameObject.activeSelf) return;
            if (_lbPreviewPanel != null && _lbPreviewPanel.IsShowing) return;

            var run = RunSessionController.Instance;
            if (run == null || run.YandexShop == null) return;
            if (run.Dialogues != null && run.IsIntroDialoguePendingOrPlaying) return;
            if (run.FeatureUnlocks != null && run.FeatureUnlocks.TryGetPendingNotificationFeature(out _)) return;
            if (YG2.saves == null || YG2.saves.hasStarterPackPurchased || YG2.saves.hasSeenStarterOfferPopup) return;
            if (RunSessionController.GetEffectiveRunsCompleted() < 2) return;
            if (!run.YandexShop.TryGetShopItem(YandexShopService.StarterPackId, out _)) return;

            ShowStarterOfferModal(markAsSeen: true);
        }

        /// <summary>
        /// Контекстный переход в нужную секцию вкладки «Магазин»:
        /// закрывает открытые модалки, переключает док на Магазин и прокручивает к секции.
        /// </summary>
        public void OpenShopSection(ShopFocusSection section)
        {
            bool isTv = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;
            if (isTv) return;

            _dronesModal?.Hide();
            _skillTreeModal?.Hide();
            _challengesModal?.Hide();
            _achievementsModal?.Hide();
            _dailyRewardsModal?.Hide();
            _dailyContractsModal?.Hide();
            _commanderPassModal?.Hide();
            CloseSettingsModal();
            CloseStarterOfferModal();

            _pendingShopFocusSection = section;
            if (_activeTab == HangarTab.Shop)
            {
                RebuildActiveTabContent();
            }
            else
            {
                SelectTab(HangarTab.Shop);
            }
        }

        private void ScrollToShopSectionIfPending()
        {
            if (!_pendingShopFocusSection.HasValue) return;
            ShopFocusSection target = _pendingShopFocusSection.Value;
            _pendingShopFocusSection = null;

            ApplyScrollToShopSection(target);
            // Повторяем на следующем кадре после завершения layout-прохода Canvas (zero-allocation),
            // чтобы скролл гарантированно попал на нужную секцию при первом открытии вкладки.
            _deferredShopScrollTarget = target;
            _deferredShopScrollFrames = 1;
        }

        private void ApplyScrollToShopSection(ShopFocusSection target)
        {
            if (_activeTab != HangarTab.Shop || _scrollRect == null || _contentParent == null) return;
            int idx = (int)target;
            RectTransform headerRt = (idx >= 0 && idx < _shopSectionHeaderRts.Length) ? _shopSectionHeaderRts[idx] : null;
            if (headerRt == null)
            {
                _scrollRect.StopMovement();
                _scrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_contentParent);
            Canvas.ForceUpdateCanvases();

            float contentH = _contentParent.rect.height;
            float viewportH = _scrollRect.viewport != null ? _scrollRect.viewport.rect.height : 0f;
            float scrollableH = contentH - viewportH;
            _scrollRect.StopMovement();
            if (scrollableH <= 1f)
            {
                _scrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            float headerTopLocalY = headerRt.localPosition.y + headerRt.rect.height * (1f - headerRt.pivot.y);
            float topFromContentTop = Mathf.Clamp(-headerTopLocalY - 6f, 0f, scrollableH);
            Vector2 pos = _contentParent.anchoredPosition;
            pos.y = topFromContentTop;
            _contentParent.anchoredPosition = pos;
            _scrollRect.verticalNormalizedPosition = 1f - (topFromContentTop / scrollableH);
        }

        private void BuildLeaderboardPreviewPanel()
        {
            var go = new GameObject("LeaderboardPreviewPanel", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _lbPreviewPanel = go.AddComponent<LeaderboardPreviewPanelView>();
            _lbPreviewPanel.Build(transform);
            // Размещаем сразу над HangarDockPanel, но ПОД всеми модалками (настройки, достижения, дроны и т.д.)
            if (_dockPanel != null)
            {
                int idx = _dockPanel.GetSiblingIndex() + 1;
                go.transform.SetSiblingIndex(idx);
                _lbPreviewPanel.SetBaseSiblingIndex(idx);
            }
        }

        public void OpenSkillTreeModal()
        {
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.SkillTree))
            {
                EventBus.Publish(new ToastEvent
                {
                    Message = unlocks.GetLockReasonLocalized(GameFeatureId.SkillTree),
                    AccentColor = UIThemeConfig.DangerRed
                });
                return;
            }
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            _skillTreeModal?.Show();
        }

        public void OpenDronesModal()
        {
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.Drones))
            {
                EventBus.Publish(new ToastEvent
                {
                    Message = unlocks.GetLockReasonLocalized(GameFeatureId.Drones),
                    AccentColor = UIThemeConfig.DangerRed
                });
                return;
            }
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            _dronesModal?.Show();
        }

        public void OpenAchievementsModal()
        {
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            _achievementsModal?.Show();
        }

        public void OpenChallengesModal()
        {
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.SpecialChallenges))
            {
                EventBus.Publish(new ToastEvent
                {
                    Message = unlocks.GetLockReasonLocalized(GameFeatureId.SpecialChallenges),
                    AccentColor = UIThemeConfig.DangerRed
                });
                return;
            }
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            _challengesModal?.Show();
        }

        private void BuildFeatureUnlockBanner()
        {
            var go = new GameObject("FeatureUnlockBanner", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _featureUnlockBanner = go.AddComponent<FeatureUnlockBannerView>();
            _featureUnlockBanner.Build(transform);
        }

        private void TryShowPendingFeatureUnlockBanner()
        {
            if (_featureUnlockBanner == null || _featureUnlockBanner.IsShowing) return;
            if (GameBootstrapper.Instance == null || GameBootstrapper.Instance.CurrentState != AppState.HangarHub) return;
            if (_settingsModal != null && _settingsModal.activeSelf) return;
            if (_dailyRewardsModal != null && _dailyRewardsModal.gameObject.activeSelf) return;
            if (_starterOfferModal != null && _starterOfferModal.activeSelf) return;

            var run = RunSessionController.Instance;
            if (run == null || run.FeatureUnlocks == null) return;

            int pendingCount = run.FeatureUnlocks.GetPendingNotificationCount();
            if (pendingCount <= 0 || !run.FeatureUnlocks.TryGetPendingNotificationFeature(out GameFeatureId feature))
            {
                _unlockBannerBatchIndex = 0;
                _unlockBannerBatchTotal = 0;
                return;
            }

            if (run.Dialogues != null && run.IsIntroDialoguePendingOrPlaying)
            {
                if (!_waitingDialogueForUnlockBanner)
                {
                    _waitingDialogueForUnlockBanner = true;
                    run.Dialogues.OnDialogueClosed += HandleDialogueClosedForUnlockBanner;
                }
                return;
            }

            if (_unlockBannerBatchTotal <= 0)
            {
                _unlockBannerBatchTotal = pendingCount;
                _unlockBannerBatchIndex = 1;
            }
            else
            {
                _unlockBannerBatchIndex++;
                if (_unlockBannerBatchIndex > _unlockBannerBatchTotal)
                {
                    _unlockBannerBatchTotal = _unlockBannerBatchIndex;
                }
            }

            int showIdx = _unlockBannerBatchTotal > 1 ? _unlockBannerBatchIndex : 0;
            int showTotal = _unlockBannerBatchTotal > 1 ? _unlockBannerBatchTotal : 0;

            run.FeatureUnlocks.MarkNotificationShown(feature, saveImmediately: true);
            _featureUnlockBanner.Show(feature, () =>
            {
                if (this == null || !gameObject.activeInHierarchy) return;
                if (feature == GameFeatureId.SkillTree && run.TryStartSkillTreeTutorialIfNeeded(() =>
                    {
                        if (this == null || !gameObject.activeInHierarchy) return;
                        if (run.FeatureUnlocks != null && run.FeatureUnlocks.TryGetPendingNotificationFeature(out _))
                        {
                            TryShowPendingFeatureUnlockBanner();
                        }
                        else
                        {
                            _unlockBannerBatchIndex = 0;
                            _unlockBannerBatchTotal = 0;
                            TryAutoOpenDailyRewards();
                            TryShowStarterOfferPopupIfEligible();
                        }
                    }))
                {
                    return;
                }
                if (run.FeatureUnlocks != null && run.FeatureUnlocks.TryGetPendingNotificationFeature(out _))
                {
                    TryShowPendingFeatureUnlockBanner();
                }
                else
                {
                    _unlockBannerBatchIndex = 0;
                    _unlockBannerBatchTotal = 0;
                    TryAutoOpenDailyRewards();
                    TryShowStarterOfferPopupIfEligible();
                }
            }, showIdx, showTotal);
        }

        private void HandleDialogueClosedForUnlockBanner()
        {
            UnsubscribeDialogueUnlockBanner();
            if (this != null && gameObject.activeInHierarchy)
            {
                TryShowPendingFeatureUnlockBanner();
            }
        }

        private void UnsubscribeDialogueUnlockBanner()
        {
            if (!_waitingDialogueForUnlockBanner) return;
            _waitingDialogueForUnlockBanner = false;
            var run = RunSessionController.Instance;
            if (run != null && run.Dialogues != null)
            {
                run.Dialogues.OnDialogueClosed -= HandleDialogueClosedForUnlockBanner;
            }
        }

        public void OpenDailyRewardsModal()
        {
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.DailyRewards))
            {
                EventBus.Publish(new ToastEvent
                {
                    Message = unlocks.GetLockReasonLocalized(GameFeatureId.DailyRewards),
                    AccentColor = UIThemeConfig.DangerRed
                });
                return;
            }
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            _dailyRewardsModal?.Show();
        }

        public void OpenDailyContractsModal()
        {
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.DailyContracts))
            {
                EventBus.Publish(new ToastEvent
                {
                    Message = unlocks.GetLockReasonLocalized(GameFeatureId.DailyContracts),
                    AccentColor = UIThemeConfig.DangerRed
                });
                return;
            }
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            _dailyContractsModal?.Show();
        }

        public void OpenCommanderPassModal()
        {
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.CommanderPass))
            {
                EventBus.Publish(new ToastEvent
                {
                    Message = unlocks.GetLockReasonLocalized(GameFeatureId.CommanderPass),
                    AccentColor = UIThemeConfig.DangerRed
                });
                return;
            }
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            _commanderPassModal?.Show();
        }

        private void TryAutoOpenDailyRewards()
        {
            if (_autoOpenedDailyThisSession) return;
            if (GameBootstrapper.Instance == null || GameBootstrapper.Instance.CurrentState != AppState.HangarHub) return;
            if (_settingsModal != null && _settingsModal.activeSelf) return;
            if (_featureUnlockBanner != null && _featureUnlockBanner.IsShowing) return;

            var run = RunSessionController.Instance;
            if (run == null || run.DailyRewards == null) return;
            if (run.FeatureUnlocks != null && run.FeatureUnlocks.TryGetPendingNotificationFeature(out _)) return;
            if (run.FeatureUnlocks != null && !run.FeatureUnlocks.IsUnlocked(GameFeatureId.DailyRewards))
            {
                return;
            }
            // Отложенный авто-попап для новых игроков: не открываем до первого сыгранного боя.
            if (!RunSessionController.HasPlayedAnyRun())
            {
                return;
            }
            if (!run.DailyRewards.CanClaimToday)
            {
                _autoOpenedDailyThisSession = true;
                return;
            }

            if (run.Dialogues != null && run.IsIntroDialoguePendingOrPlaying)
            {
                if (!_waitingDialogueForAutoDaily)
                {
                    _waitingDialogueForAutoDaily = true;
                    run.Dialogues.OnDialogueClosed += HandleDialogueClosedForAutoDaily;
                }
                return;
            }

            _autoOpenedDailyThisSession = true;
            _dailyRewardsModal?.Show();
        }

        private void HandleDialogueClosedForAutoDaily()
        {
            UnsubscribeDialogueAutoDaily();
            UnsubscribeDialogueUnlockBanner();
            if (this != null && gameObject.activeInHierarchy)
            {
                TryShowPendingFeatureUnlockBanner();
                TryAutoOpenDailyRewards();
                TryShowStarterOfferPopupIfEligible();
            }
        }

        private void UnsubscribeDialogueAutoDaily()
        {
            if (!_waitingDialogueForAutoDaily) return;
            _waitingDialogueForAutoDaily = false;
            var run = RunSessionController.Instance;
            if (run != null && run.Dialogues != null)
            {
                run.Dialogues.OnDialogueClosed -= HandleDialogueClosedForAutoDaily;
            }
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            if (_dockPanel == null) return;
            if (isPortrait)
            {
                _dockPanel.anchorMin = new Vector2(0.03f, 0.02f);
                _dockPanel.anchorMax = new Vector2(0.97f, 0.56f);
                _dockPanel.offsetMin = Vector2.zero;
                _dockPanel.offsetMax = Vector2.zero;
            }
            else
            {
                _dockPanel.anchorMin = new Vector2(0.018f, 0.03f);
                _dockPanel.anchorMax = new Vector2(0.50f, 0.87f);
                _dockPanel.offsetMin = Vector2.zero;
                _dockPanel.offsetMax = Vector2.zero;
            }
            _dailyRewardsModal?.ApplyResponsiveLayout(isPortrait);
            _dailyContractsModal?.ApplyResponsiveLayout(isPortrait);
            _commanderPassModal?.ApplyResponsiveLayout(isPortrait);
            _challengesModal?.ApplyResponsiveLayout(isPortrait);
            _achievementsModal?.ApplyResponsiveLayout(isPortrait);
            _dronesModal?.ApplyResponsiveLayout(isPortrait);
            _skillTreeModal?.ApplyResponsiveLayout(isPortrait);
            _featureUnlockBanner?.ApplyResponsiveLayout(isPortrait);
            _lbPreviewPanel?.ApplyResponsiveLayout(isPortrait, IsMobilePlatform());
        }

        private static bool IsMobilePlatform()
        {
            return GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsMobile;
        }

        public void RefreshLocalization()
        {
            RefreshHeaderAndTabs();
            RebuildActiveTabContent();
            if (_settingsModal != null && _settingsModal.activeSelf) RefreshSettingsModal();
            if (_starterOfferModal != null && _starterOfferModal.activeSelf) RefreshStarterOfferModal();
            if (_dailyRewardsModal != null && _dailyRewardsModal.gameObject.activeSelf) _dailyRewardsModal.RefreshLocalization();
            if (_dailyContractsModal != null && _dailyContractsModal.gameObject.activeSelf) _dailyContractsModal.RefreshLocalization();
            if (_commanderPassModal != null && _commanderPassModal.gameObject.activeSelf) _commanderPassModal.RefreshLocalization();
            if (_challengesModal != null && _challengesModal.gameObject.activeSelf) _challengesModal.RefreshLocalization();
            if (_achievementsModal != null && _achievementsModal.gameObject.activeSelf) _achievementsModal.RefreshLocalization();
            if (_dronesModal != null && _dronesModal.gameObject.activeSelf) _dronesModal.RefreshLocalization();
            if (_skillTreeModal != null && _skillTreeModal.gameObject.activeSelf) _skillTreeModal.RefreshLocalization();
            if (_featureUnlockBanner != null && _featureUnlockBanner.IsShowing) _featureUnlockBanner.RefreshLocalization();
            if (_lbPreviewPanel != null && _lbPreviewPanel.IsShowing) _lbPreviewPanel.RefreshLocalization();
        }

        private void OnSubmitSecretCode()
        {
            var run = RunSessionController.Instance;
            if (run == null || run.Skins == null || _secretCodeInput == null) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            string rawCode = _secretCodeInput.text;
            var result = run.Skins.TryRedeemSecretCode(rawCode, out TankSkinData matchedSkin);

            string skinName = matchedSkin != null ? matchedSkin.title.Get() : string.Empty;
            string message;
            Color color;

            switch (result)
            {
                case Game.Cosmetics.SecretCodeRedeemResult.Unlocked:
                    message = LocalizationService.Format("secret_code_unlocked", skinName);
                    color = UIThemeConfig.HpGreen;
                    _secretCodeInput.SetTextWithoutNotify(string.Empty);
                    if (_activeTab == HangarTab.Skins) RebuildActiveTabContent();
                    break;
                case Game.Cosmetics.SecretCodeRedeemResult.AlreadyUnlocked:
                    message = LocalizationService.Format("secret_code_already_unlocked", skinName);
                    color = UIThemeConfig.ActionAmber;
                    break;
                default:
                    message = LocalizationService.T("secret_code_invalid");
                    color = new Color(1f, 0.42f, 0.42f, 1f);
                    break;
            }

            if (_secretCodeStatusLabel != null)
            {
                _secretCodeStatusLabel.color = color;
                UIThemeConfig.SetDualText(_secretCodeStatusLabel, message);
            }
            EventBus.Publish(new ToastEvent { Message = message, AccentColor = color });
        }

        private void SelectTab(HangarTab tab)
        {
            if (tab == HangarTab.Skins)
            {
                var unlocks = RunSessionController.Instance?.FeatureUnlocks;
                if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.Skins))
                {
                    EventBus.Publish(new ToastEvent
                    {
                        Message = unlocks.GetLockReasonLocalized(GameFeatureId.Skins),
                        AccentColor = UIThemeConfig.DangerRed
                    });
                    return;
                }
            }

            if ((_activeTab == HangarTab.Skins || _activeTab == HangarTab.Shop) &&
                tab != HangarTab.Skins && tab != HangarTab.Shop)
            {
                RunSessionController.Instance?.Skins?.ClearPreview();
            }
            if (_activeTab == HangarTab.Leaderboard && tab != HangarTab.Leaderboard)
            {
                _lbPreviewPanel?.Hide();
            }
            _activeTab = tab;
            RefreshHeaderAndTabs();
            RebuildActiveTabContent();
        }

        private void RefreshHeaderAndTabs()
        {
            if (_titleText == null) return;
            UIThemeConfig.SetDualText(_titleText, LocalizationService.T("game_title"));
            long scrap = RunSessionController.Instance?.HangarUpgrades?.ScrapBalance ?? 0;
            UIThemeConfig.SetDualText(_scrapText, LocalizationService.Format("scrap_currency", scrap));
            int shards = RunSessionController.Instance?.HangarUpgrades?.DroneShardsBalance ?? 0;
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            bool dronesUnlocked = unlocks != null && unlocks.IsUnlocked(GameFeatureId.Drones);
            bool skillTreeUnlocked = unlocks != null && unlocks.IsUnlocked(GameFeatureId.SkillTree);
            if (_shardsBox != null) _shardsBox.SetActive(dronesUnlocked || skillTreeUnlocked || shards > 0);
            UIThemeConfig.SetDualText(_shardsText, LocalizationService.Format("shards_currency", shards));
            bool dailyUnlocked = unlocks == null || unlocks.IsUnlocked(GameFeatureId.DailyRewards);
            ApplyFeatureButtonLockState(
                _dailyRewardsBtn,
                _dailyRewardsBtnLabel,
                _dailyRewardsBtnBg,
                dailyUnlocked,
                GameFeatureId.DailyRewards,
                UITheme.NavBtnBg,
                UITheme.TextPrimary,
                LocalizationService.T("daily_rewards_btn"));
            var dailyBorder = _dailyRewardsBtn != null ? _dailyRewardsBtn.GetComponent<BeveledBorder>() : null;
            if (dailyBorder != null && dailyBorder.BorderImage != null)
            {
                dailyBorder.BorderImage.color = dailyUnlocked ? UITheme.NavBtnBorder : UITheme.BtnLockedBorder;
            }

            bool canClaimDaily = dailyUnlocked && (RunSessionController.Instance?.DailyRewards?.CanClaimToday ?? false);
            if (_dailyRewardsBadgeDot != null) _dailyRewardsBadgeDot.SetActive(canClaimDaily);
            RefreshContractsButtonState();
            RefreshPassButtonState();
            var hangarUpgrades = RunSessionController.Instance?.HangarUpgrades;
            Image freeBg = _freeSupplyBtn != null ? _freeSupplyBtn.targetGraphic as Image : null;
            BeveledBorder freeBorder = _freeSupplyBtn != null ? _freeSupplyBtn.GetComponent<BeveledBorder>() : null;
            if (hangarUpgrades != null)
            {
                int remainingSupply = hangarUpgrades.GetFreeSupplyAdRemainingToday();
                int supplyReward = hangarUpgrades.GetCurrentFreeSupplyScrapReward();
                bool canClaimSupply = remainingSupply > 0;
                if (_freeSupplyBtn != null) _freeSupplyBtn.interactable = canClaimSupply;
                if (freeBg != null) freeBg.color = canClaimSupply ? UITheme.AccentEmeraldBg : UITheme.BtnDisabledBg;
                if (freeBorder != null && freeBorder.BorderImage != null) freeBorder.BorderImage.color = canClaimSupply ? UITheme.AccentEmeraldBorder : UITheme.BtnDisabledBorder;
                if (_freeSupplyBtnLabel != null) _freeSupplyBtnLabel.color = canClaimSupply ? UITheme.AccentEmeraldLight : UITheme.TextMuted;
                if (canClaimSupply)
                {
                    UIThemeConfig.SetDualText(
                        _freeSupplyBtnLabel,
                        LocalizationService.Format("daily_supply_ad_scaled", supplyReward, remainingSupply, HangarUpgradeService.MaxFreeSupplyAdsPerDay));
                }
                else
                {
                    UIThemeConfig.SetDualText(
                        _freeSupplyBtnLabel,
                        LocalizationService.Format("daily_supply_ad_limit", 0, HangarUpgradeService.MaxFreeSupplyAdsPerDay));
                }
            }
            else
            {
                if (_freeSupplyBtn != null) _freeSupplyBtn.interactable = false;
                if (freeBg != null) freeBg.color = UITheme.BtnDisabledBg;
                if (freeBorder != null && freeBorder.BorderImage != null) freeBorder.BorderImage.color = UITheme.BtnDisabledBorder;
                if (_freeSupplyBtnLabel != null) _freeSupplyBtnLabel.color = UITheme.TextMuted;
                UIThemeConfig.SetDualText(_freeSupplyBtnLabel, LocalizationService.T("daily_supply_ad"));
            }
            UIThemeConfig.SetDualText(_langTopLabel, LocalizationService.GetNativeName());
            UIThemeConfig.SetDualText(_deployBtnLabel, LocalizationService.T("deploy_btn"));
            RefreshDronesButtonState();
            RefreshSkillTreeButtonState();
            RefreshChallengesButtonState();
            RefreshAchievementsButtonState();

            bool auth = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsAuthorized;
            if (_authTopBtn != null)
            {
                _authTopBtn.gameObject.SetActive(!auth);
                UIThemeConfig.SetDualText(_authTopBtnLabel, LocalizationService.T("login_btn"));
            }

            bool isTv = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;
            if (_scrapPlusBadge != null) _scrapPlusBadge.SetActive(!isTv);
            if (_scrapBoxBtn != null) _scrapBoxBtn.interactable = !isTv;
            if (_shardsPlusBadge != null) _shardsPlusBadge.SetActive(!isTv);
            if (_shardsBoxBtn != null) _shardsBoxBtn.interactable = !isTv;
            if (isTv && _activeTab == HangarTab.Shop) _activeTab = HangarTab.Operations;

            for (int i = 0; i < 5; i++)
            {
                bool active = (int)_activeTab == i;
                if (i == (int)HangarTab.Shop)
                {
                    _tabButtons[i].gameObject.SetActive(!isTv);
                }
                Color activeBg = UITheme.AccentCyan;
                Color inactiveBg = UITheme.NavBtnBg;
                var tabBorder = _tabButtons[i] != null ? _tabButtons[i].GetComponent<BeveledBorder>() : null;
                if (i == (int)HangarTab.Skins)
                {
                    bool skinsUnlocked = unlocks == null || unlocks.IsUnlocked(GameFeatureId.Skins);
                    ApplyFeatureButtonLockState(
                        _tabButtons[i],
                        _tabLabels[i],
                        _tabBgs[i],
                        skinsUnlocked,
                        GameFeatureId.Skins,
                        active ? activeBg : inactiveBg,
                        active ? UITheme.TextOnAccent : UITheme.TextSecondary,
                        LocalizationService.T(_tabKeys[i]));
                    if (tabBorder != null && tabBorder.BorderImage != null)
                    {
                        tabBorder.BorderImage.color = !skinsUnlocked
                            ? UITheme.BtnLockedBorder
                            : (active ? UITheme.AccentCyanLight : UITheme.NavBtnBorder);
                    }
                }
                else
                {
                    UIThemeConfig.SetDualText(_tabLabels[i], LocalizationService.T(_tabKeys[i]));
                    _tabBgs[i].color = active ? activeBg : inactiveBg;
                    _tabLabels[i].color = active ? UITheme.TextOnAccent : UITheme.TextSecondary;
                    if (tabBorder != null && tabBorder.BorderImage != null)
                    {
                        tabBorder.BorderImage.color = active ? UITheme.AccentCyanLight : UITheme.NavBtnBorder;
                    }
                }
                _tabBgs[i].SetVerticesDirty();
                _tabBgs[i].SetMaterialDirty();
            }
        }

        private void RefreshSettingsModal()
        {
            if (_settingsTitle == null) return;
            UIThemeConfig.SetDualText(_settingsTitle, LocalizationService.T("settings_title"));
            UIThemeConfig.SetDualText(_musicTitleLabel, LocalizationService.T("music_vol"));
            UIThemeConfig.SetDualText(_sfxTitleLabel, LocalizationService.T("sfx_vol"));

            if (YG2.saves != null)
            {
                float mv = Mathf.Clamp01(YG2.saves.musicVolume);
                float sv = Mathf.Clamp01(YG2.saves.sfxVolume);
                if (_musicSlider != null)
                {
                    _musicSlider.SetValueWithoutNotify(mv);
                    _musicPctLabel.text = $"{Mathf.RoundToInt(mv * 100f)}%";
                    Sprite sp = UIThemeConfig.GetSoundIcon(mv, false);
                    if (sp != null && _musicIcon != null) _musicIcon.sprite = sp;
                }
                if (_sfxSlider != null)
                {
                    _sfxSlider.SetValueWithoutNotify(sv);
                    _sfxPctLabel.text = $"{Mathf.RoundToInt(sv * 100f)}%";
                    Sprite sp = UIThemeConfig.GetSoundIcon(sv, false);
                    if (sp != null && _sfxIcon != null) _sfxIcon.sprite = sp;
                }
            }

            bool twinStick = YG2.saves != null && YG2.saves.twinStickMode;
            string modeWord = LocalizationService.T(twinStick ? "control_mode_twinstick" : "control_mode_autoaim");
            UIThemeConfig.SetDualText(_settingsAimLabel, $"{LocalizationService.T("control_mode_label")}: {modeWord}");
            if (_settingsAimBg != null)
                _settingsAimBg.color = twinStick ? UIThemeConfig.TacticalCyan : UIThemeConfig.SurfaceCard;
            if (_settingsAimLabel != null)
                _settingsAimLabel.color = twinStick ? UIThemeConfig.TextOnLight : UIThemeConfig.TextPrimary;
            if (_settingsAimBorder != null && _settingsAimBorder.BorderImage != null)
                _settingsAimBorder.BorderImage.color = twinStick ? UIThemeConfig.TacticalCyan : UIThemeConfig.BorderSubtle;

            bool isMobile = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsMobile;
            bool autoFire = YG2.saves != null && YG2.saves.twinStickAutoFire;
            string autoFireWord = LocalizationService.T(autoFire ? "on_short" : "off_short");
            UIThemeConfig.SetDualText(_settingsAutoFireLabel, $"{LocalizationService.T("twinstick_autofire_label")}: {autoFireWord}");
            if (_settingsAutoFireBtn != null)
                _settingsAutoFireBtn.interactable = twinStick && !isMobile;
            if (_settingsAutoFireBg != null)
                _settingsAutoFireBg.color = (twinStick && !isMobile && autoFire) ? UIThemeConfig.TacticalLime : UIThemeConfig.SurfaceCard;
            if (_settingsAutoFireLabel != null)
                _settingsAutoFireLabel.color = (twinStick && !isMobile) ? (autoFire ? UIThemeConfig.TextOnLight : UIThemeConfig.TextPrimary) : UIThemeConfig.TextSecondary;
            if (_secretCodeTitleLabel != null)
                UIThemeConfig.SetDualText(_secretCodeTitleLabel, LocalizationService.T("secret_code_title"));
            if (_secretCodePlaceholder != null)
                UIThemeConfig.SetDualText(_secretCodePlaceholder, LocalizationService.T("secret_code_placeholder"));
            if (_secretCodeApplyLabel != null)
                UIThemeConfig.SetDualText(_secretCodeApplyLabel, LocalizationService.T("secret_code_apply"));
            UIThemeConfig.SetDualText(_settingsAuthHint, LocalizationService.T("login_benefit"));
            UIThemeConfig.SetDualText(_settingsAuthBtnLabel, LocalizationService.T("login_btn"));
            UIThemeConfig.SetDualText(_settingsSupportLabel, LocalizationService.Format("support_label", "selyutin.ratmir@yandex.ru"));
            UIThemeConfig.SetDualText(_settingsCloseLabel, LocalizationService.T("close_btn"));

            bool auth = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsAuthorized;
            _settingsAuthBtn.gameObject.SetActive(!auth);
            _settingsAuthHint.gameObject.SetActive(!auth);
        }

        private void RebuildActiveTabContent()
        {
            RebuildActiveTabContent(preserveWorkshopScroll: false);
        }

        private void RebuildActiveTabContent(bool preserveWorkshopScroll)
        {
            bool shouldRestoreWorkshopScroll = preserveWorkshopScroll
                                               && _activeTab == HangarTab.Workshop
                                               && _scrollRect != null
                                               && _contentParent != null;
            float savedWorkshopAnchoredY = shouldRestoreWorkshopScroll ? _contentParent.anchoredPosition.y : 0f;
            float savedWorkshopNormY = shouldRestoreWorkshopScroll ? _scrollRect.verticalNormalizedPosition : 1f;

            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                GameObject row = _spawnedRows[i];
                if (row == null) continue;
                row.SetActive(false);
                row.transform.SetParent(null, false);
                Destroy(row);
            }
            _spawnedRows.Clear();
            _workshopCardRefs.Clear();
            _shardSynthCardRef = default;
            _activeCustomSkinRowSwatch = null;
            _localLbTitleRefs.Clear();
            _lbRowVisualRefs.Clear();
            _lbFramePillRefs.Clear();
            _lbStatusCardBg = null;
            _lbStatusCardBorder = null;
            System.Array.Clear(_shopSectionHeaderRts, 0, _shopSectionHeaderRts.Length);

            var run = RunSessionController.Instance;
            if (run == null || run.Catalog == null) return;

            switch (_activeTab)
            {
                case HangarTab.Operations: BuildOperationsTab(run); break;
                case HangarTab.Workshop: BuildWorkshopTab(run); break;
                case HangarTab.Skins: BuildSkinsTab(run); break;
                case HangarTab.Shop: BuildShopTab(run); break;
                case HangarTab.Leaderboard: BuildLeaderboardTab(); break;
            }

            SyncCustomColorPanelVisibility();
            if (_contentParent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentParent);
            Canvas.ForceUpdateCanvases();
            if (_scrollRect != null && _activeTab != HangarTab.Skins)
            {
                if (shouldRestoreWorkshopScroll)
                {
                    RestoreWorkshopScrollPosition(savedWorkshopAnchoredY, savedWorkshopNormY);
                    _deferredWorkshopScrollAnchoredY = savedWorkshopAnchoredY;
                    _deferredWorkshopScrollNormY = savedWorkshopNormY;
                    _hasDeferredWorkshopScrollRestore = true;
                }
                else if (_activeTab == HangarTab.Shop && _pendingShopFocusSection.HasValue)
                {
                    ScrollToShopSectionIfPending();
                }
                else
                {
                    _hasDeferredWorkshopScrollRestore = false;
                    _scrollRect.StopMovement();
                    _scrollRect.verticalNormalizedPosition = 1f;
                }
            }
        }

        private void RestoreWorkshopScrollPosition(float savedAnchoredY, float savedNormY)
        {
            if (_scrollRect == null || _contentParent == null) return;
            _scrollRect.velocity = Vector2.zero;
            float viewportH = _scrollRect.viewport != null ? _scrollRect.viewport.rect.height : 0f;
            float maxScrollY = Mathf.Max(0f, _contentParent.rect.height - viewportH);
            Vector2 pos = _contentParent.anchoredPosition;
            pos.y = maxScrollY > 0.01f ? Mathf.Clamp(savedAnchoredY, 0f, maxScrollY) : 0f;
            _contentParent.anchoredPosition = pos;
            _scrollRect.verticalNormalizedPosition = maxScrollY > 0.01f ? Mathf.Clamp01(savedNormY) : 1f;
            _scrollRect.velocity = Vector2.zero;
        }

        private void RefreshTestDriveDockPanel(TestDriveService td)
        {
            if (_testDriveDockPanel == null || td == null) return;
            bool isActive = td.IsActiveForNextRun;
            TestDriveOffer shownOffer = isActive ? td.ActiveRunOffer : td.CurrentOffer;
            string itemName = TestDriveService.GetOfferDisplayName(in shownOffer);

            if (isActive)
            {
                _testDriveDockBg.color = UITheme.AccentEmeraldBg;
                if (_testDriveDockBorder != null) _testDriveDockBorder.effectColor = UITheme.AccentEmeraldBorder;
                _testDriveDockTitle.color = UITheme.AccentEmeraldLight;
                _testDriveDockTitle.rectTransform.anchorMax = new Vector2(0.98f, 0.92f);
                _testDriveDockDesc.color = UITheme.TextPrimary;
                _testDriveDockDesc.rectTransform.anchorMax = new Vector2(0.98f, 0.50f);
                UIThemeConfig.SetDualText(_testDriveDockTitle, LocalizationService.Format("test_drive_active_badge", itemName));
                UIThemeConfig.SetDualText(_testDriveDockDesc, LocalizationService.T("test_drive_active_hint"));
                _testDriveDockBtn.gameObject.SetActive(false);
                return;
            }

            int remaining = td.GetRemainingToday();
            bool canWatch = td.CanActivateOffer();
            _testDriveDockBg.color = UITheme.BgCard;
            if (_testDriveDockBorder != null) _testDriveDockBorder.effectColor = canWatch ? UITheme.BorderStrong : UITheme.BorderNeutral;
            _testDriveDockTitle.color = canWatch ? UITheme.TextPrimary : UITheme.TextSecondary;
            _testDriveDockTitle.rectTransform.anchorMax = new Vector2(0.71f, 0.92f);
            _testDriveDockDesc.color = UITheme.TextSecondary;
            _testDriveDockDesc.rectTransform.anchorMax = new Vector2(0.71f, 0.50f);
            UIThemeConfig.SetDualText(_testDriveDockTitle, LocalizationService.Format("test_drive_card_title", itemName));
            UIThemeConfig.SetDualText(_testDriveDockDesc, LocalizationService.T("test_drive_card_desc"));

            _testDriveDockBtn.gameObject.SetActive(true);
            _testDriveDockBtn.interactable = canWatch;
            _testDriveDockBtnBg.color = canWatch ? UITheme.AccentEmeraldBg : UITheme.BtnDisabledBg;
            _testDriveDockBtnLabel.color = canWatch ? UITheme.AccentEmeraldLight : UITheme.TextMuted;
            if (_testDriveDockBtnBorder != null) _testDriveDockBtnBorder.effectColor = canWatch ? UITheme.AccentEmeraldBorder : UITheme.BtnDisabledBorder;
            string btnCaption = canWatch
                ? LocalizationService.Format("test_drive_video_btn", remaining, TestDriveService.MaxClaimsPerDay)
                : LocalizationService.Format("test_drive_limit_btn", TestDriveService.MaxClaimsPerDay);
            UIThemeConfig.SetDualText(_testDriveDockBtnLabel, btnCaption);
        }

        private void BuildOperationsTab(RunSessionController run)
        {
            int effectiveRuns = RunSessionController.GetEffectiveRunsCompleted();
            bool isTv = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;

            // Неагрессивная кнопка-бейдж Стартового набора (показывается при runsCompleted >= 1 до покупки)
            if (effectiveRuns >= 1 &&
                !isTv &&
                YG2.saves != null &&
                !YG2.saves.hasStarterPackPurchased &&
                run.YandexShop != null &&
                run.YandexShop.TryGetShopItem(YandexShopService.StarterPackId, out ShopItemViewModel starterItem))
            {
                BuildStarterOfferBadgeCard(in starterItem);
            }

            var lvls = run.Catalog.levels;
            for (int i = 0; i < lvls.Count; i++)
            {
                LevelConfigData lvl = lvls[i];
                if (lvl == null) continue;
                int idx = i;
                bool unlocked = lvl.isEndlessMode && run.FeatureUnlocks != null
                    ? run.FeatureUnlocks.IsUnlocked(GameFeatureId.EndlessMode)
                    : run.LevelProgression.IsLevelUnlocked(i);
                bool selected = run.LevelProgression.SelectedLevelIndex == i;
                bool completed = run.LevelProgression.IsLevelCompleted(lvl.levelId);

                Color border = selected ? UITheme.AccentCyanBorder : (unlocked ? UITheme.BorderNeutral : UITheme.BtnLockedBorder);
                var card = CreateRowCard(unlocked ? 104f : 112f, border);
                if (selected && unlocked)
                {
                    card.color = UITheme.BgCardSelected;
                }

                if (unlocked)
                {
                    var t = UIThemeConfig.CreateText(card.transform, "LvlTitle", lvl.levelTitle.Get(), UITypography.Subtitle, UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.overflowMode = TextOverflowModes.Ellipsis;
                    UITypography.ApplyAutoSize(t, UITypography.Subtitle, UITypography.Body);
                    if (completed)
                    {
                        t.rectTransform.anchorMin = new Vector2(0f, 0.48f);
                        t.rectTransform.anchorMax = new Vector2(0.70f, 0.90f);
                        t.rectTransform.offsetMin = new Vector2(16f, 0f);
                        t.rectTransform.offsetMax = new Vector2(-6f, 0f);

                        var donePill = UITheme.CreateStatusPill(
                            card.transform,
                            "CompletedBadge",
                            LocalizationService.T("level_completed"),
                            UITheme.AccentEmeraldBg,
                            UITheme.AccentEmeraldBorder,
                            UITheme.AccentEmeraldLight,
                            out TMP_Text doneLbl);
                        doneLbl.overflowMode = TextOverflowModes.Ellipsis;
                        var dpRt = donePill.rectTransform;
                        dpRt.anchorMin = new Vector2(0f, 0.14f);
                        dpRt.anchorMax = new Vector2(0f, 0.14f);
                        dpRt.pivot = new Vector2(0f, 0f);
                        dpRt.anchoredPosition = new Vector2(16f, 0f);
                        dpRt.sizeDelta = new Vector2(164f, 28f);
                    }
                    else
                    {
                        t.rectTransform.anchorMin = new Vector2(0f, 0.14f);
                        t.rectTransform.anchorMax = new Vector2(0.70f, 0.86f);
                        t.rectTransform.offsetMin = new Vector2(16f, 0f);
                        t.rectTransform.offsetMax = new Vector2(-6f, 0f);
                    }
                }
                else
                {
                    string lockReason = lvl.isEndlessMode && run.FeatureUnlocks != null
                        ? run.FeatureUnlocks.GetLockReasonLocalized(GameFeatureId.EndlessMode)
                        : LocalizationService.T("complete_previous_level");

                    var lockTitle = UIThemeConfig.CreateText(card.transform, "LockedTitle", LocalizationService.T("locked_title"), UITypography.Subtitle, UITheme.AccentDangerLight, TextAlignmentOptions.Left, true, FontStyles.Bold);
                    lockTitle.textWrappingMode = TextWrappingModes.NoWrap;
                    lockTitle.overflowMode = TextOverflowModes.Ellipsis;
                    UITypography.ApplyAutoSize(lockTitle, UITypography.Subtitle, UITypography.Body);
                    lockTitle.rectTransform.anchorMin = new Vector2(0f, 0.52f);
                    lockTitle.rectTransform.anchorMax = new Vector2(0.70f, 0.92f);
                    lockTitle.rectTransform.offsetMin = new Vector2(16f, 0f);
                    lockTitle.rectTransform.offsetMax = new Vector2(-6f, 0f);

                    var lockHint = UIThemeConfig.CreateText(card.transform, "LockedHint", lockReason, UITypography.Body, UITheme.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Normal);
                    UITypography.ApplyAutoSize(lockHint, UITypography.Body, UITypography.Caption);
                    lockHint.rectTransform.anchorMin = new Vector2(0f, 0.08f);
                    lockHint.rectTransform.anchorMax = new Vector2(0.70f, 0.50f);
                    lockHint.rectTransform.offsetMin = new Vector2(16f, 0f);
                    lockHint.rectTransform.offsetMax = new Vector2(-6f, 0f);
                }

                Color btnBg = selected ? UITheme.AccentEmeraldBg : UITheme.AccentCyan;
                Color btnTxtCol = selected ? UITheme.AccentEmeraldLight : UITheme.TextOnAccent;
                Color? btnBorder = selected ? (Color?)UITheme.AccentEmeraldBorder : null;
                string btnTxt = LocalizationService.T(selected ? "selected_short" : "select_short");

                var selBtn = UIThemeConfig.CreateButton(card.transform, "SelectBtn", btnTxt, btnBg, btnTxtCol, UITypography.Body, btnBorder);
                UITypography.ApplyAutoSize(selBtn.label, UITypography.Body, UITypography.Caption);
                PlaceRowActionButton(selBtn.button.GetComponent<RectTransform>());

                if (!unlocked)
                {
                    ApplyFeatureButtonLockState(
                        selBtn.button,
                        selBtn.label,
                        selBtn.bg,
                        false,
                        GameFeatureId.EndlessMode,
                        btnBg,
                        btnTxtCol,
                        btnTxt,
                        showReasonOnButton: false);
                    var lockBorder = selBtn.button.GetComponent<BeveledBorder>();
                    if (lockBorder == null) lockBorder = UIThemeConfig.AddBeveledBorder(selBtn.button.gameObject, UITheme.BtnLockedBorder);
                    else if (lockBorder.BorderImage != null) lockBorder.BorderImage.color = UITheme.BtnLockedBorder;
                }
                else
                {
                    selBtn.button.interactable = true;
                    if (selected && UIThemeConfig.Assets.CheckIcon != null)
                    {
                        var spImg = UIThemeConfig.CreateIconImage(selBtn.button.transform, "Badge", UIThemeConfig.Assets.CheckIcon, btnTxtCol, new Vector2(20f, 20f));
                        spImg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                        spImg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                        spImg.rectTransform.pivot = new Vector2(0f, 0.5f);
                        spImg.rectTransform.anchoredPosition = new Vector2(10f, 2f);
                        selBtn.label.rectTransform.offsetMin = new Vector2(32f, 8f);
                    }
                }

                selBtn.button.onClick.AddListener(() =>
                {
                    run.LevelProgression.SelectedLevelIndex = idx;
                    run.LevelProgression.SelectedEndlessMode = lvl.isEndlessMode;
                    RebuildActiveTabContent();
                });

                if (selected && unlocked && !lvl.isEndlessMode)
                {
                    BuildThreatLevelSelectorCard(run, lvl.levelIndex);
                }
            }
        }

        private void BuildThreatLevelSelectorCard(RunSessionController run, int storyLevelIndex)
        {
            var prog = run.LevelProgression;
            if (prog == null) return;

            int activeThreat = prog.GetSelectedThreatForLevel(storyLevelIndex);
            Color accent = activeThreat switch
            {
                2 => UITheme.AccentAmberSoft,
                3 => UITheme.AccentDangerLight,
                _ => UITheme.AccentCyanLight
            };
            Color borderAccent = activeThreat switch
            {
                2 => UITheme.AccentAmberBorder,
                3 => UITheme.AccentDangerBorder,
                _ => UITheme.BorderNeutral
            };

            var card = CreateRowCard(82f, borderAccent);
            card.color = UITheme.BgCard;

            string headerKey = activeThreat switch
            {
                2 => "threat_selector_title_2",
                3 => "threat_selector_title_3",
                _ => "threat_selector_title_1"
            };
            var header = UIThemeConfig.CreateText(card.transform, "ThreatHeader", LocalizationService.T(headerKey), UITypography.Body, accent, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(header, UITypography.Body, UITypography.Caption);
            header.textWrappingMode = TextWrappingModes.NoWrap;
            header.overflowMode = TextOverflowModes.Ellipsis;
            header.rectTransform.anchorMin = new Vector2(0f, 0.54f);
            header.rectTransform.anchorMax = new Vector2(0.58f, 0.92f);
            header.rectTransform.offsetMin = new Vector2(16f, 0f);
            header.rectTransform.offsetMax = new Vector2(-6f, 0f);

            string infoKey = activeThreat switch
            {
                2 => "threat_info_2",
                3 => "threat_info_3",
                _ => (prog.IsThreatUnlocked(storyLevelIndex, 2) ? "threat_info_1" : "threat_info_1_unlock_hint")
            };
            var infoTxt = UIThemeConfig.CreateText(card.transform, "ThreatInfo", LocalizationService.T(infoKey), UITypography.Caption, UITheme.TextSecondary, TextAlignmentOptions.Left, false);
            UITypography.ApplyAutoSize(infoTxt, UITypography.Caption, UITypography.Caption);
            infoTxt.rectTransform.anchorMin = new Vector2(0f, 0.08f);
            infoTxt.rectTransform.anchorMax = new Vector2(0.58f, 0.54f);
            infoTxt.rectTransform.offsetMin = new Vector2(16f, 0f);
            infoTxt.rectTransform.offsetMax = new Vector2(-6f, 0f);

            var btnRow = UIThemeConfig.CreateRect(card.transform, "ThreatButtons");
            btnRow.anchorMin = new Vector2(0.60f, 0.18f);
            btnRow.anchorMax = new Vector2(0.98f, 0.82f);
            btnRow.offsetMin = Vector2.zero;
            btnRow.offsetMax = Vector2.zero;
            var hl = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 6f;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            string[] roman = { "I", "II", "III" };
            for (int tier = 1; tier <= LevelProgressionService.MaxThreatLevel; tier++)
            {
                int capturedTier = tier;
                bool tierUnlocked = prog.IsThreatUnlocked(storyLevelIndex, tier);
                bool tierSelected = activeThreat == tier;

                Color tierFill = tier switch
                {
                    2 => UITheme.AccentAmber,
                    3 => UITheme.AccentDanger,
                    _ => UITheme.AccentCyan
                };
                Color bgCol = tierSelected
                    ? tierFill
                    : (tierUnlocked ? UITheme.NavBtnBg : UITheme.BtnDisabledBg);
                Color txtCol = tierSelected
                    ? (tier == 2 ? UITheme.TextOnLight : UITheme.TextOnAccent)
                    : (tierUnlocked ? UITheme.TextSecondary : UITheme.TextMuted);
                Color? borderCol = tierSelected
                    ? (Color?)tierFill
                    : (tierUnlocked ? (Color?)UITheme.NavBtnBorder : UITheme.BtnDisabledBorder);

                var tb = UIThemeConfig.CreateButton(btnRow, "ThreatBtn_" + tier, roman[tier - 1], bgCol, txtCol, UITypography.Body, borderCol);
                UITypography.ApplyAutoSize(tb.label, UITypography.Body, UITypography.Caption);
                tb.button.interactable = true;

                if (!tierUnlocked && UIThemeConfig.Assets.LockIcon != null)
                {
                    var lockImg = UIThemeConfig.CreateIconImage(tb.button.transform, "LockIcon", UIThemeConfig.Assets.LockIcon, UITheme.TextMuted, new Vector2(15f, 15f));
                    var le = lockImg.gameObject.AddComponent<LayoutElement>();
                    le.ignoreLayout = true;
                    lockImg.rectTransform.anchorMin = new Vector2(1f, 1f);
                    lockImg.rectTransform.anchorMax = new Vector2(1f, 1f);
                    lockImg.rectTransform.pivot = new Vector2(1f, 1f);
                    lockImg.rectTransform.anchoredPosition = new Vector2(-4f, -4f);
                }

                tb.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    if (!tierUnlocked)
                    {
                        string lockKey = capturedTier == 2 ? "threat_lock_need_1" : "threat_lock_need_2";
                        EventBus.Publish(new ToastEvent
                        {
                            Message = LocalizationService.T(lockKey),
                            AccentColor = UIThemeConfig.DangerRed
                        });
                        return;
                    }
                    prog.SetSelectedThreatForLevel(storyLevelIndex, capturedTier);
                    RebuildActiveTabContent();
                });
            }
        }

        private void BuildStarterOfferBadgeCard(in ShopItemViewModel starterItem)
        {
            var card = CreateRowCard(76f, UITheme.AccentAmberBorder);
            card.color = UITheme.AccentAmberBg;

            var t = UIThemeConfig.CreateText(card.transform, "StarterTitle", LocalizationService.T("hangar_starter_badge"), UITypography.Body, UITheme.AccentAmberSoft, TextAlignmentOptions.Left, true, FontStyles.Bold);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            UITypography.ApplyAutoSize(t, UITypography.Body, UITypography.Caption);
            t.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            t.rectTransform.anchorMax = new Vector2(0.70f, 0.92f);
            t.rectTransform.offsetMin = new Vector2(16f, 0f);
            t.rectTransform.offsetMax = new Vector2(-6f, 0f);

            var d = UIThemeConfig.CreateText(card.transform, "StarterDesc", LocalizationService.T("shop_starter_pack_desc"), UITypography.Caption, UITheme.TextSecondary);
            UITypography.ApplyAutoSize(d, UITypography.Caption, UITypography.Caption);
            d.rectTransform.anchorMin = new Vector2(0f, 0.08f);
            d.rectTransform.anchorMax = new Vector2(0.70f, 0.50f);
            d.rectTransform.offsetMin = new Vector2(16f, 0f);
            d.rectTransform.offsetMax = new Vector2(-6f, 0f);

            string priceLabel = YandexShopService.FormatPriceLabel(in starterItem);
            var btn = UIThemeConfig.CreateButton(card.transform, "StarterOfferBtn", priceLabel, UITheme.AccentAmber, UITheme.TextOnLight, UITypography.Body, UITheme.AccentAmberBorder);
            UITypography.ApplyAutoSize(btn.label, UITypography.Body, UITypography.Caption);
            PlaceRowActionButton(btn.button.GetComponent<RectTransform>());
            if (starterItem.CurrencySprite != null)
            {
                var curImg = UIThemeConfig.CreateIconImage(btn.button.transform, "YanIcon", starterItem.CurrencySprite, Color.white, new Vector2(22f, 22f));
                curImg.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                curImg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                curImg.rectTransform.pivot = new Vector2(1f, 0.5f);
                curImg.rectTransform.anchoredPosition = new Vector2(-8f, 2f);
                btn.label.rectTransform.offsetMax = new Vector2(-34f, -4f);
            }
            btn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                ShowStarterOfferModal(markAsSeen: false);
            });
        }

        private void BuildWorkshopTab(RunSessionController run)
        {
            _workshopCardRefs.Clear();
            _shardSynthCardRef = default;

            // Карточка «Синтез Осколков» (показывается только после открытия Дронов)
            bool dronesUnlocked = run.FeatureUnlocks != null && run.FeatureUnlocks.IsUnlocked(GameFeatureId.Drones);
            if (dronesUnlocked && run.HangarUpgrades != null)
            {
                BuildShardSynthesisCard(run);
            }

            var metas = run.Catalog.metaUpgrades;
            for (int i = 0; i < metas.Count; i++)
            {
                MetaUpgradeData m = metas[i];
                if (m == null) continue;

                var card = CreateRowCard(100f, UITheme.BorderNeutral);
                var t = UIThemeConfig.CreateText(card.transform, "Title", string.Empty, UITypography.Subtitle, UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.overflowMode = TextOverflowModes.Ellipsis;
                UITypography.ApplyAutoSize(t, UITypography.Subtitle, UITypography.Body);
                t.rectTransform.anchorMin = new Vector2(0f, 0.52f);
                t.rectTransform.anchorMax = new Vector2(0.70f, 0.92f);
                t.rectTransform.offsetMin = new Vector2(16f, 0f);
                t.rectTransform.offsetMax = new Vector2(-6f, 0f);

                var d = UIThemeConfig.CreateText(card.transform, "Desc", m.description.Get(), UITypography.Body, UITheme.TextSecondary);
                UITypography.ApplyAutoSize(d, UITypography.Body, UITypography.Caption);
                d.rectTransform.anchorMin = new Vector2(0f, 0.08f);
                d.rectTransform.anchorMax = new Vector2(0.70f, 0.52f);
                d.rectTransform.offsetMin = new Vector2(16f, 0f);
                d.rectTransform.offsetMax = new Vector2(-6f, 0f);

                var btn = UIThemeConfig.CreateButton(card.transform, "UpBtn", string.Empty, UITheme.BtnDisabledBg, UITheme.TextMuted, UITypography.Body, UITheme.BtnDisabledBorder);
                UITypography.ApplyAutoSize(btn.label, UITypography.Body, UITypography.Caption);
                PlaceRowActionButton(btn.button.GetComponent<RectTransform>());

                MetaUpgradeData capturedMeta = m;
                btn.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    var activeRun = RunSessionController.Instance;
                    if (activeRun == null || activeRun.HangarUpgrades == null || capturedMeta == null) return;

                    bool isTvNow = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;
                    int curLvl = activeRun.HangarUpgrades.GetUpgradeLevel(capturedMeta.upgradeId);
                    bool curMax = curLvl >= capturedMeta.maxLevel;
                    int curCost = capturedMeta.GetCostForLevel(curLvl);
                    bool curCanBuy = !curMax && activeRun.HangarUpgrades.ScrapBalance >= curCost;
                    if (!curMax && !curCanBuy && !isTvNow)
                    {
                        OpenShopSection(ShopFocusSection.Scrap);
                        return;
                    }
                    if (activeRun.HangarUpgrades.TryPurchaseUpgrade(capturedMeta))
                    {
                        RefreshHeaderAndTabs();
                        RefreshWorkshopCardsInPlace();
                    }
                });

                var cardRef = new WorkshopUpgradeCardRef
                {
                    Data = m,
                    CardBorder = card.GetComponent<BeveledBorder>(),
                    TitleText = t,
                    DescText = d,
                    ActionBtn = btn.button,
                    BtnBg = btn.bg,
                    BtnBorder = btn.button.GetComponent<BeveledBorder>(),
                    BtnLabel = btn.label
                };
                _workshopCardRefs.Add(cardRef);
            }

            RefreshWorkshopCardsInPlace();
        }

        private void BuildShardSynthesisCard(RunSessionController run)
        {
            var card = CreateRowCard(104f, UITheme.BorderNeutral);

            var t = UIThemeConfig.CreateText(
                card.transform,
                "SynthTitle",
                string.Empty,
                UITypography.Subtitle,
                UITheme.TextPrimary,
                TextAlignmentOptions.Left,
                true,
                FontStyles.Bold);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            UITypography.ApplyAutoSize(t, UITypography.Subtitle, UITypography.Body);
            t.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            t.rectTransform.anchorMax = new Vector2(0.70f, 0.92f);
            t.rectTransform.offsetMin = new Vector2(16f, 0f);
            t.rectTransform.offsetMax = new Vector2(-6f, 0f);

            var d = UIThemeConfig.CreateText(card.transform, "SynthDesc", string.Empty, UITypography.Body, UITheme.TextSecondary, TextAlignmentOptions.Left);
            d.textWrappingMode = TextWrappingModes.NoWrap;
            d.overflowMode = TextOverflowModes.Ellipsis;
            UITypography.ApplyAutoSize(d, UITypography.Body, UITypography.Caption);
            d.rectTransform.anchorMin = new Vector2(0f, 0.10f);
            d.rectTransform.anchorMax = new Vector2(0.42f, 0.50f);
            d.rectTransform.offsetMin = new Vector2(16f, 0f);
            d.rectTransform.offsetMax = new Vector2(-4f, 0f);

            var dRight = UIThemeConfig.CreateText(card.transform, "SynthCostDesc", string.Empty, UITypography.Body, UITheme.TextSecondary, TextAlignmentOptions.Right);
            dRight.textWrappingMode = TextWrappingModes.NoWrap;
            dRight.overflowMode = TextOverflowModes.Ellipsis;
            UITypography.ApplyAutoSize(dRight, UITypography.Body, UITypography.Caption);
            dRight.rectTransform.anchorMin = new Vector2(0.42f, 0.10f);
            dRight.rectTransform.anchorMax = new Vector2(0.70f, 0.50f);
            dRight.rectTransform.offsetMin = new Vector2(4f, 0f);
            dRight.rectTransform.offsetMax = new Vector2(-8f, 0f);

            var btn = UIThemeConfig.CreateButton(
                card.transform,
                "SynthBtn",
                string.Empty,
                UITheme.BtnDisabledBg,
                UITheme.TextMuted,
                UITypography.Body,
                UITheme.BtnDisabledBorder);
            UITypography.ApplyAutoSize(btn.label, UITypography.Body, UITypography.Caption);
            PlaceRowActionButton(btn.button.GetComponent<RectTransform>());
            btn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                var activeRun = RunSessionController.Instance;
                if (activeRun == null || activeRun.HangarUpgrades == null) return;

                var upgrades = activeRun.HangarUpgrades;
                bool isTvNow = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;
                bool hasLimit = upgrades.GetShardSynthesisRemainingToday() > 0;
                int curCost = upgrades.GetCurrentShardSynthesisCost();
                bool canSynth = hasLimit && upgrades.ScrapBalance >= curCost;
                if (hasLimit && !canSynth && !isTvNow)
                {
                    OpenShopSection(ShopFocusSection.Scrap);
                    return;
                }
                if (upgrades.TrySynthesizeShards())
                {
                    EventBus.Publish(new ToastEvent
                    {
                        Message = LocalizationService.Format("toast_shard_synthesized", HangarUpgradeService.ShardSynthesisRewardAmount),
                        AccentColor = UITheme.AccentShardLight
                    });
                    RefreshHeaderAndTabs();
                    RefreshWorkshopCardsInPlace();
                }
            });

            _shardSynthCardRef = new ShardSynthesisCardRef
            {
                IsValid = true,
                CardBorder = card.GetComponent<BeveledBorder>(),
                TitleText = t,
                DescText = d,
                DescRightText = dRight,
                ActionBtn = btn.button,
                BtnBg = btn.bg,
                BtnBorder = btn.button.GetComponent<BeveledBorder>(),
                BtnLabel = btn.label
            };
        }

        private void RefreshWorkshopCardsInPlace()
        {
            var run = RunSessionController.Instance;
            if (run == null || run.HangarUpgrades == null || run.Catalog == null) return;
            if (_workshopCardRefs.Count == 0 && !_shardSynthCardRef.IsValid)
            {
                RebuildActiveTabContent(preserveWorkshopScroll: true);
                return;
            }

            var upgrades = run.HangarUpgrades;
            bool isTv = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;

            if (_shardSynthCardRef.IsValid)
            {
                int remaining = upgrades.GetShardSynthesisRemainingToday();
                int maxPerDay = HangarUpgradeService.MaxShardSynthesisPerDay;
                int cost = upgrades.GetCurrentShardSynthesisCost();
                int rewardShards = HangarUpgradeService.ShardSynthesisRewardAmount;
                bool hasLimit = remaining > 0;
                bool canSynthesize = hasLimit && upgrades.ScrapBalance >= cost;
                bool redirectShop = hasLimit && !canSynthesize && !isTv;
                string costWithCurrency = LocalizationService.Format("skill_tree_scrap_cost_short", cost);

                if (_shardSynthCardRef.CardBorder != null)
                {
                    _shardSynthCardRef.CardBorder.effectColor = canSynthesize ? UITheme.AccentShardBorder : UITheme.BorderNeutral;
                }
                if (_shardSynthCardRef.TitleText != null)
                {
                    string rewardTag = LocalizationService.Format("shard_synth_reward_tag", rewardShards);
                    UIThemeConfig.SetDualText(_shardSynthCardRef.TitleText, $"{LocalizationService.T("shard_synth_title")}  <color=#C2AEFF>[{rewardTag}]</color>");
                }
                if (_shardSynthCardRef.DescText != null)
                {
                    if (hasLimit)
                    {
                        string fullDesc = LocalizationService.Format("shard_synth_desc", remaining, maxPerDay, cost);
                        int splitIdx = fullDesc.IndexOf("  /  ", System.StringComparison.Ordinal);
                        if (splitIdx >= 0 && _shardSynthCardRef.DescRightText != null)
                        {
                            _shardSynthCardRef.DescText.rectTransform.anchorMax = new Vector2(0.42f, 0.50f);
                            UIThemeConfig.SetDualText(_shardSynthCardRef.DescText, fullDesc.Substring(0, splitIdx));
                            _shardSynthCardRef.DescRightText.gameObject.SetActive(true);
                            UIThemeConfig.SetDualText(_shardSynthCardRef.DescRightText, fullDesc.Substring(splitIdx + 5));
                        }
                        else
                        {
                            _shardSynthCardRef.DescText.rectTransform.anchorMax = new Vector2(0.70f, 0.50f);
                            UIThemeConfig.SetDualText(_shardSynthCardRef.DescText, fullDesc);
                            if (_shardSynthCardRef.DescRightText != null) _shardSynthCardRef.DescRightText.gameObject.SetActive(false);
                        }
                    }
                    else
                    {
                        _shardSynthCardRef.DescText.rectTransform.anchorMax = new Vector2(0.70f, 0.50f);
                        UIThemeConfig.SetDualText(_shardSynthCardRef.DescText, LocalizationService.Format("shard_synth_limit_desc", 0, maxPerDay));
                        if (_shardSynthCardRef.DescRightText != null) _shardSynthCardRef.DescRightText.gameObject.SetActive(false);
                    }
                }
                if (_shardSynthCardRef.BtnLabel != null)
                {
                    string btnText = !hasLimit
                        ? LocalizationService.T("shard_synth_limit_btn")
                        : (redirectShop ? LocalizationService.Format("workshop_short_to_shop", costWithCurrency) : $"{LocalizationService.T("shard_synth_btn")}\n{costWithCurrency}");
                    UIThemeConfig.SetDualText(_shardSynthCardRef.BtnLabel, btnText);
                    _shardSynthCardRef.BtnLabel.color = canSynthesize ? UITheme.TextOnAccent : (redirectShop ? UITheme.AccentAmberSoft : UITheme.TextMuted);
                }
                if (_shardSynthCardRef.BtnBg != null)
                {
                    _shardSynthCardRef.BtnBg.color = canSynthesize ? UITheme.AccentShard : (redirectShop ? UITheme.AccentAmberBg : UITheme.BtnDisabledBg);
                }
                if (_shardSynthCardRef.BtnBorder != null && _shardSynthCardRef.BtnBorder.BorderImage != null)
                {
                    _shardSynthCardRef.BtnBorder.effectColor = canSynthesize ? UITheme.AccentShardBorder : (redirectShop ? UITheme.AccentAmberBorder : UITheme.BtnDisabledBorder);
                }
                if (_shardSynthCardRef.ActionBtn != null)
                {
                    _shardSynthCardRef.ActionBtn.interactable = canSynthesize || redirectShop;
                }
            }

            for (int i = 0; i < _workshopCardRefs.Count; i++)
            {
                WorkshopUpgradeCardRef r = _workshopCardRefs[i];
                MetaUpgradeData m = r.Data;
                if (m == null) continue;

                int lvl = upgrades.GetUpgradeLevel(m.upgradeId);
                bool isMax = lvl >= m.maxLevel;
                int cost = m.GetCostForLevel(lvl);
                bool canBuy = !isMax && upgrades.ScrapBalance >= cost;
                bool redirectShop = !isMax && !canBuy && !isTv;

                if (r.CardBorder != null)
                {
                    r.CardBorder.effectColor = canBuy ? UITheme.AccentEmeraldBorder : UITheme.BorderNeutral;
                }
                if (r.TitleText != null)
                {
                    UIThemeConfig.SetDualText(r.TitleText, $"{m.title.Get()}  <color=#54C6F7>[{lvl}/{m.maxLevel}]</color>");
                }
                if (r.DescText != null)
                {
                    UIThemeConfig.SetDualText(r.DescText, m.description.Get());
                }
                if (r.BtnLabel != null)
                {
                    string btnText = isMax
                        ? LocalizationService.T("max_level")
                        : (redirectShop ? LocalizationService.Format("workshop_short_to_shop", cost) : $"{LocalizationService.T("upgrade_btn")}\n{cost}");
                    UIThemeConfig.SetDualText(r.BtnLabel, btnText);
                    r.BtnLabel.color = canBuy
                        ? UITheme.TextOnAccent
                        : (redirectShop ? UITheme.AccentAmberSoft : UITheme.TextMuted);
                }
                if (r.BtnBg != null)
                {
                    r.BtnBg.color = canBuy
                        ? UITheme.AccentEmerald
                        : (redirectShop ? UITheme.AccentAmberBg : UITheme.BtnDisabledBg);
                }
                if (r.BtnBorder != null)
                {
                    r.BtnBorder.effectColor = canBuy
                        ? UITheme.AccentEmeraldBorder
                        : (redirectShop ? UITheme.AccentAmberBorder : UITheme.BtnDisabledBorder);
                }
                if (r.ActionBtn != null)
                {
                    r.ActionBtn.interactable = canBuy || redirectShop;
                }
            }
        }

        private void BuildSkinsTab(RunSessionController run)
        {
            var skins = run.Skins.GetVisibleSkins();
            if (skins == null) return;
            var shop = run.YandexShop;
            bool isTv = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;

            for (int i = 0; i < skins.Count; i++)
            {
                TankSkinData sk = skins[i];
                if (sk == null) continue;
                bool owned = run.Skins.IsSkinOwned(sk);
                bool equipped = run.Skins.ActiveSkin == sk;
                bool isPreviewing = run.Skins.IsPreviewActive && run.Skins.PreviewSkin == sk;
                bool isIapUnowned = !owned && sk.unlockType == SkinUnlockType.YanIAP;

                // п. 1.6.3.4: на ТВ платные скины за Яны не показываются как покупаемые
                if (isIapUnowned && isTv) continue;

                Color borderColor = isPreviewing
                    ? UITheme.AccentCyanBorder
                    : (equipped ? UITheme.AccentEmeraldBorder : UITheme.BorderNeutral);

                var card = CreateRowCard(100f, borderColor);
                if (isPreviewing || equipped)
                {
                    card.color = UITheme.BgCardSelected;
                }

                // Клик по любой карточке скина (включая некупленный) сразу включает предпросмотр на 3D-подиуме
                card.raycastTarget = true;
                var rowBtn = card.gameObject.AddComponent<UnityEngine.UI.Button>();
                rowBtn.targetGraphic = card;
                var rowColors = rowBtn.colors;
                rowColors.normalColor = Color.white;
                rowColors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
                rowColors.pressedColor = new Color(0.92f, 0.94f, 0.98f, 1f);
                rowColors.selectedColor = Color.white;
                rowBtn.colors = rowColors;
                rowBtn.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    if (equipped && !sk.isCustomColor)
                    {
                        run.Skins.ClearPreview();
                    }
                    else
                    {
                        Color? customPreview = sk.isCustomColor ? (Color?)run.Skins.DisplayedCustomColor : null;
                        run.Skins.SetPreviewSkin(sk.skinId, customPreview);
                    }
                });

                Color swatchColor = sk.isCustomColor
                    ? (isPreviewing ? run.Skins.DisplayedCustomColor : run.Skins.CustomColor)
                    : sk.GetEffectiveBaseTint(run.Skins.CustomColor, false);
                var swatch = UIThemeConfig.CreatePanel(card.transform, "Swatch", swatchColor, isIapUnowned ? UITheme.AccentAmberBorder : sk.secondaryAccentColor, false);
                if (sk.isCustomColor) _activeCustomSkinRowSwatch = swatch;
                var sRt = swatch.rectTransform;
                sRt.anchorMin = new Vector2(0f, 0.5f);
                sRt.anchorMax = new Vector2(0f, 0.5f);
                sRt.pivot = new Vector2(0f, 0.5f);
                sRt.anchoredPosition = new Vector2(14f, 0f);
                sRt.sizeDelta = new Vector2(56f, 56f);

                string titleText = sk.title.Get();
                if (isIapUnowned)
                {
                    titleText += $"  <color=#FFD24A>[{LocalizationService.T("shop_premium_badge")}]</color>";
                }

                var t = UIThemeConfig.CreateText(card.transform, "Title", titleText, UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                UITypography.ApplyAutoSize(t, UITypography.Subtitle, UITypography.Body);
                t.rectTransform.anchorMin = new Vector2(0f, 0.52f);
                t.rectTransform.anchorMax = new Vector2(0.71f, 0.94f);
                t.rectTransform.offsetMin = new Vector2(86f, 0f);
                t.rectTransform.offsetMax = Vector2.zero;

                var d = UIThemeConfig.CreateText(card.transform, "Desc", sk.description.Get(), UITypography.Body, UIThemeConfig.TextSecondary);
                UITypography.ApplyAutoSize(d, UITypography.Body, UITypography.Caption);
                d.rectTransform.anchorMin = new Vector2(0f, 0.08f);
                d.rectTransform.anchorMax = new Vector2(0.71f, 0.52f);
                d.rectTransform.offsetMin = new Vector2(86f, 0f);
                d.rectTransform.offsetMax = Vector2.zero;

                bool canBuyScrap = !owned && sk.unlockType == SkinUnlockType.Currency && run.HangarUpgrades.ScrapBalance >= sk.scrapCost;
                bool isDailyReward = !owned && sk.unlockType == SkinUnlockType.DailyReward;
                bool purchaseBusy = shop != null && shop.IsPurchaseInProgress;
                ShopItemViewModel iapItem = default;
                bool hasIapItem = isIapUnowned && shop != null && shop.TryGetShopItemForSkin(sk, out iapItem);

                string caption;
                Color btnBg;
                Color btnFg;
                Color? btnOutline = null;
                bool btnInteractable = false;

                if (equipped)
                {
                    caption = LocalizationService.T("equipped_skin");
                    btnBg = UITheme.AccentEmeraldBg;
                    btnFg = UITheme.AccentEmeraldLight;
                    btnOutline = UITheme.AccentEmeraldBorder;
                }
                else if (owned)
                {
                    caption = LocalizationService.T("equip_skin");
                    btnBg = UITheme.AccentCyan;
                    btnFg = UITheme.TextOnAccent;
                    btnInteractable = true;
                }
                else if (isDailyReward)
                {
                    caption = LocalizationService.T("skin_daily_reward_day2");
                    btnBg = UITheme.NavBtnBg;
                    btnFg = UITheme.AccentAmberSoft;
                    btnOutline = UITheme.AccentAmberBorder;
                    btnInteractable = true;
                }
                else if (sk.unlockType == SkinUnlockType.Currency)
                {
                    caption = $"{LocalizationService.T("buy_btn")}\n{sk.scrapCost}";
                    btnBg = canBuyScrap ? UITheme.AccentEmerald : UITheme.BtnDisabledBg;
                    btnFg = canBuyScrap ? UITheme.TextOnAccent : UITheme.TextMuted;
                    btnOutline = canBuyScrap ? (Color?)UITheme.AccentEmeraldBorder : UITheme.BtnDisabledBorder;
                    btnInteractable = canBuyScrap;
                }
                else if (isIapUnowned)
                {
                    if (purchaseBusy)
                    {
                        caption = LocalizationService.T("shop_waiting_short");
                        btnBg = UITheme.BtnDisabledBg;
                        btnFg = UITheme.TextMuted;
                        btnOutline = UITheme.BtnDisabledBorder;
                        btnInteractable = false;
                    }
                    else if (hasIapItem)
                    {
                        caption = $"{LocalizationService.T("go_to_shop_btn")}\n{YandexShopService.FormatPriceLabel(in iapItem)}";
                        btnBg = UITheme.AccentAmber;
                        btnFg = UITheme.TextOnLight;
                        btnOutline = UITheme.AccentAmberBorder;
                        btnInteractable = true;
                    }
                    else
                    {
                        caption = LocalizationService.T("go_to_shop_btn");
                        btnBg = UITheme.AccentAmberBg;
                        btnFg = UITheme.AccentAmberSoft;
                        btnOutline = UITheme.AccentAmberBorder;
                        btnInteractable = true;
                    }
                }
                else
                {
                    caption = LocalizationService.T("locked_short");
                    btnBg = UITheme.BtnDisabledBg;
                    btnFg = UITheme.TextMuted;
                    btnOutline = UITheme.BtnDisabledBorder;
                }

                var btn = UIThemeConfig.CreateButton(card.transform, "SkinAction", caption, btnBg, btnFg, isDailyReward ? UITypography.Caption : UITypography.Body, btnOutline);
                if (!isDailyReward) UITypography.ApplyAutoSize(btn.label, UITypography.Body, UITypography.Caption);
                PlaceRowActionButton(btn.button.GetComponent<RectTransform>());
                btn.button.interactable = btnInteractable;

                if (isIapUnowned && !purchaseBusy && hasIapItem && iapItem.CurrencySprite != null)
                {
                    var curImg = UIThemeConfig.CreateIconImage(btn.button.transform, "YanIcon", iapItem.CurrencySprite, Color.white, new Vector2(24f, 24f));
                    curImg.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                    curImg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                    curImg.rectTransform.pivot = new Vector2(1f, 0.5f);
                    curImg.rectTransform.anchoredPosition = new Vector2(-8f, 2f);
                    btn.label.rectTransform.offsetMax = new Vector2(-36f, -4f);
                }

                btn.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    if (owned)
                    {
                        run.Skins.EquipSkin(sk);
                    }
                    else if (sk.unlockType == SkinUnlockType.DailyReward)
                    {
                        OpenDailyRewardsModal();
                        return;
                    }
                    else if (sk.unlockType == SkinUnlockType.Currency)
                    {
                        run.Skins.TryBuySkinWithScrap(sk);
                    }
                    else if (sk.unlockType == SkinUnlockType.YanIAP)
                    {
                        ShopFocusSection targetSection = hasIapItem ? iapItem.Section : ShopFocusSection.Skins;
                        _suppressSkinListRebuild = true;
                        run.Skins.SetPreviewSkin(sk.skinId);
                        _suppressSkinListRebuild = false;
                        OpenShopSection(targetSection);
                        if (!hasIapItem && shop != null)
                        {
                            shop.RetryLoadCatalog();
                        }
                        return;
                    }
                    RebuildActiveTabContent();
                });
            }
        }

        private void BuildShopTab(RunSessionController run)
        {
            var shop = run.YandexShop;
            if (shop == null || !shop.IsShopAvailable || shop.VisibleItems.Count == 0)
            {
                var empty = CreateRowCard(104f, UIThemeConfig.BorderSubtle);
                var msg = UIThemeConfig.CreateText(empty.transform, "Empty", LocalizationService.T("shop_unavailable"), UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left);
                UITypography.ApplyAutoSize(msg, UITypography.Body, UITypography.Caption);
                msg.rectTransform.anchorMin = new Vector2(0f, 0f);
                msg.rectTransform.anchorMax = new Vector2(0.71f, 1f);
                msg.rectTransform.offsetMin = new Vector2(16f, 8f);
                msg.rectTransform.offsetMax = new Vector2(-6f, -8f);

                var retryBtn = UIThemeConfig.CreateButton(empty.transform, "RetryShopBtn", LocalizationService.T("shop_retry_btn"), UITheme.AccentCyan, UITheme.TextOnAccent, UITypography.Body);
                UITypography.ApplyAutoSize(retryBtn.label, UITypography.Body, UITypography.Caption);
                PlaceRowActionButton(retryBtn.button.GetComponent<RectTransform>());
                retryBtn.button.interactable = shop != null && !shop.IsPurchaseInProgress;
                retryBtn.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    shop?.RetryLoadCatalog();
                });
                return;
            }

            if (shop.IsPurchaseInProgress)
            {
                var waitCard = CreateRowCard(48f, UITheme.AccentCyanBorder);
                waitCard.color = UITheme.AccentCyanBg;
                var waitTxt = UIThemeConfig.CreateText(waitCard.transform, "WaitStatus", LocalizationService.T("shop_waiting_payment"), UITypography.Body, UITheme.AccentCyanLight, TextAlignmentOptions.Center, true, FontStyles.Bold);
                UIThemeConfig.StretchFull(waitTxt.rectTransform, 14f, 4f, 14f, 4f);
            }

#if UNITY_EDITOR
            if (shop.HasEditorFallbackItems)
            {
                var hintRt = UIThemeConfig.CreateRect(_contentParent, "EditorHint");
                hintRt.sizeDelta = new Vector2(hintRt.sizeDelta.x, 26f);
                var hintLe = hintRt.gameObject.AddComponent<LayoutElement>();
                hintLe.preferredHeight = 26f;
                hintLe.minHeight = 26f;
                _spawnedRows.Add(hintRt.gameObject);
                var hintTxt = UIThemeConfig.CreateText(hintRt, "EditorHintTxt", LocalizationService.T("shop_editor_mock_hint"), UITypography.Caption, UITheme.TextMuted, TextAlignmentOptions.Left, false);
                hintTxt.textWrappingMode = TextWrappingModes.NoWrap;
                hintTxt.overflowMode = TextOverflowModes.Ellipsis;
                UIThemeConfig.StretchFull(hintTxt.rectTransform, 6f, 0f, 6f, 0f);
            }
#endif

            bool purchaseBusy = shop.IsPurchaseInProgress;
            bool isMobile = IsMobilePlatform();

            // 1. Секция «Выгодные наборы»: no_ads_pack, starter_pack, commander_pass, bundle_commander
            bool hasFeatured = HasAnyShopItemsInSection(shop, ShopFocusSection.Featured);
            if (hasFeatured)
            {
                _shopSectionHeaderRts[(int)ShopFocusSection.Featured] = BuildShopSectionHeader(
                    LocalizationService.T("shop_section_featured"),
                    UITheme.AccentAmberSoft,
                    isMobile);

                BuildShopItemIfPresent(run, shop, YandexShopService.NoAdsPackId, purchaseBusy, isMobile);
                BuildShopItemIfPresent(run, shop, YandexShopService.StarterPackId, purchaseBusy, isMobile);
                BuildShopItemIfPresent(run, shop, YandexShopService.CommanderPassId, purchaseBusy, isMobile);
                BuildShopItemIfPresent(run, shop, YandexShopService.CommanderBundleId, purchaseBusy, isMobile);

                for (int i = 0; i < shop.VisibleItems.Count; i++)
                {
                    ShopItemViewModel item = shop.VisibleItems[i];
                    if (item.Section != ShopFocusSection.Featured) continue;
                    string id = YandexShopService.GetItemProductId(in item);
                    if (id == YandexShopService.NoAdsPackId || id == YandexShopService.StarterPackId || id == YandexShopService.CommanderPassId || id == YandexShopService.CommanderBundleId) continue;
                    BuildShopProductCard(run, shop, in item, purchaseBusy, isMobile);
                }
            }

            // 2. Секция «Пакеты осколков»
            if (HasAnyShopItemsInSection(shop, ShopFocusSection.Shards))
            {
                _shopSectionHeaderRts[(int)ShopFocusSection.Shards] = BuildShopSectionHeader(
                    LocalizationService.T("shop_section_shards"),
                    UITheme.AccentShardLight,
                    isMobile);

                var unlocks = run.FeatureUnlocks;
                bool dronesUnlocked = unlocks != null && unlocks.IsUnlocked(GameFeatureId.Drones);
                bool skillTreeUnlocked = unlocks != null && unlocks.IsUnlocked(GameFeatureId.SkillTree);
                if (!dronesUnlocked && !skillTreeUnlocked)
                {
                    var lockHintCard = CreateRowCard(isMobile ? 48f : 40f, UITheme.BorderNeutral);
                    var lockHintTxt = UIThemeConfig.CreateText(lockHintCard.transform, "ShardUnlockHint", LocalizationService.T("shop_shards_locked_hint"), UITypography.Caption, UITheme.TextSecondary, TextAlignmentOptions.Left);
                    UIThemeConfig.StretchFull(lockHintTxt.rectTransform, 14f, 4f, 14f, 4f);
                }

                for (int i = 0; i < shop.VisibleItems.Count; i++)
                {
                    ShopItemViewModel item = shop.VisibleItems[i];
                    if (item.Section != ShopFocusSection.Shards) continue;
                    BuildShopProductCard(run, shop, in item, purchaseBusy, isMobile);
                }
            }

            // 3. Секция «Скины и бустеры»
            if (HasAnyShopItemsInSection(shop, ShopFocusSection.Skins))
            {
                _shopSectionHeaderRts[(int)ShopFocusSection.Skins] = BuildShopSectionHeader(
                    LocalizationService.T("shop_section_skins_boosters"),
                    UITheme.AccentCyanLight,
                    isMobile);

                for (int i = 0; i < shop.VisibleItems.Count; i++)
                {
                    ShopItemViewModel item = shop.VisibleItems[i];
                    if (item.Section != ShopFocusSection.Skins) continue;
                    BuildShopProductCard(run, shop, in item, purchaseBusy, isMobile);
                }
            }

            // 4. Секция «Пакеты лома»
            if (HasAnyShopItemsInSection(shop, ShopFocusSection.Scrap))
            {
                _shopSectionHeaderRts[(int)ShopFocusSection.Scrap] = BuildShopSectionHeader(
                    LocalizationService.T("shop_section_scrap"),
                    UITheme.AccentAmberSoft,
                    isMobile);

                for (int i = 0; i < shop.VisibleItems.Count; i++)
                {
                    ShopItemViewModel item = shop.VisibleItems[i];
                    if (item.Section != ShopFocusSection.Scrap) continue;
                    BuildShopProductCard(run, shop, in item, purchaseBusy, isMobile);
                }
            }
        }

        private static bool HasAnyShopItemsInSection(YandexShopService shop, ShopFocusSection section)
        {
            for (int i = 0; i < shop.VisibleItems.Count; i++)
            {
                if (shop.VisibleItems[i].Section == section) return true;
            }
            return false;
        }

        private void BuildShopItemIfPresent(RunSessionController run, YandexShopService shop, string productId, bool purchaseBusy, bool isMobile)
        {
            if (shop.TryGetShopItem(productId, out ShopItemViewModel item))
            {
                BuildShopProductCard(run, shop, in item, purchaseBusy, isMobile);
            }
        }

        private RectTransform BuildShopSectionHeader(string label, Color accent, bool isMobile)
        {
            RectTransform headerRt = UITheme.CreateSectionDivider(_contentParent, "ShopSectionDivider", label, accent, isMobile);
            _spawnedRows.Add(headerRt.gameObject);
            return headerRt;
        }

        private void BuildShopProductCard(RunSessionController run, YandexShopService shop, in ShopItemViewModel item, bool purchaseBusy, bool isMobile)
        {
            bool isShardPack = item.IsShardPack;
            TankSkinData linkedSkin = null;
            string prodId = YandexShopService.GetItemProductId(in item);

            if (!isShardPack && item.Product != null)
            {
                linkedSkin = item.Product.unlockSkin;
                if (linkedSkin == null && shop.TryGetSkinIdForProduct(prodId, out string mappedSkinId))
                {
                    linkedSkin = run.Catalog.FindSkinExact(mappedSkinId);
                }
            }

            bool isSkinProduct = linkedSkin != null;
            bool isCommanderBundle = string.Equals(prodId, YandexShopService.CommanderBundleId, System.StringComparison.Ordinal) ||
                                     (item.Product != null && item.Product.category == ShopProductCategory.StarterBundle && !item.IsStarterPack);
            bool isFeaturedOffer = item.IsSpecialOffer || isCommanderBundle;
            bool isSkinEquipped = isSkinProduct && run.Skins != null && run.Skins.ActiveSkin == linkedSkin;
            bool isSkinPreviewing = isSkinProduct && run.Skins != null && run.Skins.IsPreviewActive && run.Skins.PreviewSkin == linkedSkin;
            bool isPremiumUnownedSkin = isSkinProduct && !item.IsOwnedPermanent && !isCommanderBundle;
            bool isBestValueShardPack = isShardPack && item.BonusPercent >= 40;

            Color stripAccent = item.IsOwnedPermanent
                ? UITheme.BorderNeutral
                : (item.IsNoAdsPack
                    ? UITheme.AccentEmerald
                    : (isFeaturedOffer
                        ? UITheme.AccentAmber
                        : (isShardPack ? UITheme.AccentShard : (isPremiumUnownedSkin ? UITheme.AccentAmber : UITheme.AccentCyan))));
            Color cardBorder = isSkinPreviewing ? UITheme.AccentCyanBorder : UITheme.BorderNeutral;

            float cardHeight = isFeaturedOffer
                ? (isMobile ? 132f : 118f)
                : (isShardPack ? (isMobile ? 106f : 94f) : (isMobile ? 114f : 102f));
            var card = CreateRowCard(cardHeight, cardBorder);
            card.color = isSkinPreviewing ? UITheme.BgCardSelected : UITheme.BgCard;
            UIThemeConfig.CreateRarityStrip(card.transform, stripAccent, 4f, 4f);

            // Предпросмотр 3D-скина на подиуме прямо из вкладки магазина
            if (isSkinProduct)
            {
                card.raycastTarget = true;
                var rowBtn = card.gameObject.AddComponent<UnityEngine.UI.Button>();
                rowBtn.targetGraphic = card;
                var rowColors = rowBtn.colors;
                rowColors.normalColor = Color.white;
                rowColors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
                rowColors.pressedColor = new Color(0.92f, 0.94f, 0.98f, 1f);
                rowColors.selectedColor = Color.white;
                rowBtn.colors = rowColors;
                rowBtn.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    if (isSkinEquipped && !linkedSkin.isCustomColor)
                    {
                        run.Skins.ClearPreview();
                    }
                    else
                    {
                        run.Skins.SetPreviewSkin(linkedSkin.skinId);
                    }
                });
            }

            string title = YandexShopService.GetLocalizedTitle(in item);
            string badgeText = string.Empty;
            Color badgeBg = UITheme.AccentAmberBg;
            Color badgeBorder = UITheme.AccentAmberBorder;
            Color badgeFg = UITheme.AccentAmberSoft;
            if (!string.IsNullOrEmpty(item.BadgeLocKey))
            {
                badgeText = LocalizationService.T(item.BadgeLocKey);
            }
            else if (isPremiumUnownedSkin)
            {
                badgeText = LocalizationService.T("shop_premium_badge");
            }
            else if (isShardPack && item.BonusPercent > 0)
            {
                badgeText = LocalizationService.Format("shop_bonus_badge", item.BonusPercent);
                badgeBg = isBestValueShardPack ? UITheme.AccentEmeraldBg : UITheme.AccentShardBg;
                badgeBorder = isBestValueShardPack ? UITheme.AccentEmeraldBorder : UITheme.AccentShardBorder;
                badgeFg = isBestValueShardPack ? UITheme.AccentEmeraldLight : UITheme.AccentShardLight;
            }
            string desc = YandexShopService.GetLocalizedDescription(in item);

            float textLeft = 18f;
            if (isFeaturedOffer)
            {
                Color iconBg = item.IsNoAdsPack ? UITheme.AccentEmeraldBg : UITheme.AccentAmberBg;
                Color iconBorder = item.IsNoAdsPack ? UITheme.AccentEmeraldBorder : UITheme.AccentAmberBorder;
                Color iconFg = item.IsNoAdsPack ? UITheme.AccentEmeraldLight : UITheme.AccentAmberSoft;
                string iconCaption = item.IsNoAdsPack
                    ? "NO\nAD"
                    : (item.IsCommanderPass ? "PASS" : (isCommanderBundle ? "PACK" : "x2"));

                var badgeBox = UIThemeConfig.CreatePanel(card.transform, "SpecialOfferIcon", iconBg, iconBorder, false);
                var bRt = badgeBox.rectTransform;
                bRt.anchorMin = new Vector2(0f, 0.5f);
                bRt.anchorMax = new Vector2(0f, 0.5f);
                bRt.pivot = new Vector2(0f, 0.5f);
                bRt.anchoredPosition = new Vector2(16f, 0f);
                bRt.sizeDelta = new Vector2(54f, 54f);
                var bLbl = UIThemeConfig.CreateText(
                    bRt,
                    "IconText",
                    iconCaption,
                    UITypography.Caption,
                    iconFg,
                    TextAlignmentOptions.Center,
                    true,
                    FontStyles.Bold);
                bLbl.textWrappingMode = item.IsNoAdsPack ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                UIThemeConfig.StretchFull(bLbl.rectTransform, 2f, 2f, 2f, 2f);
                textLeft = 84f;
            }
            else if (isSkinProduct)
            {
                Color swatchColor = linkedSkin.GetEffectiveBaseTint(run.Skins.CustomColor, false);
                var swatch = UIThemeConfig.CreatePanel(card.transform, "Swatch", swatchColor, UITheme.BorderStrong, false);
                var sRt = swatch.rectTransform;
                sRt.anchorMin = new Vector2(0f, 0.5f);
                sRt.anchorMax = new Vector2(0f, 0.5f);
                sRt.pivot = new Vector2(0f, 0.5f);
                sRt.anchoredPosition = new Vector2(16f, 0f);
                sRt.sizeDelta = new Vector2(54f, 54f);
                textLeft = 84f;
            }
            else if (isShardPack)
            {
                var iconWrap = new GameObject("ShardIcon", typeof(RectTransform));
                iconWrap.transform.SetParent(card.transform, false);
                var iwRt = iconWrap.GetComponent<RectTransform>();
                iwRt.anchorMin = new Vector2(0f, 0.5f);
                iwRt.anchorMax = new Vector2(0f, 0.5f);
                iwRt.pivot = new Vector2(0f, 0.5f);
                iwRt.anchoredPosition = new Vector2(16f, 0f);
                iwRt.sizeDelta = new Vector2(54f, 54f);

                var crystalBg = UIThemeConfig.CreatePanel(iconWrap.transform, "ShardBg", UITheme.AccentShardBg, UITheme.AccentShardBorder, false);
                UIThemeConfig.StretchFull(crystalBg.rectTransform, 0f, 0f, 0f, 0f);

                var crystal = UIThemeConfig.CreatePanel(iconWrap.transform, "Crystal", UITheme.AccentShard, UITheme.AccentShardLight, false);
                var cRt = crystal.rectTransform;
                cRt.anchorMin = new Vector2(0.5f, 0.5f);
                cRt.anchorMax = new Vector2(0.5f, 0.5f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.sizeDelta = new Vector2(24f, 24f);
                cRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
                textLeft = 84f;
            }

            // Выделенная строка заголовка: название (ellipsis) + отдельный компактный бейдж (не ломает перенос!)
            var titleRow = UIThemeConfig.CreateRect(card.transform, "TitleRow");
            titleRow.anchorMin = new Vector2(0f, 0.58f);
            titleRow.anchorMax = new Vector2(0.70f, 0.93f);
            titleRow.offsetMin = new Vector2(textLeft, 0f);
            titleRow.offsetMax = new Vector2(-6f, 0f);
            var thl = titleRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            thl.spacing = 8f;
            thl.childAlignment = TextAnchor.MiddleLeft;
            thl.childControlWidth = true;
            thl.childControlHeight = false;
            thl.childForceExpandWidth = false;
            thl.childForceExpandHeight = false;

            var t = UIThemeConfig.CreateText(titleRow, "Title", title, UITypography.Subtitle, UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            UITypography.ApplyAutoSize(t, UITypography.Subtitle, UITypography.Body);
            var tLe = t.gameObject.AddComponent<LayoutElement>();
            tLe.flexibleWidth = 1f;
            tLe.minWidth = 80f;
            t.rectTransform.sizeDelta = new Vector2(0f, 34f);

            if (!string.IsNullOrEmpty(badgeText))
            {
                var pill = UITheme.CreateStatusPill(titleRow, "TagPill", badgeText, badgeBg, badgeBorder, badgeFg, out TMP_Text pillLbl);
                pillLbl.overflowMode = TextOverflowModes.Ellipsis;
                float measuredW = pillLbl.GetPreferredValues(pillLbl.text, float.PositiveInfinity, 24f).x;
                float pillW = Mathf.Clamp(measuredW + 24f, 72f, 200f);
                pill.rectTransform.sizeDelta = new Vector2(pillW, 24f);
                var pillLe = pill.gameObject.AddComponent<LayoutElement>();
                pillLe.preferredWidth = pillW;
                pillLe.minWidth = pillW;
                pillLe.flexibleWidth = 0f;
            }

            var d = UIThemeConfig.CreateText(card.transform, "Desc", desc, UITypography.Body, UITheme.TextSecondary);
            d.maxVisibleLines = 3;
            d.overflowMode = TextOverflowModes.Ellipsis;
            UITypography.ApplyAutoSize(d, UITypography.Body, UITypography.Caption);
            d.rectTransform.anchorMin = new Vector2(0f, 0.08f);
            d.rectTransform.anchorMax = new Vector2(0.70f, 0.56f);
            d.rectTransform.offsetMin = new Vector2(textLeft, 0f);
            d.rectTransform.offsetMax = new Vector2(-6f, 0f);

            string btnLabel;
            Color btnBg;
            Color btnFg;
            Color? btnOutline = null;
            bool btnInteractable;
            bool showYanIcon = false;

            if (item.IsOwnedPermanent && isSkinProduct)
            {
                if (isSkinEquipped)
                {
                    btnLabel = LocalizationService.T("equipped_skin");
                    btnBg = UITheme.AccentEmeraldBg;
                    btnFg = UITheme.AccentEmeraldLight;
                    btnOutline = UITheme.AccentEmeraldBorder;
                    btnInteractable = false;
                }
                else
                {
                    btnLabel = LocalizationService.T("equip_skin");
                    btnBg = UITheme.AccentCyan;
                    btnFg = UITheme.TextOnAccent;
                    btnInteractable = true;
                }
            }
            else if (item.IsOwnedPermanent)
            {
                btnLabel = LocalizationService.T("purchased");
                btnBg = UITheme.BtnDisabledBg;
                btnFg = UITheme.TextMuted;
                btnOutline = UITheme.BtnDisabledBorder;
                btnInteractable = false;
            }
            else if (purchaseBusy)
            {
                btnLabel = LocalizationService.T("shop_waiting_short");
                btnBg = UITheme.BtnDisabledBg;
                btnFg = UITheme.TextMuted;
                btnOutline = UITheme.BtnDisabledBorder;
                btnInteractable = false;
            }
            else
            {
                // Все активные покупки за Яны — единый янтарный акцент
                btnLabel = YandexShopService.FormatPriceLabel(in item);
                btnBg = UITheme.AccentAmber;
                btnFg = UITheme.TextOnLight;
                btnOutline = UITheme.AccentAmberBorder;
                btnInteractable = true;
                showYanIcon = item.CurrencySprite != null;
            }

            var btn = UIThemeConfig.CreateButton(card.transform, "BuyBtn", btnLabel, btnBg, btnFg, UITypography.Body, btnOutline);
            UITypography.ApplyAutoSize(btn.label, UITypography.Body, UITypography.Caption);
            PlaceRowActionButton(btn.button.GetComponent<RectTransform>());
            btn.button.interactable = btnInteractable;

            if (showYanIcon)
            {
                var curImg = UIThemeConfig.CreateIconImage(btn.button.transform, "YanIcon", item.CurrencySprite, Color.white, new Vector2(24f, 24f));
                curImg.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                curImg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                curImg.rectTransform.pivot = new Vector2(1f, 0.5f);
                curImg.rectTransform.anchoredPosition = new Vector2(-8f, 2f);
                btn.label.rectTransform.offsetMax = new Vector2(-36f, -4f);
            }

            bool captureEquip = item.IsOwnedPermanent && isSkinProduct && !isSkinEquipped;
            btn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                if (captureEquip)
                {
                    run.Skins?.EquipSkin(linkedSkin);
                    RebuildActiveTabContent();
                    return;
                }
                shop.Purchase(prodId);
            });
        }

        private void BuildLeaderboardTab()
        {
            _localLbTitleRefs.Clear();
            _lbRowVisualRefs.Clear();
            _lbFramePillRefs.Clear();

            var run = RunSessionController.Instance;
            var skins = run != null ? run.Skins : null;
            string rawLocalFrame = skins != null ? skins.SelectedLeaderboardFrameId : (YG2.saves != null ? YG2.saves.selectedLeaderboardFrameId : string.Empty);
            bool hasPassFrame = CommanderPassService.HasUnlockedPassFrameInSaves();
            string localFrameId = skins != null
                ? skins.GetEffectiveLeaderboardFrameId(rawLocalFrame, hasPassFrame)
                : (!string.IsNullOrEmpty(rawLocalFrame) ? rawLocalFrame : (hasPassFrame ? CommanderPassService.CommanderPassFrameId : string.Empty));

            var loadingCard = CreateRowCard(76f, UITheme.BorderNeutral);
            _lbStatusCardBg = loadingCard;
            _lbStatusCardBorder = loadingCard.GetComponent<BeveledBorder>();
            ApplyLeaderboardCardFrameVisual(loadingCard, _lbStatusCardBorder, localFrameId, skins, UITheme.AccentCyanBorder, false);

            var status = UIThemeConfig.CreateText(loadingCard.transform, "Status", LocalizationService.T("lb_loading"), UITypography.Body, UITheme.AccentCyanLight, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(status, UITypography.Body, UITypography.Caption);
            status.rectTransform.anchorMin = new Vector2(0f, 0f);
            status.rectTransform.anchorMax = new Vector2(0.64f, 1f);
            status.rectTransform.offsetMin = new Vector2(16f, 6f);
            status.rectTransform.offsetMax = new Vector2(-4f, -6f);

            string localTitleId = YG2.saves != null ? YG2.saves.equippedTitleId : string.Empty;
            var statusTitleRef = CreateLeaderboardTitleTag(loadingCard.transform, localTitleId, 160f, 30f);
            var stRt = statusTitleRef.PillObj.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.65f, 0.5f);
            stRt.anchorMax = new Vector2(0.98f, 0.5f);
            stRt.pivot = new Vector2(1f, 0.5f);
            stRt.anchoredPosition = Vector2.zero;
            stRt.sizeDelta = new Vector2(0f, 30f);
            _localLbTitleRefs.Add(statusTitleRef);

            bool isAuth = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsAuthorized;
            if (!isAuth)
            {
                var guestCard = CreateRowCard(72f, UITheme.AccentAmberBorder);
                var guestHint = UIThemeConfig.CreateText(guestCard.transform, "GuestHint", LocalizationService.T("lb_guest_hint"), UITypography.Caption, UITheme.TextSecondary, TextAlignmentOptions.Left);
                guestHint.rectTransform.anchorMin = new Vector2(0f, 0f);
                guestHint.rectTransform.anchorMax = new Vector2(0.71f, 1f);
                guestHint.rectTransform.offsetMin = new Vector2(16f, 6f);
                guestHint.rectTransform.offsetMax = new Vector2(-6f, -6f);

                var signBtn = UIThemeConfig.CreateButton(guestCard.transform, "LbAuthBtn", LocalizationService.T("login_btn"), UITheme.AccentCyan, UITheme.TextOnAccent, UITypography.Caption);
                PlaceRowActionButton(signBtn.button.GetComponent<RectTransform>());
                signBtn.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    GameBootstrapper.Instance?.Platform?.OpenAuthDialog();
                });
            }

            // Компактный блок ручного выбора цветной рамки лидерборда за открытые секретные скины
            BuildLeaderboardFrameSelectorCard(skins);

            // Компактная подсказка по клику на строку
            var hintCard = UIThemeConfig.CreateRect(_contentParent, "LbInspectHint");
            hintCard.sizeDelta = new Vector2(hintCard.sizeDelta.x, 26f);
            var hintLe = hintCard.gameObject.AddComponent<LayoutElement>();
            hintLe.preferredHeight = 26f;
            hintLe.minHeight = 26f;
            _spawnedRows.Add(hintCard.gameObject);
            var hintTxt = UIThemeConfig.CreateText(hintCard, "Text", LocalizationService.T("lb_tap_to_inspect"), UITypography.Caption, UITheme.TextMuted, TextAlignmentOptions.Left, false);
            hintTxt.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(hintTxt.rectTransform, 6f, 0f, 6f, 0f);

            GameBootstrapper.Instance?.Platform?.FetchLeaderboard(Game.Platform.LeaderboardExtraDataHelper.MainLeaderboardName, snap =>
            {
                if (this == null || _activeTab != HangarTab.Leaderboard || status == null) return;

                if (snap.HasCurrentPlayer)
                {
                    UIThemeConfig.SetDualText(status, LocalizationService.Format("lb_your_rank", snap.CurrentPlayer.Rank, snap.CurrentPlayer.Score));
                }
                else
                {
                    int best = YG2.saves != null ? YG2.saves.bestScore : 0;
                    UIThemeConfig.SetDualText(status, best > 0 ? LocalizationService.Format("lb_your_best", best) : LocalizationService.T("lb_empty"));
                }

                string liveLocalTitle = YG2.saves != null ? YG2.saves.equippedTitleId : string.Empty;
                string liveLocalFrame = skins != null ? skins.SelectedLeaderboardFrameId : (YG2.saves != null ? YG2.saves.selectedLeaderboardFrameId : string.Empty);
                if (_localLbTitleRefs.Count > 0) ApplyLeaderboardTitleTag(_localLbTitleRefs[0], liveLocalTitle);
                if (_lbStatusCardBg != null) ApplyLeaderboardCardFrameVisual(_lbStatusCardBg, _lbStatusCardBorder, liveLocalFrame, skins, UITheme.AccentCyanBorder, false);

                if (snap.TopPlayers == null || snap.TopPlayers.Length == 0)
                {
                    _lbPreviewPanel?.Hide();
                    return;
                }

                int autoSelectIdx = -1;
                for (int i = 0; i < snap.TopPlayers.Length; i++)
                {
                    var entry = snap.TopPlayers[i];
                    if (entry.IsCurrentPlayer)
                    {
                        entry.TitleId = liveLocalTitle;
                        entry.FrameId = liveLocalFrame;
                    }

                    string shownTitleId = entry.TitleId;
                    string shownFrameId = entry.FrameId;
                    Color baseOutline = i == 0
                        ? UITheme.AccentAmberBorder
                        : (entry.IsCurrentPlayer ? UITheme.AccentCyanBorder : UITheme.BorderNeutral);

                    var row = CreateRowCard(72f, baseOutline);
                    row.raycastTarget = true;
                    var rowBorder = row.GetComponent<BeveledBorder>();

                    if (!string.IsNullOrEmpty(_selectedLbUniqueId) && string.Equals(entry.UniqueId, _selectedLbUniqueId, System.StringComparison.Ordinal))
                    {
                        autoSelectIdx = i;
                    }

                    bool isSelected = i == _selectedLbRowIndex;
                    ApplyLeaderboardCardFrameVisual(row, rowBorder, shownFrameId, skins, baseOutline, isSelected);

                    var nameT = UIThemeConfig.CreateText(row.transform, "Name", $"#{entry.Rank}   {entry.PlayerName}", UITypography.Body, entry.IsCurrentPlayer ? UITheme.AccentCyanLight : UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                    nameT.textWrappingMode = TextWrappingModes.NoWrap;
                    UITypography.ApplyAutoSize(nameT, UITypography.Body, UITypography.Caption);
                    nameT.rectTransform.anchorMin = new Vector2(0f, 0.44f);
                    nameT.rectTransform.anchorMax = new Vector2(0.70f, 0.96f);
                    nameT.rectTransform.offsetMin = new Vector2(16f, 0f);
                    nameT.rectTransform.offsetMax = new Vector2(-4f, 0f);

                    var titleTag = CreateLeaderboardTitleTag(row.transform, shownTitleId, 176f, 26f);
                    var ttRt = titleTag.PillObj.GetComponent<RectTransform>();
                    ttRt.anchorMin = new Vector2(0f, 0.06f);
                    ttRt.anchorMax = new Vector2(0.48f, 0.44f);
                    ttRt.pivot = new Vector2(0f, 0.5f);
                    ttRt.offsetMin = new Vector2(16f, 1f);
                    ttRt.offsetMax = new Vector2(-6f, -1f);
                    if (entry.IsCurrentPlayer) _localLbTitleRefs.Add(titleTag);

                    if (entry.Build.HasBuild)
                    {
                        var v2Pill = UIThemeConfig.CreatePanel(row.transform, "BuildBadge", UITheme.AccentCyanBg, UITheme.AccentCyanBorder, false, true);
                        var bRt = v2Pill.rectTransform;
                        bRt.anchorMin = new Vector2(0.70f, 0.5f);
                        bRt.anchorMax = new Vector2(0.70f, 0.5f);
                        bRt.pivot = new Vector2(1f, 0.5f);
                        bRt.anchoredPosition = new Vector2(-4f, -10f);
                        bRt.sizeDelta = new Vector2(48f, 24f);
                        var bLbl = UIThemeConfig.CreateDigitsText(bRt, "Txt", LocalizationService.T("lb_v2_badge"), UITypography.Caption, UITheme.AccentCyanLight, TextAlignmentOptions.Center);
                        UIThemeConfig.StretchFull(bLbl.rectTransform);
                    }

                    var scoreT = UIThemeConfig.CreateDigitsText(row.transform, "Score", entry.Score.ToString(), UITypography.Body, UITheme.AccentAmberSoft, TextAlignmentOptions.Right);
                    scoreT.rectTransform.anchorMin = new Vector2(0.71f, 0f);
                    scoreT.rectTransform.anchorMax = new Vector2(1f, 1f);
                    scoreT.rectTransform.offsetMin = Vector2.zero;
                    scoreT.rectTransform.offsetMax = new Vector2(-16f, 0f);

                    var visualRef = new LbRowVisualRef
                    {
                        Entry = entry,
                        Bg = row,
                        Border = rowBorder,
                        NameText = nameT,
                        IsTopRank = i == 0,
                        RowIndex = i
                    };
                    _lbRowVisualRefs.Add(visualRef);

                    int capturedIdx = i;
                    var rowBtn = row.gameObject.AddComponent<UnityEngine.UI.Button>();
                    rowBtn.targetGraphic = row;
                    var rowColors = rowBtn.colors;
                    rowColors.normalColor = Color.white;
                    rowColors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
                    rowColors.pressedColor = new Color(0.92f, 0.94f, 0.98f, 1f);
                    rowColors.selectedColor = Color.white;
                    rowBtn.colors = rowColors;
                    rowBtn.onClick.AddListener(() =>
                    {
                        GameBootstrapper.Instance?.Audio?.PlayUiClick();
                        SelectLeaderboardRow(capturedIdx, openPreview: true);
                    });
                }

                if (_contentParent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentParent);

                // На широком десктоп-экране сразу показываем 3D-сборку выбранной (или #1) строки справа;
                // на узком/мобильном — не перекрываем список, пока игрок сам не нажмёт на строку.
                bool isPortraitNow = Screen.width < Screen.height;
                bool isMobileNow = IsMobilePlatform();
                bool autoOpenPreview = !isPortraitNow && !(isMobileNow && Screen.width < 1100);
                if (autoOpenPreview && _lbRowVisualRefs.Count > 0)
                {
                    int targetIdx = autoSelectIdx >= 0 ? autoSelectIdx : 0;
                    SelectLeaderboardRow(targetIdx, openPreview: true);
                }
            }, 10);
        }

        private void BuildLeaderboardFrameSelectorCard(Game.Cosmetics.SkinLoadoutService skins)
        {
            var card = CreateRowCard(98f, UITheme.BorderNeutral);

            var title = UIThemeConfig.CreateText(card.transform, "FrameSelectorTitle", LocalizationService.T("lb_frame_label"), UITypography.Caption, UITheme.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.rectTransform.anchorMin = new Vector2(0f, 0.62f);
            title.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            title.rectTransform.offsetMin = new Vector2(14f, 0f);
            title.rectTransform.offsetMax = new Vector2(-14f, 0f);

            var scrollGo = new GameObject("FramePillsScroll", typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(card.transform, false);
            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0.08f);
            sRt.anchorMax = new Vector2(1f, 0.60f);
            sRt.offsetMin = new Vector2(12f, 0f);
            sRt.offsetMax = new Vector2(-12f, 0f);

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            vpGo.transform.SetParent(scrollGo.transform, false);
            var vpImg = vpGo.GetComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.001f);
            vpImg.raycastTarget = true;
            var vpRt = vpGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpGo.transform, false);
            var cRt = contentGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 0f);
            cRt.anchorMax = new Vector2(0f, 1f);
            cRt.pivot = new Vector2(0f, 0.5f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;

            var hl = contentGo.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.padding = new RectOffset(2, 2, 2, 2);
            hl.childControlWidth = false;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;
            contentGo.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = cRt;
            sr.horizontal = true;
            sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.inertia = true;
            sr.decelerationRate = 0.135f;
            sr.scrollSensitivity = UIThemeConfig.DefaultScrollSensitivity;

            string activeFrameId = skins != null ? skins.SelectedLeaderboardFrameId : string.Empty;

            // Кнопка "Без рамки"
            CreateLeaderboardFramePill(cRt, string.Empty, LocalizationService.T("lb_frame_none"), UITheme.BorderStrong, string.IsNullOrEmpty(activeFrameId), skins, isLocked: false);

            int lockedSecretCount = 0;
            if (skins != null)
            {
                skins.GetAllSecretFrameSkins(_lbAllSecretFramesScratch);
                skins.GetUnlockedSecretFrameSkins(_lbSecretFramesScratch);
                lockedSecretCount = Mathf.Max(0, _lbAllSecretFramesScratch.Count - _lbSecretFramesScratch.Count);

                for (int i = 0; i < _lbSecretFramesScratch.Count; i++)
                {
                    TankSkinData skin = _lbSecretFramesScratch[i];
                    if (skin == null) continue;
                    Color accent = Game.Cosmetics.SkinLoadoutService.GetFrameAccentColor(skin);
                    bool selected = string.Equals(activeFrameId, skin.skinId, System.StringComparison.Ordinal);
                    CreateLeaderboardFramePill(cRt, skin.skinId, skin.title.Get(), accent, selected, skins, isLocked: false);
                }
            }

            if (lockedSecretCount > 0)
            {
                CreateLeaderboardFramePill(cRt, null, LocalizationService.T("lb_frame_secret_locked"), UITheme.BorderNeutral, false, skins, isLocked: true);
            }
        }

        private void CreateLeaderboardFramePill(
            Transform parent,
            string frameId,
            string caption,
            Color accentColor,
            bool isSelected,
            Game.Cosmetics.SkinLoadoutService skins,
            bool isLocked)
        {
            float pillWidth = isLocked ? 168f : Mathf.Clamp(72f + caption.Length * 9.5f, 118f, 200f);
            Color bgCol = isLocked
                ? UITheme.BtnDisabledBg
                : (isSelected ? Color.Lerp(UITheme.NavBtnBg, accentColor, 0.24f) : UITheme.NavBtnBg);
            Color borderCol = isLocked
                ? UITheme.BtnDisabledBorder
                : (isSelected ? accentColor : new Color(accentColor.r, accentColor.g, accentColor.b, 0.55f));

            var pill = UIThemeConfig.CreatePanel(parent, "FramePill_" + (isLocked ? "locked" : (string.IsNullOrEmpty(frameId) ? "none" : frameId)), bgCol, borderCol, !isLocked, true);
            var border = pill.GetComponent<BeveledBorder>();
            var le = pill.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = pillWidth;
            le.minWidth = pillWidth;

            float textLeft = 10f;
            if (isLocked && UIThemeConfig.Assets.LockIcon != null)
            {
                var lockImg = UIThemeConfig.CreateIconImage(pill.transform, "Lock", UIThemeConfig.Assets.LockIcon, UIThemeConfig.TextSecondary, new Vector2(16f, 16f));
                lockImg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                lockImg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                lockImg.rectTransform.pivot = new Vector2(0f, 0.5f);
                lockImg.rectTransform.anchoredPosition = new Vector2(8f, 0f);
                textLeft = 28f;
            }
            else if (!isLocked && !string.IsNullOrEmpty(frameId))
            {
                var swatch = UIThemeConfig.CreatePanel(pill.transform, "Swatch", accentColor, Color.white, false, true);
                var swRt = swatch.rectTransform;
                swRt.anchorMin = new Vector2(0f, 0.5f);
                swRt.anchorMax = new Vector2(0f, 0.5f);
                swRt.pivot = new Vector2(0f, 0.5f);
                swRt.anchoredPosition = new Vector2(8f, 0f);
                swRt.sizeDelta = new Vector2(14f, 14f);
                textLeft = 30f;
            }

            var lbl = UIThemeConfig.CreateText(pill.transform, "Label", caption, UITypography.Caption, isLocked ? UIThemeConfig.TextDisabled : (isSelected ? Color.white : UIThemeConfig.TextPrimary), TextAlignmentOptions.Center, true, FontStyles.Bold);
            lbl.textWrappingMode = TextWrappingModes.Normal;
            lbl.maxVisibleLines = 2;
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            lbl.rectTransform.offsetMin = new Vector2(textLeft, 3f);
            lbl.rectTransform.offsetMax = new Vector2(-8f, -3f);

            if (isLocked) return;

            _lbFramePillRefs.Add(new LbFramePillRef
            {
                FrameId = frameId ?? string.Empty,
                Bg = pill,
                Border = border,
                Label = lbl,
                AccentColor = accentColor
            });

            var btn = pill.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = pill;
            string capturedId = frameId ?? string.Empty;
            string capturedName = caption;
            Color capturedAccent = accentColor;
            btn.onClick.AddListener(() =>
            {
                if (skins == null) return;
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                if (skins.EquipLeaderboardFrame(capturedId, saveImmediately: true))
                {
                    string toastMsg = string.IsNullOrEmpty(capturedId)
                        ? LocalizationService.T("lb_frame_cleared_toast")
                        : LocalizationService.Format("lb_frame_equipped_toast", capturedName);
                    EventBus.Publish(new ToastEvent
                    {
                        Message = toastMsg,
                        AccentColor = string.IsNullOrEmpty(capturedId) ? UIThemeConfig.TacticalCyan : capturedAccent
                    });
                }
            });
        }

        private void SelectLeaderboardRow(int rowIndex, bool openPreview)
        {
            if (rowIndex < 0 || rowIndex >= _lbRowVisualRefs.Count) return;

            _selectedLbRowIndex = rowIndex;
            var selectedRef = _lbRowVisualRefs[rowIndex];
            _selectedLbUniqueId = selectedRef.Entry.UniqueId ?? string.Empty;

            var run = RunSessionController.Instance;
            var skins = run != null ? run.Skins : null;

            RefreshAllLeaderboardRowVisuals(skins);

            if (openPreview && _lbPreviewPanel != null && run != null)
            {
                _lbPreviewPanel.ShowEntry(in selectedRef.Entry, run.Catalog, skins, Screen.width < Screen.height, IsMobilePlatform());
            }
        }

        private void RefreshAllLeaderboardRowVisuals(Game.Cosmetics.SkinLoadoutService skins)
        {
            string liveLocalFrame = skins != null ? skins.SelectedLeaderboardFrameId : (YG2.saves != null ? YG2.saves.selectedLeaderboardFrameId : string.Empty);
            for (int i = 0; i < _lbRowVisualRefs.Count; i++)
            {
                var r = _lbRowVisualRefs[i];
                if (r.Entry.IsCurrentPlayer)
                {
                    r.Entry.FrameId = liveLocalFrame;
                    _lbRowVisualRefs[i] = r;
                }
                Color baseOutline = r.IsTopRank
                    ? UITheme.AccentAmberBorder
                    : (r.Entry.IsCurrentPlayer ? UITheme.AccentCyanBorder : UITheme.BorderNeutral);
                ApplyLeaderboardCardFrameVisual(r.Bg, r.Border, r.Entry.FrameId, skins, baseOutline, i == _selectedLbRowIndex);
            }
        }

        private static void ApplyLeaderboardCardFrameVisual(
            Image bg,
            BeveledBorder border,
            string frameId,
            Game.Cosmetics.SkinLoadoutService skins,
            Color fallbackOutline,
            bool isSelected)
        {
            if (bg == null) return;

            TankSkinData frameSkin = (skins != null && !string.IsNullOrEmpty(frameId))
                ? skins.ResolveLeaderboardFrameSkin(frameId)
                : null;

            if (frameSkin != null)
            {
                Color accent = Game.Cosmetics.SkinLoadoutService.GetFrameAccentColor(frameSkin);
                if (border != null) border.effectColor = isSelected ? Color.Lerp(accent, Color.white, 0.25f) : accent;
                bg.color = Color.Lerp(UITheme.BgCard, accent, isSelected ? 0.24f : 0.14f);
            }
            else if (CommanderPassService.IsPassFrameId(frameId))
            {
                Color accent = CommanderPassService.FrameAccentColor;
                if (border != null) border.effectColor = isSelected ? Color.Lerp(accent, CommanderPassService.FrameGoldAccent, 0.55f) : accent;
                bg.color = Color.Lerp(UITheme.BgCard, accent, isSelected ? 0.22f : 0.13f);
            }
            else
            {
                if (border != null) border.effectColor = isSelected ? UITheme.AccentCyan : fallbackOutline;
                bg.color = isSelected ? UITheme.BgCardSelected : UITheme.BgCard;
            }
        }

        private static LocalLbTitleTagRef CreateLeaderboardTitleTag(Transform parent, string titleId, float width, float height)
        {
            var pill = UIThemeConfig.CreatePanel(parent, "TitleTag", UITheme.NavBtnBg, UITheme.BorderNeutral, false, true);
            pill.rectTransform.sizeDelta = new Vector2(width, height);
            var lbl = UIThemeConfig.CreateText(pill.transform, "Label", string.Empty, UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(lbl.rectTransform, 6f, 1f, 6f, 1f);
            var r = new LocalLbTitleTagRef
            {
                PillObj = pill.gameObject,
                PillBg = pill,
                PillBorder = pill.GetComponent<BeveledBorder>(),
                PillLabel = lbl
            };
            ApplyLeaderboardTitleTag(r, titleId);
            return r;
        }

        private static void ApplyLeaderboardTitleTag(LocalLbTitleTagRef tag, string titleId)
        {
            if (tag.PillObj == null) return;
            TitleDefinition resolved = default;
            bool hasTitle = !string.IsNullOrEmpty(titleId) && AchievementCatalog.TryGetTitle(titleId, out resolved);
            tag.PillObj.SetActive(hasTitle);
            if (!hasTitle) return;
            Color accent = resolved.AccentColor;
            tag.PillBg.color = new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 0.94f);
            if (tag.PillBorder != null) tag.PillBorder.effectColor = accent;
            tag.PillLabel.color = accent;
            UIThemeConfig.SetDualText(tag.PillLabel, LocalizationService.T(resolved.NameKey));
        }

        private UnityEngine.UI.Image CreateRowCard(float height, Color outline)
        {
            var card = UIThemeConfig.CreatePanel(_contentParent, "Row", UITheme.BgCard, outline, false);
            card.rectTransform.sizeDelta = new Vector2(card.rectTransform.sizeDelta.x, height);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            _spawnedRows.Add(card.gameObject);
            return card;
        }

        private static void PlaceRowActionButton(RectTransform rt)
        {
            rt.anchorMin = new Vector2(0.73f, 0.14f);
            rt.anchorMax = new Vector2(0.98f, 0.86f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Единый helper-метод оформления заблокированной/разблокированной кнопки фичи в ангаре
        /// (цвет, иконка замка, текст условия из FeatureUnlockService.GetLockReasonLocalized).
        /// Готов для переиспользования в Чате 6 (кнопка «Испытания»).
        /// </summary>
        public static void ApplyFeatureButtonLockState(
            UnityEngine.UI.Button button,
            TMP_Text label,
            UnityEngine.UI.Image bg,
            bool isUnlocked,
            GameFeatureId featureId,
            Color unlockedBgColor,
            Color unlockedTextColor,
            string unlockedText,
            bool showReasonOnButton = false,
            TMP_Text externalReasonLabel = null,
            bool keepInteractableWhenLocked = false,
            bool keepUnlockedTextWhenLocked = false)
        {
            if (button == null) return;

            const string lockIconName = "FeatureLockIcon";
            Transform existingIcon = button.transform.Find(lockIconName);

            button.interactable = isUnlocked || keepInteractableWhenLocked;

            if (isUnlocked)
            {
                if (bg != null) bg.color = unlockedBgColor;
                if (label != null)
                {
                    label.color = unlockedTextColor;
                    UIThemeConfig.SetDualText(label, unlockedText);
                    if (existingIcon != null)
                    {
                        var om = label.rectTransform.offsetMin;
                        if (Mathf.Approximately(om.x, 32f))
                        {
                            label.rectTransform.offsetMin = new Vector2(12f, om.y);
                        }
                    }
                }
                if (existingIcon != null) existingIcon.gameObject.SetActive(false);
                if (externalReasonLabel != null) externalReasonLabel.gameObject.SetActive(false);
                return;
            }

            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            string reason = unlocks != null
                ? unlocks.GetLockReasonLocalized(featureId)
                : LocalizationService.T("locked_short");

            if (bg != null) bg.color = UITheme.BtnLockedBg;
            if (label != null)
            {
                label.color = UITheme.TextSecondary;
                string lockedCaption = keepUnlockedTextWhenLocked
                    ? unlockedText
                    : (showReasonOnButton ? reason : LocalizationService.T("locked_short"));
                UIThemeConfig.SetDualText(label, lockedCaption);
            }

            if (UIThemeConfig.Assets.LockIcon != null)
            {
                Image lockImg;
                if (existingIcon != null)
                {
                    lockImg = existingIcon.GetComponent<Image>();
                    lockImg.color = UITheme.AccentDangerLight;
                    existingIcon.gameObject.SetActive(true);
                }
                else
                {
                    lockImg = UIThemeConfig.CreateIconImage(button.transform, lockIconName, UIThemeConfig.Assets.LockIcon, UITheme.AccentDangerLight, new Vector2(18f, 18f));
                    var le = lockImg.gameObject.AddComponent<LayoutElement>();
                    le.ignoreLayout = true;
                    lockImg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                    lockImg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    lockImg.rectTransform.pivot = new Vector2(0f, 0.5f);
                    lockImg.rectTransform.anchoredPosition = new Vector2(10f, 1f);
                }
                if (label != null)
                {
                    var om = label.rectTransform.offsetMin;
                    label.rectTransform.offsetMin = new Vector2(32f, om.y);
                }
            }

            if (externalReasonLabel != null)
            {
                externalReasonLabel.gameObject.SetActive(true);
                UIThemeConfig.SetDualText(externalReasonLabel, reason);
            }
        }

        private void OnScrapChanged(ScrapChangedEvent e)
        {
            UIThemeConfig.SetDualText(_scrapText, LocalizationService.Format("scrap_currency", e.TotalScrap));
            RefreshSkillTreeButtonState();
            if (_activeTab == HangarTab.Workshop) RefreshWorkshopCardsInPlace();
            else if (_activeTab == HangarTab.Skins) RebuildActiveTabContent();
        }

        private void OnDroneShardsChanged(DroneShardsChangedEvent e)
        {
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            bool dronesUnlocked = unlocks?.IsUnlocked(GameFeatureId.Drones) ?? false;
            bool skillTreeUnlocked = unlocks?.IsUnlocked(GameFeatureId.SkillTree) ?? false;
            if (_shardsBox != null) _shardsBox.SetActive(dronesUnlocked || skillTreeUnlocked || e.TotalShards > 0);
            if (_shardsText != null)
            {
                UIThemeConfig.SetDualText(_shardsText, LocalizationService.Format("shards_currency", e.TotalShards));
            }
            RefreshDronesButtonState();
        }

        private void OnSkillTreeStateChanged(SkillTreeStateChangedEvent e)
        {
            RefreshSkillTreeButtonState();
        }

        private void RefreshSkillTreeButtonState()
        {
            if (_skillTreeBtn == null) return;
            var run = RunSessionController.Instance;
            var unlocks = run?.FeatureUnlocks;
            bool unlocked = unlocks != null && unlocks.IsUnlocked(GameFeatureId.SkillTree);
            ApplyFeatureButtonLockState(
                _skillTreeBtn,
                _skillTreeBtnLabel,
                _skillTreeBtnBg,
                unlocked,
                GameFeatureId.SkillTree,
                UITheme.NavBtnBg,
                UITheme.TextPrimary,
                LocalizationService.T("skill_tree_btn"),
                showReasonOnButton: true);

            var border = _skillTreeBtn.GetComponent<BeveledBorder>();
            if (border != null && border.BorderImage != null)
            {
                border.BorderImage.color = unlocked
                    ? UITheme.NavBtnBorder
                    : UITheme.BtnLockedBorder;
            }

            bool showBadge = unlocked && run?.SkillTree != null && run.SkillTree.HasAnyUnlockableNode();
            if (_skillTreeBadgeDot != null) _skillTreeBadgeDot.SetActive(showBadge);
        }

        private void OnDroneStateChanged(DroneStateChangedEvent e)
        {
            RefreshDronesButtonState();
        }

        private void RefreshDronesButtonState()
        {
            if (_dronesBtn == null) return;
            var run = RunSessionController.Instance;
            var unlocks = run?.FeatureUnlocks;
            bool dronesUnlocked = unlocks != null && unlocks.IsUnlocked(GameFeatureId.Drones);
            ApplyFeatureButtonLockState(
                _dronesBtn,
                _dronesBtnLabel,
                _dronesBtnBg,
                dronesUnlocked,
                GameFeatureId.Drones,
                UITheme.NavBtnBg,
                UITheme.TextPrimary,
                LocalizationService.T("drones_btn"),
                showReasonOnButton: true);

            var border = _dronesBtn.GetComponent<BeveledBorder>();
            if (border != null && border.BorderImage != null)
            {
                border.BorderImage.color = dronesUnlocked
                    ? UITheme.NavBtnBorder
                    : UITheme.BtnLockedBorder;
            }

            bool showBadge = false;
            if (dronesUnlocked && run?.Drones != null)
            {
                var all = run.Drones.GetAllDrones();
                for (int i = 0; i < all.Count; i++)
                {
                    DroneData d = all[i];
                    if (d == null) continue;
                    if (run.Drones.CanUnlockDrone(d.id) ||
                        run.Drones.CanUpgradeDroneLevel(d.id) ||
                        run.Drones.CanUpgradeDroneMastery(d.id))
                    {
                        showBadge = true;
                        break;
                    }
                }
            }
            if (_dronesBadgeDot != null) _dronesBadgeDot.SetActive(showBadge);
        }

        private void OnDailyRewardStateChanged(DailyRewardStateChangedEvent e)
        {
            bool canClaim = RunSessionController.Instance?.DailyRewards?.CanClaimToday ?? false;
            if (_dailyRewardsBadgeDot != null) _dailyRewardsBadgeDot.SetActive(canClaim);
            if (_activeTab == HangarTab.Skins) RebuildActiveTabContent();
        }

        private void OnDailyContractStateChanged(DailyContractStateChangedEvent e)
        {
            RefreshContractsButtonState();
        }

        private void OnCommanderPassStateChanged(CommanderPassStateChangedEvent e)
        {
            RefreshPassButtonState();
        }

        private void RefreshPassButtonState()
        {
            if (_passBtn == null) return;
            var run = RunSessionController.Instance;
            var unlocks = run?.FeatureUnlocks;
            bool unlocked = unlocks != null && unlocks.IsUnlocked(GameFeatureId.CommanderPass);
            bool showBtn = unlocked || (unlocks != null && unlocks.IsUnlocked(GameFeatureId.TestDrive));
            _passBtn.gameObject.SetActive(showBtn);
            if (!showBtn)
            {
                if (_passBadgeDot != null) _passBadgeDot.SetActive(false);
                return;
            }

            ApplyFeatureButtonLockState(
                _passBtn,
                _passBtnLabel,
                _passBtnBg,
                unlocked,
                GameFeatureId.CommanderPass,
                UITheme.NavBtnBg,
                UITheme.TextPrimary,
                LocalizationService.T("pass_btn"),
                showReasonOnButton: false,
                externalReasonLabel: null,
                keepInteractableWhenLocked: true,
                keepUnlockedTextWhenLocked: true);

            var border = _passBtn.GetComponent<BeveledBorder>();
            if (border != null && border.BorderImage != null)
            {
                border.BorderImage.color = unlocked
                    ? UITheme.NavBtnBorder
                    : UITheme.BtnLockedBorder;
            }

            bool hasClaimable = unlocked && (run?.CommanderPass?.HasClaimableRewards() ?? false);
            if (_passBadgeDot != null) _passBadgeDot.SetActive(hasClaimable);
        }

        private void OnThreatLevelChanged(ThreatLevelChangedEvent e)
        {
            if (_activeTab == HangarTab.Operations) RebuildActiveTabContent();
        }

        private void RefreshContractsButtonState()
        {
            if (_contractsBtn == null) return;
            var run = RunSessionController.Instance;
            var unlocks = run?.FeatureUnlocks;
            bool unlocked = unlocks != null && unlocks.IsUnlocked(GameFeatureId.DailyContracts);
            bool showBtn = unlocked || (unlocks != null && unlocks.IsUnlocked(GameFeatureId.TestDrive));
            _contractsBtn.gameObject.SetActive(showBtn);
            if (!showBtn)
            {
                if (_contractsBadgeDot != null) _contractsBadgeDot.SetActive(false);
                return;
            }

            ApplyFeatureButtonLockState(
                _contractsBtn,
                _contractsBtnLabel,
                _contractsBtnBg,
                unlocked,
                GameFeatureId.DailyContracts,
                UITheme.NavBtnBg,
                UITheme.TextPrimary,
                LocalizationService.T("daily_contracts_btn"),
                showReasonOnButton: false,
                externalReasonLabel: null,
                keepInteractableWhenLocked: true,
                keepUnlockedTextWhenLocked: true);

            var border = _contractsBtn.GetComponent<BeveledBorder>();
            if (border != null && border.BorderImage != null)
            {
                border.BorderImage.color = unlocked
                    ? UITheme.NavBtnBorder
                    : UITheme.BtnLockedBorder;
            }

            bool hasClaimable = unlocked && (run?.DailyContracts?.HasClaimableRewards() ?? false);
            if (_contractsBadgeDot != null) _contractsBadgeDot.SetActive(hasClaimable);
        }

        private void OnChallengeStateChanged(ChallengeStateChangedEvent e)
        {
            RefreshChallengesButtonState();
        }

        private void OnAchievementStateChanged(AchievementStateChangedEvent e)
        {
            RefreshAchievementsButtonState();
        }

        private void OnEquippedTitleChanged(EquippedTitleChangedEvent e)
        {
            // Обновляем локальный тег звания в уже загруженном лидерборде без запросов getEntries()
            if (_activeTab != HangarTab.Leaderboard) return;
            for (int i = 0; i < _localLbTitleRefs.Count; i++)
            {
                ApplyLeaderboardTitleTag(_localLbTitleRefs[i], e.TitleId);
            }
            if (_lbPreviewPanel != null && _lbPreviewPanel.IsShowing && _lbPreviewPanel.IsInspectingCurrentPlayer)
            {
                _lbPreviewPanel.UpdateCurrentEntryTitle(e.TitleId);
            }
        }

        private void OnLeaderboardFrameChanged(LeaderboardFrameChangedEvent e)
        {
            // Обновляем локальную рамку в уже загруженном лидерборде и превью без запросов getEntries()
            if (_activeTab != HangarTab.Leaderboard) return;
            var skins = RunSessionController.Instance != null ? RunSessionController.Instance.Skins : null;
            string frameId = e.FrameId ?? string.Empty;

            for (int i = 0; i < _lbFramePillRefs.Count; i++)
            {
                var p = _lbFramePillRefs[i];
                bool selected = string.Equals(p.FrameId, frameId, System.StringComparison.Ordinal);
                if (p.Bg != null)
                {
                    p.Bg.color = selected
                        ? Color.Lerp(UITheme.NavBtnBg, p.AccentColor, 0.24f)
                        : UITheme.NavBtnBg;
                }
                if (p.Border != null)
                {
                    p.Border.effectColor = selected
                        ? p.AccentColor
                        : new Color(p.AccentColor.r, p.AccentColor.g, p.AccentColor.b, 0.55f);
                }
                if (p.Label != null)
                {
                    p.Label.color = selected ? UITheme.TextPrimary : UITheme.TextSecondary;
                }
            }

            if (_lbStatusCardBg != null)
            {
                ApplyLeaderboardCardFrameVisual(_lbStatusCardBg, _lbStatusCardBorder, frameId, skins, UITheme.AccentCyanBorder, false);
            }

            RefreshAllLeaderboardRowVisuals(skins);

            if (_lbPreviewPanel != null && _lbPreviewPanel.IsShowing && _lbPreviewPanel.IsInspectingCurrentPlayer)
            {
                _lbPreviewPanel.UpdateCurrentEntryFrame(frameId);
            }
        }

        private void RefreshAchievementsButtonState()
        {
            if (_achievementsBtn == null) return;
            UIThemeConfig.SetDualText(_achievementsBtnLabel, LocalizationService.T("achievements_btn"));
            int unclaimed = RunSessionController.Instance?.Achievements?.UnclaimedTierCount ?? 0;
            if (_achievementsBadgeDot != null)
            {
                _achievementsBadgeDot.SetActive(unclaimed > 0);
                if (unclaimed > 0 && _achievementsBadgeCountText != null)
                {
                    _achievementsBadgeCountText.text = unclaimed > 9 ? "9+" : unclaimed.ToString();
                }
            }
        }

        private void OnFeatureUnlocked(FeatureUnlockedEvent e)
        {
            RefreshHeaderAndTabs();
            if (e.Feature == GameFeatureId.TestDrive && _activeTab == HangarTab.Operations)
            {
                SyncBottomDockPanels();
            }
        }

        private void RefreshChallengesButtonState()
        {
            if (_challengesBtn == null) return;
            var run = RunSessionController.Instance;
            var unlocks = run?.FeatureUnlocks;
            bool challengesUnlocked = unlocks != null && unlocks.IsUnlocked(GameFeatureId.SpecialChallenges);
            ApplyFeatureButtonLockState(
                _challengesBtn,
                _challengesBtnLabel,
                _challengesBtnBg,
                challengesUnlocked,
                GameFeatureId.SpecialChallenges,
                UITheme.NavBtnBg,
                UITheme.TextPrimary,
                LocalizationService.T("challenges_btn"),
                showReasonOnButton: true);

            var border = _challengesBtn.GetComponent<BeveledBorder>();
            if (border != null && border.BorderImage != null)
            {
                border.BorderImage.color = challengesUnlocked
                    ? UITheme.NavBtnBorder
                    : UITheme.BtnLockedBorder;
            }

            int unclaimed = challengesUnlocked && run?.SpecialChallenges != null
                ? run.SpecialChallenges.UnclaimedRewardCount
                : 0;
            if (_challengesBadgeDot != null)
            {
                _challengesBadgeDot.SetActive(unclaimed > 0);
                if (unclaimed > 0 && _challengesBadgeCountText != null)
                {
                    _challengesBadgeCountText.text = unclaimed.ToString();
                }
            }
        }

#if UNITY_EDITOR
        [ContextMenu("Daily Rewards/Reset Claim Timer (Test)")]
        private void ContextResetDailyTimer()
        {
            RunSessionController.Instance?.DailyRewards?.ResetDailyClaimTimerForTest();
            Debug.Log("[DailyRewards] Claim timer reset for test.");
        }

        [ContextMenu("Shop/Simulate Purchase Success (skin_royal)")]
        private void ContextSimulateRoyalPurchaseSuccess()
        {
            RunSessionController.Instance?.YandexShop?.SimulatePurchaseSuccess(YandexShopService.RoyalProductId);
        }

        [ContextMenu("Shop/Simulate Purchase Failed")]
        private void ContextSimulateRoyalPurchaseFailed()
        {
            RunSessionController.Instance?.YandexShop?.SimulatePurchaseFailed(YandexShopService.RoyalProductId);
        }

        [ContextMenu("Shop/Reset Royal Ownership (Test)")]
        private void ContextResetRoyalOwnership()
        {
            RunSessionController.Instance?.YandexShop?.ResetRoyalOwnershipForTest();
        }
#endif

        private void HandleShopCatalogRefreshed()
        {
            if (_starterOfferModal != null && _starterOfferModal.activeSelf)
            {
                RefreshStarterOfferModal();
            }
            if (_activeTab == HangarTab.Operations || _activeTab == HangarTab.Skins || _activeTab == HangarTab.Shop)
            {
                if (_activeTab == HangarTab.Shop && !_pendingShopFocusSection.HasValue && _deferredShopScrollTarget.HasValue)
                {
                    _pendingShopFocusSection = _deferredShopScrollTarget;
                }
                RebuildActiveTabContent();
            }
            TryShowStarterOfferPopupIfEligible();
        }

        private void OnTestDriveStateChanged(TestDriveStateChangedEvent e)
        {
            if (_activeTab == HangarTab.Operations)
            {
                SyncBottomDockPanels();
            }
        }

        private void OnSkinChanged(SkinChangedEvent e)
        {
            if (_suppressSkinListRebuild) return;
            if (_activeTab == HangarTab.Skins || _activeTab == HangarTab.Shop) RebuildActiveTabContent();
        }
    }

    /// <summary>
    /// Процедурный HSV-цветовой круг (кэшированная Texture2D 128x128) с поддержкой мыши и тача.
    /// </summary>
    internal sealed class HsvColorWheelWidget : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const int TexSize = 128;
        private static Texture2D _cachedWheelTex;

        private RectTransform _wheelRect;
        private RectTransform _cursorRect;
        private System.Action<float, float> _onColorChanged;
        private System.Action _onPointerReleased;

        public static Texture2D GetOrCreateWheelTexture()
        {
            if (_cachedWheelTex != null) return _cachedWheelTex;

            var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
            tex.name = "HsvColorWheel_128";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            var pixels = new Color32[TexSize * TexSize];
            float invHalf = 2f / TexSize;
            for (int y = 0; y < TexSize; y++)
            {
                float ny = (y + 0.5f) * invHalf - 1f;
                int row = y * TexSize;
                for (int x = 0; x < TexSize; x++)
                {
                    float nx = (x + 0.5f) * invHalf - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 1f)
                    {
                        pixels[row + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float angle = Mathf.Atan2(ny, nx);
                    float hue = angle / (Mathf.PI * 2f);
                    if (hue < 0f) hue += 1f;
                    Color c = Color.HSVToRGB(hue, Mathf.Clamp01(r), 1f);
                    c.a = Mathf.Clamp01((1f - r) * 48f);
                    pixels[row + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _cachedWheelTex = tex;
            return _cachedWheelTex;
        }

        public void Configure(RectTransform wheelRect, RectTransform cursorRect, System.Action<float, float> onChanged, System.Action onReleased)
        {
            _wheelRect = wheelRect;
            _cursorRect = cursorRect;
            _onColorChanged = onChanged;
            _onPointerReleased = onReleased;
        }

        public void SetCursor(float hue, float saturation)
        {
            if (_wheelRect == null || _cursorRect == null) return;
            float radius = Mathf.Min(_wheelRect.rect.width, _wheelRect.rect.height) * 0.5f;
            if (radius <= 0.1f) radius = _wheelRect.sizeDelta.x * 0.5f;
            float rad = hue * Mathf.PI * 2f;
            float dist = Mathf.Clamp01(saturation) * (radius - 4f);
            _cursorRect.anchoredPosition = new Vector2(Mathf.Cos(rad) * dist, Mathf.Sin(rad) * dist);
        }

        public void OnPointerDown(PointerEventData eventData) => SamplePointer(eventData);
        public void OnDrag(PointerEventData eventData) => SamplePointer(eventData);
        public void OnPointerUp(PointerEventData eventData) => _onPointerReleased?.Invoke();

        private void SamplePointer(PointerEventData eventData)
        {
            if (_wheelRect == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_wheelRect, eventData.position, eventData.pressEventCamera, out Vector2 local))
                return;

            float radius = Mathf.Min(_wheelRect.rect.width, _wheelRect.rect.height) * 0.5f;
            if (radius <= 0.1f) radius = _wheelRect.sizeDelta.x * 0.5f;
            if (radius <= 0.1f) return;

            Vector2 norm = local / radius;
            float mag = norm.magnitude;
            if (mag > 1f)
            {
                norm /= mag;
                mag = 1f;
            }

            float hue = Mathf.Atan2(norm.y, norm.x) / (Mathf.PI * 2f);
            if (hue < 0f) hue += 1f;
            SetCursor(hue, mag);
            _onColorChanged?.Invoke(hue, mag);
        }
    }

    internal sealed class PointerUpRelay : MonoBehaviour, IPointerUpHandler
    {
        public System.Action OnReleased;
        public void OnPointerUp(PointerEventData eventData) => OnReleased?.Invoke();
    }
}
