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
        private static readonly Color ClaimableCardBg = new Color(0.14f, 0.13f, 0.10f, 0.98f);
        private static readonly Color CompletedCardBg = UITheme.AccentEmeraldBg;
        private static readonly Color SecretCardBg = new Color(0.12f, 0.09f, 0.18f, 0.98f);
        private static readonly Color NormalCardBg = UITheme.BgCard;
        private static readonly Color ClaimableBorderBase = UITheme.AccentAmber;
        private static readonly Color ClaimableBorderPulse = UITheme.AccentAmberSoft;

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
        private BeveledBorder _claimAllBorder;
        private TMP_Text _claimAllLabel;
        private TMP_Text _titleBarCaption;
        private Image _currentTitlePillBg;
        private BeveledBorder _currentTitlePillBorder;
        private TMP_Text _currentTitlePillLabel;
        private TMP_Text _changeTitleBtnLabel;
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
            backdrop.color = UITheme.BgBackdrop;
            backdrop.raycastTarget = true;

            var panel = UIThemeConfig.CreatePanel(transform, "Panel", UITheme.BgPanel, UITheme.BorderStrong, true);
            _panelRt = panel.rectTransform;
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(1040f, 670f);

            BuildHeader();
            BuildTitleBar();
            BuildScrollList();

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
            _titleLabel = UIThemeConfig.CreateText(_panelRt, "Title", "", UITypography.Title, UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_titleLabel, UITypography.Title, UITypography.Body);
            _titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _titleLabel.rectTransform.anchorMin = new Vector2(0.03f, 1f);
            _titleLabel.rectTransform.anchorMax = new Vector2(0.38f, 1f);
            _titleLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -15f);
            _titleLabel.rectTransform.sizeDelta = new Vector2(0f, 44f);

            var progPill = UIThemeConfig.CreatePanel(_panelRt, "ProgressPill", UITheme.AccentAmberBg, UITheme.AccentAmberBorder, false, true);
            progPill.rectTransform.anchorMin = new Vector2(0.40f, 1f);
            progPill.rectTransform.anchorMax = new Vector2(0.67f, 1f);
            progPill.rectTransform.pivot = new Vector2(0.5f, 1f);
            progPill.rectTransform.anchoredPosition = new Vector2(0f, -17f);
            progPill.rectTransform.sizeDelta = new Vector2(0f, 40f);
            _progressLabel = UIThemeConfig.CreateText(progPill.transform, "ProgressText", "", UITypography.Body, UITheme.AccentAmberSoft, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_progressLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_progressLabel.rectTransform, 8f, 2f, 8f, 2f);

            var claimAll = UIThemeConfig.CreateButton(_panelRt, "ClaimAllBtn", "", UITheme.AccentEmerald, UITheme.TextOnAccent, UITypography.Body, UITheme.AccentEmeraldBorder);
            var caRt = claimAll.button.GetComponent<RectTransform>();
            caRt.anchorMin = new Vector2(0.69f, 1f);
            caRt.anchorMax = new Vector2(0.90f, 1f);
            caRt.pivot = new Vector2(0.5f, 1f);
            caRt.anchoredPosition = new Vector2(0f, -16f);
            caRt.sizeDelta = new Vector2(0f, 42f);
            _claimAllBtn = claimAll.button;
            _claimAllBg = claimAll.bg;
            _claimAllBorder = claimAll.button.GetComponent<BeveledBorder>();
            _claimAllLabel = claimAll.label;
            UITypography.ApplyAutoSize(_claimAllLabel, UITypography.Body, UITypography.Caption);
            _claimAllBtn.onClick.AddListener(OnClaimAllClicked);

            var xBtn = UIThemeConfig.CreateButton(_panelRt, "CloseXBtn", "X", UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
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
            var bar = UIThemeConfig.CreatePanel(_panelRt, "EquippedTitleBar", UITheme.BgInset, UITheme.BorderNeutral, false, true);
            var rt = bar.rectTransform;
            rt.anchorMin = new Vector2(0.03f, 1f);
            rt.anchorMax = new Vector2(0.97f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -66f);
            rt.sizeDelta = new Vector2(0f, 48f);

            _titleBarCaption = UIThemeConfig.CreateText(rt, "Caption", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _titleBarCaption.textWrappingMode = TextWrappingModes.NoWrap;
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

            _currentTitlePillLabel = UIThemeConfig.CreateText(pill.transform, "TitleName", "", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _currentTitlePillLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_currentTitlePillLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_currentTitlePillLabel.rectTransform, 8f, 2f, 8f, 2f);

            var changeBtn = UIThemeConfig.CreateButton(rt, "ChangeTitleBtn", "", UIThemeConfig.TacticalCyan, Color.white, UITypography.Caption);
            var cbRt = changeBtn.button.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.81f, 0.12f);
            cbRt.anchorMax = new Vector2(0.985f, 0.88f);
            cbRt.offsetMin = Vector2.zero;
            cbRt.offsetMax = Vector2.zero;
            _changeTitleBtnLabel = changeBtn.label;
            changeBtn.button.onClick.AddListener(() => { GameBootstrapper.Instance?.Audio?.PlayUiClick(); _titlePicker?.Show(); });
        }

        private void BuildScrollList()
        {
            var scrollGo = new GameObject("AchievementsScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_panelRt, false);
            var sImg = scrollGo.GetComponent<Image>();
            sImg.color = UITheme.BgInset;
            sImg.raycastTarget = true;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null) { sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite; sImg.type = Image.Type.Sliced; }
            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.03f, 0f);
            sRt.anchorMax = new Vector2(0.97f, 1f);
            sRt.offsetMin = new Vector2(0f, 18f);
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
            _secretHeaderLabel = UIThemeConfig.CreateText(_secretHeaderObj.transform, "Label", "", UITypography.Body, AchievementCatalog.SecretRuslanColor, TextAlignmentOptions.Center, true, FontStyles.Bold);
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

            r.TitleLabel = UIThemeConfig.CreateText(r.TextBlock, "Title", "", UITypography.Subtitle, UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(r.TitleLabel, UITypography.Subtitle, UITypography.Body); r.TitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            r.TitleLabel.rectTransform.anchorMin = new Vector2(0f, 0.72f); r.TitleLabel.rectTransform.anchorMax = new Vector2(0.76f, 1f);
            r.TitleLabel.rectTransform.offsetMin = Vector2.zero; r.TitleLabel.rectTransform.offsetMax = Vector2.zero;

            var tp = UIThemeConfig.CreatePanel(r.TextBlock, "TierPill", UITheme.NavBtnBg, UITheme.AccentCyanBorder, false, true);
            r.TierPillBg = tp;
            tp.rectTransform.anchorMin = new Vector2(0.77f, 0.75f); tp.rectTransform.anchorMax = new Vector2(1f, 0.98f);
            tp.rectTransform.offsetMin = Vector2.zero; tp.rectTransform.offsetMax = Vector2.zero;
            r.TierPillLabel = UIThemeConfig.CreateText(tp.transform, "TierText", "", UITypography.Caption, UITheme.AccentCyanLight, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(r.TierPillLabel.rectTransform, 4f, 1f, 4f, 1f);

            r.DescLabel = UIThemeConfig.CreateText(r.TextBlock, "Desc", "", UITypography.Caption, UITheme.TextSecondary, TextAlignmentOptions.Left, false);
            r.DescLabel.rectTransform.anchorMin = new Vector2(0f, 0.49f); r.DescLabel.rectTransform.anchorMax = new Vector2(1f, 0.72f);
            r.DescLabel.rectTransform.offsetMin = Vector2.zero; r.DescLabel.rectTransform.offsetMax = Vector2.zero;

            var bar = UIThemeConfig.CreateBar(r.TextBlock, "ProgressBar", UITheme.BgInset, UITheme.AccentCyan);
            r.BarRoot = bar.bg.gameObject; r.BarFill = bar.fill;
            bar.bg.rectTransform.anchorMin = new Vector2(0f, 0.21f); bar.bg.rectTransform.anchorMax = new Vector2(1f, 0.47f);
            bar.bg.rectTransform.offsetMin = Vector2.zero; bar.bg.rectTransform.offsetMax = Vector2.zero;
            UIThemeConfig.AddBeveledBorder(bar.bg.gameObject, UITheme.BorderNeutral, 1.4f);
            r.BarText = UIThemeConfig.CreateDigitsText(bar.bg.transform, "BarDigits", "0 / 1", UITypography.Caption, UITheme.TextPrimary, TextAlignmentOptions.Center);
            r.BarText.enableAutoSizing = false;
            r.BarText.fontSize = UITypography.Caption;
            var barShadow = r.BarText.gameObject.AddComponent<Shadow>();
            barShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            barShadow.effectDistance = new Vector2(1f, -1f);
            UIThemeConfig.StretchFull(r.BarText.rectTransform, 8f, 3f, 8f, 3f);

            r.RewardLabel = UIThemeConfig.CreateText(r.TextBlock, "Reward", "", UITypography.Caption, UITheme.AccentAmberSoft, TextAlignmentOptions.Left, true, FontStyles.Bold);
            r.RewardLabel.rectTransform.anchorMin = new Vector2(0f, 0f); r.RewardLabel.rectTransform.anchorMax = new Vector2(1f, 0.20f);
            r.RewardLabel.rectTransform.offsetMin = Vector2.zero; r.RewardLabel.rectTransform.offsetMax = Vector2.zero;

            r.ActionSlot = UIThemeConfig.CreateRect(r.Root, "ActionSlot");
            var btn = UIThemeConfig.CreateButton(r.ActionSlot, "ClaimBtn", "", UIThemeConfig.HpGreen, Color.white, UITypography.Body);
            UIThemeConfig.StretchFull(btn.button.GetComponent<RectTransform>());
            r.ClaimBtn = btn.button; r.ClaimBtnBg = btn.bg; r.ClaimBtnLabel = btn.label;
            UITypography.ApplyAutoSize(r.ClaimBtnLabel, UITypography.Body, UITypography.Caption);
            string id = def.Id;
            r.ClaimBtn.onClick.AddListener(() => OnClaimCardClicked(id));

            var pill = UIThemeConfig.CreatePanel(r.ActionSlot, "StatusPill", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            UIThemeConfig.StretchFull(pill.rectTransform);
            r.StatusPill = pill.gameObject; r.StatusPillBg = pill;
            r.StatusIcon = UIThemeConfig.CreateIconImage(pill.transform, "Icon", UIThemeConfig.Assets.CheckIcon, UIThemeConfig.HpGreen, new Vector2(20f, 20f));
            r.StatusIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f); r.StatusIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            r.StatusIcon.rectTransform.pivot = new Vector2(0f, 0.5f); r.StatusIcon.rectTransform.anchoredPosition = new Vector2(10f, 0f);
            r.StatusLabel = UIThemeConfig.CreateText(pill.transform, "Label", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, true, FontStyles.Bold);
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

        public bool TryCloseChildOverlay()
        {
            if (_titlePicker != null && _titlePicker.gameObject.activeSelf)
            {
                _titlePicker.Hide();
                return true;
            }
            return false;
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
                c.Layout.preferredHeight = 220f; c.Layout.minHeight = 212f;
                c.TextBlock.anchorMin = new Vector2(0f, 0.27f); c.TextBlock.anchorMax = new Vector2(1f, 1f);
                c.TextBlock.offsetMin = new Vector2(18f, 6f); c.TextBlock.offsetMax = new Vector2(-12f, -8f);
                c.ActionSlot.anchorMin = new Vector2(0f, 0f); c.ActionSlot.anchorMax = new Vector2(1f, 0.26f);
                c.ActionSlot.offsetMin = new Vector2(18f, 8f); c.ActionSlot.offsetMax = new Vector2(-12f, -2f);
            }
            else
            {
                c.Layout.preferredHeight = 160f; c.Layout.minHeight = 156f;
                c.TextBlock.anchorMin = new Vector2(0f, 0f); c.TextBlock.anchorMax = new Vector2(0.75f, 1f);
                c.TextBlock.offsetMin = new Vector2(20f, 10f); c.TextBlock.offsetMax = new Vector2(-10f, -8f);
                c.ActionSlot.anchorMin = new Vector2(0.76f, 0.22f); c.ActionSlot.anchorMax = new Vector2(0.98f, 0.78f);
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

            bool hasUnclaimed = ach.HasUnclaimedRewards;
            _claimAllBtn.interactable = hasUnclaimed;
            _claimAllBg.color = hasUnclaimed ? UITheme.AccentEmerald : UITheme.BtnDisabledBg;
            if (_claimAllBorder != null) _claimAllBorder.effectColor = hasUnclaimed ? UITheme.AccentEmeraldBorder : UITheme.BtnDisabledBorder;
            _claimAllLabel.color = hasUnclaimed ? UITheme.TextOnAccent : UITheme.TextMuted;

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
            if (c.Border != null) c.Border.effectColor = state == AchievementCardState.Completed ? UITheme.AccentEmeraldBorder : (state == AchievementCardState.Claimable ? ClaimableBorderBase : (def.IsSecret ? secretAccent : UITheme.BorderNeutral));

            c.ClaimBtn.gameObject.SetActive(state == AchievementCardState.Claimable);
            c.StatusPill.SetActive(state != AchievementCardState.Claimable);
            if (state == AchievementCardState.Claimable)
            {
                string btnText = def.MaxTier > 1 ? LocalizationService.Format("ach_claim_tier_btn", AchievementCatalog.GetTierRomanNumeral(claimed + 1)) : LocalizationService.T("ach_claim_btn");
                UIThemeConfig.SetDualText(c.ClaimBtnLabel, btnText);
            }
            else if (state == AchievementCardState.Completed)
            {
                c.StatusPillBg.color = UITheme.AccentEmeraldBg;
                var spb = c.StatusPillBg.GetComponent<BeveledBorder>();
                if (spb != null) spb.effectColor = UITheme.AccentEmeraldBorder;
                c.StatusIcon.gameObject.SetActive(UIThemeConfig.Assets.CheckIcon != null);
                c.StatusLabel.color = UITheme.AccentEmeraldLight;
                c.StatusLabel.rectTransform.offsetMin = new Vector2(UIThemeConfig.Assets.CheckIcon != null ? 32f : 8f, 2f);
                UIThemeConfig.SetDualText(c.StatusLabel, LocalizationService.T("ach_claimed_status"));
            }
            else
            {
                c.StatusPillBg.color = UITheme.BtnDisabledBg;
                var spb = c.StatusPillBg.GetComponent<BeveledBorder>();
                if (spb != null) spb.effectColor = UITheme.BtnDisabledBorder;
                c.StatusIcon.gameObject.SetActive(false);
                c.StatusLabel.color = UITheme.TextMuted;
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
