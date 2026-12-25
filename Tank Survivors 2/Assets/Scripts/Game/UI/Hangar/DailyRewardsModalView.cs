using System;
using Game.Core;
using Game.Meta;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Hangar
{
    /// <summary>
    /// Процедурное модальное окно ежедневных наград (7-дневный накопительный цикл, UTC).
    /// Создаёт карточки один раз при инициализации и обновляет их без аллокаций в Update.
    /// </summary>
    public sealed class DailyRewardsModalView : MonoBehaviour
    {
        private static readonly Color ShardsAccent = new Color(0.56f, 0.42f, 1.00f, 1f);
        private static readonly Color ShardsBadgeBg = new Color(0.14f, 0.11f, 0.24f, 0.95f);
        private static readonly Color ShogunSwatchBg = new Color(0.31f, 0.35f, 0.39f, 1f);
        private static readonly Color ShogunSwatchBorder = new Color(0.90f, 0.61f, 0.23f, 1f);
        private static readonly Color ClaimedCardBg = new Color(0.08f, 0.18f, 0.15f, 0.95f);
        private static readonly Color AvailableCardBg = new Color(0.14f, 0.22f, 0.30f, 0.98f);
        private static readonly Color FutureCardBg = new Color(0.10f, 0.13f, 0.18f, 0.92f);

        private sealed class DayCardRefs
        {
            public RectTransform Root;
            public Image Bg;
            public BeveledBorder Border;
            public Image TopStrip;
            public Image SwatchBg;
            public BeveledBorder SwatchBorder;
            public TMP_Text SwatchText;
            public TMP_Text DayLabel;
            public TMP_Text RewardTitle;
            public TMP_Text RewardDesc;
            public Button ClaimBtn;
            public TMP_Text ClaimBtnLabel;
            public GameObject StatusPill;
            public Image StatusPillBg;
            public Image StatusIcon;
            public TMP_Text StatusLabel;
        }

        private RectTransform _panelRt;
        private RectTransform _cardsAreaRt;
        private ScrollRect _portraitScroll;
        private RectTransform _cardsGridRt;

        private TMP_Text _titleLabel;
        private TMP_Text _weekLabel;
        private TMP_Text _progressLabel;
        private TMP_Text _clockWarningLabel;
        private RectTransform _timerBoxRt;
        private TMP_Text _timerPrefixLabel;
        private TMP_Text _timerDigitsLabel;

        private Button _bottomClaimBtn;
        private TMP_Text _bottomClaimLabel;
        private Button _bottomClaimDoubleAdBtn;
        private TMP_Text _bottomClaimDoubleAdLabel;
        private Button _closeBtn;
        private TMP_Text _closeLabel;

        private readonly DayCardRefs[] _cards = new DayCardRefs[DailyRewardService.CycleLength];
        private readonly char[] _timerCharBuf = new char[8];

        private bool _isBuilt;
        private int _activeAvailableDayIndex = -1;
        private int _lastTimerSecond = -1;
        private int _lastUtcDateKey = -1;

        public void Build(Transform parent)
        {
            if (_isBuilt) return;
            _isBuilt = true;

            if (transform.parent != parent) transform.SetParent(parent, false);
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            UIThemeConfig.StretchFull(rootRt);

            var selfImg = gameObject.GetComponent<Image>();
            if (selfImg == null) selfImg = gameObject.AddComponent<Image>();
            selfImg.color = UIThemeConfig.ModalBackdrop;
            selfImg.raycastTarget = true;

            var panel = UIThemeConfig.CreatePanel(transform, "Panel", UIThemeConfig.SurfaceDark, UIThemeConfig.TacticalCyan, true);
            _panelRt = panel.rectTransform;
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(1000f, 620f);

            // Заголовок и подзаголовок недели
            _titleLabel = UIThemeConfig.CreateText(_panelRt, "Title", "", UITypography.Title, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _titleLabel.rectTransform.anchorMin = new Vector2(0.08f, 1f);
            _titleLabel.rectTransform.anchorMax = new Vector2(0.92f, 1f);
            _titleLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -16f);
            _titleLabel.rectTransform.sizeDelta = new Vector2(0f, 44f);

            var weekRow = UIThemeConfig.CreateRect(_panelRt, "WeekInfoRow");
            weekRow.anchorMin = new Vector2(0.04f, 1f);
            weekRow.anchorMax = new Vector2(0.96f, 1f);
            weekRow.pivot = new Vector2(0.5f, 1f);
            weekRow.anchoredPosition = new Vector2(0f, -64f);
            weekRow.sizeDelta = new Vector2(0f, 34f);

            var weekPill = UIThemeConfig.CreatePanel(weekRow, "WeekPill", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false, true);
            weekPill.rectTransform.anchorMin = new Vector2(0f, 0f);
            weekPill.rectTransform.anchorMax = new Vector2(0.60f, 1f);
            weekPill.rectTransform.offsetMin = Vector2.zero;
            weekPill.rectTransform.offsetMax = new Vector2(-8f, 0f);
            _weekLabel = UIThemeConfig.CreateText(weekPill.transform, "WeekText", "", UITypography.Body, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_weekLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_weekLabel.rectTransform, 10f, 2f, 10f, 2f);

            var progPill = UIThemeConfig.CreatePanel(weekRow, "ProgressPill", UIThemeConfig.SurfaceCard, UIThemeConfig.ActionAmber, false, true);
            progPill.rectTransform.anchorMin = new Vector2(0.60f, 0f);
            progPill.rectTransform.anchorMax = new Vector2(1f, 1f);
            progPill.rectTransform.offsetMin = new Vector2(8f, 0f);
            progPill.rectTransform.offsetMax = Vector2.zero;
            _progressLabel = UIThemeConfig.CreateText(progPill.transform, "ProgText", "", UITypography.Body, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_progressLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_progressLabel.rectTransform, 10f, 2f, 10f, 2f);

            // Кнопка закрытия X в правом верхнем углу
            var xBtn = UIThemeConfig.CreateButton(_panelRt, "CloseXBtn", "X", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderSubtle);
            var xRt = xBtn.button.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 1f);
            xRt.anchorMax = new Vector2(1f, 1f);
            xRt.pivot = new Vector2(1f, 1f);
            xRt.anchoredPosition = new Vector2(-16f, -14f);
            xRt.sizeDelta = new Vector2(46f, 44f);
            xBtn.button.onClick.AddListener(Hide);

            // Область карточек (ScrollRect для безопасного отображения в портретном режиме и на маленьких экранах)
            var scrollGo = new GameObject("CardsScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_panelRt, false);
            var sImg = scrollGo.GetComponent<Image>();
            sImg.color = new Color(0.05f, 0.08f, 0.13f, 0.45f);
            sImg.raycastTarget = true;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                sImg.type = Image.Type.Sliced;
            }
            _cardsAreaRt = scrollGo.GetComponent<RectTransform>();
            _cardsAreaRt.anchorMin = new Vector2(0.03f, 0f);
            _cardsAreaRt.anchorMax = new Vector2(0.97f, 1f);
            _cardsAreaRt.offsetMin = new Vector2(0f, 106f);
            _cardsAreaRt.offsetMax = new Vector2(0f, -110f);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var vpImg = viewportGo.GetComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.001f);
            vpImg.raycastTarget = true;
            var vpRt = viewportGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt);

            _cardsGridRt = UIThemeConfig.CreateRect(viewportGo.transform, "CardsContainer");
            _cardsGridRt.anchorMin = new Vector2(0f, 1f);
            _cardsGridRt.anchorMax = new Vector2(1f, 1f);
            _cardsGridRt.pivot = new Vector2(0.5f, 1f);
            _cardsGridRt.offsetMin = Vector2.zero;
            _cardsGridRt.offsetMax = Vector2.zero;

            _portraitScroll = scrollGo.GetComponent<ScrollRect>();
            _portraitScroll.viewport = vpRt;
            _portraitScroll.content = _cardsGridRt;
            UIThemeConfig.ConfigureScrollRect(_portraitScroll, ScrollRect.MovementType.Clamped);
            UIThemeConfig.AttachVerticalScrollbar(_portraitScroll, scrollGo.transform, 7f, 4f, 6f, 6f, autoHide: true);

            for (int i = 0; i < DailyRewardService.CycleLength; i++)
            {
                _cards[i] = CreateDayCard(_cardsGridRt, i);
            }

            // Предупреждение при откате системной даты
            _clockWarningLabel = UIThemeConfig.CreateText(_panelRt, "ClockWarning", "", UITypography.Caption, UIThemeConfig.DangerRed, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _clockWarningLabel.rectTransform.anchorMin = new Vector2(0.04f, 0f);
            _clockWarningLabel.rectTransform.anchorMax = new Vector2(0.96f, 0f);
            _clockWarningLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
            _clockWarningLabel.rectTransform.anchoredPosition = new Vector2(0f, 76f);
            _clockWarningLabel.rectTransform.sizeDelta = new Vector2(0f, 26f);
            _clockWarningLabel.gameObject.SetActive(false);

            // Нижняя строка: таймер до 00:00 UTC + главные кнопки
            var bottomRow = UIThemeConfig.CreateRect(_panelRt, "BottomRow");
            bottomRow.anchorMin = new Vector2(0.03f, 0f);
            bottomRow.anchorMax = new Vector2(0.97f, 0f);
            bottomRow.pivot = new Vector2(0.5f, 0f);
            bottomRow.anchoredPosition = new Vector2(0f, 16f);
            bottomRow.sizeDelta = new Vector2(0f, 62f);

            var timerBox = UIThemeConfig.CreatePanel(bottomRow, "TimerBox", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false, true);
            var tRt = timerBox.rectTransform;
            _timerBoxRt = tRt;
            tRt.anchorMin = new Vector2(0f, 0.08f);
            tRt.anchorMax = new Vector2(0.50f, 0.92f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = new Vector2(-8f, 0f);

            _timerPrefixLabel = UIThemeConfig.CreateText(tRt, "TimerPrefix", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Right, true, FontStyles.Normal);
            _timerPrefixLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _timerPrefixLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _timerPrefixLabel.rectTransform.anchorMax = new Vector2(0.68f, 1f);
            _timerPrefixLabel.rectTransform.offsetMin = new Vector2(12f, 2f);
            _timerPrefixLabel.rectTransform.offsetMax = new Vector2(-4f, -2f);

            _timerDigitsLabel = UIThemeConfig.CreateDigitsText(tRt, "TimerDigits", "00:00:00", UITypography.Body, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left);
            _timerDigitsLabel.rectTransform.anchorMin = new Vector2(0.69f, 0f);
            _timerDigitsLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _timerDigitsLabel.rectTransform.offsetMin = new Vector2(2f, 2f);
            _timerDigitsLabel.rectTransform.offsetMax = new Vector2(-10f, -2f);

            var claimBtn = UIThemeConfig.CreateButton(bottomRow, "ClaimTodayBtn", "", UIThemeConfig.HpGreen, Color.white, UITypography.Body);
            UITypography.ApplyAutoSize(claimBtn.label, UITypography.Body, UITypography.Caption);
            var cRt = claimBtn.button.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.51f, 0f);
            cRt.anchorMax = new Vector2(0.76f, 1f);
            cRt.offsetMin = new Vector2(6f, 0f);
            cRt.offsetMax = new Vector2(-6f, 0f);
            _bottomClaimBtn = claimBtn.button;
            _bottomClaimLabel = claimBtn.label;
            _bottomClaimBtn.onClick.AddListener(OnClaimClicked);

            var claimDoubleBtn = UIThemeConfig.CreateButton(bottomRow, "ClaimTodayDoubleAdBtn", "", UIThemeConfig.ActionAmber, Color.white, UITypography.Caption, UIThemeConfig.ScrapGold);
            UITypography.ApplyAutoSize(claimDoubleBtn.label, UITypography.Body, UITypography.Caption);
            var cdRt = claimDoubleBtn.button.GetComponent<RectTransform>();
            cdRt.anchorMin = new Vector2(0.54f, 0f);
            cdRt.anchorMax = new Vector2(0.81f, 1f);
            cdRt.offsetMin = new Vector2(4f, 0f);
            cdRt.offsetMax = new Vector2(-4f, 0f);
            _bottomClaimDoubleAdBtn = claimDoubleBtn.button;
            _bottomClaimDoubleAdLabel = claimDoubleBtn.label;
            _bottomClaimDoubleAdBtn.onClick.AddListener(OnClaimDoubleAdClicked);
            _bottomClaimDoubleAdBtn.gameObject.SetActive(false);

            var closeBtn = UIThemeConfig.CreateButton(bottomRow, "CloseBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderSubtle);
            var clRt = closeBtn.button.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.76f, 0f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.offsetMin = new Vector2(6f, 0f);
            clRt.offsetMax = Vector2.zero;
            _closeBtn = closeBtn.button;
            _closeLabel = closeBtn.label;
            _closeBtn.onClick.AddListener(Hide);

            ApplyResponsiveLayout(Screen.width < Screen.height);
            EventBus.Subscribe<DailyRewardStateChangedEvent>(OnStateChanged);
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<DailyRewardStateChangedEvent>(OnStateChanged);
        }

        private DayCardRefs CreateDayCard(Transform parent, int index)
        {
            var refs = new DayCardRefs();
            var bg = UIThemeConfig.CreatePanel(parent, "DayCard_" + (index + 1), FutureCardBg, UIThemeConfig.BorderSubtle, true);
            refs.Root = bg.rectTransform;
            refs.Bg = bg;
            refs.Border = bg.GetComponent<BeveledBorder>();

            var stripGo = new GameObject("TopStrip", typeof(RectTransform), typeof(Image));
            stripGo.transform.SetParent(refs.Root, false);
            refs.TopStrip = stripGo.GetComponent<Image>();
            refs.TopStrip.raycastTarget = false;
            var sRt = refs.TopStrip.rectTransform;
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0.5f, 1f);
            sRt.offsetMin = new Vector2(4f, -8f);
            sRt.offsetMax = new Vector2(-4f, -2f);

            refs.DayLabel = UIThemeConfig.CreateText(refs.Root, "DayLabel", "", UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(refs.DayLabel, UITypography.Body, UITypography.Caption);
            refs.DayLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            refs.DayLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            refs.DayLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            refs.DayLabel.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            refs.DayLabel.rectTransform.sizeDelta = new Vector2(-12f, 24f);

            var swatch = UIThemeConfig.CreatePanel(refs.Root, "IconSwatch", UIThemeConfig.ScrapBadgeBg, UIThemeConfig.ActionAmber, false, true);
            refs.SwatchBg = swatch;
            refs.SwatchBorder = swatch.GetComponent<BeveledBorder>();
            var swRt = swatch.rectTransform;
            swRt.anchorMin = new Vector2(0.5f, 0.5f);
            swRt.anchorMax = new Vector2(0.5f, 0.5f);
            swRt.pivot = new Vector2(0.5f, 0.5f);
            swRt.anchoredPosition = new Vector2(0f, 18f);
            swRt.sizeDelta = new Vector2(68f, 52f);

            refs.SwatchText = UIThemeConfig.CreateDigitsText(swatch.transform, "SwatchVal", "", UITypography.Subtitle, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center);
            UITypography.ApplyAutoSize(refs.SwatchText, UITypography.Subtitle, UITypography.Caption);
            UIThemeConfig.StretchFull(refs.SwatchText.rectTransform, 4f, 4f, 4f, 4f);

            refs.RewardTitle = UIThemeConfig.CreateText(refs.Root, "RewardTitle", "", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(refs.RewardTitle, UITypography.Body, UITypography.Caption);
            refs.RewardTitle.rectTransform.anchorMin = new Vector2(0.05f, 0.25f);
            refs.RewardTitle.rectTransform.anchorMax = new Vector2(0.95f, 0.45f);
            refs.RewardTitle.rectTransform.offsetMin = Vector2.zero;
            refs.RewardTitle.rectTransform.offsetMax = Vector2.zero;

            refs.RewardDesc = UIThemeConfig.CreateText(refs.Root, "RewardDesc", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, false);
            refs.RewardDesc.rectTransform.anchorMin = new Vector2(0.06f, 0.16f);
            refs.RewardDesc.rectTransform.anchorMax = new Vector2(0.94f, 0.30f);
            refs.RewardDesc.rectTransform.offsetMin = Vector2.zero;
            refs.RewardDesc.rectTransform.offsetMax = Vector2.zero;

            var cBtn = UIThemeConfig.CreateButton(refs.Root, "CardClaimBtn", "", UIThemeConfig.HpGreen, Color.white, UITypography.Caption);
            var cbRt = cBtn.button.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.08f, 0.04f);
            cbRt.anchorMax = new Vector2(0.92f, 0.21f);
            cbRt.offsetMin = Vector2.zero;
            cbRt.offsetMax = Vector2.zero;
            refs.ClaimBtn = cBtn.button;
            refs.ClaimBtnLabel = cBtn.label;
            refs.ClaimBtn.onClick.AddListener(OnClaimClicked);

            var pill = UIThemeConfig.CreatePanel(refs.Root, "StatusPill", UIThemeConfig.SurfaceElevated, null, false, true);
            refs.StatusPill = pill.gameObject;
            refs.StatusPillBg = pill;
            var pRt = pill.rectTransform;
            pRt.anchorMin = new Vector2(0.08f, 0.04f);
            pRt.anchorMax = new Vector2(0.92f, 0.21f);
            pRt.offsetMin = Vector2.zero;
            pRt.offsetMax = Vector2.zero;

            refs.StatusIcon = UIThemeConfig.CreateIconImage(pill.transform, "StatusIcon", UIThemeConfig.Assets.CheckIcon, Color.white, new Vector2(18f, 18f));
            refs.StatusIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            refs.StatusIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            refs.StatusIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            refs.StatusIcon.rectTransform.anchoredPosition = new Vector2(8f, 0f);

            refs.StatusLabel = UIThemeConfig.CreateText(pill.transform, "StatusLabel", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(refs.StatusLabel.rectTransform, 28f, 2f, 6f, 2f);

            return refs;
        }

        public void Show()
        {
            if (!_isBuilt) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _lastTimerSecond = -1;
            _lastUtcDateKey = GetUtcDateKey();
            ApplyResponsiveLayout(Screen.width < Screen.height);
            Refresh();
            UpdateTimerZeroAlloc(true);
        }

        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                gameObject.SetActive(false);
            }
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            if (!_isBuilt || _panelRt == null || _cardsGridRt == null) return;

            if (isPortrait)
            {
                _panelRt.anchorMin = new Vector2(0.03f, 0.06f);
                _panelRt.anchorMax = new Vector2(0.97f, 0.94f);
                _panelRt.offsetMin = Vector2.zero;
                _panelRt.offsetMax = Vector2.zero;
                _panelRt.sizeDelta = Vector2.zero;

                float pad = 12f;
                float gap = 10f;
                float cardH = 190f;
                float gridH = pad * 2f + 4f * cardH + 3f * gap;
                _cardsGridRt.sizeDelta = new Vector2(0f, gridH);

                // 2 columns x 3 rows + wide Day 7 at bottom
                for (int i = 0; i < 6; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    float xMin = col == 0 ? 0.02f : 0.51f;
                    float xMax = col == 0 ? 0.49f : 0.98f;
                    float topY = -(pad + row * (cardH + gap));
                    RectTransform rt = _cards[i].Root;
                    rt.anchorMin = new Vector2(xMin, 1f);
                    rt.anchorMax = new Vector2(xMax, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.anchoredPosition = new Vector2(0f, topY);
                    rt.offsetMin = new Vector2(0f, topY - cardH);
                    rt.offsetMax = new Vector2(0f, topY);
                    LayoutCardInternals(_cards[i], false);
                }

                RectTransform day7 = _cards[6].Root;
                float d7Top = -(pad + 3f * (cardH + gap));
                day7.anchorMin = new Vector2(0.02f, 1f);
                day7.anchorMax = new Vector2(0.98f, 1f);
                day7.pivot = new Vector2(0.5f, 1f);
                day7.offsetMin = new Vector2(0f, d7Top - cardH);
                day7.offsetMax = new Vector2(0f, d7Top);
                LayoutCardInternals(_cards[6], true);
            }
            else
            {
                _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
                _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
                _panelRt.sizeDelta = new Vector2(1020f, 650f);
                _panelRt.anchoredPosition = Vector2.zero;

                // Fixed crisp 4+3 layout inside scrollable container
                float totalH = 418f;
                _cardsGridRt.sizeDelta = new Vector2(0f, totalH);
                float padX = 12f;
                float padY = 12f;
                float gap = 12f;
                float rowH = (totalH - padY * 2f - gap) * 0.5f;

                // Row 1: Days 1-4 (4 equal cards)
                float topY1 = -padY;
                for (int i = 0; i < 4; i++)
                {
                    float x0 = i * 0.25f;
                    float x1 = (i + 1) * 0.25f;
                    RectTransform rt = _cards[i].Root;
                    rt.anchorMin = new Vector2(x0, 1f);
                    rt.anchorMax = new Vector2(x1, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.offsetMin = new Vector2(i == 0 ? padX : gap * 0.5f, topY1 - rowH);
                    rt.offsetMax = new Vector2(i == 3 ? -padX : -gap * 0.5f, topY1);
                    LayoutCardInternals(_cards[i], false);
                }

                // Row 2: Days 5-6 (0.25 each) + Day 7 grand reward (0.50 width)
                float topY2 = -(padY + rowH + gap);
                for (int i = 4; i < 6; i++)
                {
                    int col = i - 4;
                    float x0 = col * 0.25f;
                    float x1 = (col + 1) * 0.25f;
                    RectTransform rt = _cards[i].Root;
                    rt.anchorMin = new Vector2(x0, 1f);
                    rt.anchorMax = new Vector2(x1, 1f);
                    rt.pivot = new Vector2(0.5f, 1f);
                    rt.offsetMin = new Vector2(col == 0 ? padX : gap * 0.5f, topY2 - rowH);
                    rt.offsetMax = new Vector2(-gap * 0.5f, topY2);
                    LayoutCardInternals(_cards[i], false);
                }

                RectTransform d7Rt = _cards[6].Root;
                d7Rt.anchorMin = new Vector2(0.5f, 1f);
                d7Rt.anchorMax = new Vector2(1f, 1f);
                d7Rt.pivot = new Vector2(0.5f, 1f);
                d7Rt.offsetMin = new Vector2(gap * 0.5f, topY2 - rowH);
                d7Rt.offsetMax = new Vector2(-padX, topY2);
                LayoutCardInternals(_cards[6], true);
            }

            if (_portraitScroll != null)
            {
                _portraitScroll.StopMovement();
                _portraitScroll.verticalNormalizedPosition = 1f;
            }
        }

        private static void LayoutCardInternals(DayCardRefs card, bool isWideGrandCard)
        {
            if (card == null) return;
            var swRt = card.SwatchBg.rectTransform;
            if (isWideGrandCard)
            {
                swRt.anchorMin = new Vector2(0.18f, 0.54f);
                swRt.anchorMax = new Vector2(0.18f, 0.54f);
                swRt.anchoredPosition = Vector2.zero;
                swRt.sizeDelta = new Vector2(98f, 66f);

                card.RewardTitle.rectTransform.anchorMin = new Vector2(0.35f, 0.52f);
                card.RewardTitle.rectTransform.anchorMax = new Vector2(0.95f, 0.74f);
                card.RewardTitle.alignment = TextAlignmentOptions.Left;

                card.RewardDesc.rectTransform.anchorMin = new Vector2(0.35f, 0.28f);
                card.RewardDesc.rectTransform.anchorMax = new Vector2(0.95f, 0.50f);
                card.RewardDesc.alignment = TextAlignmentOptions.Left;
            }
            else
            {
                swRt.anchorMin = new Vector2(0.5f, 0.63f);
                swRt.anchorMax = new Vector2(0.5f, 0.63f);
                swRt.anchoredPosition = Vector2.zero;
                swRt.sizeDelta = new Vector2(84f, 44f);

                card.RewardTitle.rectTransform.anchorMin = new Vector2(0.06f, 0.34f);
                card.RewardTitle.rectTransform.anchorMax = new Vector2(0.94f, 0.49f);
                card.RewardTitle.alignment = TextAlignmentOptions.Center;

                card.RewardDesc.rectTransform.anchorMin = new Vector2(0.06f, 0.23f);
                card.RewardDesc.rectTransform.anchorMax = new Vector2(0.94f, 0.34f);
                card.RewardDesc.alignment = TextAlignmentOptions.Center;
            }
        }

        public void RefreshLocalization()
        {
            if (!_isBuilt) return;
            Refresh();
        }

        public void Refresh()
        {
            var daily = RunSessionController.Instance?.DailyRewards;
            if (daily == null || !_isBuilt) return;

            UIThemeConfig.SetDualText(_titleLabel, LocalizationService.T("daily_rewards_title"));
            int weekNum = daily.DisplayedWeekNumber;
            string weekStr = weekNum == 1
                ? LocalizationService.T("daily_rewards_week_1")
                : LocalizationService.Format("daily_rewards_week_repeat", weekNum);
            UIThemeConfig.SetDualText(_weekLabel, weekStr);
            UIThemeConfig.SetDualText(_progressLabel, LocalizationService.Format("daily_rewards_progress", daily.TotalClaims));
            UIThemeConfig.SetDualText(_timerPrefixLabel, LocalizationService.T("daily_next_timer"));
            UIThemeConfig.SetDualText(_bottomClaimLabel, LocalizationService.T("daily_claim_btn"));
            UIThemeConfig.SetDualText(_closeLabel, LocalizationService.T("close_btn"));

            bool rollback = daily.IsClockRollbackDetected;
            _clockWarningLabel.gameObject.SetActive(rollback);
            if (rollback)
            {
                UIThemeConfig.SetDualText(_clockWarningLabel, LocalizationService.T("daily_clock_warning"));
            }

            bool canClaim = daily.CanClaimToday;
            bool canDouble = daily.CanDoubleTodayReward(out DailyRewardEntry todayEntry);
            _bottomClaimBtn.gameObject.SetActive(canClaim);
            _bottomClaimBtn.interactable = canClaim;
            if (_bottomClaimDoubleAdBtn != null)
            {
                _bottomClaimDoubleAdBtn.gameObject.SetActive(canDouble);
                _bottomClaimDoubleAdBtn.interactable = canDouble;
                if (canDouble)
                {
                    string dblKey = todayEntry.RewardType == DailyRewardType.UniqueDrone
                        ? "daily_claim_x2_drone_btn"
                        : "daily_claim_x2_btn";
                    UIThemeConfig.SetDualText(_bottomClaimDoubleAdLabel, LocalizationService.T(dblKey));
                }
            }

            if (_timerBoxRt != null && _bottomClaimBtn != null && _closeBtn != null)
            {
                var cRt = _bottomClaimBtn.GetComponent<RectTransform>();
                var clRt = _closeBtn.GetComponent<RectTransform>();
                if (canDouble && _bottomClaimDoubleAdBtn != null)
                {
                    _timerBoxRt.anchorMax = new Vector2(0.35f, 0.92f);
                    cRt.anchorMin = new Vector2(0.36f, 0f);
                    cRt.anchorMax = new Vector2(0.54f, 1f);
                    var cdRt = _bottomClaimDoubleAdBtn.GetComponent<RectTransform>();
                    cdRt.anchorMin = new Vector2(0.55f, 0f);
                    cdRt.anchorMax = new Vector2(0.81f, 1f);
                    clRt.anchorMin = new Vector2(0.82f, 0f);
                    clRt.anchorMax = new Vector2(1f, 1f);
                }
                else
                {
                    _timerBoxRt.anchorMax = new Vector2(0.50f, 0.92f);
                    cRt.anchorMin = new Vector2(0.51f, 0f);
                    cRt.anchorMax = new Vector2(0.76f, 1f);
                    clRt.anchorMin = new Vector2(0.76f, 0f);
                    clRt.anchorMax = new Vector2(1f, 1f);
                }
            }

            _activeAvailableDayIndex = -1;
            for (int i = 0; i < DailyRewardService.CycleLength; i++)
            {
                DailyRewardEntry entry = daily.GetEntryForDisplayedDay(i);
                DailyRewardCardState state = daily.GetCardStateForDisplayedDay(i);
                if (state == DailyRewardCardState.AvailableToday) _activeAvailableDayIndex = i;
                PopulateCard(_cards[i], entry, state, daily);
            }

            _lastTimerSecond = -1;
            UpdateTimerZeroAlloc(true);
        }

        private static void PopulateCard(DayCardRefs card, in DailyRewardEntry entry, DailyRewardCardState state, DailyRewardService daily)
        {
            UIThemeConfig.SetDualText(card.DayLabel, LocalizationService.Format("daily_day_label", entry.DayNumber));

            Color accent;
            switch (entry.RewardType)
            {
                case DailyRewardType.Scrap:
                    accent = UIThemeConfig.ActionAmber;
                    card.SwatchBg.color = UIThemeConfig.ScrapBadgeBg;
                    if (card.SwatchBorder != null) card.SwatchBorder.effectColor = UIThemeConfig.ActionAmber;
                    card.SwatchText.color = UIThemeConfig.ScrapGold;
                    card.SwatchText.text = "+" + entry.ScrapAmount;
                    UIThemeConfig.SetDualText(card.RewardTitle, LocalizationService.Format("daily_reward_scrap_val", entry.ScrapAmount));
                    UIThemeConfig.SetDualText(card.RewardDesc, LocalizationService.T("daily_reward_scrap_title"));
                    break;

                case DailyRewardType.Skin:
                    accent = ShogunSwatchBorder;
                    card.SwatchBg.color = ShogunSwatchBg;
                    if (card.SwatchBorder != null) card.SwatchBorder.effectColor = ShogunSwatchBorder;
                    card.SwatchText.color = UIThemeConfig.ScrapGold;
                    card.SwatchText.text = "3D";
                    UIThemeConfig.SetDualText(card.RewardTitle, LocalizationService.T("skin_3d_shogun"));
                    bool ownedBeforeClaim = state != DailyRewardCardState.Claimed && daily.IsSkinOwnedByPlayer(entry.SkinId);
                    UIThemeConfig.SetDualText(card.RewardDesc, ownedBeforeClaim
                        ? LocalizationService.Format("daily_reward_compensation", entry.ScrapAmount)
                        : LocalizationService.T("daily_reward_shogun_desc"));
                    break;

                case DailyRewardType.DroneShards:
                    accent = ShardsAccent;
                    card.SwatchBg.color = ShardsBadgeBg;
                    if (card.SwatchBorder != null) card.SwatchBorder.effectColor = ShardsAccent;
                    card.SwatchText.color = new Color(0.76f, 0.66f, 1f, 1f);
                    card.SwatchText.text = "+" + entry.ShardsAmount;
                    UIThemeConfig.SetDualText(card.RewardTitle, LocalizationService.Format("daily_reward_shards_val", entry.ShardsAmount));
                    UIThemeConfig.SetDualText(card.RewardDesc, LocalizationService.T("daily_reward_shards_title"));
                    break;

                case DailyRewardType.UniqueDrone:
                default:
                    accent = UIThemeConfig.TacticalCyan;
                    card.SwatchBg.color = new Color(0.08f, 0.22f, 0.30f, 0.98f);
                    if (card.SwatchBorder != null) card.SwatchBorder.effectColor = UIThemeConfig.ScrapGold;
                    card.SwatchText.color = UIThemeConfig.TacticalCyan;
                    card.SwatchText.text = "+" + entry.ShardsAmount;
                    UIThemeConfig.SetDualText(card.RewardTitle, LocalizationService.T(entry.UniqueDroneNameKey));
                    string droneDesc = state == DailyRewardCardState.Claimed
                        ? LocalizationService.T("daily_reward_drone_unlocked_tag") + "  /  +" + entry.ShardsAmount + " " + LocalizationService.T("shards_short")
                        : LocalizationService.Format("daily_reward_unique_drone_desc", entry.ShardsAmount);
                    UIThemeConfig.SetDualText(card.RewardDesc, droneDesc);
                    break;
            }

            card.TopStrip.color = accent;

            bool isClaimed = state == DailyRewardCardState.Claimed;
            bool isAvailable = state == DailyRewardCardState.AvailableToday;

            card.Bg.color = isClaimed ? ClaimedCardBg : (isAvailable ? AvailableCardBg : FutureCardBg);
            if (card.Border != null)
            {
                card.Border.effectColor = isClaimed
                    ? UIThemeConfig.HpGreen
                    : (isAvailable ? UIThemeConfig.ScrapGold : UIThemeConfig.BorderSubtle);
            }
            card.DayLabel.color = isAvailable ? UIThemeConfig.ScrapGold : (isClaimed ? UIThemeConfig.HpGreen : UIThemeConfig.TextSecondary);

            card.ClaimBtn.gameObject.SetActive(isAvailable);
            card.StatusPill.SetActive(!isAvailable);

            if (isAvailable)
            {
                UIThemeConfig.SetDualText(card.ClaimBtnLabel, LocalizationService.T("daily_claim_btn"));
            }
            else if (isClaimed)
            {
                card.StatusPillBg.color = new Color(0.06f, 0.32f, 0.24f, 0.95f);
                card.StatusIcon.sprite = UIThemeConfig.Assets.CheckIcon;
                card.StatusIcon.color = UIThemeConfig.HpGreen;
                card.StatusIcon.gameObject.SetActive(UIThemeConfig.Assets.CheckIcon != null);
                card.StatusLabel.color = UIThemeConfig.HpGreen;
                UIThemeConfig.SetDualText(card.StatusLabel, LocalizationService.T("daily_status_claimed"));
            }
            else
            {
                card.StatusPillBg.color = UIThemeConfig.SurfaceElevated;
                card.StatusIcon.sprite = UIThemeConfig.Assets.LockIcon;
                card.StatusIcon.color = UIThemeConfig.TextSecondary;
                card.StatusIcon.gameObject.SetActive(UIThemeConfig.Assets.LockIcon != null);
                card.StatusLabel.color = UIThemeConfig.TextSecondary;
                UIThemeConfig.SetDualText(card.StatusLabel, LocalizationService.T("daily_status_future"));
            }
        }

        private void OnClaimClicked()
        {
            var daily = RunSessionController.Instance?.DailyRewards;
            if (daily == null) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            if (!daily.TryClaimToday(out DailyClaimResult result))
            {
                Refresh();
                return;
            }

            PublishClaimToast(result);
            Refresh();
        }

        private void OnClaimDoubleAdClicked()
        {
            var daily = RunSessionController.Instance?.DailyRewards;
            var platform = GameBootstrapper.Instance?.Platform;
            if (daily == null || platform == null || platform.IsAdShowing) return;
            if (!daily.CanDoubleTodayReward()) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            platform.ShowRewarded("double_daily_reward", () =>
            {
                if (daily.TryClaimToday(out DailyClaimResult result, doubleCurrency: true))
                {
                    PublishClaimToast(result);
                }
                Refresh();
            });
        }

        private static void PublishClaimToast(DailyClaimResult result)
        {
            string toastMsg;
            Color toastColor;
            switch (result.Entry.RewardType)
            {
                case DailyRewardType.Scrap:
                    toastMsg = LocalizationService.Format("daily_claimed_toast_scrap", result.Entry.DayNumber, result.GrantedScrap);
                    toastColor = UIThemeConfig.ActionAmber;
                    break;
                case DailyRewardType.Skin:
                    if (result.WasSkinCompensation)
                    {
                        toastMsg = LocalizationService.Format("daily_claimed_toast_skin_comp", result.GrantedScrap);
                        toastColor = UIThemeConfig.ActionAmber;
                    }
                    else
                    {
                        toastMsg = LocalizationService.Format("daily_claimed_toast_skin", result.Entry.DayNumber, LocalizationService.T("skin_3d_shogun"));
                        toastColor = ShogunSwatchBorder;
                    }
                    break;
                case DailyRewardType.DroneShards:
                    toastMsg = LocalizationService.Format("daily_claimed_toast_shards", result.Entry.DayNumber, result.GrantedShards);
                    toastColor = ShardsAccent;
                    break;
                case DailyRewardType.UniqueDrone:
                default:
                    toastMsg = LocalizationService.Format("daily_claimed_toast_drone", LocalizationService.T(result.Entry.UniqueDroneNameKey), result.GrantedShards);
                    toastColor = UIThemeConfig.TacticalCyan;
                    break;
            }

            EventBus.Publish(new ToastEvent { Message = toastMsg, AccentColor = toastColor });
        }

        private void OnStateChanged(DailyRewardStateChangedEvent evt)
        {
            if (gameObject.activeInHierarchy) Refresh();
        }

        private void Update()
        {
            int dateKey = GetUtcDateKey();
            if (dateKey != _lastUtcDateKey)
            {
                _lastUtcDateKey = dateKey;
                Refresh();
            }

            UpdateTimerZeroAlloc(false);

            // Мягкая пульсация рамки доступного дня (без аллокаций)
            if (_activeAvailableDayIndex >= 0 && _activeAvailableDayIndex < _cards.Length)
            {
                BeveledBorder border = _cards[_activeAvailableDayIndex].Border;
                if (border != null && border.BorderImage != null)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
                    border.BorderImage.color = Color.Lerp(UIThemeConfig.ActionAmber, new Color(1f, 0.94f, 0.55f, 1f), pulse);
                }
            }
        }

        private void UpdateTimerZeroAlloc(bool force)
        {
            if (_timerDigitsLabel == null) return;
            DateTime nowUtc = DateTime.UtcNow;
            int secondsInDay = nowUtc.Hour * 3600 + nowUtc.Minute * 60 + nowUtc.Second;
            int remaining = 86400 - secondsInDay;
            if (remaining < 0) remaining = 0;

            if (!force && remaining == _lastTimerSecond) return;
            _lastTimerSecond = remaining;

            int hh = remaining / 3600;
            int mm = (remaining % 3600) / 60;
            int ss = remaining % 60;

            _timerCharBuf[0] = (char)('0' + (hh / 10));
            _timerCharBuf[1] = (char)('0' + (hh % 10));
            _timerCharBuf[2] = ':';
            _timerCharBuf[3] = (char)('0' + (mm / 10));
            _timerCharBuf[4] = (char)('0' + (mm % 10));
            _timerCharBuf[5] = ':';
            _timerCharBuf[6] = (char)('0' + (ss / 10));
            _timerCharBuf[7] = (char)('0' + (ss % 10));
            _timerDigitsLabel.SetCharArray(_timerCharBuf, 0, 8);
        }

        private static int GetUtcDateKey()
        {
            DateTime d = DateTime.UtcNow;
            return d.Year * 10000 + d.Month * 100 + d.Day;
        }
    }
}
