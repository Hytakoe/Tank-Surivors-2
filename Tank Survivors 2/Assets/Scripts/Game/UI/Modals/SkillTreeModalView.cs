using System;
using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Meta;
using Game.Shop;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YG;

namespace Game.UI.Modals
{
    /// <summary>
    /// Процедурное модальное окно «Дерево технологий» (SkillTree):
    /// - Вкладки категорий: Корпуса / Башни / Оружие.
    /// - Левая/верхняя область: структура веток с соединительными линиями, базовой группой и цепочками по 3 узла.
    /// - Правая/нижняя область: инспектор детали, переключатель 6 редкостей, таблица статов, мифический бонус и кнопки действий.
    /// Zero-Allocation (нет Update), адаптация под mobile/portrait и соотношение сторон <= 2:1.
    /// </summary>
    public sealed class SkillTreeModalView : MonoBehaviour
    {
        private static readonly PartSlotType[] SlotOrder =
        {
            PartSlotType.Hull,
            PartSlotType.Turret,
            PartSlotType.Weapon
        };

        private static readonly string[] CategoryTabKeys =
        {
            "skill_tree_tab_hulls",
            "skill_tree_tab_turrets",
            "skill_tree_tab_weapons"
        };

        private static readonly Rarity[] AllRarities =
        {
            Rarity.Common,
            Rarity.Uncommon,
            Rarity.Rare,
            Rarity.Epic,
            Rarity.Legendary,
            Rarity.Mythic
        };

        private static readonly Color ShardsAccent = UITheme.AccentShard;
        private static readonly Color ShardsPillBg = UITheme.AccentShardBg;
        private static readonly Color ConnectorLockedColor = UITheme.BorderNeutral;

        private sealed class TreeNodeCardRef
        {
            public string ArchetypeId;
            public PartBranch Branch;
            public bool IsGridManaged;
            public Image Bg;
            public BeveledBorder Border;
            public Image BranchStrip;
            public RectTransform IconPlateRt;
            public RectTransform TitleRt;
            public RectTransform MetaRowRt;
            public RectTransform PipsRowRt;
            public LayoutElement CardLe;
            public Image BranchTagBg;
            public TMP_Text BranchTagLabel;
            public TMP_Text TitleLabel;
            public TMP_Text StatusLabel;
            public GameObject LockIconObj;
            public Image[] Pips;
        }

        private sealed class ConnectorRef
        {
            public string TargetArchetypeId;
            public PartBranch Branch;
            public Image Line;
        }

        // Основные контейнеры
        private RectTransform _panelRt;
        private RectTransform _headerRt;
        private RectTransform _tabsRowRt;
        private RectTransform _currenciesRt;
        private RectTransform _bodyRt;
        private RectTransform _treeAreaRt;
        private ScrollRect _treeScrollRect;
        private RectTransform _treeContentRt;
        private RectTransform _inspectorAreaRt;

        // Верхняя панель
        private TMP_Text _titleLabel;
        private TMP_Text _scrapLabel;
        private TMP_Text _shardsLabel;
        private Button _freeShardsAdBtn;
        private Image _freeShardsAdBg;
        private BeveledBorder _freeShardsAdBorder;
        private TMP_Text _freeShardsAdLabel;
        private readonly Button[] _catTabBtns = new Button[3];
        private readonly Image[] _catTabBgs = new Image[3];
        private readonly TMP_Text[] _catTabLabels = new TMP_Text[3];

        // Инспектор (собирается в BuildInspector)
        private Image _inspBorderBg;
        private BeveledBorder _inspBorder;
        private GameObject _inspEmptyHintObj;
        private TMP_Text _inspEmptyHintLabel;
        private GameObject _inspContentObj;
        private TMP_Text _inspTitleLabel;
        private Image _inspIconFrame;
        private Image _inspIconImg;
        private Image _inspBranchPillBg;
        private BeveledBorder _inspBranchPillBorder;
        private TMP_Text _inspBranchPillLabel;
        private TMP_Text _inspDescLabel;
        private TMP_Text _inspRarityHeaderLabel;
        private readonly Button[] _rarityBtns = new Button[6];
        private readonly Image[] _rarityBgs = new Image[6];
        private readonly BeveledBorder[] _rarityBorders = new BeveledBorder[6];
        private readonly TMP_Text[] _rarityLabels = new TMP_Text[6];
        private TMP_Text _inspSelectedRarityLabel;
        private TMP_Text _inspScaledNoteLabel;
        private ScrollRect _inspStatsScrollRect;
        private RectTransform _inspStatsContentRt;
        private Image _mythicBoxBg;
        private BeveledBorder _mythicBoxBorder;
        private TMP_Text _mythicHeaderLabel;
        private TMP_Text _mythicTitleLabel;
        private TMP_Text _mythicDescLabel;
        private GameObject _unlockActionObj;
        private Button _unlockBtn;
        private Image _unlockBtnBg;
        private BeveledBorder _unlockBtnBorder;
        private TMP_Text _unlockBtnLabel;
        private TMP_Text _unlockHintLabel;
        private GameObject _parentHintObj;
        private TMP_Text _parentHintLabel;
        private GameObject _boostActionObj;
        private TMP_Text _boostStatusLabel;
        private readonly Image[] _boostPips = new Image[5];
        private Button _boostBtn;
        private Image _boostBtnBg;
        private BeveledBorder _boostBtnBorder;
        private TMP_Text _boostBtnLabel;
        private GameObject _boostMaxBadgeObj;
        private TMP_Text _boostMaxBadgeLabel;

        // Кэш динамических объектов
        private readonly List<GameObject> _treeObjects = new List<GameObject>(64);
        private readonly List<TreeNodeCardRef> _nodeCards = new List<TreeNodeCardRef>(24);
        private readonly List<ConnectorRef> _connectors = new List<ConnectorRef>(24);
        private readonly List<LayoutElement> _expBranchColLes = new List<LayoutElement>(4);
        private readonly List<VerticalLayoutGroup> _expBranchColVls = new List<VerticalLayoutGroup>(4);
        private readonly List<GameObject> _statRows = new List<GameObject>(16);
        private readonly Dictionary<StatType, float> _statAggMap = new Dictionary<StatType, float>(16);
        private readonly List<SkillTreeNodeInfo> _baseNodesBuf = new List<SkillTreeNodeInfo>(10);
        private readonly List<SkillTreeNodeInfo> _branchNodesBuf = new List<SkillTreeNodeInfo>(4);

        private GridLayoutGroup _baseGrid;
        private LayoutElement _baseGridLe;
        private RectTransform _baseGridRt;
        private int _baseGridNodeCount;
        private HorizontalLayoutGroup _expColsHl;
        private LayoutElement _expColsLe;
        private int _expBranchCount;

        private PartSlotType _activeSlot = PartSlotType.Hull;
        private string _selectedArchetypeId = string.Empty;
        private Rarity _selectedRarity = Rarity.Common;
        private bool _isBuilt;
        private bool _isPortrait;
        private bool _isStackedLayout;
        private bool _isUpdatingLayout;
        private float _lastPanelW = -1f;
        private float _lastPanelH = -1f;
        private float _lastTreeW = -1f;
        private bool _subscribed;
        private Action<ShopFocusSection> _onOpenShopSection;
        private bool _unlockOpensShop;
        private bool _boostOpensShop;
        private Button _scrapPillBtn;
        private GameObject _scrapPlusBadge;
        private Button _shardsPillBtn;
        private GameObject _shardsPlusBadge;

        public bool IsShowing => gameObject.activeSelf;

        public void Build(Transform parent, Action<ShopFocusSection> onOpenShopSection = null)
        {
            if (_isBuilt) return;
            _isBuilt = true;
            _onOpenShopSection = onOpenShopSection;

            if (transform.parent != parent) transform.SetParent(parent, false);
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            UIThemeConfig.StretchFull(rootRt);

            var backdrop = GetComponent<Image>();
            if (backdrop == null) backdrop = gameObject.AddComponent<Image>();
            backdrop.color = UITheme.BgBackdrop;
            backdrop.raycastTarget = true;

            var panel = UIThemeConfig.CreatePanel(transform, "Panel", UITheme.BgPanel, UITheme.BorderStrong, true);
            _panelRt = panel.rectTransform;

            BuildHeader();

            _bodyRt = UIThemeConfig.CreateRect(_panelRt, "Body");

            BuildTreeArea();
            BuildInspectorArea();

            SubscribeEvents();
            ApplyResponsiveLayout(Screen.width < Screen.height);
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!_isBuilt || _isUpdatingLayout || !gameObject.activeInHierarchy) return;
            HandleDimensionsChanged();
        }

        private void HandleDimensionsChanged()
        {
            var selfRt = transform as RectTransform;
            float selfW = selfRt != null ? selfRt.rect.width : Screen.width;
            float selfH = selfRt != null ? selfRt.rect.height : Screen.height;
            if (selfW <= 1f || selfH <= 1f) return;

            bool isPortrait = selfW < selfH || Screen.width < Screen.height;
            bool shouldStack = ShouldUseStackedLayout(isPortrait, selfW);
            float treeW = _treeAreaRt != null ? _treeAreaRt.rect.width : 0f;

            bool panelChanged = Mathf.Abs(selfW - _lastPanelW) > 1f || Mathf.Abs(selfH - _lastPanelH) > 1f;
            bool modeChanged = isPortrait != _isPortrait || shouldStack != _isStackedLayout;
            bool treeChanged = Mathf.Abs(treeW - _lastTreeW) > 1f;
            if (!panelChanged && !modeChanged && !treeChanged) return;

            _lastPanelW = selfW;
            _lastPanelH = selfH;

            _isUpdatingLayout = true;
            try
            {
                if (modeChanged || panelChanged)
                {
                    ApplyResponsiveLayoutInternal(isPortrait, shouldStack);
                }
                RecalculateTreeGridMetrics(force: modeChanged || treeChanged || panelChanged);
            }
            finally
            {
                _isUpdatingLayout = false;
            }
        }

        private static bool ShouldUseStackedLayout(bool isPortrait, float rootWidth)
        {
            if (isPortrait) return true;
            bool isMobile = YG2.envir != null && YG2.envir.isMobile;
            // Более ранний порог перехода в вертикальный стек (дерево сверху / инспектор снизу),
            // чтобы 3-колоночное дерево оружия не сжималось в узком окне ПК.
            float threshold = isMobile ? 1120f : 1020f;
            return rootWidth > 1f && rootWidth < threshold;
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<ScrapChangedEvent>(OnScrapChanged);
            EventBus.Subscribe<DroneShardsChangedEvent>(OnShardsChanged);
            EventBus.Subscribe<SkillTreeStateChangedEvent>(OnSkillTreeChanged);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<ScrapChangedEvent>(OnScrapChanged);
            EventBus.Unsubscribe<DroneShardsChangedEvent>(OnShardsChanged);
            EventBus.Unsubscribe<SkillTreeStateChangedEvent>(OnSkillTreeChanged);
        }

        private void OnScrapChanged(ScrapChangedEvent e)
        {
            if (gameObject.activeSelf) RefreshAllVisible();
        }

        private void OnShardsChanged(DroneShardsChangedEvent e)
        {
            if (gameObject.activeSelf) RefreshAllVisible();
        }

        private void OnSkillTreeChanged(SkillTreeStateChangedEvent e)
        {
            if (gameObject.activeSelf) RefreshAllVisible();
        }

        private void BuildHeader()
        {
            _headerRt = UIThemeConfig.CreateRect(_panelRt, "HeaderBar");

            _titleLabel = UIThemeConfig.CreateText(_headerRt, "Title", "", UITypography.Title, UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_titleLabel, UITypography.Title, UITypography.Body);
            _titleLabel.textWrappingMode = TextWrappingModes.NoWrap;

            _tabsRowRt = UIThemeConfig.CreateRect(_headerRt, "CategoryTabs");
            var tabsHl = _tabsRowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabsHl.spacing = 8f;
            tabsHl.childControlWidth = true;
            tabsHl.childControlHeight = true;
            tabsHl.childForceExpandWidth = true;
            tabsHl.childForceExpandHeight = true;

            for (int i = 0; i < 3; i++)
            {
                PartSlotType slot = SlotOrder[i];
                var btn = UIThemeConfig.CreateButton(_tabsRowRt, "CatTab_" + slot, "", UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
                UITypography.ApplyAutoSize(btn.label, UITypography.Body, UITypography.Caption);
                btn.label.textWrappingMode = TextWrappingModes.NoWrap;
                btn.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    SelectCategory(slot);
                });
                _catTabBtns[i] = btn.button;
                _catTabBgs[i] = btn.bg;
                _catTabLabels[i] = btn.label;
            }

            _currenciesRt = UIThemeConfig.CreateRect(_headerRt, "CurrenciesRow");
            var curHl = _currenciesRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            curHl.spacing = 8f;
            curHl.childAlignment = TextAnchor.MiddleRight;
            curHl.childControlWidth = true;
            curHl.childControlHeight = true;
            curHl.childForceExpandWidth = false;
            curHl.childForceExpandHeight = true;

