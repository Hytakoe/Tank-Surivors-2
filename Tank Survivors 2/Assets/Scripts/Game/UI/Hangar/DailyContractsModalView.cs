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
    /// Процедурное модальное окно Ежедневных контрактов (3 квеста/день UTC + бонусный сундук 3/3).
    /// Использует 4 константы UITypography и обновляет таймер до 00:00 UTC через char[] без аллокаций.
    /// </summary>
    public sealed class DailyContractsModalView : MonoBehaviour
    {
        private static readonly Color ContractsAccent = UITheme.AccentCyan;
        private static readonly Color ActiveCardBg = UITheme.BgCard;
        private static readonly Color ReadyCardBg = new Color(0.09f, 0.17f, 0.15f, 0.98f);
        private static readonly Color ClaimedCardBg = UITheme.AccentEmeraldBg;
        private static readonly Color ReadyBorderBase = UITheme.AccentAmber;
        private static readonly Color ReadyBorderPulse = UITheme.AccentAmberSoft;

        private sealed class ContractCardRefs
        {
            public RectTransform Root;
            public LayoutElement Layout;
            public Image Bg;
            public BeveledBorder Border;
            public Image AccentStrip;
            public RectTransform TextBlock;
            public TMP_Text TitleLabel;
            public TMP_Text DescLabel;
            public RectTransform ProgressBarBg;
            public Image ProgressBarFill;
            public TMP_Text ProgressText;
            public TMP_Text RewardLabel;
            public RectTransform ActionSlot;
            public Button ClaimBtn;
            public TMP_Text ClaimBtnLabel;
            public GameObject StatusPill;
            public Image StatusPillBg;
            public Image StatusIcon;
            public TMP_Text StatusLabel;
            public bool IsReadyToClaim;
        }

        private RectTransform _panelRt;
        private ScrollRect _scrollRect;
        private RectTransform _contentRt;

        private TMP_Text _titleLabel;
        private TMP_Text _subtitleLabel;
        private TMP_Text _timerPrefixLabel;
        private TMP_Text _timerDigitsLabel;

        // Нижний блок бонусного сундука 3/3
        private RectTransform _bonusBoxRt;
        private Image _bonusBoxBg;
        private BeveledBorder _bonusBoxBorder;
        private TMP_Text _bonusTitleLabel;
        private TMP_Text _bonusDescLabel;
        private Image _bonusBarFill;
        private TMP_Text _bonusBarText;
        private Button _bonusClaimBtn;
        private Image _bonusClaimBtnBg;
        private BeveledBorder _bonusClaimBtnBorder;
        private TMP_Text _bonusClaimBtnLabel;
        private bool _bonusReadyToClaim;

        private readonly ContractCardRefs[] _cards = new ContractCardRefs[DailyContractService.SlotsPerDay];
        private readonly char[] _timerCharBuf = new char[8];

        private bool _isBuilt;
        private bool _isPortrait;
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

            var backdrop = gameObject.GetComponent<Image>();
            if (backdrop == null) backdrop = gameObject.AddComponent<Image>();
            backdrop.color = UITheme.BgBackdrop;
            backdrop.raycastTarget = true;

            var panel = UIThemeConfig.CreatePanel(transform, "Panel", UITheme.BgPanel, UITheme.BorderStrong, true);
            _panelRt = panel.rectTransform;
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(980f, 660f);

            // Заголовок и подзаголовок
            _titleLabel = UIThemeConfig.CreateText(_panelRt, "Title", "", UITypography.Title, UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_titleLabel, UITypography.Title, UITypography.Body);
            _titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _titleLabel.rectTransform.anchorMin = new Vector2(0.03f, 1f);
            _titleLabel.rectTransform.anchorMax = new Vector2(0.70f, 1f);
            _titleLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            _titleLabel.rectTransform.sizeDelta = new Vector2(0f, 40f);

            _subtitleLabel = UIThemeConfig.CreateText(_panelRt, "Subtitle", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, false);
            UITypography.ApplyAutoSize(_subtitleLabel, UITypography.Caption, UITypography.Caption);
            _subtitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _subtitleLabel.rectTransform.anchorMin = new Vector2(0.03f, 1f);
            _subtitleLabel.rectTransform.anchorMax = new Vector2(0.70f, 1f);
            _subtitleLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _subtitleLabel.rectTransform.anchoredPosition = new Vector2(0f, -54f);
            _subtitleLabel.rectTransform.sizeDelta = new Vector2(0f, 24f);

            var timerPill = UIThemeConfig.CreatePanel(_panelRt, "TimerPill", UITheme.BgInset, UITheme.BorderNeutral, false, true);
            timerPill.rectTransform.anchorMin = new Vector2(0.68f, 1f);
            timerPill.rectTransform.anchorMax = new Vector2(0.91f, 1f);
            timerPill.rectTransform.pivot = new Vector2(0.5f, 1f);
            timerPill.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            timerPill.rectTransform.sizeDelta = new Vector2(0f, 46f);

            _timerPrefixLabel = UIThemeConfig.CreateText(timerPill.transform, "TimerPrefix", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, false);
            _timerPrefixLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _timerPrefixLabel.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            _timerPrefixLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _timerPrefixLabel.rectTransform.offsetMin = new Vector2(8f, 0f);
            _timerPrefixLabel.rectTransform.offsetMax = new Vector2(-8f, -2f);

            _timerDigitsLabel = UIThemeConfig.CreateDigitsText(timerPill.transform, "TimerDigits", "00:00:00", UITypography.Body, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center);
            _timerDigitsLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _timerDigitsLabel.rectTransform.anchorMax = new Vector2(1f, 0.54f);
            _timerDigitsLabel.rectTransform.offsetMin = new Vector2(8f, 2f);
            _timerDigitsLabel.rectTransform.offsetMax = new Vector2(-8f, 0f);

            var xBtn = UIThemeConfig.CreateButton(_panelRt, "CloseXBtn", "X", UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var xRt = xBtn.button.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 1f);
            xRt.anchorMax = new Vector2(1f, 1f);
            xRt.pivot = new Vector2(1f, 1f);
            xRt.anchoredPosition = new Vector2(-16f, -18f);
            xRt.sizeDelta = new Vector2(46f, 42f);
            xBtn.button.onClick.AddListener(Hide);

            // Область 3 карточек контрактов (ScrollRect для безопасной адаптации на узких/мобильных экранах)
            var scrollGo = new GameObject("ContractsScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_panelRt, false);
            var sImg = scrollGo.GetComponent<Image>();
            sImg.color = UITheme.BgInset;
            sImg.raycastTarget = true;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                sImg.type = Image.Type.Sliced;
            }
            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.03f, 0f);
            sRt.anchorMax = new Vector2(0.97f, 1f);
            sRt.offsetMin = new Vector2(0f, 134f);
            sRt.offsetMax = new Vector2(0f, -86f);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var vpImg = viewportGo.GetComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.001f);
            vpImg.raycastTarget = true;
            var vpRt = viewportGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt, 0f, 0f, 12f, 0f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(viewportGo.transform, false);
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

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.viewport = vpRt;
            _scrollRect.content = _contentRt;
            UIThemeConfig.ConfigureScrollRect(_scrollRect, ScrollRect.MovementType.Clamped);
            UIThemeConfig.AttachVerticalScrollbar(_scrollRect, scrollGo.transform, 7f, 4f, 6f, 6f, autoHide: true);

            for (int i = 0; i < DailyContractService.SlotsPerDay; i++)
            {
                _cards[i] = CreateContractCard(_contentRt, i);
            }

            // Нижний блок бонусного сундука 3/3
            var bonusPanel = UIThemeConfig.CreatePanel(_panelRt, "BonusChestBox", UITheme.BgCard, UITheme.BorderNeutral, true);
            _bonusBoxRt = bonusPanel.rectTransform;
            _bonusBoxBg = bonusPanel;
            _bonusBoxBorder = bonusPanel.GetComponent<BeveledBorder>();
            _bonusBoxRt.anchorMin = new Vector2(0.03f, 0f);
            _bonusBoxRt.anchorMax = new Vector2(0.97f, 0f);
            _bonusBoxRt.pivot = new Vector2(0.5f, 0f);
            _bonusBoxRt.anchoredPosition = new Vector2(0f, 18f);
            _bonusBoxRt.sizeDelta = new Vector2(0f, 106f);

            _bonusTitleLabel = UIThemeConfig.CreateText(_bonusBoxRt, "BonusTitle", "", UITypography.Subtitle, UITheme.AccentAmberSoft, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_bonusTitleLabel, UITypography.Subtitle, UITypography.Body);
            _bonusTitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _bonusTitleLabel.rectTransform.anchorMin = new Vector2(0f, 0.62f);
            _bonusTitleLabel.rectTransform.anchorMax = new Vector2(0.68f, 0.96f);
            _bonusTitleLabel.rectTransform.offsetMin = new Vector2(18f, 0f);
            _bonusTitleLabel.rectTransform.offsetMax = Vector2.zero;

            _bonusDescLabel = UIThemeConfig.CreateText(_bonusBoxRt, "BonusDesc", "", UITypography.Body, UITheme.TextPrimary, TextAlignmentOptions.Left, false);
            UITypography.ApplyAutoSize(_bonusDescLabel, UITypography.Body, UITypography.Caption);
            _bonusDescLabel.rectTransform.anchorMin = new Vector2(0f, 0.34f);
            _bonusDescLabel.rectTransform.anchorMax = new Vector2(0.68f, 0.62f);
            _bonusDescLabel.rectTransform.offsetMin = new Vector2(18f, 0f);
            _bonusDescLabel.rectTransform.offsetMax = Vector2.zero;

            var bBar = UIThemeConfig.CreateBar(_bonusBoxRt, "BonusProgressBar", UITheme.BgInset, UITheme.AccentAmber);
            bBar.bg.rectTransform.anchorMin = new Vector2(0f, 0.08f);
            bBar.bg.rectTransform.anchorMax = new Vector2(0.68f, 0.32f);
            bBar.bg.rectTransform.offsetMin = new Vector2(18f, 0f);
            bBar.bg.rectTransform.offsetMax = Vector2.zero;
            UIThemeConfig.AddBeveledBorder(bBar.bg.gameObject, UITheme.BorderNeutral, 1.4f);
            _bonusBarFill = bBar.fill;
            _bonusBarText = UIThemeConfig.CreateDigitsText(bBar.bg.transform, "BonusBarDigits", "0 / 3", UITypography.Caption, UITheme.TextPrimary, TextAlignmentOptions.Center);
            var bbShadow = _bonusBarText.gameObject.AddComponent<Shadow>();
            bbShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            bbShadow.effectDistance = new Vector2(1f, -1f);
            UIThemeConfig.StretchFull(_bonusBarText.rectTransform, 8f, 2f, 8f, 2f);

            var bBtn = UIThemeConfig.CreateButton(_bonusBoxRt, "BonusClaimBtn", "", UITheme.BtnDisabledBg, UITheme.TextMuted, UITypography.Body, UITheme.BtnDisabledBorder);
            UITypography.ApplyAutoSize(bBtn.label, UITypography.Body, UITypography.Caption);
            var bbRt = bBtn.button.GetComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0.71f, 0.18f);
            bbRt.anchorMax = new Vector2(0.98f, 0.82f);
            bbRt.offsetMin = Vector2.zero;
            bbRt.offsetMax = Vector2.zero;
            _bonusClaimBtn = bBtn.button;
            _bonusClaimBtnBg = bBtn.bg;
            _bonusClaimBtnBorder = bBtn.button.GetComponent<BeveledBorder>();
            _bonusClaimBtnLabel = bBtn.label;
            _bonusClaimBtn.onClick.AddListener(OnBonusChestClicked);

            EventBus.Subscribe<DailyContractStateChangedEvent>(OnContractsChanged);
            ApplyResponsiveLayout(Screen.width < Screen.height);
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<DailyContractStateChangedEvent>(OnContractsChanged);
        }

        private ContractCardRefs CreateContractCard(Transform parent, int slotIndex)
        {
            var refs = new ContractCardRefs();
            var bg = UIThemeConfig.CreatePanel(parent, "ContractCard_" + slotIndex, ActiveCardBg, UIThemeConfig.BorderSubtle, true);
            refs.Root = bg.rectTransform;
            refs.Bg = bg;
            refs.Border = bg.GetComponent<BeveledBorder>();

            var le = bg.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 114f;
            le.minHeight = 108f;
            refs.Layout = le;

            refs.AccentStrip = UIThemeConfig.CreateRarityStrip(refs.Root, ContractsAccent, 6f, 3f);

            refs.TextBlock = UIThemeConfig.CreateRect(refs.Root, "TextBlock");

            refs.TitleLabel = UIThemeConfig.CreateText(refs.TextBlock, "Title", "", UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(refs.TitleLabel, UITypography.Subtitle, UITypography.Body);
            refs.TitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            refs.TitleLabel.rectTransform.anchorMin = new Vector2(0f, 0.68f);
            refs.TitleLabel.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            refs.TitleLabel.rectTransform.offsetMin = Vector2.zero;
            refs.TitleLabel.rectTransform.offsetMax = Vector2.zero;

            refs.RewardLabel = UIThemeConfig.CreateText(refs.TextBlock, "Reward", "", UITypography.Caption, UIThemeConfig.ScrapGold, TextAlignmentOptions.Right, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(refs.RewardLabel, UITypography.Body, UITypography.Caption);
            refs.RewardLabel.textWrappingMode = TextWrappingModes.NoWrap;
            refs.RewardLabel.rectTransform.anchorMin = new Vector2(0.62f, 0.68f);
            refs.RewardLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            refs.RewardLabel.rectTransform.offsetMin = Vector2.zero;
            refs.RewardLabel.rectTransform.offsetMax = Vector2.zero;

            refs.DescLabel = UIThemeConfig.CreateText(refs.TextBlock, "Desc", "", UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, false);
            UITypography.ApplyAutoSize(refs.DescLabel, UITypography.Body, UITypography.Caption);
            refs.DescLabel.rectTransform.anchorMin = new Vector2(0f, 0.34f);
            refs.DescLabel.rectTransform.anchorMax = new Vector2(1f, 0.68f);
            refs.DescLabel.rectTransform.offsetMin = Vector2.zero;
            refs.DescLabel.rectTransform.offsetMax = Vector2.zero;

            var bar = UIThemeConfig.CreateBar(refs.TextBlock, "ProgressBar", UITheme.BgInset, ContractsAccent);
            refs.ProgressBarBg = bar.bg.rectTransform;
            refs.ProgressBarBg.anchorMin = new Vector2(0f, 0.04f);
            refs.ProgressBarBg.anchorMax = new Vector2(1f, 0.34f);
            refs.ProgressBarBg.offsetMin = Vector2.zero;
            refs.ProgressBarBg.offsetMax = Vector2.zero;
            UIThemeConfig.AddBeveledBorder(bar.bg.gameObject, UITheme.BorderNeutral, 1.4f);
            refs.ProgressBarFill = bar.fill;

            refs.ProgressText = UIThemeConfig.CreateDigitsText(bar.bg.transform, "ProgressText", "0 / 0", UITypography.Caption, UITheme.TextPrimary, TextAlignmentOptions.Center);
            var pShadow = refs.ProgressText.gameObject.AddComponent<Shadow>();
            pShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            pShadow.effectDistance = new Vector2(1f, -1f);
            UIThemeConfig.StretchFull(refs.ProgressText.rectTransform, 8f, 2f, 8f, 2f);

            refs.ActionSlot = UIThemeConfig.CreateRect(refs.Root, "ActionSlot");

            var btn = UIThemeConfig.CreateButton(refs.ActionSlot, "ClaimBtn", "", UIThemeConfig.HpGreen, Color.white, UITypography.Body);
            UIThemeConfig.StretchFull(btn.button.GetComponent<RectTransform>());
            UITypography.ApplyAutoSize(btn.label, UITypography.Body, UITypography.Caption);
            refs.ClaimBtn = btn.button;
            refs.ClaimBtnLabel = btn.label;
            int capturedSlot = slotIndex;
            refs.ClaimBtn.onClick.AddListener(() => OnClaimContractClicked(capturedSlot));

            var pill = UIThemeConfig.CreatePanel(refs.ActionSlot, "StatusPill", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            UIThemeConfig.StretchFull(pill.rectTransform);
            refs.StatusPill = pill.gameObject;
            refs.StatusPillBg = pill;

            refs.StatusIcon = UIThemeConfig.CreateIconImage(pill.transform, "Check", UIThemeConfig.Assets.CheckIcon, UIThemeConfig.HpGreen, new Vector2(20f, 20f));
            refs.StatusIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            refs.StatusIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            refs.StatusIcon.rectTransform.pivot = new Vector2(0f, 0.5f);
            refs.StatusIcon.rectTransform.anchoredPosition = new Vector2(10f, 0f);

            refs.StatusLabel = UIThemeConfig.CreateText(pill.transform, "StatusText", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(refs.StatusLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(refs.StatusLabel.rectTransform, 8f, 4f, 8f, 4f);

            LayoutCardInternals(refs, _isPortrait);
            return refs;
        }

        public void Show()
        {
            if (!_isBuilt) return;
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.DailyContracts)) return;
            RunSessionController.Instance?.DailyContracts?.EnsureDailyContractsCurrent(saveIfChanged: true);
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
            _isPortrait = isPortrait;
            if (!_isBuilt || _panelRt == null) return;

            if (isPortrait)
            {
                _panelRt.anchorMin = new Vector2(0.03f, 0.05f);
                _panelRt.anchorMax = new Vector2(0.97f, 0.95f);
                _panelRt.offsetMin = Vector2.zero;
                _panelRt.offsetMax = Vector2.zero;
                _panelRt.sizeDelta = Vector2.zero;
            }
            else
            {
                _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
                _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
                _panelRt.sizeDelta = new Vector2(980f, 660f);
                _panelRt.anchoredPosition = Vector2.zero;
            }

            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i] != null) LayoutCardInternals(_cards[i], isPortrait);
            }

            if (_contentRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
            }
        }

        private static void LayoutCardInternals(ContractCardRefs card, bool isPortrait)
        {
            if (isPortrait)
            {
                card.Layout.preferredHeight = 178f;
                card.Layout.minHeight = 170f;

                card.TextBlock.anchorMin = new Vector2(0f, 0.32f);
                card.TextBlock.anchorMax = new Vector2(1f, 1f);
                card.TextBlock.offsetMin = new Vector2(16f, 6f);
                card.TextBlock.offsetMax = new Vector2(-12f, -8f);

                card.ActionSlot.anchorMin = new Vector2(0f, 0f);
                card.ActionSlot.anchorMax = new Vector2(1f, 0.30f);
                card.ActionSlot.offsetMin = new Vector2(16f, 8f);
                card.ActionSlot.offsetMax = new Vector2(-12f, -4f);
            }
            else
            {
                card.Layout.preferredHeight = 128f;
                card.Layout.minHeight = 124f;

                card.TextBlock.anchorMin = new Vector2(0f, 0f);
                card.TextBlock.anchorMax = new Vector2(0.73f, 1f);
                card.TextBlock.offsetMin = new Vector2(18f, 10f);
                card.TextBlock.offsetMax = new Vector2(-10f, -8f);

                card.ActionSlot.anchorMin = new Vector2(0.75f, 0.22f);
                card.ActionSlot.anchorMax = new Vector2(0.98f, 0.78f);
                card.ActionSlot.offsetMin = Vector2.zero;
                card.ActionSlot.offsetMax = Vector2.zero;
            }
        }

        public void RefreshLocalization()
        {
            if (!_isBuilt) return;
            Refresh();
        }

        public void Refresh()
        {
            if (!_isBuilt) return;
            DailyContractService svc = RunSessionController.Instance?.DailyContracts;
            if (svc == null) return;

            UIThemeConfig.SetDualText(_titleLabel, LocalizationService.T("daily_contracts_title"));
            UIThemeConfig.SetDualText(_subtitleLabel, LocalizationService.T("daily_contracts_subtitle"));
            UIThemeConfig.SetDualText(_timerPrefixLabel, LocalizationService.T("daily_contracts_timer_prefix"));

            for (int i = 0; i < DailyContractService.SlotsPerDay; i++)
            {
                if (svc.GetSlotData(i, out DailyContractDefinition def, out int progress, out bool claimed, out bool completed))
                {
                    PopulateCard(_cards[i], svc, in def, progress, claimed, completed);
                }
            }

            int completedCount = svc.GetCompletedCount();
            bool chestClaimed = svc.IsBonusChestClaimed;
            bool chestReady = svc.CanClaimBonusChest();
            _bonusReadyToClaim = chestReady;

            svc.GetEffectiveReward(DailyContractService.BonusChestScrap, DailyContractService.BonusChestShards, out int chestScrap, out int chestShards);
            UIThemeConfig.SetDualText(_bonusTitleLabel, LocalizationService.Format("daily_contracts_bonus_title", completedCount));
            string bonusDesc = chestShards > 0
                ? LocalizationService.Format("daily_contracts_bonus_desc_shards", chestScrap, chestShards)
                : LocalizationService.Format("daily_contracts_bonus_desc_scrap", chestScrap);
            UIThemeConfig.SetDualText(_bonusDescLabel, bonusDesc);
            if (_bonusBarFill != null)
            {
                _bonusBarFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(completedCount / (float)DailyContractService.SlotsPerDay), 1f, 1f);
                _bonusBarFill.color = chestClaimed ? UITheme.AccentEmerald : UITheme.AccentAmber;
            }
            if (_bonusBarText != null)
            {
                _bonusBarText.text = completedCount + " / " + DailyContractService.SlotsPerDay;
            }

            if (_bonusBoxBg != null)
            {
                _bonusBoxBg.color = chestClaimed
                    ? ClaimedCardBg
                    : (chestReady ? UITheme.AccentAmberBg : UITheme.BgCard);
            }
            if (_bonusBoxBorder != null)
            {
                _bonusBoxBorder.effectColor = chestClaimed
                    ? UITheme.AccentEmeraldBorder
                    : (chestReady ? UITheme.AccentAmber : UITheme.BorderNeutral);
            }

            _bonusClaimBtn.interactable = chestReady;
            if (chestClaimed)
            {
                _bonusClaimBtnBg.color = UITheme.AccentEmeraldBg;
                if (_bonusClaimBtnBorder != null) _bonusClaimBtnBorder.effectColor = UITheme.AccentEmeraldBorder;
                _bonusClaimBtnLabel.color = UITheme.AccentEmeraldLight;
                UIThemeConfig.SetDualText(_bonusClaimBtnLabel, LocalizationService.T("daily_contracts_bonus_claimed"));
            }
            else if (chestReady)
            {
                _bonusClaimBtnBg.color = UITheme.AccentAmber;
                if (_bonusClaimBtnBorder != null) _bonusClaimBtnBorder.effectColor = UITheme.AccentAmberSoft;
                _bonusClaimBtnLabel.color = UITheme.TextOnLight;
                UIThemeConfig.SetDualText(_bonusClaimBtnLabel, LocalizationService.T("daily_contracts_bonus_claim_btn"));
            }
            else
            {
                _bonusClaimBtnBg.color = UITheme.BtnDisabledBg;
                if (_bonusClaimBtnBorder != null) _bonusClaimBtnBorder.effectColor = UITheme.BtnDisabledBorder;
                _bonusClaimBtnLabel.color = UITheme.TextMuted;
                UIThemeConfig.SetDualText(_bonusClaimBtnLabel, LocalizationService.Format("daily_contracts_bonus_locked", completedCount));
            }

            if (_contentRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
            }

            _lastTimerSecond = -1;
            UpdateTimerZeroAlloc(true);
        }

        private static void PopulateCard(
            ContractCardRefs card,
            DailyContractService svc,
            in DailyContractDefinition def,
            int progress,
            bool claimed,
            bool completed)
        {
            if (card == null) return;
            bool readyToClaim = completed && !claimed;
            card.IsReadyToClaim = readyToClaim;

            svc.GetEffectiveReward(def.RewardScrap, def.RewardShards, out int grantScrap, out int grantShards);
            UIThemeConfig.SetDualText(card.TitleLabel, LocalizationService.T(def.TitleKey));
            UIThemeConfig.SetDualText(card.DescLabel, LocalizationService.Format(def.DescKey, def.Target));

            string rewardText = grantShards > 0
                ? LocalizationService.Format("daily_contracts_reward_pair", grantScrap, grantShards)
                : LocalizationService.Format("daily_contracts_reward_scrap_only", grantScrap);
            UIThemeConfig.SetDualText(card.RewardLabel, rewardText);

            float fillRatio = def.Target > 0 ? Mathf.Clamp01(progress / (float)def.Target) : 1f;
            if (card.ProgressBarFill != null)
            {
                card.ProgressBarFill.rectTransform.localScale = new Vector3(fillRatio, 1f, 1f);
                card.ProgressBarFill.color = claimed || completed ? UIThemeConfig.HpGreen : ContractsAccent;
            }
            if (card.ProgressText != null)
            {
                card.ProgressText.text = progress + " / " + def.Target;
            }

            card.Bg.color = claimed ? ClaimedCardBg : (readyToClaim ? ReadyCardBg : ActiveCardBg);
            card.AccentStrip.color = claimed || completed ? UIThemeConfig.HpGreen : ContractsAccent;
            if (card.Border != null)
            {
                card.Border.effectColor = claimed
                    ? UIThemeConfig.HpGreen
                    : (readyToClaim ? ReadyBorderBase : UIThemeConfig.BorderSubtle);
            }

            card.ClaimBtn.gameObject.SetActive(readyToClaim);
            card.StatusPill.SetActive(!readyToClaim);

            if (readyToClaim)
            {
                UIThemeConfig.SetDualText(card.ClaimBtnLabel, LocalizationService.T("daily_contracts_claim_btn"));
            }
            else if (claimed)
            {
                card.StatusPillBg.color = UITheme.AccentEmeraldBg;
                var spb = card.StatusPillBg.GetComponent<BeveledBorder>();
                if (spb != null) spb.effectColor = UITheme.AccentEmeraldBorder;
                bool hasCheck = UIThemeConfig.Assets.CheckIcon != null;
                card.StatusIcon.gameObject.SetActive(hasCheck);
                card.StatusIcon.sprite = UIThemeConfig.Assets.CheckIcon;
                card.StatusIcon.color = UITheme.AccentEmeraldLight;
                card.StatusLabel.color = UITheme.AccentEmeraldLight;
                UIThemeConfig.StretchFull(card.StatusLabel.rectTransform, hasCheck ? 32f : 8f, 4f, 8f, 4f);
                UIThemeConfig.SetDualText(card.StatusLabel, LocalizationService.T("daily_contracts_status_done"));
            }
            else
            {
                card.StatusPillBg.color = UITheme.BtnDisabledBg;
                var spb = card.StatusPillBg.GetComponent<BeveledBorder>();
                if (spb != null) spb.effectColor = UITheme.BtnDisabledBorder;
                card.StatusIcon.gameObject.SetActive(false);
                card.StatusLabel.color = UITheme.TextMuted;
                UIThemeConfig.StretchFull(card.StatusLabel.rectTransform, 8f, 4f, 8f, 4f);
                UIThemeConfig.SetDualText(card.StatusLabel, LocalizationService.T("daily_contracts_status_active"));
            }
        }

        private void OnClaimContractClicked(int slotIndex)
        {
            DailyContractService svc = RunSessionController.Instance?.DailyContracts;
            if (svc == null) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            if (!svc.TryClaimContract(slotIndex, out DailyContractClaimResult res))
            {
                Refresh();
                return;
            }

            string msg = res.GrantedShards > 0
                ? LocalizationService.Format("daily_contracts_toast_claimed_shards", res.GrantedScrap, res.GrantedShards)
                : LocalizationService.Format("daily_contracts_toast_claimed_scrap", res.GrantedScrap);
            EventBus.Publish(new ToastEvent { Message = msg, AccentColor = UIThemeConfig.HpGreen });
            Refresh();
        }

        private void OnBonusChestClicked()
        {
            DailyContractService svc = RunSessionController.Instance?.DailyContracts;
            if (svc == null) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            if (!svc.TryClaimBonusChest(out DailyContractClaimResult res))
            {
                Refresh();
                return;
            }

            string msg = res.GrantedShards > 0
                ? LocalizationService.Format("daily_contracts_toast_bonus_shards", res.GrantedScrap, res.GrantedShards)
                : LocalizationService.Format("daily_contracts_toast_bonus_scrap", res.GrantedScrap);
            EventBus.Publish(new ToastEvent { Message = msg, AccentColor = UIThemeConfig.ScrapGold });
            Refresh();
        }

        private void OnContractsChanged(DailyContractStateChangedEvent evt)
        {
            if (gameObject.activeInHierarchy) Refresh();
        }

        private void Update()
        {
            int dateKey = GetUtcDateKey();
            if (dateKey != _lastUtcDateKey)
            {
                _lastUtcDateKey = dateKey;
                RunSessionController.Instance?.DailyContracts?.EnsureDailyContractsCurrent(saveIfChanged: true);
                Refresh();
            }

            UpdateTimerZeroAlloc(false);

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            Color pulsed = Color.Lerp(ReadyBorderBase, ReadyBorderPulse, pulse);
            for (int i = 0; i < _cards.Length; i++)
            {
                ContractCardRefs card = _cards[i];
                if (card != null && card.IsReadyToClaim && card.Border != null && card.Border.BorderImage != null)
                {
                    card.Border.BorderImage.color = pulsed;
                }
            }
            if (_bonusReadyToClaim && _bonusBoxBorder != null && _bonusBoxBorder.BorderImage != null)
            {
                _bonusBoxBorder.BorderImage.color = pulsed;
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
            DateTime d = DateTime.UtcNow.Date;
            return d.Year * 10000 + d.Month * 100 + d.Day;
        }
    }
}
