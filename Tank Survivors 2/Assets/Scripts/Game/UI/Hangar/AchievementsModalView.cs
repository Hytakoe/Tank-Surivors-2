using System.Text;
using Game.Core;
using Game.Meta;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Hangar
{
    /// <summary>
    /// Процедурное окно «Достижения» в стиле ангара:
    /// - Шапка: прогресс основных (X / 14 (%)), кнопка «Забрать всё», плашка «Звание в лидерборде».
    /// - Карточки поднимаются вверх, если доступна награда; секретные скрыты до разблокировки.
    /// - Карточки создаются один раз при Build() без пересоздания при обновлении.
    /// </summary>
    public sealed class AchievementsModalView : MonoBehaviour
    {
        private static readonly Color ClaimableCardBg = new Color(0.16f, 0.14f, 0.24f, 0.98f);
        private static readonly Color CompletedCardBg = new Color(0.08f, 0.18f, 0.15f, 0.95f);
        private static readonly Color SecretCardBg = new Color(0.14f, 0.10f, 0.22f, 0.98f);
        private static readonly Color NormalCardBg = new Color(0.118f, 0.157f, 0.212f, 0.96f);
        private static readonly Color ClaimableBorderBase = new Color(0.961f, 0.620f, 0.043f, 1f);
        private static readonly Color ClaimableBorderPulse = new Color(1f, 0.92f, 0.50f, 1f);

        private sealed class AchCardRefs
        {
            public int Index;
            public string Id;
            public bool IsSecret;
            public RectTransform Root;
            public LayoutElement Layout;
            public Image Bg;
            public BeveledBorder Border;
            public Image Strip;
            public RectTransform TextBlock;
            public TMP_Text TitleLabel;
            public Image TierPillBg;
            public TMP_Text TierPillLabel;
            public TMP_Text DescLabel;
            public GameObject BarRoot;
            public Image BarFill;
            public TMP_Text BarText;
            public TMP_Text RewardLabel;
            public RectTransform ActionSlot;
            public Button ClaimBtn;
            public Image ClaimBtnBg;
            public TMP_Text ClaimBtnLabel;
            public GameObject StatusPill;
            public Image StatusPillBg;
            public Image StatusIcon;
            public TMP_Text StatusLabel;
            public AchievementCardState State;
        }

        private RectTransform _panelRt;
        private ScrollRect _scrollRect;
        private RectTransform _contentRt;
        private TMP_Text _titleLabel;
        private TMP_Text _progressLabel;
        private Button _claimAllBtn;
        private Image _claimAllBg;
        private TMP_Text _claimAllLabel;
        private TMP_Text _titleBarCaption;
        private Image _currentTitlePillBg;
        private BeveledBorder _currentTitlePillBorder;
        private TMP_Text _currentTitlePillLabel;
        private TMP_Text _changeTitleBtnLabel;
        private TMP_Text _closeLabel;
        private GameObject _secretHeaderObj;
        private TMP_Text _secretHeaderLabel;
        private TitlePickerOverlayView _titlePicker;
        private AchCardRefs[] _cards;
        private readonly StringBuilder _sb = new StringBuilder(64);
        private bool _isBuilt;
        private bool _isPortrait;

        public void Build(Transform parent)
        {
            if (_isBuilt) return;
            _isBuilt = true;

            if (transform.parent != parent) transform.SetParent(parent, false);
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            UIThemeConfig.StretchFull(rootRt);

            var backdrop = GetComponent<Image>();
            if (backdrop == null) backdrop = gameObject.AddComponent<Image>();
            backdrop.color = UIThemeConfig.ModalBackdrop;
            backdrop.raycastTarget = true;

            var panel = UIThemeConfig.CreatePanel(transform, "Panel", UIThemeConfig.SurfaceDark, UIThemeConfig.ScrapGold, true);
            _panelRt = panel.rectTransform;
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(1040f, 670f);

            BuildHeader();
            BuildTitleBar();
            BuildScrollList();

            var closeBtn = UIThemeConfig.CreateButton(_panelRt, "CloseBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, 20f, UIThemeConfig.BorderSubtle);
            var clRt = closeBtn.button.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.5f, 0f);
            clRt.anchorMax = new Vector2(0.5f, 0f);
            clRt.pivot = new Vector2(0.5f, 0f);
            clRt.anchoredPosition = new Vector2(0f, 14f);
            clRt.sizeDelta = new Vector2(240f, 52f);
            _closeLabel = closeBtn.label;
            closeBtn.button.onClick.AddListener(Hide);

            var pickerGo = new GameObject("TitlePickerOverlay", typeof(RectTransform));
            pickerGo.transform.SetParent(transform, false);
            _titlePicker = pickerGo.AddComponent<TitlePickerOverlayView>();
            _titlePicker.Build(transform);

            EventBus.Subscribe<AchievementStateChangedEvent>(OnStateChanged);
            EventBus.Subscribe<EquippedTitleChangedEvent>(OnTitleChanged);
            ApplyResponsiveLayout(Screen.width < Screen.height);
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<AchievementStateChangedEvent>(OnStateChanged);
            EventBus.Unsubscribe<EquippedTitleChangedEvent>(OnTitleChanged);
        }

        private void BuildHeader()
        {
            _titleLabel = UIThemeConfig.CreateText(_panelRt, "Title", "", 32f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _titleLabel.enableAutoSizing = true;
            _titleLabel.fontSizeMin = 18f;
            _titleLabel.fontSizeMax = 32f;
            _titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _titleLabel.rectTransform.anchorMin = new Vector2(0.03f, 1f);
            _titleLabel.rectTransform.anchorMax = new Vector2(0.38f, 1f);
            _titleLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -15f);
            _titleLabel.rectTransform.sizeDelta = new Vector2(0f, 44f);

            var progPill = UIThemeConfig.CreatePanel(_panelRt, "ProgressPill", UIThemeConfig.SurfaceCard, UIThemeConfig.ActionAmber, false, true);
            progPill.rectTransform.anchorMin = new Vector2(0.40f, 1f);
            progPill.rectTransform.anchorMax = new Vector2(0.67f, 1f);
            progPill.rectTransform.pivot = new Vector2(0.5f, 1f);
            progPill.rectTransform.anchoredPosition = new Vector2(0f, -17f);
            progPill.rectTransform.sizeDelta = new Vector2(0f, 40f);
            _progressLabel = UIThemeConfig.CreateText(progPill.transform, "ProgressText", "", 18f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _progressLabel.enableAutoSizing = true;
            _progressLabel.fontSizeMin = 12f;
            _progressLabel.fontSizeMax = 18f;
            UIThemeConfig.StretchFull(_progressLabel.rectTransform, 8f, 2f, 8f, 2f);

            var claimAll = UIThemeConfig.CreateButton(_panelRt, "ClaimAllBtn", "", UIThemeConfig.HpGreen, Color.white, 16f);
            var caRt = claimAll.button.GetComponent<RectTransform>();
            caRt.anchorMin = new Vector2(0.69f, 1f);
            caRt.anchorMax = new Vector2(0.90f, 1f);
            caRt.pivot = new Vector2(0.5f, 1f);
            caRt.anchoredPosition = new Vector2(0f, -16f);
            caRt.sizeDelta = new Vector2(0f, 42f);
            _claimAllBtn = claimAll.button;
            _claimAllBg = claimAll.bg;
            _claimAllLabel = claimAll.label;
            _claimAllLabel.enableAutoSizing = true;
            _claimAllLabel.fontSizeMin = 11f;
            _claimAllLabel.fontSizeMax = 16f;
            _claimAllBtn.onClick.AddListener(OnClaimAllClicked);

            var xBtn = UIThemeConfig.CreateButton(_panelRt, "CloseXBtn", "X", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, 20f, UIThemeConfig.BorderSubtle);
            var xRt = xBtn.button.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 1f);
            xRt.anchorMax = new Vector2(1f, 1f);
            xRt.pivot = new Vector2(1f, 1f);
            xRt.anchoredPosition = new Vector2(-16f, -15f);
            xRt.sizeDelta = new Vector2(46f, 42f);
            xBtn.button.onClick.AddListener(Hide);
        }

        private void BuildTitleBar()
        {
            var bar = UIThemeConfig.CreatePanel(_panelRt, "EquippedTitleBar", new Color(0.08f, 0.14f, 0.22f, 0.96f), UIThemeConfig.TacticalCyan, false, true);
            var rt = bar.rectTransform;
            rt.anchorMin = new Vector2(0.03f, 1f);
            rt.anchorMax = new Vector2(0.97f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -66f);
            rt.sizeDelta = new Vector2(0f, 48f);

            _titleBarCaption = UIThemeConfig.CreateText(rt, "Caption", "", 16f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _titleBarCaption.textWrappingMode = TextWrappingModes.NoWrap;
            _titleBarCaption.enableAutoSizing = true;
            _titleBarCaption.fontSizeMin = 11f;
            _titleBarCaption.fontSizeMax = 16f;
            _titleBarCaption.rectTransform.anchorMin = new Vector2(0f, 0f);
            _titleBarCaption.rectTransform.anchorMax = new Vector2(0.38f, 1f);
            _titleBarCaption.rectTransform.offsetMin = new Vector2(14f, 2f);
            _titleBarCaption.rectTransform.offsetMax = new Vector2(-6f, -2f);

            var pill = UIThemeConfig.CreatePanel(rt, "CurrentTitlePill", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            _currentTitlePillBg = pill;
            _currentTitlePillBorder = pill.GetComponent<BeveledBorder>();
            pill.rectTransform.anchorMin = new Vector2(0.39f, 0.14f);
            pill.rectTransform.anchorMax = new Vector2(0.79f, 0.86f);
            pill.rectTransform.offsetMin = Vector2.zero;
            pill.rectTransform.offsetMax = Vector2.zero;

            _currentTitlePillLabel = UIThemeConfig.CreateText(pill.transform, "TitleName", "", 16f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _currentTitlePillLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _currentTitlePillLabel.enableAutoSizing = true;
            _currentTitlePillLabel.fontSizeMin = 11f;
            _currentTitlePillLabel.fontSizeMax = 17f;
            UIThemeConfig.StretchFull(_currentTitlePillLabel.rectTransform, 8f, 2f, 8f, 2f);

            var changeBtn = UIThemeConfig.CreateButton(rt, "ChangeTitleBtn", "", UIThemeConfig.TacticalCyan, Color.white, 15f);
            var cbRt = changeBtn.button.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.81f, 0.12f);
            cbRt.anchorMax = new Vector2(0.985f, 0.88f);
            cbRt.offsetMin = Vector2.zero;
            cbRt.offsetMax = Vector2.zero;
            _changeTitleBtnLabel = changeBtn.label;
            _changeTitleBtnLabel.enableAutoSizing = true;
            _changeTitleBtnLabel.fontSizeMin = 11f;
            _changeTitleBtnLabel.fontSizeMax = 15f;
            changeBtn.button.onClick.AddListener(() => { GameBootstrapper.Instance?.Audio?.PlayUiClick(); _titlePicker?.Show(); });
        }

        private void BuildScrollList()
        {
            var scrollGo = new GameObject("AchievementsScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_panelRt, false);
            var sImg = scrollGo.GetComponent<Image>();
            sImg.color = new Color(0.05f, 0.08f, 0.13f, 0.48f);
            sImg.raycastTarget = true;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null) { sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite; sImg.type = Image.Type.Sliced; }
            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.03f, 0f);
            sRt.anchorMax = new Vector2(0.97f, 1f);
            sRt.offsetMin = new Vector2(0f, 80f);
            sRt.offsetMax = new Vector2(0f, -122f);

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            vpGo.transform.SetParent(scrollGo.transform, false);
            var vpImg = vpGo.GetComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.001f);
            vpImg.raycastTarget = true;
            var vpRt = vpGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt, 0f, 0f, 14f, 0f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpGo.transform, false);
            _contentRt = contentGo.GetComponent<RectTransform>();
            _contentRt.anchorMin = new Vector2(0f, 1f);
            _contentRt.anchorMax = new Vector2(1f, 1f);
            _contentRt.pivot = new Vector2(0.5f, 1f);
            _contentRt.offsetMin = Vector2.zero;
            _contentRt.offsetMax = Vector2.zero;

            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 10f;
            vl.padding = new RectOffset(10, 10, 10, 10);
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.viewport = vpRt;
            _scrollRect.content = _contentRt;
            UIThemeConfig.ConfigureScrollRect(_scrollRect, ScrollRect.MovementType.Clamped);
            UIThemeConfig.AttachVerticalScrollbar(_scrollRect, scrollGo.transform, 8f, 4f, 8f, 8f, autoHide: true);

            _secretHeaderObj = UIThemeConfig.CreatePanel(_contentRt, "SecretHeader", new Color(0.16f, 0.09f, 0.25f, 0.92f), AchievementCatalog.SecretRuslanColor, false, true).gameObject;
            var shLe = _secretHeaderObj.AddComponent<LayoutElement>();
            shLe.preferredHeight = 36f;
            shLe.minHeight = 36f;
            _secretHeaderLabel = UIThemeConfig.CreateText(_secretHeaderObj.transform, "Label", "", 16f, AchievementCatalog.SecretRuslanColor, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_secretHeaderLabel.rectTransform, 10f, 2f, 10f, 2f);
            _secretHeaderObj.SetActive(false);

            int count = AchievementCatalog.AchievementCount;
            _cards = new AchCardRefs[count];
            for (int i = 0; i < count; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                _cards[i] = CreateCard(_contentRt, i, in def);
            }
        }

        private AchCardRefs CreateCard(Transform parent, int index, in AchievementDefinition def)
        {
            var r = new AchCardRefs { Index = index, Id = def.Id, IsSecret = def.IsSecret };
            var bg = UIThemeConfig.CreatePanel(parent, "Ach_" + def.Id, NormalCardBg, UIThemeConfig.BorderSubtle, true);
            r.Root = bg.rectTransform;
            r.Bg = bg;
            r.Border = bg.GetComponent<BeveledBorder>();
            r.Layout = bg.gameObject.AddComponent<LayoutElement>();
            r.Strip = UIThemeConfig.CreateRarityStrip(r.Root, UIThemeConfig.TacticalCyan, 7f, 3f);

            r.TextBlock = UIThemeConfig.CreateRect(r.Root, "TextBlock");

            r.TitleLabel = UIThemeConfig.CreateText(r.TextBlock, "Title", "", 20f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            r.TitleLabel.enableAutoSizing = true; r.TitleLabel.fontSizeMin = 14f; r.TitleLabel.fontSizeMax = 21f; r.TitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            r.TitleLabel.rectTransform.anchorMin = new Vector2(0f, 0.70f); r.TitleLabel.rectTransform.anchorMax = new Vector2(0.76f, 1f);
            r.TitleLabel.rectTransform.offsetMin = Vector2.zero; r.TitleLabel.rectTransform.offsetMax = Vector2.zero;

            var tp = UIThemeConfig.CreatePanel(r.TextBlock, "TierPill", UIThemeConfig.SurfaceElevated, UIThemeConfig.TacticalCyan, false, true);
            r.TierPillBg = tp;
            tp.rectTransform.anchorMin = new Vector2(0.77f, 0.73f); tp.rectTransform.anchorMax = new Vector2(1f, 0.98f);
            tp.rectTransform.offsetMin = Vector2.zero; tp.rectTransform.offsetMax = Vector2.zero;
            r.TierPillLabel = UIThemeConfig.CreateText(tp.transform, "TierText", "", 13f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            r.TierPillLabel.enableAutoSizing = true; r.TierPillLabel.fontSizeMin = 10f; r.TierPillLabel.fontSizeMax = 13f;
            UIThemeConfig.StretchFull(r.TierPillLabel.rectTransform, 4f, 1f, 4f, 1f);

            r.DescLabel = UIThemeConfig.CreateText(r.TextBlock, "Desc", "", 15f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, false);
            r.DescLabel.enableAutoSizing = true; r.DescLabel.fontSizeMin = 11f; r.DescLabel.fontSizeMax = 15f;
            r.DescLabel.rectTransform.anchorMin = new Vector2(0f, 0.44f); r.DescLabel.rectTransform.anchorMax = new Vector2(1f, 0.70f);
            r.DescLabel.rectTransform.offsetMin = Vector2.zero; r.DescLabel.rectTransform.offsetMax = Vector2.zero;

            var bar = UIThemeConfig.CreateBar(r.TextBlock, "ProgressBar", UIThemeConfig.SliderTrack, UIThemeConfig.TacticalCyan);
            r.BarRoot = bar.bg.gameObject; r.BarFill = bar.fill;
            bar.bg.rectTransform.anchorMin = new Vector2(0f, 0.23f); bar.bg.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            bar.bg.rectTransform.offsetMin = Vector2.zero; bar.bg.rectTransform.offsetMax = Vector2.zero;
            r.BarText = UIThemeConfig.CreateDigitsText(bar.bg.transform, "BarDigits", "0 / 1", 13f, Color.white, TextAlignmentOptions.Center);
            UIThemeConfig.StretchFull(r.BarText.rectTransform, 4f, 0f, 4f, 0f);

            r.RewardLabel = UIThemeConfig.CreateText(r.TextBlock, "Reward", "", 14f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
            r.RewardLabel.enableAutoSizing = true; r.RewardLabel.fontSizeMin = 11f; r.RewardLabel.fontSizeMax = 15f;
            r.RewardLabel.rectTransform.anchorMin = new Vector2(0f, 0f); r.RewardLabel.rectTransform.anchorMax = new Vector2(1f, 0.22f);
            r.RewardLabel.rectTransform.offsetMin = Vector2.zero; r.RewardLabel.rectTransform.offsetMax = Vector2.zero;

            r.ActionSlot = UIThemeConfig.CreateRect(r.Root, "ActionSlot");
            var btn = UIThemeConfig.CreateButton(r.ActionSlot, "ClaimBtn", "", UIThemeConfig.HpGreen, Color.white, 16f);
            UIThemeConfig.StretchFull(btn.button.GetComponent<RectTransform>());
            r.ClaimBtn = btn.button; r.ClaimBtnBg = btn.bg; r.ClaimBtnLabel = btn.label;
            r.ClaimBtnLabel.enableAutoSizing = true; r.ClaimBtnLabel.fontSizeMin = 11f; r.ClaimBtnLabel.fontSizeMax = 17f;
            string id = def.Id;
            r.ClaimBtn.onClick.AddListener(() => OnClaimCardClicked(id));

            var pill = UIThemeConfig.CreatePanel(r.ActionSlot, "StatusPill", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            UIThemeConfig.StretchFull(pill.rectTransform);
            r.StatusPill = pill.gameObject; r.StatusPillBg = pill;
            r.StatusIcon = UIThemeConfig.CreateIconImage(pill.transform, "Icon", UIThemeConfig.Assets.CheckIcon, UIThemeConfig.HpGreen, new Vector2(20f, 20f));
            r.StatusIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f); r.StatusIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            r.StatusIcon.rectTransform.pivot = new Vector2(0f, 0.5f); r.StatusIcon.rectTransform.anchoredPosition = new Vector2(10f, 0f);
            r.StatusLabel = UIThemeConfig.CreateText(pill.transform, "Label", "", 14f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            r.StatusLabel.enableAutoSizing = true; r.StatusLabel.fontSizeMin = 10f; r.StatusLabel.fontSizeMax = 15f;
            UIThemeConfig.StretchFull(r.StatusLabel.rectTransform, 8f, 2f, 8f, 2f);

            LayoutCardInternals(r, _isPortrait);
            return r;
        }

        public void Show()
        {
            if (!_isBuilt) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ApplyResponsiveLayout(Screen.width < Screen.height);
            Refresh();
            if (_scrollRect != null) { _scrollRect.StopMovement(); _scrollRect.verticalNormalizedPosition = 1f; }
        }

        public void Hide()
        {
            if (_titlePicker != null && _titlePicker.gameObject.activeSelf) _titlePicker.gameObject.SetActive(false);
            if (gameObject.activeSelf) { GameBootstrapper.Instance?.Audio?.PlayUiClick(); gameObject.SetActive(false); }
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            _isPortrait = isPortrait;
            if (!_isBuilt || _panelRt == null) return;
            if (isPortrait)
            {
                _panelRt.anchorMin = new Vector2(0.03f, 0.04f); _panelRt.anchorMax = new Vector2(0.97f, 0.96f);
                _panelRt.offsetMin = Vector2.zero; _panelRt.offsetMax = Vector2.zero; _panelRt.sizeDelta = Vector2.zero;
            }
            else
            {
                _panelRt.anchorMin = new Vector2(0.5f, 0.5f); _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
                _panelRt.sizeDelta = new Vector2(1040f, 670f); _panelRt.anchoredPosition = Vector2.zero;
            }
            if (_cards != null)
                for (int i = 0; i < _cards.Length; i++) if (_cards[i] != null) LayoutCardInternals(_cards[i], isPortrait);
            _titlePicker?.ApplyResponsiveLayout(isPortrait);
            if (_contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
        }

        private static void LayoutCardInternals(AchCardRefs c, bool isPortrait)
        {
            if (isPortrait)
            {
                c.Layout.preferredHeight = 192f; c.Layout.minHeight = 186f;
                c.TextBlock.anchorMin = new Vector2(0f, 0.30f); c.TextBlock.anchorMax = new Vector2(1f, 1f);
                c.TextBlock.offsetMin = new Vector2(18f, 4f); c.TextBlock.offsetMax = new Vector2(-12f, -8f);
                c.ActionSlot.anchorMin = new Vector2(0f, 0f); c.ActionSlot.anchorMax = new Vector2(1f, 0.29f);
                c.ActionSlot.offsetMin = new Vector2(18f, 8f); c.ActionSlot.offsetMax = new Vector2(-12f, -2f);
            }
            else
            {
                c.Layout.preferredHeight = 132f; c.Layout.minHeight = 128f;
                c.TextBlock.anchorMin = new Vector2(0f, 0f); c.TextBlock.anchorMax = new Vector2(0.75f, 1f);
                c.TextBlock.offsetMin = new Vector2(20f, 8f); c.TextBlock.offsetMax = new Vector2(-10f, -8f);
                c.ActionSlot.anchorMin = new Vector2(0.76f, 0.20f); c.ActionSlot.anchorMax = new Vector2(0.98f, 0.80f);
                c.ActionSlot.offsetMin = Vector2.zero; c.ActionSlot.offsetMax = Vector2.zero;
            }
        }

        public void RefreshLocalization()
        {
            if (!_isBuilt) return;
            Refresh();
            if (_titlePicker != null && _titlePicker.gameObject.activeSelf) _titlePicker.Refresh();
        }

        public void Refresh()
        {
            if (!_isBuilt) return;
            var ach = RunSessionController.Instance?.Achievements;
            if (ach == null) return;

            UIThemeConfig.SetDualText(_titleLabel, LocalizationService.T("achievements_title"));
            UIThemeConfig.SetDualText(_progressLabel, LocalizationService.Format("ach_progress_format", ach.CompletedMainCount, AchievementCatalog.MainAchievementCount, ach.MainProgressPercent));
            UIThemeConfig.SetDualText(_claimAllLabel, LocalizationService.T("ach_claim_all_btn"));
            UIThemeConfig.SetDualText(_titleBarCaption, LocalizationService.T("ach_title_bar_label"));
            UIThemeConfig.SetDualText(_changeTitleBtnLabel, LocalizationService.T("ach_change_title_btn"));
            UIThemeConfig.SetDualText(_secretHeaderLabel, LocalizationService.T("ach_secret_section"));
            UIThemeConfig.SetDualText(_closeLabel, LocalizationService.T("close_btn"));

            bool hasUnclaimed = ach.HasUnclaimedRewards;
            _claimAllBtn.interactable = hasUnclaimed;
            _claimAllBg.color = hasUnclaimed ? UIThemeConfig.HpGreen : UIThemeConfig.SurfaceElevated;
            _claimAllLabel.color = hasUnclaimed ? Color.white : UIThemeConfig.TextDisabled;

            RefreshEquippedTitleBar(ach);

            int sibling = 0;
            // 1. Сначала карточки с доступной к сбору наградой (включая секретные!)
            for (int i = 0; i < _cards.Length; i++)
            {
                ref readonly AchievementDefinition def = ref AchievementCatalog.GetAchievementByIndex(i);
                int unlocked = ach.GetUnlockedTier(i);
                if (def.IsSecret && unlocked <= 0) { _cards[i].Root.gameObject.SetActive(false); continue; }
                _cards[i].Root.gameObject.SetActive(true);
                PopulateCard(_cards[i], in def, ach);
                if (_cards[i].State == AchievementCardState.Claimable) _cards[i].Root.SetSiblingIndex(sibling++);
            }
            // 2. Основные в процессе
            for (int i = 0; i < _cards.Length; i++)
                if (!_cards[i].IsSecret && _cards[i].State == AchievementCardState.InProgress) _cards[i].Root.SetSiblingIndex(sibling++);
            // 3. Основные полностью завершённые
            for (int i = 0; i < _cards.Length; i++)
                if (!_cards[i].IsSecret && _cards[i].State == AchievementCardState.Completed) _cards[i].Root.SetSiblingIndex(sibling++);
            // 4. Разблокированные секретные (header виден только если открыто хотя бы одно секретное)
            bool anyUnlockedSecret = false;
            for (int i = 0; i < _cards.Length; i++)
                if (_cards[i].IsSecret && _cards[i].Root.gameObject.activeSelf && _cards[i].State != AchievementCardState.Claimable) anyUnlockedSecret = true;
            _secretHeaderObj.SetActive(anyUnlockedSecret);
            if (anyUnlockedSecret)
            {
                _secretHeaderObj.transform.SetSiblingIndex(sibling++);
                for (int i = 0; i < _cards.Length; i++)
                    if (_cards[i].IsSecret && _cards[i].Root.gameObject.activeSelf && _cards[i].State != AchievementCardState.Claimable) _cards[i].Root.SetSiblingIndex(sibling++);
            }

            if (_contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
        }

        private void RefreshEquippedTitleBar(AchievementService ach)
        {
            string tid = ach.EquippedTitleId;
            bool hasTitle = !string.IsNullOrEmpty(tid) && AchievementCatalog.TryGetTitle(tid, out _);
            Color accent = hasTitle ? AchievementCatalog.GetTitleAccentColor(tid) : UIThemeConfig.TextSecondary;
            UIThemeConfig.SetDualText(_currentTitlePillLabel, ach.GetEquippedTitleLocalized());
            _currentTitlePillLabel.color = accent;
            _currentTitlePillBg.color = hasTitle ? new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 0.92f) : UIThemeConfig.SurfaceElevated;
            if (_currentTitlePillBorder != null) _currentTitlePillBorder.effectColor = hasTitle ? accent : UIThemeConfig.BorderSubtle;
        }

        private void PopulateCard(AchCardRefs c, in AchievementDefinition def, AchievementService ach)
        {
            int unlocked = ach.GetUnlockedTier(c.Index);
            int claimed = ach.GetClaimedTier(c.Index);
            AchievementCardState state = ach.GetCardState(c.Index);
            c.State = state;

            int shownTier = state == AchievementCardState.Claimable ? claimed + 1 : Mathf.Min(def.MaxTier, unlocked + 1);
            AchievementTierReward tierReward = def.Tiers[Mathf.Clamp(shownTier - 1, 0, def.MaxTier - 1)];
            long curVal = ach.GetCurrentProgressValue(c.Index);
            bool showBar = def.MaxTier > 1 || tierReward.Target > 1;

            UIThemeConfig.SetDualText(c.TitleLabel, LocalizationService.T(def.TitleKey));
            UIThemeConfig.SetDualText(c.DescLabel, def.MaxTier > 1 || tierReward.Target > 1 ? LocalizationService.Format(def.DescKey, tierReward.Target) : LocalizationService.T(def.DescKey));

            bool showTierPill = def.MaxTier > 1;
            c.TierPillBg.gameObject.SetActive(showTierPill);
            if (showTierPill)
            {
                string pillText = state == AchievementCardState.Completed ? LocalizationService.T("ach_tier_max") : LocalizationService.Format("ach_tier_badge", AchievementCatalog.GetTierRomanNumeral(shownTier));
                UIThemeConfig.SetDualText(c.TierPillLabel, pillText);
                c.TierPillLabel.color = state == AchievementCardState.Completed ? UIThemeConfig.HpGreen : UIThemeConfig.TacticalCyan;
            }

            c.BarRoot.SetActive(showBar);
            if (showBar)
            {
                long clamped = curVal > tierReward.Target ? tierReward.Target : curVal;
                float pct = tierReward.Target > 0 ? Mathf.Clamp01((float)clamped / tierReward.Target) : 1f;
                c.BarFill.rectTransform.localScale = new Vector3(pct, 1f, 1f);
                c.BarFill.color = state == AchievementCardState.Completed ? UIThemeConfig.HpGreen : (state == AchievementCardState.Claimable ? UIThemeConfig.ScrapGold : UIThemeConfig.TacticalCyan);
                c.BarText.text = clamped + " / " + tierReward.Target;
            }

            _sb.Clear();
            if (tierReward.Scrap > 0) _sb.Append(LocalizationService.Format("ach_reward_scrap", tierReward.Scrap));
            if (tierReward.DroneShards > 0) { if (_sb.Length > 0) _sb.Append("  /  "); _sb.Append(LocalizationService.Format("ach_reward_shards", tierReward.DroneShards)); }
            string finalTid = def.FinalTitleId;
            if (!string.IsNullOrEmpty(finalTid) && AchievementCatalog.TryGetTitle(finalTid, out TitleDefinition tDef))
            {
                if (_sb.Length > 0) _sb.Append("  /  ");
                string hex = ColorUtility.ToHtmlStringRGB(tDef.AccentColor);
                string tLabel = !string.IsNullOrEmpty(tierReward.TitleId)
                    ? LocalizationService.Format("ach_title_reward_prefix", LocalizationService.T(tDef.NameKey))
                    : LocalizationService.Format("ach_title_tier3_hint", LocalizationService.T(tDef.NameKey));
                _sb.Append("<color=#").Append(hex).Append('>').Append(tLabel).Append("</color>");
            }
            UIThemeConfig.SetDualText(c.RewardLabel, _sb.ToString());

            Color secretAccent = def.IsSecret ? AchievementCatalog.GetTitleAccentColor(finalTid) : UIThemeConfig.TacticalCyan;
            c.Bg.color = state == AchievementCardState.Completed ? CompletedCardBg : (state == AchievementCardState.Claimable ? ClaimableCardBg : (def.IsSecret ? SecretCardBg : NormalCardBg));
            c.Strip.color = state == AchievementCardState.Completed ? UIThemeConfig.HpGreen : (state == AchievementCardState.Claimable ? UIThemeConfig.ScrapGold : secretAccent);
            if (c.Border != null) c.Border.effectColor = state == AchievementCardState.Completed ? UIThemeConfig.HpGreen : (state == AchievementCardState.Claimable ? ClaimableBorderBase : (def.IsSecret ? secretAccent : UIThemeConfig.BorderSubtle));

            c.ClaimBtn.gameObject.SetActive(state == AchievementCardState.Claimable);
            c.StatusPill.SetActive(state != AchievementCardState.Claimable);
            if (state == AchievementCardState.Claimable)
            {
                string btnText = def.MaxTier > 1 ? LocalizationService.Format("ach_claim_tier_btn", AchievementCatalog.GetTierRomanNumeral(claimed + 1)) : LocalizationService.T("ach_claim_btn");
                UIThemeConfig.SetDualText(c.ClaimBtnLabel, btnText);
            }
            else if (state == AchievementCardState.Completed)
            {
                c.StatusPillBg.color = new Color(0.06f, 0.32f, 0.24f, 0.96f);
                c.StatusIcon.gameObject.SetActive(UIThemeConfig.Assets.CheckIcon != null);
                c.StatusLabel.color = UIThemeConfig.HpGreen;
                c.StatusLabel.rectTransform.offsetMin = new Vector2(UIThemeConfig.Assets.CheckIcon != null ? 32f : 8f, 2f);
                UIThemeConfig.SetDualText(c.StatusLabel, LocalizationService.T("ach_claimed_status"));
            }
            else
            {
                c.StatusPillBg.color = UIThemeConfig.SurfaceElevated;
                c.StatusIcon.gameObject.SetActive(false);
                c.StatusLabel.color = UIThemeConfig.TextSecondary;
                c.StatusLabel.rectTransform.offsetMin = new Vector2(8f, 2f);
                UIThemeConfig.SetDualText(c.StatusLabel, LocalizationService.T("ach_in_progress_status"));
            }
        }

        private void OnClaimCardClicked(string achievementId)
        {
            var ach = RunSessionController.Instance?.Achievements;
            if (ach == null) return;
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            if (ach.TryClaimNextTier(achievementId, out AchievementClaimResult res))
            {
                PublishClaimToast(in res, isBatch: false);
                Refresh();
            }
        }

        private void OnClaimAllClicked()
        {
            var ach = RunSessionController.Instance?.Achievements;
            if (ach == null) return;
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            if (ach.ClaimAllAvailable(out AchievementClaimResult res))
            {
                PublishClaimToast(in res, isBatch: true);
                Refresh();
            }
        }

        private void PublishClaimToast(in AchievementClaimResult res, bool isBatch)
        {
            _sb.Clear();
            if (res.GrantedScrap > 0) _sb.Append(LocalizationService.Format("ach_reward_scrap", res.GrantedScrap));
            if (res.GrantedShards > 0) { if (_sb.Length > 0) _sb.Append("  /  "); _sb.Append(LocalizationService.Format("ach_reward_shards", res.GrantedShards)); }
            string msg = isBatch
                ? LocalizationService.Format("ach_claimed_toast_all", res.ClaimedStepsCount) + (_sb.Length > 0 ? " (" + _sb + ")" : string.Empty)
                : LocalizationService.Format("ach_claimed_toast_summary", _sb.ToString());
            EventBus.Publish(new ToastEvent { Message = msg, AccentColor = UIThemeConfig.ScrapGold });
        }

        private void OnStateChanged(AchievementStateChangedEvent evt) { if (gameObject.activeInHierarchy) Refresh(); }
        private void OnTitleChanged(EquippedTitleChangedEvent evt)
        {
            if (gameObject.activeInHierarchy && RunSessionController.Instance?.Achievements != null)
                RefreshEquippedTitleBar(RunSessionController.Instance.Achievements);
        }

        private void Update()
        {
            if (_cards == null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            Color pulsed = Color.Lerp(ClaimableBorderBase, ClaimableBorderPulse, pulse);
            for (int i = 0; i < _cards.Length; i++)
            {
                AchCardRefs c = _cards[i];
                if (c != null && c.State == AchievementCardState.Claimable && c.Border != null && c.Border.BorderImage != null)
                    c.Border.BorderImage.color = pulsed;
            }
        }
    }
}