            var scrapPill = UIThemeConfig.CreatePanel(_currenciesRt, "ScrapPill", UITheme.AccentAmberBg, UITheme.AccentAmberBorder, false, true);
            var scLe = scrapPill.gameObject.AddComponent<LayoutElement>();
            scLe.preferredWidth = 196f;
            scLe.minWidth = 128f;
            scLe.flexibleWidth = 0f;
            _scrapLabel = UIThemeConfig.CreateText(scrapPill.transform, "ScrapVal", "0", UITypography.Body, UITheme.AccentAmberSoft, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_scrapLabel, UITypography.Body, UITypography.Caption);
            _scrapLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_scrapLabel.rectTransform, 14f, 4f, 44f, 4f);
            _scrapPlusBadge = CreateHeaderPlusBadge(scrapPill.transform, UITheme.AccentAmber, UITheme.TextOnLight);
            scrapPill.raycastTarget = true;
            _scrapPillBtn = scrapPill.gameObject.AddComponent<Button>();
            _scrapPillBtn.targetGraphic = scrapPill;
            _scrapPillBtn.onClick.AddListener(() =>
            {
                if (_onOpenShopSection == null) return;
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                Hide();
                _onOpenShopSection.Invoke(ShopFocusSection.Scrap);
            });

            var shardsPill = UIThemeConfig.CreatePanel(_currenciesRt, "ShardsPill", UITheme.AccentShardBg, UITheme.AccentShardBorder, false, true);
            var shLe = shardsPill.gameObject.AddComponent<LayoutElement>();
            shLe.preferredWidth = 172f;
            shLe.minWidth = 114f;
            shLe.flexibleWidth = 0f;
            _shardsLabel = UIThemeConfig.CreateText(shardsPill.transform, "ShardsVal", "0", UITypography.Body, UITheme.AccentShardLight, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_shardsLabel, UITypography.Body, UITypography.Caption);
            _shardsLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_shardsLabel.rectTransform, 14f, 4f, 44f, 4f);
            _shardsPlusBadge = CreateHeaderPlusBadge(shardsPill.transform, UITheme.AccentShard, UITheme.TextOnAccent);
            shardsPill.raycastTarget = true;
            _shardsPillBtn = shardsPill.gameObject.AddComponent<Button>();
            _shardsPillBtn.targetGraphic = shardsPill;
            _shardsPillBtn.onClick.AddListener(() =>
            {
                if (_onOpenShopSection == null) return;
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                Hide();
                _onOpenShopSection.Invoke(ShopFocusSection.Shards);
            });

            var rvShardsBtn = UIThemeConfig.CreateButton(_currenciesRt, "FreeShardsAdBtn", "", UITheme.AccentShard, UITheme.TextOnAccent, UITypography.Caption, UITheme.AccentShardBorder);
            var rvLe = rvShardsBtn.button.gameObject.AddComponent<LayoutElement>();
            rvLe.preferredWidth = 200f;
            rvLe.minWidth = 128f;
            rvLe.flexibleWidth = 0f;
            UITypography.ApplyAutoSize(rvShardsBtn.label, UITypography.Body, UITypography.Caption);
            rvShardsBtn.label.textWrappingMode = TextWrappingModes.NoWrap;
            _freeShardsAdBtn = rvShardsBtn.button;
            _freeShardsAdBg = rvShardsBtn.bg;
            _freeShardsAdBorder = rvShardsBtn.button.GetComponent<BeveledBorder>();
            _freeShardsAdLabel = rvShardsBtn.label;
            _freeShardsAdBtn.onClick.AddListener(OnFreeShardsAdClicked);

            var xBtn = UIThemeConfig.CreateButton(_currenciesRt, "CloseXBtn", "X", UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var xLe = xBtn.button.gameObject.AddComponent<LayoutElement>();
            xLe.preferredWidth = 46f;
            xLe.minWidth = 46f;
            xLe.flexibleWidth = 0f;
            xBtn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                Hide();
            });
        }

        private void BuildTreeArea()
        {
            var treeBg = UIThemeConfig.CreatePanel(_bodyRt, "TreeScrollArea", UITheme.BgInset, UITheme.BorderNeutral, true);
            _treeAreaRt = treeBg.rectTransform;

            _treeScrollRect = treeBg.gameObject.AddComponent<ScrollRect>();
            UIThemeConfig.ConfigureScrollRect(_treeScrollRect, ScrollRect.MovementType.Elastic);

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            vpGo.transform.SetParent(treeBg.transform, false);
            var vpImg = vpGo.GetComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.001f);
            vpImg.raycastTarget = true;
            var vpRt = vpGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt, 8f, 8f, 18f, 8f);
            _treeScrollRect.viewport = vpRt;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpGo.transform, false);
            _treeContentRt = contentGo.GetComponent<RectTransform>();
            _treeContentRt.anchorMin = new Vector2(0f, 1f);
            _treeContentRt.anchorMax = new Vector2(1f, 1f);
            _treeContentRt.pivot = new Vector2(0.5f, 1f);
            _treeContentRt.anchoredPosition = Vector2.zero;
            _treeContentRt.sizeDelta = Vector2.zero;
            _treeScrollRect.content = _treeContentRt;

            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 0f;
            vl.padding = new RectOffset(6, 6, 8, 12);
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            UIThemeConfig.AttachVerticalScrollbar(_treeScrollRect, treeBg.transform, 8f, 4f, 8f, 8f, autoHide: true);
        }

        public void Show()
        {
            if (!_isBuilt) return;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            _lastPanelW = -1f;
            _lastPanelH = -1f;
            _lastTreeW = -1f;
            ApplyResponsiveLayout(Screen.width < Screen.height);
            RebuildTreeForActiveSlot();
            RefreshAllVisible();

            // Диалоговое обучение при первом открытии Дерева технологий (если ещё не просмотрено)
            RunSessionController.Instance?.TryStartSkillTreeTutorialIfNeeded();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void RefreshLocalization()
        {
            if (!_isBuilt || !gameObject.activeSelf) return;
            RebuildTreeForActiveSlot();
            RefreshAllVisible();
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            var selfRt = transform as RectTransform;
            float selfW = (selfRt != null && selfRt.rect.width > 1f) ? selfRt.rect.width : Screen.width;
            bool shouldStack = ShouldUseStackedLayout(isPortrait, selfW);
            bool wasStacked = _isStackedLayout;

            _isUpdatingLayout = true;
            try
            {
                ApplyResponsiveLayoutInternal(isPortrait, shouldStack);
                if (gameObject.activeSelf)
                {
                    if (wasStacked != shouldStack && _nodeCards.Count > 0)
                    {
                        RecalculateTreeGridMetrics(force: true);
                    }
                    else if (_nodeCards.Count > 0)
                    {
                        RecalculateTreeGridMetrics(force: true);
                    }
                }
            }
            finally
            {
                _isUpdatingLayout = false;
            }
        }

        private void ApplyResponsiveLayoutInternal(bool isPortrait, bool useStacked)
        {
            _isPortrait = isPortrait;
            _isStackedLayout = useStacked;
            if (_panelRt == null || _headerRt == null || _bodyRt == null || _treeAreaRt == null || _inspectorAreaRt == null) return;

            bool isMobile = YG2.envir != null && YG2.envir.isMobile;
            float topMargin = isMobile ? 0.03f : 0.045f;
            float botMargin = isMobile ? 0.055f : 0.045f; // запас снизу под стики-баннер
            float sideMargin = useStacked ? 0.02f : 0.025f;

            _panelRt.anchorMin = new Vector2(sideMargin, botMargin);
            _panelRt.anchorMax = new Vector2(1f - sideMargin, 1f - topMargin);
            _panelRt.offsetMin = Vector2.zero;
            _panelRt.offsetMax = Vector2.zero;
            _panelRt.sizeDelta = Vector2.zero;

            if (useStacked)
            {
                _headerRt.anchorMin = new Vector2(0f, 1f);
                _headerRt.anchorMax = new Vector2(1f, 1f);
                _headerRt.pivot = new Vector2(0.5f, 1f);
                _headerRt.offsetMin = new Vector2(12f, -110f);
                _headerRt.offsetMax = new Vector2(-12f, -10f);

                _titleLabel.rectTransform.anchorMin = new Vector2(0f, 0.54f);
                _titleLabel.rectTransform.anchorMax = new Vector2(0.35f, 1f);
                _titleLabel.rectTransform.offsetMin = Vector2.zero;
                _titleLabel.rectTransform.offsetMax = Vector2.zero;

                _currenciesRt.anchorMin = new Vector2(0.36f, 0.54f);
                _currenciesRt.anchorMax = new Vector2(1f, 1f);
                _currenciesRt.offsetMin = Vector2.zero;
                _currenciesRt.offsetMax = Vector2.zero;

                _tabsRowRt.anchorMin = new Vector2(0f, 0f);
                _tabsRowRt.anchorMax = new Vector2(1f, 0.46f);
                _tabsRowRt.offsetMin = Vector2.zero;
                _tabsRowRt.offsetMax = Vector2.zero;

                _bodyRt.anchorMin = Vector2.zero;
                _bodyRt.anchorMax = Vector2.one;
                _bodyRt.offsetMin = new Vector2(12f, 12f);
                _bodyRt.offsetMax = new Vector2(-12f, -118f);

                _treeAreaRt.anchorMin = new Vector2(0f, 0.50f);
                _treeAreaRt.anchorMax = new Vector2(1f, 1f);
                _treeAreaRt.offsetMin = Vector2.zero;
                _treeAreaRt.offsetMax = Vector2.zero;

                _inspectorAreaRt.anchorMin = new Vector2(0f, 0f);
                _inspectorAreaRt.anchorMax = new Vector2(1f, 0.485f);
                _inspectorAreaRt.offsetMin = Vector2.zero;
                _inspectorAreaRt.offsetMax = Vector2.zero;
            }
            else
            {
                _headerRt.anchorMin = new Vector2(0f, 1f);
                _headerRt.anchorMax = new Vector2(1f, 1f);
                _headerRt.pivot = new Vector2(0.5f, 1f);
                _headerRt.offsetMin = new Vector2(16f, -66f);
                _headerRt.offsetMax = new Vector2(-16f, -12f);

                _titleLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
                _titleLabel.rectTransform.anchorMax = new Vector2(0.24f, 1f);
                _titleLabel.rectTransform.offsetMin = Vector2.zero;
                _titleLabel.rectTransform.offsetMax = Vector2.zero;

                _tabsRowRt.anchorMin = new Vector2(0.24f, 0.06f);
                _tabsRowRt.anchorMax = new Vector2(0.56f, 0.94f);
                _tabsRowRt.offsetMin = Vector2.zero;
                _tabsRowRt.offsetMax = Vector2.zero;

                _currenciesRt.anchorMin = new Vector2(0.57f, 0.06f);
                _currenciesRt.anchorMax = new Vector2(1f, 0.94f);
                _currenciesRt.offsetMin = Vector2.zero;
                _currenciesRt.offsetMax = Vector2.zero;

                _bodyRt.anchorMin = Vector2.zero;
                _bodyRt.anchorMax = Vector2.one;
                _bodyRt.offsetMin = new Vector2(16f, 14f);
                _bodyRt.offsetMax = new Vector2(-16f, -74f);

                _treeAreaRt.anchorMin = new Vector2(0f, 0f);
                _treeAreaRt.anchorMax = new Vector2(0.59f, 1f);
                _treeAreaRt.offsetMin = Vector2.zero;
                _treeAreaRt.offsetMax = Vector2.zero;

                _inspectorAreaRt.anchorMin = new Vector2(0.605f, 0f);
                _inspectorAreaRt.anchorMax = new Vector2(1f, 1f);
                _inspectorAreaRt.offsetMin = Vector2.zero;
                _inspectorAreaRt.offsetMax = Vector2.zero;
            }
        }

        private void SelectCategory(PartSlotType slot)
        {
            if (_activeSlot == slot && _nodeCards.Count > 0) return;
            _activeSlot = slot;
            _selectedArchetypeId = string.Empty;
            RebuildTreeForActiveSlot();
            RefreshAllVisible();
        }

        private void BuildInspectorArea()
        {
            var panel = UIThemeConfig.CreatePanel(_bodyRt, "InspectorPanel", UITheme.BgCard, UITheme.BorderStrong, true);
            _inspBorderBg = panel;
            _inspBorder = panel.GetComponent<BeveledBorder>();
            _inspectorAreaRt = panel.rectTransform;

            // Пустая подсказка, если ничего не выбрано
            var emptyObj = new GameObject("EmptyHint", typeof(RectTransform));
            emptyObj.transform.SetParent(_inspectorAreaRt, false);
            UIThemeConfig.StretchFull(emptyObj.GetComponent<RectTransform>(), 16f, 16f, 16f, 16f);
            _inspEmptyHintObj = emptyObj;
            _inspEmptyHintLabel = UIThemeConfig.CreateText(emptyObj.transform, "Text", "", UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_inspEmptyHintLabel.rectTransform);

            // Основной контейнер инспектора
            var contentRt = UIThemeConfig.CreateRect(_inspectorAreaRt, "InspectorContent");
            UIThemeConfig.StretchFull(contentRt, 14f, 12f, 14f, 12f);
            _inspContentObj = contentRt.gameObject;

            // 1. Шапка: крупная 3D-иконка детали поверх плашки редкости + название + плашка ветки + краткое описание
            _inspIconFrame = UIThemeConfig.CreatePanel(contentRt, "InspIconFrame", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            var iIfRt = _inspIconFrame.rectTransform;
            iIfRt.anchorMin = new Vector2(0f, 1f);
            iIfRt.anchorMax = new Vector2(0f, 1f);
            iIfRt.pivot = new Vector2(0f, 1f);
            iIfRt.offsetMin = new Vector2(0f, -108f);
            iIfRt.offsetMax = new Vector2(108f, 0f);
            _inspIconImg = UIThemeConfig.CreateIconImage(iIfRt, "InspPartIcon", null, Color.white, new Vector2(100f, 100f));
            _inspIconImg.preserveAspect = true;
            UIThemeConfig.StretchFull(_inspIconImg.rectTransform, 4f, 4f, 4f, 4f);

            _inspTitleLabel = UIThemeConfig.CreateText(contentRt, "PartTitle", "", UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_inspTitleLabel, UITypography.Subtitle, UITypography.Body);
            _inspTitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _inspTitleLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _inspTitleLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _inspTitleLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _inspTitleLabel.rectTransform.offsetMin = new Vector2(120f, -34f);
            _inspTitleLabel.rectTransform.offsetMax = new Vector2(0f, 0f);

            var branchPill = UIThemeConfig.CreatePanel(contentRt, "BranchPill", new Color(0.10f, 0.16f, 0.24f, 0.96f), UIThemeConfig.TacticalCyan, false, true);
            _inspBranchPillBg = branchPill;
            _inspBranchPillBorder = branchPill.GetComponent<BeveledBorder>();
            var bpRt = branchPill.rectTransform;
            bpRt.anchorMin = new Vector2(0f, 1f);
            bpRt.anchorMax = new Vector2(0.76f, 1f);
            bpRt.pivot = new Vector2(0f, 1f);
            bpRt.offsetMin = new Vector2(120f, -64f);
            bpRt.offsetMax = new Vector2(0f, -38f);
            _inspBranchPillLabel = UIThemeConfig.CreateText(bpRt, "Label", "", UITypography.Caption, Color.white, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _inspBranchPillLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_inspBranchPillLabel.rectTransform, 8f, 1f, 8f, 1f);

            // 2. Краткое описание особенности (справа от увеличенной иконки, без перекрытия)
            _inspDescLabel = UIThemeConfig.CreateText(contentRt, "Desc", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.TopLeft, false);
            _inspDescLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _inspDescLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _inspDescLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _inspDescLabel.rectTransform.offsetMin = new Vector2(120f, -110f);
            _inspDescLabel.rectTransform.offsetMax = new Vector2(0f, -68f);

            // 3. Переключатель 6 уровней редкости
            _inspRarityHeaderLabel = UIThemeConfig.CreateText(contentRt, "RarityHeader", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _inspRarityHeaderLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _inspRarityHeaderLabel.rectTransform.anchorMax = new Vector2(0.58f, 1f);
            _inspRarityHeaderLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _inspRarityHeaderLabel.rectTransform.offsetMin = new Vector2(0f, -138f);
            _inspRarityHeaderLabel.rectTransform.offsetMax = new Vector2(0f, -116f);

            _inspSelectedRarityLabel = UIThemeConfig.CreateText(contentRt, "SelectedRarityName", "", UITypography.Caption, Color.white, TextAlignmentOptions.Right, true, FontStyles.Bold);
            _inspSelectedRarityLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _inspSelectedRarityLabel.rectTransform.anchorMin = new Vector2(0.58f, 1f);
            _inspSelectedRarityLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _inspSelectedRarityLabel.rectTransform.pivot = new Vector2(1f, 1f);
            _inspSelectedRarityLabel.rectTransform.offsetMin = new Vector2(0f, -138f);
            _inspSelectedRarityLabel.rectTransform.offsetMax = new Vector2(0f, -116f);

            var rRow = UIThemeConfig.CreateRect(contentRt, "RarityButtonsRow");
            rRow.anchorMin = new Vector2(0f, 1f);
            rRow.anchorMax = new Vector2(1f, 1f);
            rRow.pivot = new Vector2(0.5f, 1f);
            rRow.offsetMin = new Vector2(0f, -176f);
            rRow.offsetMax = new Vector2(0f, -140f);
            var rHl = rRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            rHl.spacing = 4f;
            rHl.childControlWidth = true;
            rHl.childControlHeight = true;
            rHl.childForceExpandWidth = true;
            rHl.childForceExpandHeight = true;

            for (int i = 0; i < 6; i++)
            {
                Rarity rar = AllRarities[i];
                Color col = RarityStyles.GetUiColor(rar);
                var rb = UIThemeConfig.CreateButton(rRow, "Rarity_" + rar, "", UIThemeConfig.SurfaceElevated, col, UITypography.Caption, col);
                rb.label.textWrappingMode = TextWrappingModes.NoWrap;
                rb.label.rectTransform.offsetMin = new Vector2(2f, 2f);
                rb.label.rectTransform.offsetMax = new Vector2(-2f, -2f);
                rb.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    _selectedRarity = rar;
                    RefreshInspector();
                });
                _rarityBtns[i] = rb.button;
                _rarityBgs[i] = rb.bg;
                _rarityBorders[i] = rb.button.GetComponent<BeveledBorder>();
                _rarityLabels[i] = rb.label;
            }

            _inspScaledNoteLabel = UIThemeConfig.CreateText(contentRt, "ScaledNote", "", UITypography.Caption, UIThemeConfig.ScrapGold, TextAlignmentOptions.Left, false);
            _inspScaledNoteLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _inspScaledNoteLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _inspScaledNoteLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _inspScaledNoteLabel.rectTransform.offsetMin = new Vector2(0f, -200f);
            _inspScaledNoteLabel.rectTransform.offsetMax = new Vector2(0f, -178f);

            // 4. Таблица статов со скроллом (растягивается между редкостями и мифик-блоком)
            var statsBox = UIThemeConfig.CreatePanel(contentRt, "StatsScrollBox", UITheme.BgInset, UITheme.BorderNeutral, true);
            var sbRt = statsBox.rectTransform;
            sbRt.anchorMin = Vector2.zero;
            sbRt.anchorMax = Vector2.one;
            sbRt.offsetMin = new Vector2(0f, 208f);
            sbRt.offsetMax = new Vector2(0f, -204f);

            _inspStatsScrollRect = statsBox.gameObject.AddComponent<ScrollRect>();
            UIThemeConfig.ConfigureScrollRect(_inspStatsScrollRect, ScrollRect.MovementType.Clamped);

            var svp = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            svp.transform.SetParent(statsBox.transform, false);
            svp.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.001f);
            var svpRt = svp.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(svpRt, 10f, 6f, 18f, 6f);
            _inspStatsScrollRect.viewport = svpRt;

            var sc = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            sc.transform.SetParent(svp.transform, false);
            _inspStatsContentRt = sc.GetComponent<RectTransform>();
            _inspStatsContentRt.anchorMin = new Vector2(0f, 1f);
            _inspStatsContentRt.anchorMax = new Vector2(1f, 1f);
            _inspStatsContentRt.pivot = new Vector2(0.5f, 1f);
            _inspStatsContentRt.anchoredPosition = Vector2.zero;
            _inspStatsContentRt.sizeDelta = Vector2.zero;
            _inspStatsScrollRect.content = _inspStatsContentRt;

            var sVl = sc.GetComponent<VerticalLayoutGroup>();
            sVl.spacing = 2f;
            sVl.padding = new RectOffset(4, 4, 4, 6);
            sVl.childControlWidth = true;
            sVl.childControlHeight = true;
            sVl.childForceExpandWidth = true;
            sVl.childForceExpandHeight = false;

            var sCsf = sc.GetComponent<ContentSizeFitter>();
            sCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            UIThemeConfig.AttachVerticalScrollbar(_inspStatsScrollRect, statsBox.transform, 6f, 3f, 6f, 6f, autoHide: true);

            // 5. Выделенный блок «Мифический бонус» (виден ВСЕГДА!)
            Color mythicCol = RarityStyles.GetUiColor(Rarity.Mythic);
            var mythBox = UIThemeConfig.CreatePanel(contentRt, "MythicBonusCard", UIThemeConfig.MythicFooterBg, mythicCol, false);
            _mythicBoxBg = mythBox;
            _mythicBoxBorder = mythBox.GetComponent<BeveledBorder>();
            var mbRt = mythBox.rectTransform;
            mbRt.anchorMin = new Vector2(0f, 0f);
            mbRt.anchorMax = new Vector2(1f, 0f);
            mbRt.pivot = new Vector2(0.5f, 0f);
            mbRt.offsetMin = new Vector2(0f, 102f);
            mbRt.offsetMax = new Vector2(0f, 200f);

            var star = UIThemeConfig.CreateIconImage(mbRt, "Star", UIThemeConfig.Assets.StarBadgeIcon, mythicCol, new Vector2(22f, 22f));
            star.rectTransform.anchorMin = new Vector2(0f, 1f);
            star.rectTransform.anchorMax = new Vector2(0f, 1f);
            star.rectTransform.pivot = new Vector2(0f, 1f);
            star.rectTransform.anchoredPosition = new Vector2(10f, -8f);

            _mythicHeaderLabel = UIThemeConfig.CreateText(mbRt, "MythicHeader", "", UITypography.Caption, mythicCol, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _mythicHeaderLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _mythicHeaderLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _mythicHeaderLabel.rectTransform.anchorMax = new Vector2(0.46f, 1f);
            _mythicHeaderLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _mythicHeaderLabel.rectTransform.offsetMin = new Vector2(36f, -26f);
            _mythicHeaderLabel.rectTransform.offsetMax = new Vector2(0f, -6f);

            _mythicTitleLabel = UIThemeConfig.CreateText(mbRt, "MythicTitle", "", UITypography.Caption, Color.white, TextAlignmentOptions.Right, true, FontStyles.Bold);
            _mythicTitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _mythicTitleLabel.rectTransform.anchorMin = new Vector2(0.46f, 1f);
            _mythicTitleLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _mythicTitleLabel.rectTransform.pivot = new Vector2(1f, 1f);
            _mythicTitleLabel.rectTransform.offsetMin = new Vector2(4f, -26f);
            _mythicTitleLabel.rectTransform.offsetMax = new Vector2(-10f, -6f);

            _mythicDescLabel = UIThemeConfig.CreateText(mbRt, "MythicDesc", "", UITypography.Caption, new Color(1f, 0.90f, 0.92f, 1f), TextAlignmentOptions.TopLeft, false);
            _mythicDescLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _mythicDescLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _mythicDescLabel.rectTransform.offsetMin = new Vector2(10f, 6f);
            _mythicDescLabel.rectTransform.offsetMax = new Vector2(-10f, -30f);

            // 6. Нижний блок действий (Открыть за Лом / Подсказка родителя / Прокачка редкости за Осколки)
            var footer = UIThemeConfig.CreateRect(contentRt, "ActionFooter");
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.offsetMin = new Vector2(0f, 0f);
            footer.offsetMax = new Vector2(0f, 94f);

            // 6a. Кнопка анлока
            _unlockActionObj = new GameObject("UnlockAction", typeof(RectTransform));
            _unlockActionObj.transform.SetParent(footer, false);
            UIThemeConfig.StretchFull(_unlockActionObj.GetComponent<RectTransform>());
            var uBtn = UIThemeConfig.CreateButton(_unlockActionObj.transform, "UnlockBtn", "", UITheme.AccentEmerald, UITheme.TextOnAccent, UITypography.Body, UITheme.AccentEmeraldBorder);
            var uRt = uBtn.button.GetComponent<RectTransform>();
            uRt.anchorMin = new Vector2(0f, 0.04f);
            uRt.anchorMax = new Vector2(1f, 0.66f);
            uRt.offsetMin = Vector2.zero;
            uRt.offsetMax = Vector2.zero;
            _unlockBtn = uBtn.button;
            _unlockBtnBg = uBtn.bg;
            _unlockBtnBorder = uBtn.button.GetComponent<BeveledBorder>();
            _unlockBtnLabel = uBtn.label;
            UITypography.ApplyAutoSize(_unlockBtnLabel, UITypography.Body, UITypography.Caption);
            _unlockBtn.onClick.AddListener(OnUnlockClicked);
            var uHint = UIThemeConfig.CreateText(_unlockActionObj.transform, "UnlockHint", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, false);
            uHint.rectTransform.anchorMin = new Vector2(0f, 0.68f);
            uHint.rectTransform.anchorMax = new Vector2(1f, 1f);
            uHint.rectTransform.offsetMin = Vector2.zero;
            uHint.rectTransform.offsetMax = Vector2.zero;
            _unlockHintLabel = uHint;

            // 6b. Подсказка, что закрыт родительский узел
            var pHintPanel = UIThemeConfig.CreatePanel(footer, "ParentLockedHint", new Color(0.16f, 0.10f, 0.12f, 0.94f), UIThemeConfig.DangerRed, false);
            _parentHintObj = pHintPanel.gameObject;
            UIThemeConfig.StretchFull(pHintPanel.rectTransform, 0f, 6f, 0f, 6f);
            if (UIThemeConfig.Assets.LockIcon != null)
            {
                var li = UIThemeConfig.CreateIconImage(pHintPanel.transform, "Lock", UIThemeConfig.Assets.LockIcon, UIThemeConfig.DangerRed, new Vector2(26f, 26f));
                li.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                li.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                li.rectTransform.pivot = new Vector2(0f, 0.5f);
                li.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            }
            _parentHintLabel = UIThemeConfig.CreateText(pHintPanel.transform, "Text", "", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_parentHintLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_parentHintLabel.rectTransform, 48f, 6f, 12f, 6f);

            // 6c. Прокачка шанса высокой редкости (0..5) за Осколки
            _boostActionObj = new GameObject("BoostAction", typeof(RectTransform));
            _boostActionObj.transform.SetParent(footer, false);
            UIThemeConfig.StretchFull(_boostActionObj.GetComponent<RectTransform>());

            _boostStatusLabel = UIThemeConfig.CreateText(_boostActionObj.transform, "BoostStatus", "", UITypography.Caption, new Color(0.84f, 0.76f, 1f, 1f), TextAlignmentOptions.Left, true, FontStyles.Bold);
            _boostStatusLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _boostStatusLabel.rectTransform.anchorMin = new Vector2(0f, 0.76f);
            _boostStatusLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _boostStatusLabel.rectTransform.offsetMin = Vector2.zero;
            _boostStatusLabel.rectTransform.offsetMax = Vector2.zero;

            var bPipsRow = UIThemeConfig.CreateRect(_boostActionObj.transform, "BoostPips");
            bPipsRow.anchorMin = new Vector2(0f, 0.56f);
            bPipsRow.anchorMax = new Vector2(1f, 0.74f);
            bPipsRow.offsetMin = Vector2.zero;
            bPipsRow.offsetMax = Vector2.zero;
            var bHl = bPipsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bHl.spacing = 6f;
            bHl.childControlWidth = true;
            bHl.childControlHeight = true;
            bHl.childForceExpandWidth = true;
            bHl.childForceExpandHeight = true;
            for (int i = 0; i < 5; i++)
            {
                _boostPips[i] = UIThemeConfig.CreatePanel(bPipsRow, "Pip_" + i, UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false);
            }

            var boostBtn = UIThemeConfig.CreateButton(_boostActionObj.transform, "BoostBtn", "", UITheme.AccentShard, UITheme.TextOnAccent, UITypography.Body, UITheme.AccentShardBorder);
            var bbRt = boostBtn.button.GetComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0f, 0f);
            bbRt.anchorMax = new Vector2(1f, 0.50f);
            bbRt.offsetMin = Vector2.zero;
            bbRt.offsetMax = Vector2.zero;
            _boostBtn = boostBtn.button;
            _boostBtnBg = boostBtn.bg;
            _boostBtnBorder = boostBtn.button.GetComponent<BeveledBorder>();
            _boostBtnLabel = boostBtn.label;
            UITypography.ApplyAutoSize(_boostBtnLabel, UITypography.Body, UITypography.Caption);
            _boostBtn.onClick.AddListener(OnUpgradeBoostClicked);

            var maxBadge = UIThemeConfig.CreatePanel(_boostActionObj.transform, "BoostMaxBadge", UITheme.BtnDisabledBg, UITheme.BtnDisabledBorder, false, true);
            _boostMaxBadgeObj = maxBadge.gameObject;
            var mbxRt = maxBadge.rectTransform;
            mbxRt.anchorMin = new Vector2(0f, 0f);
            mbxRt.anchorMax = new Vector2(1f, 0.50f);
            mbxRt.offsetMin = Vector2.zero;
            mbxRt.offsetMax = Vector2.zero;
            _boostMaxBadgeLabel = UIThemeConfig.CreateText(mbxRt, "Label", "", UITypography.Body, UITheme.AccentEmeraldLight, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_boostMaxBadgeLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_boostMaxBadgeLabel.rectTransform, 8f, 2f, 8f, 2f);
            _boostMaxBadgeObj.SetActive(false);
        }

        private void RebuildTreeForActiveSlot()
        {
            for (int i = 0; i < _treeObjects.Count; i++)
            {
                if (_treeObjects[i] != null)
                {
                    _treeObjects[i].SetActive(false);
                    _treeObjects[i].transform.SetParent(null, false);
                    Destroy(_treeObjects[i]);
                }
            }
            _treeObjects.Clear();
            _nodeCards.Clear();
            _connectors.Clear();
            _expBranchColLes.Clear();
            _expBranchColVls.Clear();
            _baseGrid = null;
            _baseGridLe = null;
            _baseGridRt = null;
            _baseGridNodeCount = 0;
            _expColsHl = null;
            _expColsLe = null;
            _expBranchCount = 0;

            var tree = RunSessionController.Instance?.SkillTree;
            if (tree == null || _treeContentRt == null) return;

            IReadOnlyList<SkillTreeNodeInfo> nodes = tree.GetNodesForSlot(_activeSlot);
            _baseNodesBuf.Clear();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] != null && nodes[i].IsBaseBranch) _baseNodesBuf.Add(nodes[i]);
            }

            if (string.IsNullOrEmpty(_selectedArchetypeId) && nodes.Count > 0 && nodes[0] != null)
            {
                _selectedArchetypeId = nodes[0].ArchetypeId;
            }

            PartBranch baseBranch = _activeSlot switch
            {
                PartSlotType.Hull => PartBranch.Tracked,
                PartSlotType.Turret => PartBranch.StandardTurret,
                _ => PartBranch.Kinetic
            };

            // 1. Блок базовой ветки (открыты по умолчанию)
            BuildBaseBranchSection(baseBranch, _baseNodesBuf);

            // 2. Определяем новые ветки текущей категории
            PartBranch[] expBranches = _activeSlot switch
            {
                PartSlotType.Hull => new[] { PartBranch.Walker, PartBranch.Hover },
                PartSlotType.Turret => new[] { PartBranch.TacticalTurret },
                _ => new[] { PartBranch.Plasma, PartBranch.Rocket, PartBranch.Laser }
            };

            // 3. Соединительная шина от базовой ветки к корням новых веток
            BuildBranchConnectorBus(expBranches);

            // 4. Колонки новых веток (цепочки 1 -> 2 -> 3)
            var colsGo = new GameObject("ExperimentalBranchesRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            colsGo.transform.SetParent(_treeContentRt, false);
            _treeObjects.Add(colsGo);
            var colsHl = colsGo.GetComponent<HorizontalLayoutGroup>();
            colsHl.spacing = 12f;
            colsHl.childAlignment = TextAnchor.UpperCenter;
            colsHl.childControlWidth = true;
            colsHl.childControlHeight = true;
            colsHl.childForceExpandWidth = true;
            colsHl.childForceExpandHeight = false;

            float colHeight = 40f + 3f * 128f + 2f * 26f + 16f;
            var colsLe = colsGo.GetComponent<LayoutElement>();
            colsLe.preferredHeight = colHeight;
            colsLe.minHeight = colHeight;

            _expColsHl = colsHl;
            _expColsLe = colsLe;
            _expBranchCount = expBranches.Length;

            // Для башен (1 колонка) добавляем симметричные распорки, чтобы цепочка была аккуратно по центру
            if (expBranches.Length == 1)
            {
                AddFlexSpacer(colsGo.transform, 0.25f);
            }

            for (int b = 0; b < expBranches.Length; b++)
            {
                PartBranch branch = expBranches[b];
                _branchNodesBuf.Clear();
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (nodes[i] != null && !nodes[i].IsBaseBranch && nodes[i].Branch == branch)
                    {
                        _branchNodesBuf.Add(nodes[i]);
                    }
                }
                BuildExperimentalBranchColumn(colsGo.transform, branch, _branchNodesBuf);
            }

            if (expBranches.Length == 1)
            {
                AddFlexSpacer(colsGo.transform, 0.25f);
            }

            RecalculateTreeGridMetrics(force: true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_treeContentRt);
            Canvas.ForceUpdateCanvases();
            if (_treeScrollRect != null)
            {
                _treeScrollRect.StopMovement();
                _treeScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void BuildBaseBranchSection(PartBranch baseBranch, List<SkillTreeNodeInfo> baseNodes)
        {
            Color bCol = SkillTreeService.GetBranchColor(baseBranch);
            var box = UIThemeConfig.CreatePanel(_treeContentRt, "BaseBranchBox", UITheme.BgCard, UITheme.BorderNeutral, false);
            _treeObjects.Add(box.gameObject);

            var vl = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(10, 10, 8, 10);
            vl.spacing = 8f;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            var csf = box.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Шапка базовой ветки
            var header = UIThemeConfig.CreateRect(box.transform, "Header");
            var hLe = header.gameObject.AddComponent<LayoutElement>();
            hLe.preferredHeight = 32f;
            hLe.minHeight = 32f;

            var hTitle = UIThemeConfig.CreateText(header, "BranchTitle", LocalizationService.T(SkillTreeService.GetBranchLocalizationKey(baseBranch)), UITypography.Body, bCol, TextAlignmentOptions.Left, true, FontStyles.Bold);
            hTitle.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(hTitle, UITypography.Body, UITypography.Caption);
            hTitle.rectTransform.anchorMin = new Vector2(0f, 0f);
            hTitle.rectTransform.anchorMax = new Vector2(0.56f, 1f);
            hTitle.rectTransform.offsetMin = new Vector2(2f, 0f);
            hTitle.rectTransform.offsetMax = Vector2.zero;

            var defPill = UIThemeConfig.CreatePanel(header, "DefaultBadge", new Color(0.08f, 0.28f, 0.20f, 0.96f), UIThemeConfig.HpGreen, false, true);
            defPill.rectTransform.anchorMin = new Vector2(0.56f, 0.04f);
            defPill.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            defPill.rectTransform.offsetMin = Vector2.zero;
            defPill.rectTransform.offsetMax = Vector2.zero;
            var defLbl = UIThemeConfig.CreateText(defPill.transform, "Label", LocalizationService.T("skill_tree_unlocked_default"), UITypography.Caption, UIThemeConfig.HpGreen, TextAlignmentOptions.Center, true, FontStyles.Bold);
            defLbl.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(defLbl.rectTransform, 6f, 1f, 6f, 1f);

            // Сетка карточек базовой ветки (динамическое число колонок и cellSize от реальной ширины контейнера)
            var gridGo = new GameObject("BaseGrid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement));
            gridGo.transform.SetParent(box.transform, false);

            var grid = gridGo.GetComponent<GridLayoutGroup>();
            grid.spacing = new Vector2(8f, 8f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;

            var gLe = gridGo.GetComponent<LayoutElement>();
            _baseGrid = grid;
            _baseGridLe = gLe;
            _baseGridRt = gridGo.GetComponent<RectTransform>();
            _baseGridNodeCount = baseNodes.Count;

            for (int i = 0; i < baseNodes.Count; i++)
            {
                CreateNodeCard(gridGo.transform, baseNodes[i], 112f, isGridManaged: true);
            }
        }

        private void BuildBranchConnectorBus(PartBranch[] branches)
        {
            var busGo = new GameObject("ConnectorBus", typeof(RectTransform), typeof(LayoutElement));
            busGo.transform.SetParent(_treeContentRt, false);
            _treeObjects.Add(busGo);
            var busLe = busGo.GetComponent<LayoutElement>();
            busLe.preferredHeight = 34f;
            busLe.minHeight = 34f;
            var busRt = busGo.GetComponent<RectTransform>();

            // Вертикальный ствол от центра базовой ветки вниз
            var trunk = CreateConnectorSegment(busRt, "Trunk", ConnectorLockedColor);
            trunk.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            trunk.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            trunk.rectTransform.offsetMin = new Vector2(-2f, 0f);
            trunk.rectTransform.offsetMax = new Vector2(2f, 0f);
            trunk.color = SkillTreeService.GetBranchColor(_activeSlot == PartSlotType.Hull ? PartBranch.Tracked : (_activeSlot == PartSlotType.Turret ? PartBranch.StandardTurret : PartBranch.Kinetic));

            if (branches.Length == 1)
            {
                var drop = CreateConnectorSegment(busRt, "Drop_0", ConnectorLockedColor);
                drop.rectTransform.anchorMin = new Vector2(0.5f, 0f);
                drop.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                drop.rectTransform.offsetMin = new Vector2(-2f, 0f);
                drop.rectTransform.offsetMax = new Vector2(2f, 0f);
                _connectors.Add(new ConnectorRef { Branch = branches[0], TargetArchetypeId = string.Empty, Line = drop });
                return;
            }

            // Горизонтальная шина между центрами первой и последней колонки
            float firstCenter = 0.5f / branches.Length;
            float lastCenter = 1f - firstCenter;
            var rail = CreateConnectorSegment(busRt, "Rail", ConnectorLockedColor);
            rail.rectTransform.anchorMin = new Vector2(firstCenter, 0.5f);
            rail.rectTransform.anchorMax = new Vector2(lastCenter, 0.5f);
            rail.rectTransform.offsetMin = new Vector2(-2f, -2f);
            rail.rectTransform.offsetMax = new Vector2(2f, 2f);
            rail.color = trunk.color;

            for (int i = 0; i < branches.Length; i++)
            {
                float cx = (i + 0.5f) / branches.Length;
                var drop = CreateConnectorSegment(busRt, "Drop_" + i, ConnectorLockedColor);
                drop.rectTransform.anchorMin = new Vector2(cx, 0f);
                drop.rectTransform.anchorMax = new Vector2(cx, 0.5f);
                drop.rectTransform.offsetMin = new Vector2(-2f, 0f);
                drop.rectTransform.offsetMax = new Vector2(2f, 2f);
                _connectors.Add(new ConnectorRef { Branch = branches[i], TargetArchetypeId = string.Empty, Line = drop });
            }
        }

        private void BuildExperimentalBranchColumn(Transform parent, PartBranch branch, List<SkillTreeNodeInfo> branchNodes)
        {
            Color bCol = SkillTreeService.GetBranchColor(branch);
            var col = UIThemeConfig.CreatePanel(parent, "BranchCol_" + branch, UITheme.BgCard, UITheme.BorderNeutral, false);
            var cLe = col.gameObject.AddComponent<LayoutElement>();
            cLe.flexibleWidth = 1f;
            cLe.minWidth = 80f;
            _expBranchColLes.Add(cLe);

            var vl = col.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(8, 8, 8, 8);
            vl.spacing = 0f;
            vl.childAlignment = TextAnchor.UpperCenter;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            _expBranchColVls.Add(vl);

            var hdr = UIThemeConfig.CreatePanel(col.transform, "BranchHeader", new Color(bCol.r * 0.22f, bCol.g * 0.22f, bCol.b * 0.22f, 0.96f), bCol, false, true);
            var hLe = hdr.gameObject.AddComponent<LayoutElement>();
            hLe.preferredHeight = 36f;
            hLe.minHeight = 36f;
            var hLbl = UIThemeConfig.CreateText(hdr.transform, "Label", LocalizationService.T(SkillTreeService.GetBranchLocalizationKey(branch)), UITypography.Caption, bCol, TextAlignmentOptions.Center, true, FontStyles.Bold);
            hLbl.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(hLbl.rectTransform, 6f, 2f, 6f, 2f);

            var topGap = UIThemeConfig.CreateRect(col.transform, "TopGap");
            topGap.gameObject.AddComponent<LayoutElement>().preferredHeight = 8f;

            for (int i = 0; i < branchNodes.Count; i++)
            {
                if (i > 0)
                {
                    var segHost = new GameObject("Link_" + i, typeof(RectTransform), typeof(LayoutElement));
                    segHost.transform.SetParent(col.transform, false);
                    var sLe = segHost.GetComponent<LayoutElement>();
                    sLe.preferredHeight = 26f;
                    sLe.minHeight = 26f;
                    var segRt = segHost.GetComponent<RectTransform>();

                    var line = CreateConnectorSegment(segRt, "Line", ConnectorLockedColor);
                    line.rectTransform.anchorMin = new Vector2(0.5f, 0f);
                    line.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                    line.rectTransform.offsetMin = new Vector2(-2f, 0f);
                    line.rectTransform.offsetMax = new Vector2(2f, 0f);

                    // Стрелочка-наконечник вниз
                    if (UIThemeConfig.Assets.ArrowDownIcon != null)
                    {
                        var arr = UIThemeConfig.CreateIconImage(segRt, "Arrow", UIThemeConfig.Assets.ArrowDownIcon, ConnectorLockedColor, new Vector2(14f, 14f));
                        arr.rectTransform.anchorMin = new Vector2(0.5f, 0f);
                        arr.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                        arr.rectTransform.pivot = new Vector2(0.5f, 0f);
                        arr.rectTransform.anchoredPosition = new Vector2(0f, -1f);
                        _connectors.Add(new ConnectorRef { Branch = branch, TargetArchetypeId = branchNodes[i].ArchetypeId, Line = arr });
                    }
                    _connectors.Add(new ConnectorRef { Branch = branch, TargetArchetypeId = branchNodes[i].ArchetypeId, Line = line });
                }

                CreateNodeCard(col.transform, branchNodes[i], 128f, isGridManaged: false);
            }
        }

        private void CreateNodeCard(Transform parent, SkillTreeNodeInfo node, float height, bool isGridManaged)
        {
            Color bCol = SkillTreeService.GetBranchColor(node.Branch);
            var card = UIThemeConfig.CreatePanel(parent, "Node_" + node.ArchetypeId, UIThemeConfig.SurfaceCard, bCol, true);
            LayoutElement cardLe = null;
            if (!isGridManaged)
            {
                cardLe = card.gameObject.AddComponent<LayoutElement>();
                cardLe.preferredHeight = height;
                cardLe.minHeight = height;
            }

            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.88f, 0.91f, 0.96f, 1f);
            colors.selectedColor = Color.white;
            btn.colors = colors;

            string capturedId = node.ArchetypeId;
            btn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                _selectedArchetypeId = capturedId;
                RefreshNodeVisuals();
                RefreshInspector();
            });

            var strip = UIThemeConfig.CreateRarityStrip(card.transform, bCol, 5f, 3f);

            // 3D-иконка детали слева на узле дерева (между верхом карточки и полосой pips)
            float iconSize = isGridManaged ? 52f : 64f;
            var iconPlate = UIThemeConfig.CreatePanel(card.transform, "IconPlate", new Color(bCol.r * 0.20f, bCol.g * 0.20f, bCol.b * 0.20f, 0.96f), new Color(bCol.r, bCol.g, bCol.b, 0.65f), false, true);
            var ipRt = iconPlate.rectTransform;
            ipRt.anchorMin = new Vector2(0f, 0.59f);
            ipRt.anchorMax = new Vector2(0f, 0.59f);
            ipRt.pivot = new Vector2(0f, 0.5f);
            ipRt.anchoredPosition = new Vector2(12f, 0f);
            ipRt.sizeDelta = new Vector2(iconSize, iconSize);
            Sprite partSprite = PartIconProvider.GetIcon(node.RepresentativePart);
            var iconImg = UIThemeConfig.CreateIconImage(ipRt, "PartIcon", partSprite, Color.white, new Vector2(iconSize - 4f, iconSize - 4f));
            iconImg.preserveAspect = true;
            UIThemeConfig.StretchFull(iconImg.rectTransform, 2f, 2f, 2f, 2f);
            iconImg.gameObject.SetActive(partSprite != null);

            float textLeft = 12f + iconSize + 10f;
            string title = node.RepresentativePart != null ? node.RepresentativePart.title.Get() : node.ArchetypeId;
            var titleLbl = UIThemeConfig.CreateText(card.transform, "Title", title, UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            titleLbl.textWrappingMode = TextWrappingModes.Normal;
            titleLbl.maxVisibleLines = 2;
            titleLbl.rectTransform.anchorMin = new Vector2(0f, 0.54f);
            titleLbl.rectTransform.anchorMax = new Vector2(1f, 0.94f);
            titleLbl.rectTransform.offsetMin = new Vector2(textLeft, 0f);
            titleLbl.rectTransform.offsetMax = new Vector2(-24f, 0f);

            // Правый блок (справа от иконки): чистый статус без дублирующей плашки категории
            var metaRow = UIThemeConfig.CreateRect(card.transform, "MetaRow");
            metaRow.anchorMin = new Vector2(0f, 0.21f);
            metaRow.anchorMax = new Vector2(1f, 0.54f);
            metaRow.offsetMin = new Vector2(textLeft, 0f);
            metaRow.offsetMax = new Vector2(-10f, 0f);
            var metaVl = metaRow.gameObject.AddComponent<VerticalLayoutGroup>();
            metaVl.spacing = 2f;
            metaVl.childAlignment = TextAnchor.MiddleLeft;
            metaVl.childControlWidth = true;
            metaVl.childControlHeight = true;
            metaVl.childForceExpandWidth = true;
            metaVl.childForceExpandHeight = true;

            // Статус разблокировки / цена (избыточный повтор категории убран, т.к. блок уже озаглавлен веткой)
            var statusLbl = UIThemeConfig.CreateText(metaRow, "Status", "", UITypography.Caption, UITheme.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            var stLe = statusLbl.gameObject.AddComponent<LayoutElement>();
            stLe.flexibleHeight = 1f;
            stLe.minHeight = 20f;
            statusLbl.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(statusLbl, UITypography.Body, UITypography.Caption);

            GameObject lockObj = null;
            if (UIThemeConfig.Assets.LockIcon != null)
            {
                var li = UIThemeConfig.CreateIconImage(card.transform, "LockBadge", UIThemeConfig.Assets.LockIcon, UIThemeConfig.DangerRed, new Vector2(16f, 16f));
                li.rectTransform.anchorMin = new Vector2(1f, 1f);
                li.rectTransform.anchorMax = new Vector2(1f, 1f);
                li.rectTransform.pivot = new Vector2(1f, 1f);
                li.rectTransform.anchoredPosition = new Vector2(-6f, -6f);
                lockObj = li.gameObject;
                lockObj.SetActive(false);
            }

            // 5 точек уровня прокачки шанса редкости (0..5)
            var pipsRow = UIThemeConfig.CreateRect(card.transform, "Pips");
            pipsRow.anchorMin = new Vector2(0f, 0.06f);
            pipsRow.anchorMax = new Vector2(1f, 0.20f);
            pipsRow.offsetMin = new Vector2(12f, 0f);
            pipsRow.offsetMax = new Vector2(-10f, 0f);
            var pHl = pipsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            pHl.spacing = 4f;
            pHl.childControlWidth = true;
            pHl.childControlHeight = true;
            pHl.childForceExpandWidth = true;
            pHl.childForceExpandHeight = true;

            var pips = new Image[5];
            for (int p = 0; p < 5; p++)
            {
                pips[p] = UIThemeConfig.CreatePanel(pipsRow, "P" + p, UIThemeConfig.SurfaceElevated, null, false, true);
            }

            _nodeCards.Add(new TreeNodeCardRef
            {
                ArchetypeId = node.ArchetypeId,
                Branch = node.Branch,
                IsGridManaged = isGridManaged,
                Bg = card,
                Border = card.GetComponent<BeveledBorder>(),
                BranchStrip = strip,
                IconPlateRt = ipRt,
                TitleRt = titleLbl.rectTransform,
                MetaRowRt = metaRow,
                PipsRowRt = pipsRow,
                CardLe = cardLe,
                BranchTagBg = null,
                BranchTagLabel = null,
                TitleLabel = titleLbl,
                StatusLabel = statusLbl,
                LockIconObj = lockObj,
                Pips = pips
            });
        }

        private void RecalculateTreeGridMetrics(bool force)
        {
            if (_treeAreaRt == null || _treeContentRt == null) return;

            float rawTreeW = _treeAreaRt.rect.width;
            if (rawTreeW <= 1f)
            {
                if (!force) return;
                // Безопасная оценка только до первого layout-пасса, если rect ещё не посчитан Unity.
                float estRootW = (transform is RectTransform rt && rt.rect.width > 1f) ? rt.rect.width : Screen.width;
                rawTreeW = _isStackedLayout ? (estRootW - 48f) : (estRootW * 0.56f);
            }

            if (!force && Mathf.Abs(rawTreeW - _lastTreeW) <= 1f) return;
            _lastTreeW = rawTreeW;

            // Внутренняя доступная ширина (минус padding Viewport 8+18 и Content 6+6 и Box 10+10)
            float availW = Mathf.Max(220f, rawTreeW - 58f);

            // 1. Базовая сетка (двусторонний пересчёт колонок: 1 / 2 / 3)
            float baseCardW = availW;
            float baseCardH = 96f;
            if (_baseGrid != null && _baseGridLe != null && _baseGridNodeCount > 0)
            {
                int colCount;
                if (availW >= 620f && _baseGridNodeCount >= 5)
                    colCount = 3;
                else if (availW >= 340f)
                    colCount = 2;
                else
                    colCount = 1;

                float spX = availW < 420f ? 6f : 8f;
                float spY = spX;
                baseCardW = Mathf.Max(110f, (availW - (colCount - 1) * spX) / colCount);
                baseCardH = baseCardW < 185f ? 124f : (baseCardW >= 245f ? 114f : 112f);

                _baseGrid.constraintCount = colCount;
                _baseGrid.spacing = new Vector2(spX, spY);
                _baseGrid.cellSize = new Vector2(baseCardW, baseCardH);

                int rows = Mathf.CeilToInt(_baseGridNodeCount / (float)colCount);
                float gH = rows * baseCardH + Mathf.Max(0, rows - 1) * spY;
                _baseGridLe.preferredHeight = gH;
                _baseGridLe.minHeight = gH;
            }

            // 2. Колонки экспериментальных веток
            float expColW = availW;
            float expCardH = 104f;
            if (_expColsHl != null && _expColsLe != null && _expBranchCount > 0)
            {
                float colSpacing = availW < 480f ? 6f : (availW < 620f ? 8f : 12f);
                int colPad = availW < 480f ? 4 : (availW < 620f ? 6 : 8);
                _expColsHl.spacing = colSpacing;

                expColW = (availW - (_expBranchCount - 1) * colSpacing) / _expBranchCount;
                float innerColW = expColW - colPad * 2f;
                bool compactExp = innerColW < 168f;
                expCardH = compactExp ? 140f : (innerColW >= 230f ? 132f : 128f);

                for (int i = 0; i < _expBranchColLes.Count; i++)
                {
                    if (_expBranchColLes[i] != null)
                    {
                        _expBranchColLes[i].minWidth = 72f;
                    }
                }
                for (int i = 0; i < _expBranchColVls.Count; i++)
                {
                    if (_expBranchColVls[i] != null)
                    {
                        _expBranchColVls[i].padding = new RectOffset(colPad, colPad, colPad, colPad);
                    }
                }

                float colHeight = 44f + 3f * expCardH + 2f * 26f + colPad * 2f + 4f;
                _expColsLe.preferredHeight = colHeight;
                _expColsLe.minHeight = colHeight;
            }

            // 3. Адаптация иконки и текстовых отступов внутри каждой карточки без аллокаций
            for (int i = 0; i < _nodeCards.Count; i++)
            {
                TreeNodeCardRef r = _nodeCards[i];
                if (r.IconPlateRt == null || r.TitleRt == null || r.MetaRowRt == null) continue;

                float cardW = r.IsGridManaged ? baseCardW : expColW;
                bool compact = cardW < 176f;

                if (r.CardLe != null && !r.IsGridManaged)
                {
                    r.CardLe.preferredHeight = expCardH;
                    r.CardLe.minHeight = expCardH;
                }

                if (compact)
                {
                    // Компактная вертикальная компоновка карточки для узких колонок: иконка сверху по центру
                    float iconSz = r.IsGridManaged ? 38f : 42f;
                    r.IconPlateRt.anchorMin = new Vector2(0.5f, 1f);
                    r.IconPlateRt.anchorMax = new Vector2(0.5f, 1f);
                    r.IconPlateRt.pivot = new Vector2(0.5f, 1f);
                    r.IconPlateRt.anchoredPosition = new Vector2(0f, -5f);
                    r.IconPlateRt.sizeDelta = new Vector2(iconSz, iconSz);

                    r.TitleRt.anchorMin = new Vector2(0f, 0.40f);
                    r.TitleRt.anchorMax = new Vector2(1f, 0.65f);
                    r.TitleRt.offsetMin = new Vector2(6f, 0f);
                    r.TitleRt.offsetMax = new Vector2(-6f, 0f);
                    r.TitleLabel.alignment = TextAlignmentOptions.Center;

                    r.MetaRowRt.anchorMin = new Vector2(0f, 0.17f);
                    r.MetaRowRt.anchorMax = new Vector2(1f, 0.39f);
                    r.MetaRowRt.offsetMin = new Vector2(6f, 0f);
                    r.MetaRowRt.offsetMax = new Vector2(-6f, 0f);
                    r.StatusLabel.alignment = TextAlignmentOptions.Center;

                    if (r.PipsRowRt != null)
                    {
                        r.PipsRowRt.anchorMin = new Vector2(0f, 0.05f);
                        r.PipsRowRt.anchorMax = new Vector2(1f, 0.13f);
                        r.PipsRowRt.offsetMin = new Vector2(10f, 0f);
                        r.PipsRowRt.offsetMax = new Vector2(-10f, 0f);
                    }
                }
                else
                {
                    // Стандартная горизонтальная компоновка (плавно увеличиваем иконку на широких экранах)
                    float iconSz = r.IsGridManaged
                        ? (cardW >= 245f ? 58f : 50f)
                        : (cardW >= 245f ? 70f : 60f);
                    float leftPad = cardW >= 220f ? 12f : 9f;
                    float gap = cardW >= 220f ? 10f : 7f;
                    float textLeft = leftPad + iconSz + gap;

                    r.IconPlateRt.anchorMin = new Vector2(0f, 0.54f);
                    r.IconPlateRt.anchorMax = new Vector2(0f, 0.54f);
                    r.IconPlateRt.pivot = new Vector2(0f, 0.5f);
                    r.IconPlateRt.anchoredPosition = new Vector2(leftPad, 0f);
                    r.IconPlateRt.sizeDelta = new Vector2(iconSz, iconSz);

                    r.TitleRt.anchorMin = new Vector2(0f, 0.55f);
                    r.TitleRt.anchorMax = new Vector2(1f, 0.93f);
                    r.TitleRt.offsetMin = new Vector2(textLeft, 0f);
                    r.TitleRt.offsetMax = new Vector2(-24f, 0f);
                    r.TitleLabel.alignment = TextAlignmentOptions.Left;

                    r.MetaRowRt.anchorMin = new Vector2(0f, 0.24f);
                    r.MetaRowRt.anchorMax = new Vector2(1f, 0.54f);
                    r.MetaRowRt.offsetMin = new Vector2(textLeft, 0f);
                    r.MetaRowRt.offsetMax = new Vector2(-10f, 0f);
                    r.StatusLabel.alignment = TextAlignmentOptions.Left;

                    if (r.PipsRowRt != null)
                    {
                        r.PipsRowRt.anchorMin = new Vector2(0f, 0.06f);
                        r.PipsRowRt.anchorMax = new Vector2(1f, 0.17f);
                        r.PipsRowRt.offsetMin = new Vector2(12f, 0f);
                        r.PipsRowRt.offsetMax = new Vector2(-10f, 0f);
                    }
                }
            }

            if (_baseGridRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_baseGridRt);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(_treeContentRt);
        }

        private static Image CreateConnectorSegment(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void AddFlexSpacer(Transform parent, float flexWidth)
        {
            var go = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var le = go.GetComponent<LayoutElement>();
            le.flexibleWidth = flexWidth;
            le.minWidth = 10f;
        }

        private void RefreshAllVisible()
        {
            var run = RunSessionController.Instance;
            UIThemeConfig.SetDualText(_titleLabel, LocalizationService.T("skill_tree_title"));
            long scrap = run?.HangarUpgrades?.ScrapBalance ?? (YG2.saves != null ? YG2.saves.scrapBalance : 0);
            int shards = run?.HangarUpgrades?.DroneShardsBalance ?? (YG2.saves != null ? YG2.saves.droneShards : 0);
            UIThemeConfig.SetDualText(_scrapLabel, LocalizationService.Format("scrap_currency", scrap));
            UIThemeConfig.SetDualText(_shardsLabel, LocalizationService.Format("shards_currency", shards));
            RefreshFreeShardsAdButton();

            for (int i = 0; i < 3; i++)
            {
                bool active = SlotOrder[i] == _activeSlot;
                UIThemeConfig.SetDualText(_catTabLabels[i], LocalizationService.T(CategoryTabKeys[i]));
                _catTabBgs[i].color = active ? UITheme.AccentCyan : UITheme.NavBtnBg;
                _catTabLabels[i].color = active ? UITheme.TextOnAccent : UITheme.TextPrimary;
                var tabBorder = _catTabBtns[i] != null ? _catTabBtns[i].GetComponent<BeveledBorder>() : null;
                if (tabBorder != null) tabBorder.effectColor = active ? UITheme.AccentCyanLight : UITheme.NavBtnBorder;
            }

            RefreshNodeVisuals();
            RefreshInspector();
        }

        private void RefreshFreeShardsAdButton()
        {
            if (_freeShardsAdBtn == null) return;
            var run = RunSessionController.Instance;
            bool dronesUnlocked = (run != null && run.FeatureUnlocks != null && run.FeatureUnlocks.AreDronesUnlocked) ||
                                  (YG2.saves != null && YG2.saves.dronesUnlocked);
            _freeShardsAdBtn.gameObject.SetActive(dronesUnlocked);
            if (!dronesUnlocked) return;

            var upgrades = run != null ? run.HangarUpgrades : null;
            int remaining = upgrades != null ? upgrades.GetFreeShardsAdRemainingToday() : 0;
            bool canClaim = upgrades != null && upgrades.CanClaimFreeShardsAd();
            _freeShardsAdBtn.interactable = canClaim;
            if (_freeShardsAdBg != null)
                _freeShardsAdBg.color = canClaim ? UITheme.AccentShard : UITheme.BtnDisabledBg;
            if (_freeShardsAdBorder != null)
                _freeShardsAdBorder.effectColor = canClaim ? UITheme.AccentShardBorder : UITheme.BtnDisabledBorder;
            if (_freeShardsAdLabel != null)
                _freeShardsAdLabel.color = canClaim ? UITheme.TextOnAccent : UITheme.TextMuted;
            UIThemeConfig.SetDualText(_freeShardsAdLabel, LocalizationService.Format(
                "free_shards_rv_btn",
                HangarUpgradeService.FreeShardsAdRewardAmount,
                remaining,
                HangarUpgradeService.MaxFreeShardsAdsPerDay));
        }

        private void OnFreeShardsAdClicked()
        {
            var upgrades = RunSessionController.Instance?.HangarUpgrades;
            var platform = GameBootstrapper.Instance?.Platform;
            if (upgrades == null || platform == null || platform.IsAdShowing) return;
            if (!upgrades.CanClaimFreeShardsAd()) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            platform.ShowRewarded("free_shards_rv", () =>
            {
                int granted = upgrades.ClaimFreeShardsAdReward();
                if (granted > 0)
                {
                    EventBus.Publish(new ToastEvent
                    {
                        Message = LocalizationService.Format("toast_free_shards_claimed", granted),
                        AccentColor = ShardsAccent
                    });
                }
                RefreshAllVisible();
            });
        }

        private void RefreshNodeVisuals()
        {
            var tree = RunSessionController.Instance?.SkillTree;
            if (tree == null) return;

            for (int i = 0; i < _nodeCards.Count; i++)
            {
                TreeNodeCardRef r = _nodeCards[i];
                SkillTreeNodeInfo info = tree.GetNodeInfo(r.ArchetypeId);
                if (info == null) continue;

                Color bCol = SkillTreeService.GetBranchColor(info.Branch);
                bool unlocked = tree.IsPartUnlocked(info.ArchetypeId);
                bool selected = string.Equals(info.ArchetypeId, _selectedArchetypeId, StringComparison.OrdinalIgnoreCase);
                bool parentUnlocked = string.IsNullOrEmpty(info.ParentArchetypeId) || tree.IsPartUnlocked(info.ParentArchetypeId);
                bool canUnlock = !unlocked && tree.CanUnlockPart(info.ArchetypeId);
                int boostLvl = tree.GetRarityBoostLevel(info.ArchetypeId);

                if (selected)
                {
                    r.Bg.color = UITheme.BgCardSelected;
                    if (r.Border != null) r.Border.effectColor = UITheme.AccentAmberSoft;
                }
                else if (unlocked)
                {
                    r.Bg.color = UITheme.BgCard;
                    if (r.Border != null) r.Border.effectColor = UITheme.BorderNeutral;
                }
                else if (canUnlock)
                {
                    r.Bg.color = UITheme.AccentEmeraldBg;
                    if (r.Border != null) r.Border.effectColor = UITheme.AccentEmeraldBorder;
                }
                else if (parentUnlocked)
                {
                    r.Bg.color = UITheme.BgInset;
                    if (r.Border != null) r.Border.effectColor = UITheme.BorderNeutral;
                }
                else
                {
                    r.Bg.color = UITheme.BtnDisabledBg;
                    if (r.Border != null) r.Border.effectColor = ConnectorLockedColor;
                }

                r.BranchStrip.color = unlocked ? bCol : (parentUnlocked ? new Color(bCol.r, bCol.g, bCol.b, 0.65f) : ConnectorLockedColor);
                r.TitleLabel.color = unlocked ? UIThemeConfig.TextPrimary : (parentUnlocked ? new Color(0.86f, 0.90f, 0.96f, 1f) : UIThemeConfig.TextSecondary);

                if (r.LockIconObj != null) r.LockIconObj.SetActive(!unlocked);

                if (unlocked)
                {
                    UIThemeConfig.SetDualText(r.StatusLabel, LocalizationService.T("skill_tree_status_unlocked"));
                    r.StatusLabel.color = UIThemeConfig.HpGreen;
                }
                else if (parentUnlocked)
                {
                    UIThemeConfig.SetDualText(r.StatusLabel, LocalizationService.Format("skill_tree_scrap_cost_short", info.UnlockCostScrap));
                    r.StatusLabel.color = canUnlock ? UIThemeConfig.ScrapGold : UIThemeConfig.ActionAmber;
                }
                else
                {
                    UIThemeConfig.SetDualText(r.StatusLabel, LocalizationService.T("skill_tree_status_locked"));
                    r.StatusLabel.color = UIThemeConfig.TextDisabled;
                }

                for (int p = 0; p < r.Pips.Length; p++)
                {
                    bool filled = unlocked && p < boostLvl;
                    r.Pips[p].color = filled
                        ? (boostLvl >= SkillTreeService.MaxRarityBoostLevel ? UIThemeConfig.ScrapGold : ShardsAccent)
                        : new Color(0.16f, 0.21f, 0.29f, 0.92f);
                }
            }

            // Окраска соединительных линий
            for (int i = 0; i < _connectors.Count; i++)
            {
                ConnectorRef c = _connectors[i];
                if (c.Line == null) continue;
                Color bCol = SkillTreeService.GetBranchColor(c.Branch);

                bool lit;
                if (string.IsNullOrEmpty(c.TargetArchetypeId))
                {
                    // Шина от базовой ветки к корню новой ветки подсвечивается, если хотя бы первый узел ветки открыт
                    lit = IsAnyNodeUnlockedInBranch(tree, c.Branch);
                }
                else
                {
                    lit = tree.IsPartUnlocked(c.TargetArchetypeId);
                }
                c.Line.color = lit ? bCol : ConnectorLockedColor;
            }
        }

        private bool IsAnyNodeUnlockedInBranch(SkillTreeService tree, PartBranch branch)
        {
            IReadOnlyList<SkillTreeNodeInfo> nodes = tree.GetNodesForSlot(_activeSlot);
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] != null && nodes[i].Branch == branch && tree.IsPartUnlocked(nodes[i].ArchetypeId))
                    return true;
            }
            return false;
        }

        private void RefreshInspector()
        {
            var tree = RunSessionController.Instance?.SkillTree;
            SkillTreeNodeInfo info = (tree != null && !string.IsNullOrEmpty(_selectedArchetypeId))
                ? tree.GetNodeInfo(_selectedArchetypeId)
                : null;

            bool hasNode = info != null && info.RepresentativePart != null;
            _inspEmptyHintObj.SetActive(!hasNode);
            _inspContentObj.SetActive(hasNode);
            if (!hasNode)
            {
                UIThemeConfig.SetDualText(_inspEmptyHintLabel, LocalizationService.T("skill_tree_select_hint"));
                return;
            }

            Color bCol = SkillTreeService.GetBranchColor(info.Branch);
            Color rarCol = RarityStyles.GetUiColor(_selectedRarity);
            TankPartData rep = info.RepresentativePart;

            if (_inspBorder != null) _inspBorder.effectColor = UITheme.BorderStrong;

            if (_inspIconFrame != null)
            {
                _inspIconFrame.color = new Color(rarCol.r * 0.20f, rarCol.g * 0.20f, rarCol.b * 0.20f, 0.96f);
                var ib = _inspIconFrame.GetComponent<BeveledBorder>();
                if (ib != null) ib.effectColor = rarCol;
            }
            if (_inspIconImg != null)
            {
                Sprite inspSp = PartIconProvider.GetIcon(rep);
                _inspIconImg.sprite = inspSp;
                _inspIconImg.gameObject.SetActive(inspSp != null);
            }

            UIThemeConfig.SetDualText(_inspTitleLabel, rep.title.Get());
            UIThemeConfig.SetDualText(_inspBranchPillLabel, LocalizationService.T(SkillTreeService.GetBranchLocalizationKey(info.Branch)));
            _inspBranchPillBg.color = new Color(bCol.r * 0.20f, bCol.g * 0.20f, bCol.b * 0.20f, 0.94f);
            if (_inspBranchPillBorder != null) _inspBranchPillBorder.effectColor = new Color(bCol.r, bCol.g, bCol.b, 0.72f);
            _inspBranchPillLabel.color = bCol;

            UIThemeConfig.SetDualText(_inspRarityHeaderLabel, LocalizationService.T("skill_tree_rarity_header"));
            UIThemeConfig.SetDualText(_inspSelectedRarityLabel, LocalizationService.T("rarity_" + _selectedRarity));
            _inspSelectedRarityLabel.color = rarCol;

            // Кнопки переключения 6 редкостей
            for (int i = 0; i < 6; i++)
            {
                Rarity r = AllRarities[i];
                Color c = RarityStyles.GetUiColor(r);
                bool active = r == _selectedRarity;
                UIThemeConfig.SetDualText(_rarityLabels[i], LocalizationService.T("rarity_short_" + r));
                _rarityBgs[i].color = active ? c : new Color(c.r * 0.16f, c.g * 0.16f, c.b * 0.16f, 0.94f);
                if (_rarityBorders[i] != null) _rarityBorders[i].effectColor = active ? Color.white : c;
                float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                _rarityLabels[i].color = active ? (lum > 0.58f ? UIThemeConfig.TextOnLight : Color.white) : c;
            }

            // Получение реальных характеристик выбранной редкости (сначала агрегируем в _statAggMap)
            TankPartData previewPart = tree.GetPreviewPartAndScale(info.ArchetypeId, _selectedRarity, out float scaleRatio, out bool isExactAsset);
            bool showScaledNote = !isExactAsset && previewPart != null;
            _inspScaledNoteLabel.gameObject.SetActive(showScaledNote);
            if (showScaledNote)
            {
                UIThemeConfig.SetDualText(_inspScaledNoteLabel, LocalizationService.T("skill_tree_rarity_scaled_note"));
            }

            BuildInspectorStatsRows(previewPart, scaleRatio, isExactAsset);

            // Краткая сводка в шапке инспектора: если описание — сырой список статов (часто с дублями Регенерации в ассетах),
            // формируем чистую агрегированную строку из _statAggMap под выбранную редкость.
            string rawDesc = StripMythicAndFirstStatLine(rep.description.Get());
            UIThemeConfig.SetDualText(_inspDescLabel, ResolveInspectorSummary(rawDesc, previewPart, scaleRatio, isExactAsset));

            // Отдельный блок «Мифический бонус» (виден ВСЕГДА!)
            UIThemeConfig.SetDualText(_mythicHeaderLabel, LocalizationService.T("skill_tree_mythic_header"));
            ResolveMythicTexts(info, out string mythTitle, out string mythDesc);
            UIThemeConfig.SetDualText(_mythicTitleLabel, mythTitle);
            UIThemeConfig.SetDualText(_mythicDescLabel, mythDesc);

            // Нижний блок действий
            bool unlocked = tree.IsPartUnlocked(info.ArchetypeId);
            string parentId = info.ParentArchetypeId;
            bool parentUnlocked = string.IsNullOrEmpty(parentId) || tree.IsPartUnlocked(parentId);
            bool isTv = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;
            bool canRedirectToShop = !isTv && _onOpenShopSection != null;
            if (_scrapPlusBadge != null) _scrapPlusBadge.SetActive(canRedirectToShop);
            if (_scrapPillBtn != null) _scrapPillBtn.interactable = canRedirectToShop;
            if (_shardsPlusBadge != null) _shardsPlusBadge.SetActive(canRedirectToShop);
            if (_shardsPillBtn != null) _shardsPillBtn.interactable = canRedirectToShop;

            _unlockOpensShop = false;
            _boostOpensShop = false;

            _unlockActionObj.SetActive(!unlocked && parentUnlocked);
            _parentHintObj.SetActive(!unlocked && !parentUnlocked);
            _boostActionObj.SetActive(unlocked);

            if (!unlocked && parentUnlocked)
            {
                int cost = info.UnlockCostScrap;
                bool canUnlock = tree.CanUnlockPart(info.ArchetypeId);
                if (canUnlock || !canRedirectToShop)
                {
                    _unlockBtn.interactable = canUnlock;
                    _unlockBtnBg.color = canUnlock ? UITheme.AccentEmerald : UITheme.BtnDisabledBg;
                    if (_unlockBtnBorder != null) _unlockBtnBorder.effectColor = canUnlock ? UITheme.AccentEmeraldBorder : UITheme.BtnDisabledBorder;
                    _unlockBtnLabel.color = canUnlock ? UITheme.TextOnAccent : UITheme.TextMuted;
                    UIThemeConfig.SetDualText(_unlockBtnLabel, LocalizationService.Format("skill_tree_unlock_btn", cost));
                }
                else
                {
                    long scrapBal = YG2.saves != null ? YG2.saves.scrapBalance : 0;
                    long deficit = Math.Max(1L, cost - scrapBal);
                    _unlockOpensShop = true;
                    _unlockBtn.interactable = true;
                    _unlockBtnBg.color = UITheme.AccentAmberBg;
                    if (_unlockBtnBorder != null) _unlockBtnBorder.effectColor = UITheme.AccentAmberBorder;
                    _unlockBtnLabel.color = UITheme.AccentAmberSoft;
                    UIThemeConfig.SetDualText(_unlockBtnLabel, LocalizationService.Format("deficit_scrap_to_shop", deficit));
                }
                if (_unlockHintLabel != null)
                {
                    UIThemeConfig.SetDualText(_unlockHintLabel, LocalizationService.T("skill_tree_status_available"));
                    _unlockHintLabel.color = canUnlock ? UIThemeConfig.HpGreen : UIThemeConfig.ActionAmber;
                }
            }
            else if (!unlocked && !parentUnlocked)
            {
                SkillTreeNodeInfo pInfo = tree.GetNodeInfo(parentId);
                string parentName = (pInfo != null && pInfo.RepresentativePart != null)
                    ? pInfo.RepresentativePart.title.Get()
                    : parentId;
                UIThemeConfig.SetDualText(_parentHintLabel, LocalizationService.Format("skill_tree_unlock_parent_hint", parentName));
            }
            else
            {
                int lvl = tree.GetRarityBoostLevel(info.ArchetypeId);
                int pctBonus = Mathf.RoundToInt(lvl * SkillTreeService.RarityBoostPerLevel * 100f);
                UIThemeConfig.SetDualText(_boostStatusLabel, LocalizationService.Format("skill_tree_boost_label", lvl, pctBonus));

                for (int i = 0; i < 5; i++)
                {
                    bool filled = i < lvl;
                    _boostPips[i].color = filled
                        ? (lvl >= SkillTreeService.MaxRarityBoostLevel ? UIThemeConfig.ScrapGold : ShardsAccent)
                        : UIThemeConfig.SurfaceElevated;
                }

                bool isMax = lvl >= SkillTreeService.MaxRarityBoostLevel;
                _boostBtn.gameObject.SetActive(!isMax);
                _boostMaxBadgeObj.SetActive(isMax);
                if (isMax)
                {
                    UIThemeConfig.SetDualText(_boostMaxBadgeLabel, LocalizationService.T("skill_tree_boost_max"));
                }
                else
                {
                    int shardCost = tree.GetRarityUpgradeCostShards(info.ArchetypeId);
                    bool canUp = tree.CanUpgradeRarityBoost(info.ArchetypeId);
                    if (canUp || !canRedirectToShop)
                    {
                        _boostBtn.interactable = canUp;
                        _boostBtnBg.color = canUp ? UITheme.AccentShard : UITheme.BtnDisabledBg;
                        if (_boostBtnBorder != null) _boostBtnBorder.effectColor = canUp ? UITheme.AccentShardBorder : UITheme.BtnDisabledBorder;
                        _boostBtnLabel.color = canUp ? UITheme.TextOnAccent : UITheme.TextMuted;
                        UIThemeConfig.SetDualText(_boostBtnLabel, LocalizationService.Format("skill_tree_boost_btn", shardCost));
                    }
                    else
                    {
                        int shardsBal = YG2.saves != null ? Mathf.Max(0, YG2.saves.droneShards) : 0;
                        int deficit = Mathf.Max(1, shardCost - shardsBal);
                        _boostOpensShop = true;
                        _boostBtn.interactable = true;
                        _boostBtnBg.color = UITheme.AccentShardBg;
                        if (_boostBtnBorder != null) _boostBtnBorder.effectColor = UITheme.AccentShardBorder;
                        _boostBtnLabel.color = UITheme.AccentShardLight;
                        UIThemeConfig.SetDualText(_boostBtnLabel, LocalizationService.Format("deficit_shards_to_shop", deficit));
                    }
                }
            }
        }

        private void BuildInspectorStatsRows(TankPartData part, float scaleRatio, bool isExactAsset)
        {
            for (int i = 0; i < _statRows.Count; i++)
            {
                if (_statRows[i] != null)
                {
                    _statRows[i].SetActive(false);
                    _statRows[i].transform.SetParent(null, false);
                    Destroy(_statRows[i]);
                }
            }
            _statRows.Clear();
            if (part == null || _inspStatsContentRt == null) return;

            _statAggMap.Clear();
            if (part.mods != null)
            {
                for (int i = 0; i < part.mods.Count; i++)
                {
                    StatModifier m = part.mods[i];
                    float val = isExactAsset ? m.value : (m.value * scaleRatio);
                    if (_statAggMap.TryGetValue(m.type, out float oldVal))
                        _statAggMap[m.type] = oldVal + val;
                    else
                        _statAggMap[m.type] = val;
                }
            }

            // Базовые параметры корпуса / башни из TankHullData / TankTurretData (как в RunStatsCalculator)
            if (part is TankHullData hull)
            {
                AddStatRow(LocalizationService.T("skill_tree_stat_base_hp"), Mathf.RoundToInt(hull.baseMaxHp).ToString(), UIThemeConfig.TextSecondary, isLabelVal: false);
                AddStatRow(LocalizationService.T("skill_tree_stat_base_speed"), hull.baseMoveSpeed.ToString("0.0"), UIThemeConfig.TextSecondary, isLabelVal: false);
            }
            else if (part is TankTurretData turret)
            {
                AddStatRow(LocalizationService.T("skill_tree_stat_base_turn"), Mathf.RoundToInt(turret.baseTurnSpeed).ToString(), UIThemeConfig.TextSecondary, isLabelVal: false);
                if (turret.tacticalBehavior == TacticalTurretBehavior.TwinSync)
                {
                    AddStatRow(LocalizationService.T("skill_tree_stat_echo_dmg"), $"{Mathf.RoundToInt(turret.echoDamageMultiplier * 100f)}%", UIThemeConfig.TacticalCyan, isLabelVal: false);
                }
                else if (turret.tacticalBehavior == TacticalTurretBehavior.PulseCore)
                {
                    AddStatRow(LocalizationService.T("skill_tree_stat_pulse_rad"), $"{turret.pulseRadius:0.0}m", UIThemeConfig.TacticalCyan, isLabelVal: false);
                    AddStatRow(LocalizationService.T("skill_tree_stat_pulse_dmg"), $"x{turret.pulseDamageMultiplier:0.0}", UIThemeConfig.TacticalCyan, isLabelVal: false);
                }
                else if (turret.tacticalBehavior == TacticalTurretBehavior.Orbital)
                {
                    AddStatRow(LocalizationService.T("skill_tree_stat_orbital_cd"), $"{turret.orbitalIntervalSeconds:0.0}s", UIThemeConfig.TacticalCyan, isLabelVal: false);
                    AddStatRow(LocalizationService.T("skill_tree_stat_orbital_dmg"), $"x{turret.orbitalDamageMultiplier:0.0}", UIThemeConfig.TacticalCyan, isLabelVal: false);
                }
            }

            TankWeaponData weapon = part as TankWeaponData;
            bool isLaser = weapon != null && IsLaserWeapon(weapon);
            bool isRail = weapon != null && weapon.fireMode == WeaponFireMode.HitscanRailBeam && !isLaser;
            bool isInstant = isRail || isLaser;

            Color rarCol = RarityStyles.GetUiColor(_selectedRarity);
            foreach (StatType t in Enum.GetValues(typeof(StatType)))
            {
                bool hasMod = _statAggMap.TryGetValue(t, out float val);
                bool isOverride = (isInstant && t == StatType.ProjectileSpeed)
                                  || (isInstant && t == StatType.Pierce)
                                  || (isInstant && t == StatType.Projectiles);
                if (!hasMod && !isOverride) continue;

                string valText;
                bool isTextLabel = false;
                Color valColor = rarCol;

                if (isInstant && t == StatType.ProjectileSpeed)
                {
                    // Рельсовая пушка и лазеры — мгновенный луч (без символа ∞).
                    valText = LocalizationService.T("stat_val_instant");
                    isTextLabel = true;
                }
                else if (isRail && t == StatType.Pierce)
                {
                    valText = LocalizationService.T("stat_val_pierce_all");
                    isTextLabel = true;
                }
                else if (isLaser && t == StatType.Pierce)
                {
                    // У лазеров по умолчанию нет пробития (модификаторы StatType.Pierce в NewWeaponsLaserRig не учитываются).
                    valText = "0";
                    valColor = UIThemeConfig.TextSecondary;
                }
                else if (weapon != null && t == StatType.Projectiles)
                {
                    int projCount = ResolveWeaponProjectileCount(weapon, val);
                    valText = projCount.ToString();
                }
                else
                {
                    if (!isExactAsset && (t == StatType.MaxHp || t == StatType.Projectiles || t == StatType.Pierce))
                        val = Mathf.Round(val);
                    else if (t == StatType.MaxHp)
                        val = Mathf.Round(val);

                    valColor = val < -0.0001f ? UIThemeConfig.DangerRed : (val > 0.0001f ? rarCol : UIThemeConfig.TextSecondary);
                    valText = FormatStatModifierValue(t, val);
                }

                AddStatRow(StatModifier.GetStatDisplayName(t), valText, valColor, isTextLabel);
            }

            if (weapon != null)
            {
                BuildWeaponTraitsBlock(weapon);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_inspStatsContentRt);
            Canvas.ForceUpdateCanvases();
            if (_inspStatsScrollRect != null)
            {
                _inspStatsScrollRect.StopMovement();
                _inspStatsScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void AddStatRow(string label, string valueText, Color valueColor, bool isLabelVal)
        {
            var rowGo = new GameObject("StatRow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            rowGo.transform.SetParent(_inspStatsContentRt, false);
            var rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0f, 30f);

            var rowBg = rowGo.GetComponent<Image>();
            bool isOdd = (_statRows.Count & 1) == 1;
            rowBg.color = isOdd ? new Color(1f, 1f, 1f, 0.035f) : new Color(0f, 0f, 0f, 0f);
            rowBg.raycastTarget = false;

            var le = rowGo.GetComponent<LayoutElement>();
            le.preferredHeight = 30f;
            le.minHeight = 28f;

            var nameTmp = UIThemeConfig.CreateText(rowGo.transform, "Name", label, UITypography.Caption, UITheme.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            nameTmp.textWrappingMode = TextWrappingModes.NoWrap;
            nameTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
            nameTmp.rectTransform.anchorMax = new Vector2(0.66f, 1f);
            nameTmp.rectTransform.offsetMin = new Vector2(8f, 0f);
            nameTmp.rectTransform.offsetMax = new Vector2(-4f, 0f);

            TMP_Text valTmp = isLabelVal
                ? UIThemeConfig.CreateText(rowGo.transform, "Val", valueText, UITypography.Caption, valueColor, TextAlignmentOptions.Right, true, FontStyles.Bold)
                : UIThemeConfig.CreateDigitsText(rowGo.transform, "Val", valueText, UITypography.Caption, valueColor, TextAlignmentOptions.Right);
            valTmp.textWrappingMode = TextWrappingModes.NoWrap;
            valTmp.rectTransform.anchorMin = new Vector2(0.66f, 0f);
            valTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
            valTmp.rectTransform.offsetMin = new Vector2(4f, 0f);
            valTmp.rectTransform.offsetMax = new Vector2(-8f, 0f);

            _statRows.Add(rowGo);
        }

        private void BuildWeaponTraitsBlock(TankWeaponData weapon)
        {
            if (weapon == null || _inspStatsContentRt == null) return;

            var traits = new List<(string locKey, Color accent)>(6);
            bool isLaser = IsLaserWeapon(weapon);
            bool isRail = weapon.fireMode == WeaponFireMode.HitscanRailBeam && !isLaser;
            bool isInstant = isRail || isLaser;

            bool hasSplashMod = HasPositiveStatMod(weapon, StatType.BlastRadius);
            bool hasPierceMod = HasPositiveStatMod(weapon, StatType.Pierce);

            Color colWarn = UIThemeConfig.ActionAmber;
            Color colPos = UIThemeConfig.HpGreen;
            Color colTech = UIThemeConfig.TacticalCyan;

            // 1. Снаряды / масштабирование от +Projectiles
            if (isRail)
            {
                traits.Add(("wtrait_fixed_1_beam", colWarn));
                traits.Add(("wtrait_no_proj_scale", colWarn));
                traits.Add(("wtrait_instant_beam", colTech));
                traits.Add(("wtrait_pierce_inf", colPos));
                traits.Add(("wtrait_no_splash", colWarn));
            }
            else if (weapon.fireArchetype == WeaponFireArchetype.LaserBeam)
            {
                traits.Add(("wtrait_fixed_1_beam", colWarn));
                traits.Add(("wtrait_no_proj_scale", colWarn));
                traits.Add(("wtrait_instant_beam", colTech));
                traits.Add(("wtrait_heat_ramp", colTech));
                traits.Add(("wtrait_no_pierce", colWarn));
                traits.Add(("wtrait_no_splash", colWarn));
            }
            else if (weapon.fireArchetype == WeaponFireArchetype.LaserBurst)
            {
                traits.Add(("wtrait_fixed_burst_3", colTech));
                traits.Add(("wtrait_no_proj_scale", colWarn));
                traits.Add(("wtrait_instant_beam", colTech));
                traits.Add(("wtrait_no_pierce", colWarn));
                traits.Add(("wtrait_no_splash", colWarn));
            }
            else if (weapon.fireArchetype == WeaponFireArchetype.LaserPrism)
            {
                traits.Add(("wtrait_prism_split", colTech));
                traits.Add(("wtrait_no_proj_scale", colWarn));
                traits.Add(("wtrait_instant_beam", colTech));
                traits.Add(("wtrait_no_pierce", colWarn));
                traits.Add(("wtrait_no_splash", colWarn));
            }
            else
            {
                traits.Add(("wtrait_scales_proj", colPos));

                switch (weapon.fireArchetype)
                {
                    case WeaponFireArchetype.PlasmaPulse:
                        traits.Add(("wtrait_pulse_bolt", colTech));
                        traits.Add((hasSplashMod ? "wtrait_splash_blast" : "wtrait_no_splash", hasSplashMod ? colPos : colWarn));
                        break;
                    case WeaponFireArchetype.PlasmaMortar:
                        traits.Add(("wtrait_heavy_mortar", colTech));
                        traits.Add(("wtrait_splash_blast", colPos));
                        break;
                    case WeaponFireArchetype.PlasmaArc:
                        traits.Add(("wtrait_wide_arc", colTech));
                        traits.Add(("wtrait_pierce_arc", colPos));
                        traits.Add(("wtrait_no_splash", colWarn));
                        break;
                    case WeaponFireArchetype.RocketSwarm:
                        traits.Add(("wtrait_homing", colTech));
                        traits.Add(("wtrait_splash_blast", colPos));
                        break;
                    case WeaponFireArchetype.RocketHunter:
                        traits.Add(("wtrait_homing", colTech));
                        traits.Add(("wtrait_priority_boss", colTech));
                        traits.Add(("wtrait_splash_blast", colPos));
                        break;
                    case WeaponFireArchetype.RocketSalvo:
                        traits.Add(("wtrait_fan_salvo", colTech));
                        traits.Add(("wtrait_knockback", colTech));
                        traits.Add(("wtrait_splash_blast", colPos));
                        break;
                    default:
                        if (weapon.fireMode == WeaponFireMode.BuckshotSpread)
                            traits.Add(("wtrait_buckshot", colTech));
                        else if (weapon.fireMode == WeaponFireMode.AlternatingDuplex)
                            traits.Add(("wtrait_dual_alt", colTech));
                        else if (weapon.fireMode == WeaponFireMode.RotaryGatling)
                            traits.Add(("wtrait_rotary", colTech));

                        if (hasPierceMod)
                            traits.Add(("wtrait_pierce_arc", colPos));
                        traits.Add((hasSplashMod ? "wtrait_splash_blast" : "wtrait_no_splash", hasSplashMod ? colPos : colWarn));
                        break;
                }
            }

            if (traits.Count == 0) return;

            var spacer = UIThemeConfig.CreateRect(_inspStatsContentRt, "TraitsSpacer");
            var spLe = spacer.gameObject.AddComponent<LayoutElement>();
            spLe.preferredHeight = 6f;
            spLe.minHeight = 6f;
            _statRows.Add(spacer.gameObject);

            var hdrGo = new GameObject("WeaponTraitsHeader", typeof(RectTransform), typeof(LayoutElement));
            hdrGo.transform.SetParent(_inspStatsContentRt, false);
            var hLe = hdrGo.GetComponent<LayoutElement>();
            hLe.preferredHeight = 26f;
            hLe.minHeight = 24f;
            var hdrTmp = UIThemeConfig.CreateText(hdrGo.transform, "Label", LocalizationService.T("skill_tree_weapon_traits_header"), UITypography.Caption, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            hdrTmp.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(hdrTmp.rectTransform, 2f, 0f, 2f, 0f);
            _statRows.Add(hdrGo);

            for (int i = 0; i < traits.Count; i++)
            {
                var (locKey, accent) = traits[i];
                var pill = UIThemeConfig.CreatePanel(
                    _inspStatsContentRt,
                    "Trait_" + locKey,
                    new Color(accent.r * 0.16f, accent.g * 0.16f, accent.b * 0.16f, 0.94f),
                    new Color(accent.r, accent.g, accent.b, 0.72f),
                    false,
                    true);
                var pLe = pill.gameObject.AddComponent<LayoutElement>();
                pLe.preferredHeight = 32f;
                pLe.minHeight = 28f;

                var strip = UIThemeConfig.CreateRarityStrip(pill.transform, accent, 4f, 2f);
                strip.gameObject.name = "AccentBar";

                var lbl = UIThemeConfig.CreateText(pill.transform, "Text", LocalizationService.T(locKey), UITypography.Caption, accent, TextAlignmentOptions.Left, true, FontStyles.Bold);
                lbl.textWrappingMode = TextWrappingModes.Normal;
                UIThemeConfig.StretchFull(lbl.rectTransform, 12f, 2f, 8f, 2f);

                _statRows.Add(pill.gameObject);
            }
        }

        private static bool HasPositiveStatMod(TankPartData part, StatType type)
        {
            if (part == null || part.mods == null) return false;
            for (int i = 0; i < part.mods.Count; i++)
            {
                if (part.mods[i].type == type && part.mods[i].value > 0.01f)
                    return true;
            }
            return false;
        }

        private static GameObject CreateHeaderPlusBadge(Transform parent, Color bgColor, Color glyphColor)
        {
            var badge = UIThemeConfig.CreatePanel(parent, "PlusBadge", bgColor, null, false, true);
            badge.raycastTarget = false;
            var rt = badge.rectTransform;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-7f, 0f);
            rt.sizeDelta = new Vector2(26f, 26f);
            var txt = UIThemeConfig.CreateDigitsText(rt, "PlusTxt", "+", UITypography.Body, glyphColor, TextAlignmentOptions.Center);
            txt.raycastTarget = false;
            UIThemeConfig.StretchFull(txt.rectTransform);
            return badge.gameObject;
        }

        private void OnUnlockClicked()
        {
            if (_unlockOpensShop && _onOpenShopSection != null)
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                Hide();
                _onOpenShopSection.Invoke(ShopFocusSection.Scrap);
                return;
            }

            var tree = RunSessionController.Instance?.SkillTree;
            if (tree == null || string.IsNullOrEmpty(_selectedArchetypeId)) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            if (tree.UnlockPart(_selectedArchetypeId))
            {
                SkillTreeNodeInfo info = tree.GetNodeInfo(_selectedArchetypeId);
                string title = (info != null && info.RepresentativePart != null)
                    ? info.RepresentativePart.title.Get()
                    : _selectedArchetypeId;
                EventBus.Publish(new ToastEvent
                {
                    Message = LocalizationService.Format("skill_tree_unlocked_toast", title),
                    AccentColor = UIThemeConfig.HpGreen
                });
                RefreshAllVisible();
            }
        }

        private void OnUpgradeBoostClicked()
        {
            if (_boostOpensShop && _onOpenShopSection != null)
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                Hide();
                _onOpenShopSection.Invoke(ShopFocusSection.Shards);
                return;
            }

            var tree = RunSessionController.Instance?.SkillTree;
            if (tree == null || string.IsNullOrEmpty(_selectedArchetypeId)) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            if (tree.UpgradeRarityBoost(_selectedArchetypeId))
            {
                SkillTreeNodeInfo info = tree.GetNodeInfo(_selectedArchetypeId);
                string title = (info != null && info.RepresentativePart != null)
                    ? info.RepresentativePart.title.Get()
                    : _selectedArchetypeId;
                int newLvl = tree.GetRarityBoostLevel(_selectedArchetypeId);
                EventBus.Publish(new ToastEvent
                {
                    Message = LocalizationService.Format("skill_tree_boosted_toast", title, newLvl),
                    AccentColor = ShardsAccent
                });
                RefreshAllVisible();
            }
        }

        private static void ResolveMythicTexts(SkillTreeNodeInfo info, out string mythicTitle, out string mythicDesc)
        {
            if (info != null && info.MythicAbility != MythicAbilityId.None)
            {
                string titleKey = "mythic_title_" + info.MythicAbility;
                string descKey = "mythic_desc_" + info.MythicAbility;
                string t = LocalizationService.T(titleKey);
                string d = LocalizationService.T(descKey);
                if (!string.Equals(t, titleKey, StringComparison.Ordinal) && !string.Equals(d, descKey, StringComparison.Ordinal))
                {
                    mythicTitle = t;
                    mythicDesc = d;
                    return;
                }
            }

            mythicTitle = string.Empty;
            mythicDesc = LocalizationService.T("skill_tree_mythic_none");
        }

        private string ResolveInspectorSummary(string rawDesc, TankPartData previewPart, float scaleRatio, bool isExactAsset)
        {
            if (previewPart != null && _statAggMap.Count > 0 && LooksLikeRawStatList(rawDesc))
            {
                var sb = new System.Text.StringBuilder(96);
                foreach (StatType t in Enum.GetValues(typeof(StatType)))
                {
                    if (!_statAggMap.TryGetValue(t, out float val)) continue;
                    if (!isExactAsset && (t == StatType.MaxHp || t == StatType.Projectiles || t == StatType.Pierce))
                        val = Mathf.Round(val);
                    else if (t == StatType.MaxHp)
                        val = Mathf.Round(val);

                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(FormatStatModifierValue(t, val));
                    sb.Append(' ');
                    sb.Append(StatModifier.GetStatDisplayName(t));
                }
                if (sb.Length > 0) return sb.ToString();
            }
            return rawDesc;
        }

        private static bool LooksLikeRawStatList(string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            string trimmed = text.TrimStart();
            if (trimmed.Length < 2) return false;
            return (trimmed[0] == '+' || trimmed[0] == '-') && char.IsDigit(trimmed[1]);
        }

        private static string StripMythicAndFirstStatLine(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string cleaned = raw;
            int colorTagIdx = cleaned.IndexOf("<color=", StringComparison.OrdinalIgnoreCase);
            if (colorTagIdx >= 0)
            {
                cleaned = cleaned.Substring(0, colorTagIdx);
            }
            cleaned = cleaned.Trim();
            int nl = cleaned.IndexOf('\n');
            if (nl >= 0 && nl + 1 < cleaned.Length)
            {
                string secondPart = cleaned.Substring(nl + 1).Trim();
                if (!string.IsNullOrEmpty(secondPart)) return secondPart;
            }
            return cleaned;
        }

        private static bool IsLaserWeapon(TankWeaponData weapon)
        {
            if (weapon == null) return false;
            return weapon.fireArchetype == WeaponFireArchetype.LaserBeam
                || weapon.fireArchetype == WeaponFireArchetype.LaserBurst
                || weapon.fireArchetype == WeaponFireArchetype.LaserPrism;
        }

        private static int ResolveWeaponProjectileCount(TankWeaponData weapon, float bonusValue)
        {
            if (weapon != null)
            {
                if (weapon.fireMode == WeaponFireMode.HitscanRailBeam) return 1;
                switch (weapon.fireArchetype)
                {
                    case WeaponFireArchetype.LaserBeam: return 1;
                    case WeaponFireArchetype.LaserBurst: return 3;
                    case WeaponFireArchetype.LaserPrism: return 3;
                    case WeaponFireArchetype.RocketSwarm: return Mathf.Max(3, 1 + Mathf.RoundToInt(bonusValue));
                    case WeaponFireArchetype.RocketSalvo: return Mathf.Max(4, 1 + Mathf.RoundToInt(bonusValue));
                }
            }
            int count = Mathf.Max(1, 1 + Mathf.RoundToInt(bonusValue));
            if (weapon != null && weapon.fireMode == WeaponFireMode.BuckshotSpread && count < 3)
            {
                count = 3;
            }
            return count;
        }

        private static string FormatStatModifierValue(StatType t, float val)
        {
            var m = new StatModifier
            {
                type = t,
                value = val,
                isPercent = Mathf.Abs(val) < 1.5f &&
                            t != StatType.MaxHp && t != StatType.MoveSpeed &&
                            t != StatType.Projectiles && t != StatType.Pierce &&
                            t != StatType.MagnetRadius && t != StatType.BlastRadius && t != StatType.Regen
            };
            // Особый случай: сильные процентные бонусы урона/скорострельности/поворота (например +200%, +300%)
            if (t == StatType.Damage || t == StatType.FireRate || t == StatType.TurnSpeed || t == StatType.ProjectileSpeed)
            {
                m.isPercent = true;
            }
            return m.FormatValueSigned();
        }
    }
}
