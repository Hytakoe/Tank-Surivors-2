using Game.Core;
using Game.Meta;
using Game.Shop;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Hangar
{
    /// <summary>
    /// Процедурное модальное окно «Пропуск Командира» (20 уровней, Бесплатная + Премиум дорожки).
    /// Использует строго 4 константы UITypography, 20 предсозданных строк без пересоздания
    /// и Zero-Allocation пульсацию в Update.
    /// </summary>
    public sealed class CommanderPassModalView : MonoBehaviour
    {
        private static readonly Color LockedBg = new Color(0.085f, 0.110f, 0.155f, 0.94f);
        private static readonly Color LockedPremBg = new Color(0.145f, 0.125f, 0.082f, 0.94f);
        private static readonly Color ReadyFreeBg = new Color(0.075f, 0.235f, 0.220f, 0.98f);
        private static readonly Color ReadyPremBg = new Color(0.245f, 0.195f, 0.075f, 0.98f);
        private static readonly Color ClaimedBg = new Color(0.065f, 0.155f, 0.135f, 0.88f);
        private static readonly Color PulseGoldBase = new Color(0.961f, 0.720f, 0.120f, 1f);
        private static readonly Color PulseGoldBright = new Color(1f, 0.95f, 0.58f, 1f);

        private sealed class CellRefs
        {
            public Button Btn;
            public Image Bg;
            public BeveledBorder Border;
            public TMP_Text RewardText;
            public Image StateIcon;
            public TMP_Text StateText;
            public bool IsReady;
        }

        private sealed class RowRefs
        {
            public RectTransform Root;
            public Image LvlBg;
            public BeveledBorder LvlBorder;
            public TMP_Text LvlLabel;
            public CellRefs Free;
            public CellRefs Premium;
        }

        private RectTransform _panelRt;
        private ScrollRect _scrollRect;
        private RectTransform _contentRt;

        private TMP_Text _titleLabel;
        private TMP_Text _levelLabel;
        private Image _xpBarFill;
        private TMP_Text _xpText;
        private Button _claimAllBtn;
        private Image _claimAllBg;
        private TMP_Text _claimAllLabel;
        private Button _buyPremBtn;
        private TMP_Text _buyPremLabel;
        private Image _buyPremYanIcon;
        private GameObject _premActiveBadge;
        private TMP_Text _premActiveLabel;
        private TMP_Text _colFreeLabel;
        private TMP_Text _colPremLabel;
        private TMP_Text _closeLabel;

        private readonly RowRefs[] _rows = new RowRefs[CommanderPassService.MaxLevel];
        private bool _isBuilt;
        private int _pendingScrollLevel = -1;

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

            var panel = UIThemeConfig.CreatePanel(transform, "PassPanel", UIThemeConfig.SurfaceDark, CommanderPassService.FrameAccentColor, true);
            _panelRt = panel.rectTransform;
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(1060f, 690f);

            BuildHeader();
            BuildColumnHeaders();
            BuildScrollList();

            var closeBtn = UIThemeConfig.CreateButton(_panelRt, "CloseBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderSubtle);
            var clRt = closeBtn.button.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.5f, 0f);
            clRt.anchorMax = new Vector2(0.5f, 0f);
            clRt.pivot = new Vector2(0.5f, 0f);
            clRt.anchoredPosition = new Vector2(0f, 12f);
            clRt.sizeDelta = new Vector2(240f, 48f);
            _closeLabel = closeBtn.label;
            closeBtn.button.onClick.AddListener(Hide);

            EventBus.Subscribe<CommanderPassStateChangedEvent>(OnPassStateChanged);
            var shop = RunSessionController.Instance?.YandexShop;
            if (shop != null) shop.OnShopCatalogRefreshed += HandleShopRefreshed;

            ApplyResponsiveLayout(Screen.width < Screen.height);
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<CommanderPassStateChangedEvent>(OnPassStateChanged);
            var shop = RunSessionController.Instance?.YandexShop;
            if (shop != null) shop.OnShopCatalogRefreshed -= HandleShopRefreshed;
        }

        private void BuildHeader()
        {
            _titleLabel = UIThemeConfig.CreateText(_panelRt, "Title", "", UITypography.Title, CommanderPassService.FrameGoldAccent, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_titleLabel, UITypography.Title, UITypography.Body);
            _titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _titleLabel.rectTransform.anchorMin = new Vector2(0.03f, 1f);
            _titleLabel.rectTransform.anchorMax = new Vector2(0.54f, 1f);
            _titleLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            _titleLabel.rectTransform.sizeDelta = new Vector2(0f, 38f);

            var xBtn = UIThemeConfig.CreateButton(_panelRt, "CloseXBtn", "X", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderSubtle);
            var xRt = xBtn.button.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 1f);
            xRt.anchorMax = new Vector2(1f, 1f);
            xRt.pivot = new Vector2(1f, 1f);
            xRt.anchoredPosition = new Vector2(-14f, -12f);
            xRt.sizeDelta = new Vector2(44f, 40f);
            xBtn.button.onClick.AddListener(Hide);

            // Уровень + Полоса XP
            _levelLabel = UIThemeConfig.CreateText(_panelRt, "LevelLabel", "", UITypography.Subtitle, CommanderPassService.FrameAccentColor, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _levelLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_levelLabel, UITypography.Subtitle, UITypography.Body);
            _levelLabel.rectTransform.anchorMin = new Vector2(0.03f, 1f);
            _levelLabel.rectTransform.anchorMax = new Vector2(0.20f, 1f);
            _levelLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _levelLabel.rectTransform.anchoredPosition = new Vector2(0f, -54f);
            _levelLabel.rectTransform.sizeDelta = new Vector2(0f, 30f);

            var xpBar = UIThemeConfig.CreateBar(_panelRt, "PassXpBar", UIThemeConfig.SliderTrack, CommanderPassService.FrameAccentColor);
            xpBar.bg.rectTransform.anchorMin = new Vector2(0.20f, 1f);
            xpBar.bg.rectTransform.anchorMax = new Vector2(0.49f, 1f);
            xpBar.bg.rectTransform.pivot = new Vector2(0f, 1f);
            xpBar.bg.rectTransform.anchoredPosition = new Vector2(0f, -58f);
            xpBar.bg.rectTransform.sizeDelta = new Vector2(0f, 24f);
            _xpBarFill = xpBar.fill;

            _xpText = UIThemeConfig.CreateDigitsText(xpBar.bg.transform, "XpText", "0 / 100", UITypography.Caption, Color.white, TextAlignmentOptions.Center);
            UIThemeConfig.StretchFull(_xpText.rectTransform, 4f, 1f, 4f, 1f);

            // Кнопка «Забрать всё»
            var caBtn = UIThemeConfig.CreateButton(_panelRt, "ClaimAllBtn", "", UIThemeConfig.ActionAmber, UIThemeConfig.TextOnLight, UITypography.Body, CommanderPassService.FrameGoldAccent);
            UITypography.ApplyAutoSize(caBtn.label, UITypography.Body, UITypography.Caption);
            var caRt = caBtn.button.GetComponent<RectTransform>();
            caRt.anchorMin = new Vector2(0.51f, 1f);
            caRt.anchorMax = new Vector2(0.71f, 1f);
            caRt.pivot = new Vector2(0f, 1f);
            caRt.anchoredPosition = new Vector2(0f, -50f);
            caRt.sizeDelta = new Vector2(0f, 40f);
            _claimAllBtn = caBtn.button;
            _claimAllBg = caBtn.bg;
            _claimAllLabel = caBtn.label;
            _claimAllBtn.onClick.AddListener(OnClaimAllClicked);

            // Кнопка «Открыть Премиум» / бейдж «Премиум активен»
            var buyBtn = UIThemeConfig.CreateButton(_panelRt, "BuyPremiumBtn", "", UIThemeConfig.HpGreen, Color.white, UITypography.Body, CommanderPassService.FrameGoldAccent);
            UITypography.ApplyAutoSize(buyBtn.label, UITypography.Body, UITypography.Caption);
            var bRt = buyBtn.button.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.725f, 1f);
            bRt.anchorMax = new Vector2(0.97f, 1f);
            bRt.pivot = new Vector2(0f, 1f);
            bRt.anchoredPosition = new Vector2(0f, -50f);
            bRt.sizeDelta = new Vector2(0f, 40f);
            _buyPremBtn = buyBtn.button;
            _buyPremLabel = buyBtn.label;
            _buyPremYanIcon = UIThemeConfig.CreateIconImage(buyBtn.button.transform, "YanIcon", null, Color.white, new Vector2(22f, 22f));
            _buyPremYanIcon.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            _buyPremYanIcon.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _buyPremYanIcon.rectTransform.pivot = new Vector2(1f, 0.5f);
            _buyPremYanIcon.rectTransform.anchoredPosition = new Vector2(-10f, 1f);
            _buyPremYanIcon.gameObject.SetActive(false);
            _buyPremBtn.onClick.AddListener(OnBuyPremiumClicked);

            var badge = UIThemeConfig.CreatePanel(_panelRt, "PremiumActiveBadge", new Color(0.06f, 0.32f, 0.24f, 0.96f), UIThemeConfig.HpGreen, false, true);
            _premActiveBadge = badge.gameObject;
            var pbRt = badge.rectTransform;
            pbRt.anchorMin = new Vector2(0.725f, 1f);
            pbRt.anchorMax = new Vector2(0.97f, 1f);
            pbRt.pivot = new Vector2(0f, 1f);
            pbRt.anchoredPosition = new Vector2(0f, -50f);
            pbRt.sizeDelta = new Vector2(0f, 40f);
            _premActiveLabel = UIThemeConfig.CreateText(pbRt, "Label", "", UITypography.Caption, UIThemeConfig.HpGreen, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_premActiveLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_premActiveLabel.rectTransform, 8f, 2f, 8f, 2f);
            _premActiveBadge.SetActive(false);
        }

        private void BuildColumnHeaders()
        {
            _colFreeLabel = UIThemeConfig.CreateText(_panelRt, "ColFree", "", UITypography.Caption, CommanderPassService.FrameAccentColor, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _colFreeLabel.rectTransform.anchorMin = new Vector2(0.14f, 1f);
            _colFreeLabel.rectTransform.anchorMax = new Vector2(0.55f, 1f);
            _colFreeLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _colFreeLabel.rectTransform.anchoredPosition = new Vector2(0f, -98f);
            _colFreeLabel.rectTransform.sizeDelta = new Vector2(0f, 22f);

            _colPremLabel = UIThemeConfig.CreateText(_panelRt, "ColPrem", "", UITypography.Caption, CommanderPassService.FrameGoldAccent, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _colPremLabel.rectTransform.anchorMin = new Vector2(0.56f, 1f);
            _colPremLabel.rectTransform.anchorMax = new Vector2(0.96f, 1f);
            _colPremLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _colPremLabel.rectTransform.anchoredPosition = new Vector2(0f, -98f);
            _colPremLabel.rectTransform.sizeDelta = new Vector2(0f, 22f);
        }

        private void BuildScrollList()
        {
            var scrollGo = new GameObject("PassScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_panelRt, false);
            var sImg = scrollGo.GetComponent<Image>();
            sImg.color = new Color(0.045f, 0.072f, 0.115f, 0.56f);
            sImg.raycastTarget = true;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                sImg.type = Image.Type.Sliced;
            }
            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.03f, 0f);
            sRt.anchorMax = new Vector2(0.97f, 1f);
            sRt.offsetMin = new Vector2(0f, 68f);
            sRt.offsetMax = new Vector2(0f, -122f);

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            vpGo.transform.SetParent(scrollGo.transform, false);
            var vpImg = vpGo.GetComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.001f);
            vpImg.raycastTarget = true;
            var vpRt = vpGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt, 0f, 0f, 12f, 0f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpGo.transform, false);
            _contentRt = contentGo.GetComponent<RectTransform>();
            _contentRt.anchorMin = new Vector2(0f, 1f);
            _contentRt.anchorMax = new Vector2(1f, 1f);
            _contentRt.pivot = new Vector2(0.5f, 1f);
            _contentRt.offsetMin = Vector2.zero;
            _contentRt.offsetMax = Vector2.zero;

            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 8f;
            vl.padding = new RectOffset(8, 8, 8, 8);
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.viewport = vpRt;
            _scrollRect.content = _contentRt;
            UIThemeConfig.ConfigureScrollRect(_scrollRect, ScrollRect.MovementType.Clamped);
            UIThemeConfig.AttachVerticalScrollbar(_scrollRect, scrollGo.transform, 7f, 4f, 6f, 6f, autoHide: true);

            for (int lvl = 1; lvl <= CommanderPassService.MaxLevel; lvl++)
            {
                _rows[lvl - 1] = CreateRow(lvl);
            }
        }

        private RowRefs CreateRow(int levelOneBased)
        {
            var r = new RowRefs();
            var rowGo = new GameObject("PassRow_" + levelOneBased, typeof(RectTransform), typeof(LayoutElement));
            rowGo.transform.SetParent(_contentRt, false);
            r.Root = rowGo.GetComponent<RectTransform>();
            var le = rowGo.GetComponent<LayoutElement>();
            le.preferredHeight = 76f;
            le.minHeight = 72f;

            var lvlBg = UIThemeConfig.CreatePanel(r.Root, "LevelBadge", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false, true);
            lvlBg.rectTransform.anchorMin = new Vector2(0f, 0.06f);
            lvlBg.rectTransform.anchorMax = new Vector2(0.11f, 0.94f);
            lvlBg.rectTransform.offsetMin = Vector2.zero;
            lvlBg.rectTransform.offsetMax = Vector2.zero;
            r.LvlBg = lvlBg;
            r.LvlBorder = lvlBg.GetComponent<BeveledBorder>();
            r.LvlLabel = UIThemeConfig.CreateDigitsText(lvlBg.transform, "LvlTxt", levelOneBased.ToString(), UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center);
            UIThemeConfig.StretchFull(r.LvlLabel.rectTransform, 4f, 2f, 4f, 2f);

            r.Free = CreateCell(r.Root, "FreeCell", 0.125f, 0.555f, levelOneBased, isPremium: false);
            r.Premium = CreateCell(r.Root, "PremCell", 0.57f, 1f, levelOneBased, isPremium: true);
            return r;
        }

        private CellRefs CreateCell(Transform parent, string name, float xMin, float xMax, int levelOneBased, bool isPremium)
        {
            var c = new CellRefs();
            var bg = UIThemeConfig.CreatePanel(parent, name, isPremium ? LockedPremBg : LockedBg, isPremium ? CommanderPassService.FrameGoldAccent : UIThemeConfig.BorderSubtle, true, true);
            var rt = bg.rectTransform;
            rt.anchorMin = new Vector2(xMin, 0.04f);
            rt.anchorMax = new Vector2(xMax, 0.96f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            c.Bg = bg;
            c.Border = bg.GetComponent<BeveledBorder>();

            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            int capLvl = levelOneBased;
            bool capPrem = isPremium;
            btn.onClick.AddListener(() => OnCellClicked(capLvl, capPrem));
            c.Btn = btn;

            c.RewardText = UIThemeConfig.CreateText(rt, "Reward", "", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(c.RewardText, UITypography.Body, UITypography.Caption);
            c.RewardText.rectTransform.anchorMin = new Vector2(0f, 0f);
            c.RewardText.rectTransform.anchorMax = new Vector2(0.72f, 1f);
            c.RewardText.rectTransform.offsetMin = new Vector2(14f, 4f);
            c.RewardText.rectTransform.offsetMax = new Vector2(-4f, -4f);

            c.StateIcon = UIThemeConfig.CreateIconImage(rt, "StateIcon", null, UIThemeConfig.TextSecondary, new Vector2(20f, 20f));
            c.StateIcon.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            c.StateIcon.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            c.StateIcon.rectTransform.pivot = new Vector2(1f, 0.5f);
            c.StateIcon.rectTransform.anchoredPosition = new Vector2(-12f, 0f);

            c.StateText = UIThemeConfig.CreateText(rt, "StateText", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Right, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(c.StateText, UITypography.Caption, UITypography.Caption);
            c.StateText.textWrappingMode = TextWrappingModes.NoWrap;
            c.StateText.rectTransform.anchorMin = new Vector2(0.68f, 0f);
            c.StateText.rectTransform.anchorMax = new Vector2(1f, 1f);
            c.StateText.rectTransform.offsetMin = new Vector2(0f, 4f);
            c.StateText.rectTransform.offsetMax = new Vector2(-36f, -4f);

            return c;
        }

        public void Show()
        {
            if (!_isBuilt) return;
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            if (unlocks != null && !unlocks.IsUnlocked(GameFeatureId.CommanderPass)) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ApplyResponsiveLayout(Screen.width < Screen.height);
            Refresh();
            var pass = RunSessionController.Instance?.CommanderPass;
            _pendingScrollLevel = pass != null ? pass.GetFirstClaimableLevel() : 1;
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
            if (!_isBuilt || _panelRt == null) return;
            if (isPortrait)
            {
                _panelRt.anchorMin = new Vector2(0.02f, 0.04f);
                _panelRt.anchorMax = new Vector2(0.98f, 0.96f);
                _panelRt.offsetMin = Vector2.zero;
                _panelRt.offsetMax = Vector2.zero;
                _panelRt.sizeDelta = Vector2.zero;
            }
            else
            {
                _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
                _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
                _panelRt.sizeDelta = new Vector2(1060f, 690f);
                _panelRt.anchoredPosition = Vector2.zero;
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
            var run = RunSessionController.Instance;
            var pass = run?.CommanderPass;
            if (pass == null) return;

            UIThemeConfig.SetDualText(_titleLabel, LocalizationService.T("pass_modal_title"));
            UIThemeConfig.SetDualText(_colFreeLabel, LocalizationService.T("pass_free_col"));
            UIThemeConfig.SetDualText(_colPremLabel, LocalizationService.T("pass_premium_col"));
            UIThemeConfig.SetDualText(_closeLabel, LocalizationService.T("close_btn"));

            pass.GetLevelProgress(out int curLvl, out int curInLvl, out int reqNext);
            UIThemeConfig.SetDualText(_levelLabel, LocalizationService.Format("pass_level_label", curLvl, CommanderPassService.MaxLevel));
            float ratio = reqNext > 0 ? Mathf.Clamp01(curInLvl / (float)reqNext) : 1f;
            if (_xpBarFill != null) _xpBarFill.rectTransform.localScale = new Vector3(ratio, 1f, 1f);
            UIThemeConfig.SetDualText(_xpText, curLvl >= CommanderPassService.MaxLevel
                ? LocalizationService.T("pass_xp_max")
                : LocalizationService.Format("pass_xp_progress", curInLvl, reqNext));

            int claimable = pass.GetClaimableCount();
            _claimAllBtn.interactable = claimable > 0;
            _claimAllBg.color = claimable > 0 ? UIThemeConfig.ActionAmber : UIThemeConfig.SurfaceElevated;
            _claimAllLabel.color = claimable > 0 ? UIThemeConfig.TextOnLight : UIThemeConfig.TextSecondary;
            UIThemeConfig.SetDualText(_claimAllLabel, claimable > 0
                ? LocalizationService.Format("pass_claim_all_btn", claimable)
                : LocalizationService.T("pass_claim_all_empty"));

            bool isTv = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;
            bool hasPrem = pass.HasPremium;
            _premActiveBadge.SetActive(hasPrem);
            _buyPremBtn.gameObject.SetActive(!hasPrem && !isTv);
            if (hasPrem)
            {
                UIThemeConfig.SetDualText(_premActiveLabel, LocalizationService.T("pass_premium_active_badge"));
            }
            else if (!isTv)
            {
                var shop = run.YandexShop;
                bool busy = shop != null && shop.IsPurchaseInProgress;
                ShopItemViewModel item = default;
                bool hasItem = shop != null && shop.TryGetShopItem(YandexShopService.CommanderPassId, out item);
                _buyPremBtn.interactable = !busy && hasItem;
                if (busy)
                {
                    UIThemeConfig.SetDualText(_buyPremLabel, LocalizationService.T("shop_waiting_short"));
                    _buyPremYanIcon.gameObject.SetActive(false);
                }
                else if (hasItem)
                {
                    string price = YandexShopService.FormatPriceLabel(in item);
                    UIThemeConfig.SetDualText(_buyPremLabel, LocalizationService.Format("pass_buy_premium_btn", price));
                    bool hasSp = item.CurrencySprite != null;
                    _buyPremYanIcon.sprite = item.CurrencySprite;
                    _buyPremYanIcon.gameObject.SetActive(hasSp);
                    _buyPremLabel.rectTransform.offsetMax = hasSp ? new Vector2(-36f, -2f) : new Vector2(-8f, -2f);
                }
                else
                {
                    UIThemeConfig.SetDualText(_buyPremLabel, LocalizationService.T("pass_buy_premium_noprice"));
                    _buyPremYanIcon.gameObject.SetActive(false);
                }
            }

            for (int lvl = 1; lvl <= CommanderPassService.MaxLevel; lvl++)
            {
                RowRefs row = _rows[lvl - 1];
                bool reached = curLvl >= lvl;
                row.LvlBg.color = reached ? new Color(0.08f, 0.24f, 0.26f, 0.96f) : UIThemeConfig.SurfaceCard;
                if (row.LvlBorder != null) row.LvlBorder.effectColor = reached ? CommanderPassService.FrameAccentColor : UIThemeConfig.BorderSubtle;
                row.LvlLabel.color = reached ? CommanderPassService.FrameAccentColor : UIThemeConfig.TextSecondary;

                ref readonly PassRewardDef freeDef = ref CommanderPassService.GetFreeReward(lvl);
                ApplyCellVisual(row.Free, in freeDef, isPremium: false, pass.IsFreeClaimed(lvl), pass.CanClaimFree(lvl));

                ref readonly PassRewardDef premDef = ref CommanderPassService.GetPremiumReward(lvl);
                ApplyCellVisual(row.Premium, in premDef, isPremium: true, pass.IsPremiumClaimed(lvl), pass.CanClaimPremium(lvl));
            }

            if (_contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
        }

        private static void ApplyCellVisual(CellRefs c, in PassRewardDef def, bool isPremium, bool claimed, bool ready)
        {
            c.IsReady = ready;
            c.Btn.interactable = ready;
            UIThemeConfig.SetDualText(c.RewardText, FormatRewardText(in def));

            if (claimed)
            {
                c.Bg.color = ClaimedBg;
                if (c.Border != null) c.Border.effectColor = UIThemeConfig.HpGreen;
                c.RewardText.color = UIThemeConfig.TextSecondary;
                c.StateText.color = UIThemeConfig.HpGreen;
                UIThemeConfig.SetDualText(c.StateText, LocalizationService.T("pass_status_claimed"));
                c.StateIcon.sprite = UIThemeConfig.Assets.CheckIcon;
                c.StateIcon.color = UIThemeConfig.HpGreen;
                c.StateIcon.gameObject.SetActive(UIThemeConfig.Assets.CheckIcon != null);
            }
            else if (ready)
            {
                c.Bg.color = isPremium ? ReadyPremBg : ReadyFreeBg;
                if (c.Border != null) c.Border.effectColor = PulseGoldBase;
                c.RewardText.color = Color.white;
                c.StateText.color = CommanderPassService.FrameGoldAccent;
                UIThemeConfig.SetDualText(c.StateText, LocalizationService.T("pass_status_claim"));
                c.StateIcon.gameObject.SetActive(false);
            }
            else
            {
                c.Bg.color = isPremium ? LockedPremBg : LockedBg;
                if (c.Border != null) c.Border.effectColor = isPremium ? new Color(0.75f, 0.58f, 0.22f, 0.55f) : UIThemeConfig.BorderSubtle;
                c.RewardText.color = isPremium ? new Color(0.95f, 0.86f, 0.62f, 0.85f) : UIThemeConfig.TextSecondary;
                c.StateText.color = UIThemeConfig.TextDisabled;
                UIThemeConfig.SetDualText(c.StateText, LocalizationService.T("pass_status_locked"));
                c.StateIcon.sprite = UIThemeConfig.Assets.LockIcon;
                c.StateIcon.color = isPremium ? CommanderPassService.FrameGoldAccent : UIThemeConfig.TextDisabled;
                c.StateIcon.gameObject.SetActive(UIThemeConfig.Assets.LockIcon != null);
            }
        }

        private static string FormatRewardText(in PassRewardDef def)
        {
            string s = string.Empty;
            if (def.GrantsFrame)
            {
                s = LocalizationService.T("pass_reward_frame");
            }
            if (def.Scrap > 0)
            {
                string part = LocalizationService.Format("pass_reward_scrap", def.Scrap);
                s = string.IsNullOrEmpty(s) ? part : (s + "  +  " + part);
            }
            if (def.Shards > 0)
            {
                string part = LocalizationService.Format("pass_reward_shards", def.Shards);
                s = string.IsNullOrEmpty(s) ? part : (s + "  +  " + part);
            }
            if (!string.IsNullOrEmpty(def.TitleId) && AchievementCatalog.TryGetTitle(def.TitleId, out TitleDefinition tDef))
            {
                string part = LocalizationService.Format("pass_reward_title_short", LocalizationService.T(tDef.NameKey));
                s = string.IsNullOrEmpty(s) ? part : (s + "  +  " + part);
            }
            return s;
        }

        private void OnCellClicked(int levelOneBased, bool isPremium)
        {
            var pass = RunSessionController.Instance?.CommanderPass;
            if (pass == null) return;
            GameBootstrapper.Instance?.Audio?.PlayUiClick();

            bool ok = isPremium
                ? pass.TryClaimPremium(levelOneBased, out PassClaimResult res)
                : pass.TryClaimFree(levelOneBased, out res);

            if (!ok) { Refresh(); return; }

            ref readonly PassRewardDef def = ref (isPremium ? ref CommanderPassService.GetPremiumReward(levelOneBased) : ref CommanderPassService.GetFreeReward(levelOneBased));
            EventBus.Publish(new ToastEvent
            {
                Message = LocalizationService.Format("pass_toast_claimed_single", FormatRewardText(in def)),
                AccentColor = isPremium ? CommanderPassService.FrameGoldAccent : UIThemeConfig.HpGreen
            });
            Refresh();
        }

        private void OnClaimAllClicked()
        {
            var pass = RunSessionController.Instance?.CommanderPass;
            if (pass == null) return;
            GameBootstrapper.Instance?.Audio?.PlayUiClick();

            if (!pass.ClaimAllAvailable(out PassClaimResult res)) { Refresh(); return; }

            EventBus.Publish(new ToastEvent
            {
                Message = LocalizationService.Format("pass_toast_claimed_all", res.ClaimedCellsCount, res.GrantedScrap, res.GrantedShards),
                AccentColor = CommanderPassService.FrameGoldAccent
            });
            Refresh();
        }

        private void OnBuyPremiumClicked()
        {
            var shop = RunSessionController.Instance?.YandexShop;
            if (shop == null) return;
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            shop.Purchase(YandexShopService.CommanderPassId);
            Refresh();
        }

        private void OnPassStateChanged(CommanderPassStateChangedEvent evt)
        {
            if (gameObject.activeInHierarchy) Refresh();
        }

        private void HandleShopRefreshed()
        {
            if (gameObject.activeInHierarchy) Refresh();
        }

        private void Update()
        {
            if (_pendingScrollLevel >= 1 && _scrollRect != null && _contentRt != null)
            {
                int targetIdx = Mathf.Clamp(_pendingScrollLevel - 1, 0, CommanderPassService.MaxLevel - 1);
                _pendingScrollLevel = -1;
                ScrollToRow(targetIdx);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            Color pulsed = Color.Lerp(PulseGoldBase, PulseGoldBright, pulse);
            for (int i = 0; i < _rows.Length; i++)
            {
                RowRefs r = _rows[i];
                if (r == null) continue;
                if (r.Free != null && r.Free.IsReady && r.Free.Border != null && r.Free.Border.BorderImage != null)
                    r.Free.Border.BorderImage.color = pulsed;
                if (r.Premium != null && r.Premium.IsReady && r.Premium.Border != null && r.Premium.Border.BorderImage != null)
                    r.Premium.Border.BorderImage.color = pulsed;
            }
        }

        private void ScrollToRow(int rowIndex)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
            Canvas.ForceUpdateCanvases();
            float contentH = _contentRt.rect.height;
            float viewportH = _scrollRect.viewport != null ? _scrollRect.viewport.rect.height : 0f;
            float scrollableH = contentH - viewportH;
            _scrollRect.StopMovement();
            if (scrollableH <= 1f)
            {
                _scrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            RectTransform rowRt = _rows[rowIndex].Root;
            float rowTopLocalY = rowRt.localPosition.y + rowRt.rect.height * (1f - rowRt.pivot.y);
            float topFromContentTop = Mathf.Clamp(-rowTopLocalY - 12f, 0f, scrollableH);
            _scrollRect.verticalNormalizedPosition = 1f - (topFromContentTop / scrollableH);
        }
    }
}
