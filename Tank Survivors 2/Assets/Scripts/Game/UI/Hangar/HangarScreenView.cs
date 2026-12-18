using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Shop;
using Game.UI.Common;
using TMPro;
using UnityEngine;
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
        private RectTransform _contentParent;
        private ScrollRect _scrollRect;

        private TMP_Text _titleText;
        private TMP_Text _scrapText;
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
        private TMP_InputField _secretCodeInput;
        private TMP_Text _secretCodePlaceholder;
        private TMP_Text _secretCodeApplyLabel;
        private TMP_Text _secretCodeStatusLabel;

        private GameObject _colorPickerModal;
        private Image _colorPickerSwatch;
        private TMP_Text _colorPickerTitle;
        private Slider _hueSlider;
        private Slider _satSlider;
        private Slider _valSlider;
        private TMP_Text _hueLabel;
        private TMP_Text _satLabel;
        private TMP_Text _valLabel;
        private TMP_InputField _hexInput;
        private TMP_Text _colorSaveLabel;
        private TMP_Text _colorCancelLabel;
        private Texture2D _hueGradientTex;
        private Sprite _hueGradientSprite;
        private TankSkinData _colorPickerTargetSkin;
        private Color _colorPickerWorking = new Color(0f, 0.847f, 1f, 1f);
        private bool _updatingColorPickerUi;

        private readonly List<GameObject> _spawnedRows = new List<GameObject>(24);

        public void Build(Transform parent)
        {
            BuildTopBar();
            BuildMainDock();
            BuildSettingsModal();
            BuildColorPickerModal();

            EventBus.Subscribe<ScrapChangedEvent>(OnScrapChanged);
            EventBus.Subscribe<SkinChangedEvent>(OnSkinChanged);

            var run = RunSessionController.Instance;
            if (run != null && run.YandexShop != null)
            {
                run.YandexShop.OnShopCatalogRefreshed += RebuildActiveTabContent;
            }
            if (GameBootstrapper.Instance != null && GameBootstrapper.Instance.YandexPlatform != null)
            {
                GameBootstrapper.Instance.YandexPlatform.OnSdkDataUpdated += RefreshHeaderAndTabs;
            }

            ApplyResponsiveLayout(Screen.width < Screen.height);
        }

        private void OnDisable()
        {
            RunSessionController.Instance?.Skins?.ClearPreview();
        }

        private void OnDestroy()
        {
            if (_hueGradientSprite != null) Destroy(_hueGradientSprite);
            if (_hueGradientTex != null) Destroy(_hueGradientTex);
            EventBus.Unsubscribe<ScrapChangedEvent>(OnScrapChanged);
            EventBus.Unsubscribe<SkinChangedEvent>(OnSkinChanged);

            var run = RunSessionController.Instance;
            if (run != null && run.YandexShop != null)
            {
                run.YandexShop.OnShopCatalogRefreshed -= RebuildActiveTabContent;
            }
            if (GameBootstrapper.Instance != null && GameBootstrapper.Instance.YandexPlatform != null)
            {
                GameBootstrapper.Instance.YandexPlatform.OnSdkDataUpdated -= RefreshHeaderAndTabs;
            }
        }

        private void BuildTopBar()
        {
            var bar = UIThemeConfig.CreatePanel(transform, "TopBar", UIThemeConfig.SurfaceDark, UIThemeConfig.BorderSubtle, true);
            var bRt = bar.rectTransform;
            bRt.anchorMin = new Vector2(0.015f, 1f);
            bRt.anchorMax = new Vector2(0.985f, 1f);
            bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = new Vector2(0f, -10f);
            bRt.sizeDelta = new Vector2(0f, 80f);

            _titleText = UIThemeConfig.CreateText(bRt, "GameTitle", LocalizationService.T("game_title"), 30f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _titleText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleText.enableAutoSizing = true;
            _titleText.fontSizeMin = 20f;
            _titleText.fontSizeMax = 30f;
            _titleText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _titleText.rectTransform.anchorMax = new Vector2(0.30f, 1f);
            _titleText.rectTransform.offsetMin = new Vector2(22f, 6f);
            _titleText.rectTransform.offsetMax = new Vector2(0f, -6f);

            var rightRow = UIThemeConfig.CreateRect(bRt, "TopActionsRow");
            rightRow.anchorMin = new Vector2(0.30f, 0f);
            rightRow.anchorMax = new Vector2(1f, 1f);
            rightRow.offsetMin = new Vector2(8f, 12f);
            rightRow.offsetMax = new Vector2(-16f, -12f);
            var hl = rightRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10f;
            hl.childAlignment = TextAnchor.MiddleRight;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;

            // Светлая тёплая капсула баланса техно-лома
            var scrapBox = UIThemeConfig.CreatePanel(rightRow, "ScrapBox", UIThemeConfig.ScrapBadgeBg, UIThemeConfig.ActionAmber, false, true);
            scrapBox.gameObject.AddComponent<LayoutElement>().preferredWidth = 225f;
            _scrapText = UIThemeConfig.CreateText(scrapBox.transform, "ScrapVal", "0", 19f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_scrapText.rectTransform, 10f, 4f, 10f, 4f);

            // Бесплатный ящик снабжения за видеорекламу (п. 4.5.1)
            var freeBtn = UIThemeConfig.CreateButton(rightRow, "FreeSupplyAdBtn", "", UIThemeConfig.HpGreen, Color.white, 16f);
            freeBtn.button.gameObject.AddComponent<LayoutElement>().preferredWidth = 258f;
            _freeSupplyBtnLabel = freeBtn.label;
            _freeSupplyBtnLabel.enableAutoSizing = true;
            _freeSupplyBtnLabel.fontSizeMin = 12f;
            _freeSupplyBtnLabel.fontSizeMax = 16f;
            freeBtn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                GameBootstrapper.Instance?.Platform?.ShowRewarded("hangar_free_supply", () =>
                {
                    RunSessionController.Instance?.HangarUpgrades?.AddScrap(120);
                    EventBus.Publish(new ToastEvent { Message = "+120", AccentColor = UIThemeConfig.ActionAmber });
                });
            });

            // Вход с Яндекс ID (только для гостя)
            var authBtn = UIThemeConfig.CreateButton(rightRow, "AuthBtn", "", UIThemeConfig.TacticalCyan, Color.white, 15f);
            authBtn.button.gameObject.AddComponent<LayoutElement>().preferredWidth = 190f;
            _authTopBtn = authBtn.button;
            _authTopBtnLabel = authBtn.label;
            _authTopBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                GameBootstrapper.Instance?.Platform?.OpenAuthDialog();
            });

            // Универсальная кнопка языка с глобусом + самоназванием (п. 6.9)
            var langBtn = UIThemeConfig.CreateButton(rightRow, "LangBtn", "", UIThemeConfig.SurfaceCard, UIThemeConfig.TextPrimary, 18f, UIThemeConfig.BorderSubtle);
            langBtn.button.gameObject.AddComponent<LayoutElement>().preferredWidth = 172f;
            _langTopLabel = langBtn.label;
            if (UIThemeConfig.WorldIcon != null)
            {
                var icon = UIThemeConfig.CreateIconImage(langBtn.button.transform, "Globe", UIThemeConfig.WorldIcon, UIThemeConfig.TacticalCyan, new Vector2(26f, 26f));
                icon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                icon.rectTransform.pivot = new Vector2(0f, 0.5f);
                icon.rectTransform.anchoredPosition = new Vector2(12f, 0f);
                _langTopLabel.rectTransform.offsetMin = new Vector2(44f, 6f);
            }
            langBtn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                LocalizationService.CycleLanguage(GameBootstrapper.Instance?.Platform);
            });

            // Кнопка настроек с векторной иконкой шестерёнки (п. 6.9)
            var setBtn = UIThemeConfig.CreateButton(rightRow, "SettingsBtn", string.Empty, UIThemeConfig.SurfaceCard, UIThemeConfig.TacticalCyan, 22f, UIThemeConfig.BorderSubtle);
            setBtn.button.gameObject.AddComponent<LayoutElement>().preferredWidth = 68f;
            if (UIThemeConfig.SettingsIcon != null)
            {
                var gIcon = UIThemeConfig.CreateIconImage(setBtn.button.transform, "GearIcon", UIThemeConfig.SettingsIcon, UIThemeConfig.TacticalCyan, new Vector2(30f, 30f));
                gIcon.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                gIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                gIcon.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            }
            setBtn.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                if (_secretCodeStatusLabel != null) _secretCodeStatusLabel.text = string.Empty;
                RefreshSettingsModal();
                _settingsModal.SetActive(true);
            });
        }

        private void BuildMainDock()
        {
            var dock = UIThemeConfig.CreatePanel(transform, "HangarDockPanel", UIThemeConfig.SurfaceDark, UIThemeConfig.BorderSubtle, true);
            _dockPanel = dock.rectTransform;

            var tabsRow = UIThemeConfig.CreateRect(_dockPanel, "TabsRow");
            tabsRow.anchorMin = new Vector2(0f, 1f);
            tabsRow.anchorMax = new Vector2(1f, 1f);
            tabsRow.pivot = new Vector2(0.5f, 1f);
            tabsRow.anchoredPosition = new Vector2(0f, -14f);
            tabsRow.sizeDelta = new Vector2(-28f, 60f);
            var hl = tabsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            for (int i = 0; i < 5; i++)
            {
                int tabIdx = i;
                var tab = UIThemeConfig.CreateButton(tabsRow, "Tab_" + i, LocalizationService.T(_tabKeys[i]), UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, 17f);
                _tabButtons[i] = tab.button;
                _tabBgs[i] = tab.bg;
                _tabLabels[i] = tab.label;
                _tabLabels[i].textWrappingMode = TextWrappingModes.NoWrap;
                _tabLabels[i].enableAutoSizing = true;
                _tabLabels[i].fontSizeMin = 11f;
                _tabLabels[i].fontSizeMax = 17f;
                tab.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    SelectTab((HangarTab)tabIdx);
                });
            }

            // Светлая скругленная область списка с RectMask2D
            var scrollGo = new GameObject("ScrollArea", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(_dockPanel, false);
            var sImg = scrollGo.GetComponent<UnityEngine.UI.Image>();
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                sImg.type = UnityEngine.UI.Image.Type.Sliced;
            }
            sImg.color = new Color(0.059f, 0.090f, 0.165f, 0.55f);

            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.offsetMin = new Vector2(14f, 108f);
            sRt.offsetMax = new Vector2(-14f, -86f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cRt = contentGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;

            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 10f;
            vl.padding = new RectOffset(10, 10, 10, 10);
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = cRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 28f;
            _scrollRect = sr;
            _contentParent = cRt;

            // Сочная оранжевая кнопка В БОЙ!
            var deploy = UIThemeConfig.CreateButton(_dockPanel, "DeployBtn", LocalizationService.T("deploy_btn"), UIThemeConfig.ActionAmber, Color.white, 28f);
            var dRt = deploy.button.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(1f, 0f);
            dRt.pivot = new Vector2(0.5f, 0f);
            dRt.anchoredPosition = new Vector2(0f, 16f);
            dRt.sizeDelta = new Vector2(-28f, 78f);
            _deployBtn = deploy.button;
            _deployBtnLabel = deploy.label;
            _deployBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                RunSessionController.Instance?.Skins?.ClearPreview();
                RunSessionController.Instance?.StartSelectedOperation();
            });
        }

        private void BuildSettingsModal()
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "SettingsModal", UIThemeConfig.ModalBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);
            _settingsModal = backdrop.gameObject;

            var panel = UIThemeConfig.CreatePanel(backdrop.transform, "Panel", UIThemeConfig.SurfaceDark, UIThemeConfig.BorderSubtle, true);
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(640f, 768f);

            _settingsTitle = UIThemeConfig.CreateText(rt, "Title", "", 34f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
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
            var aim = UIThemeConfig.CreateButton(rt, "AimBtn", "", UIThemeConfig.SurfaceCard, UIThemeConfig.TextPrimary, 20f, UIThemeConfig.BorderSubtle);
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
            var autoFire = UIThemeConfig.CreateButton(rt, "TwinStickAutoFireBtn", "", UIThemeConfig.SurfaceCard, UIThemeConfig.TextPrimary, 19f, UIThemeConfig.BorderSubtle);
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
                var lb = UIThemeConfig.CreateButton(langRow, "Lang_" + l, LocalizationService.GetNativeName(l), UIThemeConfig.SurfaceElevated, UIThemeConfig.TacticalCyan, 19f, UIThemeConfig.BorderSubtle);
                lb.button.onClick.AddListener(() =>
                {
                    LocalizationService.SetLanguage(l, GameBootstrapper.Instance?.Platform);
                    RefreshSettingsModal();
                });
            }

            // Блок ввода секретных кодов для разблокировки скинов
            var codeRow = UIThemeConfig.CreateRect(rt, "SecretCodeRow");
            PlaceModalRow(codeRow, -422f, 52f);

            var inputPanel = UIThemeConfig.CreatePanel(codeRow, "CodeInputBg", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, true);
            var ipRt = inputPanel.rectTransform;
            ipRt.anchorMin = new Vector2(0f, 0f);
            ipRt.anchorMax = new Vector2(0.68f, 1f);
            ipRt.offsetMin = Vector2.zero;
            ipRt.offsetMax = new Vector2(-8f, 0f);

            var textArea = UIThemeConfig.CreateRect(inputPanel.transform, "Text Area");
            UIThemeConfig.StretchFull(textArea, 14f, 6f, 14f, 6f);
            textArea.gameObject.AddComponent<RectMask2D>();

            _secretCodePlaceholder = UIThemeConfig.CreateText(textArea, "Placeholder", "", 18f, UIThemeConfig.TextSecondary, TextAlignmentOptions.MidlineLeft, false);
            UIThemeConfig.StretchFull(_secretCodePlaceholder.rectTransform);
            _secretCodePlaceholder.fontStyle = FontStyles.Italic;

            var inputText = UIThemeConfig.CreateText(textArea, "Text", "", 19f, UIThemeConfig.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIThemeConfig.StretchFull(inputText.rectTransform);

            _secretCodeInput = inputPanel.gameObject.AddComponent<TMP_InputField>();
            _secretCodeInput.textViewport = textArea;
            _secretCodeInput.textComponent = inputText;
            _secretCodeInput.placeholder = _secretCodePlaceholder;
            _secretCodeInput.lineType = TMP_InputField.LineType.SingleLine;
            _secretCodeInput.characterLimit = 40;
            _secretCodeInput.targetGraphic = inputPanel;
            _secretCodeInput.onSubmit.AddListener(_ => OnSubmitSecretCode());

            var applyBtn = UIThemeConfig.CreateButton(codeRow, "ApplySecretCodeBtn", "", UIThemeConfig.TacticalCyan, Color.white, 17f);
            var abRt = applyBtn.button.GetComponent<RectTransform>();
            abRt.anchorMin = new Vector2(0.68f, 0f);
            abRt.anchorMax = new Vector2(1f, 1f);
            abRt.offsetMin = Vector2.zero;
            abRt.offsetMax = Vector2.zero;
            _secretCodeApplyLabel = applyBtn.label;
            applyBtn.button.onClick.AddListener(OnSubmitSecretCode);

            _secretCodeStatusLabel = UIThemeConfig.CreateText(rt, "SecretCodeStatus", "", 15f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, false);
            PlaceModalRow(_secretCodeStatusLabel.rectTransform, -478f, 26f);

            // Блок авторизации Яндекс ID с пояснением преимуществ (п. 1.2.1)
            _settingsAuthHint = UIThemeConfig.CreateText(rt, "AuthHint", "", 16f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center);
            PlaceModalRow(_settingsAuthHint.rectTransform, -508f, 60f);

            var auth = UIThemeConfig.CreateButton(rt, "SettingsAuthBtn", "", UIThemeConfig.TacticalCyan, Color.white, 20f);
            PlaceModalRow(auth.button.GetComponent<RectTransform>(), -574f, 58f);
            _settingsAuthBtn = auth.button;
            _settingsAuthBtnLabel = auth.label;
            _settingsAuthBtn.onClick.AddListener(() => GameBootstrapper.Instance?.Platform?.OpenAuthDialog());

            // Почта поддержки разработчика обычным текстом (пп. 6.1, 8.4.4)
            _settingsSupportLabel = UIThemeConfig.CreateText(rt, "SupportEmail", "", 17f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center);
            PlaceModalRow(_settingsSupportLabel.rectTransform, -642f, 36f);

            var close = UIThemeConfig.CreateButton(rt, "CloseBtn", LocalizationService.T("close_btn"), UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, 21f, UIThemeConfig.BorderSubtle);
            var cRt = close.button.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0f);
            cRt.anchorMax = new Vector2(0.5f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.anchoredPosition = new Vector2(0f, 18f);
            cRt.sizeDelta = new Vector2(260f, 60f);
            _settingsCloseLabel = close.label;
            close.button.onClick.AddListener(() => _settingsModal.SetActive(false));

            _settingsModal.SetActive(false);
        }

        private void BuildColorPickerModal()
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "ColorPickerModal", UIThemeConfig.ModalBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);
            _colorPickerModal = backdrop.gameObject;

            var panel = UIThemeConfig.CreatePanel(backdrop.transform, "Panel", UIThemeConfig.SurfaceDark, UIThemeConfig.BorderSubtle, true);
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(560f, 560f);

            _colorPickerTitle = UIThemeConfig.CreateText(rt, "Title", "", 30f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _colorPickerTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            _colorPickerTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _colorPickerTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            _colorPickerTitle.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            _colorPickerTitle.rectTransform.sizeDelta = new Vector2(0f, 44f);

            // Образец выбранного цвета + поле HEX
            var topRow = UIThemeConfig.CreateRect(rt, "SwatchHexRow");
            PlaceModalRow(topRow, -74f, 64f);

            _colorPickerSwatch = UIThemeConfig.CreatePanel(topRow, "ColorSwatch", _colorPickerWorking, UIThemeConfig.BorderSubtle, true);
            var swRt = _colorPickerSwatch.rectTransform;
            swRt.anchorMin = new Vector2(0f, 0f);
            swRt.anchorMax = new Vector2(0.32f, 1f);
            swRt.offsetMin = Vector2.zero;
            swRt.offsetMax = new Vector2(-10f, 0f);

            var hexBg = UIThemeConfig.CreatePanel(topRow, "HexInputBg", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, true);
            var hbRt = hexBg.rectTransform;
            hbRt.anchorMin = new Vector2(0.32f, 0f);
            hbRt.anchorMax = new Vector2(1f, 1f);
            hbRt.offsetMin = Vector2.zero;
            hbRt.offsetMax = Vector2.zero;

            var hexArea = UIThemeConfig.CreateRect(hexBg.transform, "Text Area");
            UIThemeConfig.StretchFull(hexArea, 14f, 8f, 14f, 8f);
            hexArea.gameObject.AddComponent<RectMask2D>();

            var hexText = UIThemeConfig.CreateText(hexArea, "Text", "#00D8FF", 22f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(hexText.rectTransform);

            _hexInput = hexBg.gameObject.AddComponent<TMP_InputField>();
            _hexInput.textViewport = hexArea;
            _hexInput.textComponent = hexText;
            _hexInput.lineType = TMP_InputField.LineType.SingleLine;
            _hexInput.characterLimit = 9;
            _hexInput.targetGraphic = hexBg;
            _hexInput.onEndEdit.AddListener(OnHexInputEdited);

            // Спектральная текстура для полосы Оттенка (Hue)
            _hueGradientTex = new Texture2D(128, 1, TextureFormat.RGBA32, false);
            _hueGradientTex.wrapMode = TextureWrapMode.Clamp;
            for (int x = 0; x < 128; x++)
            {
                _hueGradientTex.SetPixel(x, 0, Color.HSVToRGB(x / 127f, 1f, 1f));
            }
            _hueGradientTex.Apply();
            _hueGradientSprite = Sprite.Create(_hueGradientTex, new Rect(0f, 0f, 128f, 1f), new Vector2(0.5f, 0.5f));

            // Слайдеры H, S, V
            (_hueLabel, _hueSlider) = CreateColorSliderRow(rt, "HueRow", -156f, _hueGradientSprite, OnHsvSliderChanged);
            (_satLabel, _satSlider) = CreateColorSliderRow(rt, "SatRow", -232f, null, OnHsvSliderChanged);
            (_valLabel, _valSlider) = CreateColorSliderRow(rt, "ValRow", -308f, null, OnHsvSliderChanged);

            // Быстрые пресеты цветов
            var presetsRow = UIThemeConfig.CreateRect(rt, "PresetsRow");
            PlaceModalRow(presetsRow, -392f, 52f);
            var pl = presetsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            pl.spacing = 8f;
            pl.childControlWidth = true;
            pl.childControlHeight = true;
            pl.childForceExpandWidth = true;
            pl.childForceExpandHeight = true;

            Color[] presets =
            {
                new Color(0f, 0.85f, 1f),      // Cyan
                new Color(0.22f, 0.48f, 1f),   // Blue
                new Color(0.65f, 0.25f, 1f),   // Purple
                new Color(1f, 0.40f, 0.70f),   // Pink
                new Color(1f, 0.24f, 0.28f),   // Red
                new Color(1f, 0.62f, 0.14f),   // Orange
                new Color(0.32f, 0.90f, 0.38f),// Lime
                new Color(0.95f, 0.96f, 0.98f) // White
            };
            for (int i = 0; i < presets.Length; i++)
            {
                Color pCol = presets[i];
                var pb = UIThemeConfig.CreateButton(presetsRow, "Preset_" + i, string.Empty, pCol, Color.white, 12f, UIThemeConfig.BorderSubtle);
                pb.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    SetColorPickerColor(pCol, true);
                });
            }

            // Кнопки Сохранить / Отмена
            var btnRow = UIThemeConfig.CreateRect(rt, "ColorButtonsRow");
            var brRt = btnRow;
            brRt.anchorMin = new Vector2(0f, 0f);
            brRt.anchorMax = new Vector2(1f, 0f);
            brRt.pivot = new Vector2(0.5f, 0f);
            brRt.anchoredPosition = new Vector2(0f, 22f);
            brRt.sizeDelta = new Vector2(-48f, 60f);

            var bl = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bl.spacing = 14f;
            bl.childControlWidth = true;
            bl.childControlHeight = true;
            bl.childForceExpandWidth = true;
            bl.childForceExpandHeight = true;

            var cancelBtn = UIThemeConfig.CreateButton(btnRow, "CancelColorBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, 20f, UIThemeConfig.BorderSubtle);
            _colorCancelLabel = cancelBtn.label;
            cancelBtn.button.onClick.AddListener(CloseColorPickerCancel);

            var saveBtn = UIThemeConfig.CreateButton(btnRow, "SaveColorBtn", "", UIThemeConfig.HpGreen, Color.white, 20f);
            _colorSaveLabel = saveBtn.label;
            saveBtn.button.onClick.AddListener(ConfirmColorPickerSave);

            _colorPickerModal.SetActive(false);
        }

        private (TMP_Text label, Slider slider) CreateColorSliderRow(RectTransform parent, string name, float topY, Sprite trackSprite, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var row = UIThemeConfig.CreateRect(parent, name);
            PlaceModalRow(row, topY, 64f);

            var lbl = UIThemeConfig.CreateText(row, "Label", "", 18f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, false);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0.56f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            lbl.rectTransform.offsetMin = Vector2.zero;
            lbl.rectTransform.offsetMax = Vector2.zero;

            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(row, false);
            var sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 0.52f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;

            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = trackSprite;
            bgImg.color = trackSprite != null ? Color.white : UIThemeConfig.SurfaceCard;
            bgImg.type = Image.Type.Simple;
            UIThemeConfig.StretchFull(bgImg.rectTransform, 0f, 5f, 0f, 5f);

            var handleArea = UIThemeConfig.CreateRect(sliderGo.transform, "Handle Slide Area");
            UIThemeConfig.StretchFull(handleArea, 12f, 0f, 12f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleArea, false);
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.color = Color.white;
            var hRt = handleImg.rectTransform;
            hRt.sizeDelta = new Vector2(24f, 0f);

            var slider = sliderGo.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.targetGraphic = handleImg;
            slider.handleRect = hRt;
            slider.direction = Slider.Direction.LeftToRight;
            slider.onValueChanged.AddListener(onChanged);

            return (lbl, slider);
        }

        private void OpenColorPicker(TankSkinData skin)
        {
            var run = RunSessionController.Instance;
            if (run == null || run.Skins == null || _colorPickerModal == null) return;

            _colorPickerTargetSkin = skin;
            UIThemeConfig.SetDualText(_colorPickerTitle, LocalizationService.T("color_picker_title"));
            UIThemeConfig.SetDualText(_hueLabel, LocalizationService.T("color_hue"));
            UIThemeConfig.SetDualText(_satLabel, LocalizationService.T("color_saturation"));
            UIThemeConfig.SetDualText(_valLabel, LocalizationService.T("color_brightness"));
            UIThemeConfig.SetDualText(_colorSaveLabel, LocalizationService.T("save_btn"));
            UIThemeConfig.SetDualText(_colorCancelLabel, LocalizationService.T("cancel_btn"));

            SetColorPickerColor(run.Skins.CustomColor, true);
            _colorPickerModal.SetActive(true);
        }

        private void SetColorPickerColor(Color color, bool previewOnTank)
        {
            color.a = 1f;
            _colorPickerWorking = color;
            _updatingColorPickerUi = true;
            Color.RGBToHSV(color, out float h, out float s, out float v);
            if (_hueSlider != null) _hueSlider.SetValueWithoutNotify(h);
            if (_satSlider != null) _satSlider.SetValueWithoutNotify(s);
            if (_valSlider != null) _valSlider.SetValueWithoutNotify(v);
            if (_colorPickerSwatch != null) _colorPickerSwatch.color = color;
            if (_hexInput != null) _hexInput.SetTextWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(color));
            _updatingColorPickerUi = false;

            if (previewOnTank && _colorPickerTargetSkin != null)
            {
                RunSessionController.Instance?.Skins?.SetPreviewSkin(_colorPickerTargetSkin.skinId, color);
            }
        }

        private void OnHsvSliderChanged(float _)
        {
            if (_updatingColorPickerUi) return;
            float h = _hueSlider != null ? _hueSlider.value : 0f;
            float s = _satSlider != null ? _satSlider.value : 1f;
            float v = _valSlider != null ? _valSlider.value : 1f;
            Color c = Color.HSVToRGB(h, s, v);
            c.a = 1f;
            _colorPickerWorking = c;
            if (_colorPickerSwatch != null) _colorPickerSwatch.color = c;
            if (_hexInput != null) _hexInput.SetTextWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(c));
            if (_colorPickerTargetSkin != null)
            {
                RunSessionController.Instance?.Skins?.SetPreviewSkin(_colorPickerTargetSkin.skinId, c);
            }
        }

        private void OnHexInputEdited(string raw)
        {
            if (_updatingColorPickerUi || string.IsNullOrWhiteSpace(raw)) return;
            string hex = raw.Trim();
            if (!hex.StartsWith("#")) hex = "#" + hex;
            if (ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                SetColorPickerColor(parsed, true);
            }
            else if (_hexInput != null)
            {
                _hexInput.SetTextWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(_colorPickerWorking));
            }
        }

        private void ConfirmColorPickerSave()
        {
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            var run = RunSessionController.Instance;
            if (run != null && run.Skins != null)
            {
                run.Skins.SetCustomColor(_colorPickerWorking, true);
            }
            if (_colorPickerModal != null) _colorPickerModal.SetActive(false);
            RebuildActiveTabContent();
        }

        private void CloseColorPickerCancel()
        {
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            RunSessionController.Instance?.Skins?.ClearPreview();
            if (_colorPickerModal != null) _colorPickerModal.SetActive(false);
            RebuildActiveTabContent();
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
            gameObject.SetActive(visible);
            if (visible)
            {
                RefreshHeaderAndTabs();
                RebuildActiveTabContent();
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
        }

        public void RefreshLocalization()
        {
            RefreshHeaderAndTabs();
            RebuildActiveTabContent();
            if (_settingsModal != null && _settingsModal.activeSelf) RefreshSettingsModal();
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
            if (_activeTab == HangarTab.Skins && tab != HangarTab.Skins)
            {
                RunSessionController.Instance?.Skins?.ClearPreview();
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
            UIThemeConfig.SetDualText(_freeSupplyBtnLabel, LocalizationService.T("daily_supply_ad"));
            UIThemeConfig.SetDualText(_langTopLabel, LocalizationService.GetNativeName());
            UIThemeConfig.SetDualText(_deployBtnLabel, LocalizationService.T("deploy_btn"));

            bool auth = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsAuthorized;
            if (_authTopBtn != null)
            {
                _authTopBtn.gameObject.SetActive(!auth);
                UIThemeConfig.SetDualText(_authTopBtnLabel, LocalizationService.T("login_btn"));
            }

            for (int i = 0; i < 5; i++)
            {
                bool active = (int)_activeTab == i;
                UIThemeConfig.SetDualText(_tabLabels[i], LocalizationService.T(_tabKeys[i]));
                _tabBgs[i].color = active ? UIThemeConfig.TacticalCyan : UIThemeConfig.SurfaceElevated;
                _tabLabels[i].color = active ? Color.white : UIThemeConfig.TextPrimary;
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
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                GameObject row = _spawnedRows[i];
                if (row == null) continue;
                row.SetActive(false);
                row.transform.SetParent(null, false);
                Destroy(row);
            }
            _spawnedRows.Clear();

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

            if (_contentParent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentParent);
            if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;
        }

        private void BuildOperationsTab(RunSessionController run)
        {
            var lvls = run.Catalog.levels;
            for (int i = 0; i < lvls.Count; i++)
            {
                LevelConfigData lvl = lvls[i];
                if (lvl == null) continue;
                int idx = i;
                bool unlocked = run.LevelProgression.IsLevelUnlocked(i);
                bool selected = run.LevelProgression.SelectedLevelIndex == i;
                bool completed = run.LevelProgression.IsLevelCompleted(lvl.levelId);

                Color border = selected ? UIThemeConfig.ActionAmber : (unlocked ? UIThemeConfig.TacticalCyan : UIThemeConfig.DangerRed);
                var card = CreateRowCard(120f, border);

                if (unlocked)
                {
                    string titleStr = lvl.levelTitle.Get();
                    if (completed) titleStr += $"  <color=#1C9E4D>[{LocalizationService.T("level_completed")}]</color>";

                    var t = UIThemeConfig.CreateText(card.transform, "LvlTitle", titleStr, 22f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.enableAutoSizing = true;
                    t.fontSizeMin = 16f;
                    t.fontSizeMax = 24f;
                    t.rectTransform.anchorMin = new Vector2(0f, 0.12f);
                    t.rectTransform.anchorMax = new Vector2(0.71f, 0.88f);
                    t.rectTransform.offsetMin = new Vector2(16f, 0f);
                    t.rectTransform.offsetMax = Vector2.zero;
                }
                else
                {
                    var lockTitle = UIThemeConfig.CreateText(card.transform, "LockedTitle", LocalizationService.T("locked_title"), 22f, UIThemeConfig.DangerRed, TextAlignmentOptions.Left, true, FontStyles.Bold);
                    lockTitle.textWrappingMode = TextWrappingModes.NoWrap;
                    lockTitle.enableAutoSizing = true;
                    lockTitle.fontSizeMin = 16f;
                    lockTitle.fontSizeMax = 24f;
                    lockTitle.rectTransform.anchorMin = new Vector2(0f, 0.52f);
                    lockTitle.rectTransform.anchorMax = new Vector2(0.71f, 0.92f);
                    lockTitle.rectTransform.offsetMin = new Vector2(16f, 0f);
                    lockTitle.rectTransform.offsetMax = Vector2.zero;

                    var lockHint = UIThemeConfig.CreateText(card.transform, "LockedHint", LocalizationService.T("complete_previous_level"), 18f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Normal);
                    lockHint.enableAutoSizing = true;
                    lockHint.fontSizeMin = 14f;
                    lockHint.fontSizeMax = 19f;
                    lockHint.rectTransform.anchorMin = new Vector2(0f, 0.08f);
                    lockHint.rectTransform.anchorMax = new Vector2(0.71f, 0.50f);
                    lockHint.rectTransform.offsetMin = new Vector2(16f, 0f);
                    lockHint.rectTransform.offsetMax = Vector2.zero;
                }

                Color btnBg = selected ? UIThemeConfig.HpGreen : (unlocked ? UIThemeConfig.TacticalCyan : UIThemeConfig.DangerRed);
                Color btnTxtCol = Color.white;
                string btnTxt = unlocked
                    ? LocalizationService.T(selected ? "selected_short" : "select_short")
                    : LocalizationService.T("locked_short");

                var selBtn = UIThemeConfig.CreateButton(card.transform, "SelectBtn", btnTxt, btnBg, btnTxtCol, 16f);
                PlaceRowActionButton(selBtn.button.GetComponent<RectTransform>());
                selBtn.button.interactable = unlocked;

                // Векторный спрайт галочки (выбрано) или замка (закрыто)
                Sprite badgeSp = selected ? UIThemeConfig.Assets.CheckIcon : (!unlocked ? UIThemeConfig.Assets.LockIcon : null);
                if (badgeSp != null)
                {
                    var spImg = UIThemeConfig.CreateIconImage(selBtn.button.transform, "Badge", badgeSp, btnTxtCol, new Vector2(20f, 20f));
                    spImg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                    spImg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    spImg.rectTransform.pivot = new Vector2(0f, 0.5f);
                    spImg.rectTransform.anchoredPosition = new Vector2(10f, 2f);
                    selBtn.label.rectTransform.offsetMin = new Vector2(32f, 8f);
                }

                selBtn.button.onClick.AddListener(() =>
                {
                    run.LevelProgression.SelectedLevelIndex = idx;
                    run.LevelProgression.SelectedEndlessMode = lvl.isEndlessMode;
                    RebuildActiveTabContent();
                });
            }
        }

        private void BuildWorkshopTab(RunSessionController run)
        {
            var metas = run.Catalog.metaUpgrades;
            for (int i = 0; i < metas.Count; i++)
            {
                MetaUpgradeData m = metas[i];
                if (m == null) continue;
                int lvl = run.HangarUpgrades.GetUpgradeLevel(m.upgradeId);
                bool isMax = lvl >= m.maxLevel;
                int cost = m.GetCostForLevel(lvl);
                bool canBuy = !isMax && run.HangarUpgrades.ScrapBalance >= cost;

                var card = CreateRowCard(104f, canBuy ? UIThemeConfig.HpGreen : UIThemeConfig.BorderSubtle);
                var t = UIThemeConfig.CreateText(card.transform, "Title", $"{m.title.Get()}  <color=#207EE6>[{lvl}/{m.maxLevel}]</color>", 20f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                t.rectTransform.anchorMin = new Vector2(0f, 0.52f);
                t.rectTransform.anchorMax = new Vector2(0.71f, 0.94f);
                t.rectTransform.offsetMin = new Vector2(16f, 0f);
                t.rectTransform.offsetMax = Vector2.zero;

                var d = UIThemeConfig.CreateText(card.transform, "Desc", m.description.Get(), 16f, UIThemeConfig.TextSecondary);
                d.rectTransform.anchorMin = new Vector2(0f, 0.08f);
                d.rectTransform.anchorMax = new Vector2(0.71f, 0.52f);
                d.rectTransform.offsetMin = new Vector2(16f, 0f);
                d.rectTransform.offsetMax = Vector2.zero;

                string btnText = isMax ? LocalizationService.T("max_level") : $"{LocalizationService.T("upgrade_btn")}\n{cost}";
                var btn = UIThemeConfig.CreateButton(card.transform, "UpBtn", btnText, canBuy ? UIThemeConfig.HpGreen : UIThemeConfig.SurfaceElevated, canBuy ? Color.white : UIThemeConfig.TextDisabled, 16f);
                PlaceRowActionButton(btn.button.GetComponent<RectTransform>());
                btn.button.interactable = canBuy;
                btn.button.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    if (run.HangarUpgrades.TryPurchaseUpgrade(m))
                    {
                        RefreshHeaderAndTabs();
                        RebuildActiveTabContent();
                    }
                });
            }
        }

        private void BuildSkinsTab(RunSessionController run)
        {
            var skins = run.Skins.GetVisibleSkins();
            if (skins == null) return;

            for (int i = 0; i < skins.Count; i++)
            {
                TankSkinData sk = skins[i];
                if (sk == null) continue;
                bool owned = run.Skins.IsSkinOwned(sk);
                bool equipped = run.Skins.ActiveSkin == sk;
                bool isPreviewing = run.Skins.IsPreviewActive && run.Skins.PreviewSkin == sk;

                Color borderColor = isPreviewing
                    ? UIThemeConfig.TacticalCyan
                    : (equipped ? UIThemeConfig.ActionAmber : UIThemeConfig.BorderSubtle);

                var card = CreateRowCard(104f, borderColor);
                Color swatchColor = sk.isCustomColor ? run.Skins.CustomColor : sk.GetEffectiveBaseTint(run.Skins.CustomColor, false);
                var swatch = UIThemeConfig.CreatePanel(card.transform, "Swatch", swatchColor, sk.secondaryAccentColor, false);
                var sRt = swatch.rectTransform;
                sRt.anchorMin = new Vector2(0f, 0.5f);
                sRt.anchorMax = new Vector2(0f, 0.5f);
                sRt.pivot = new Vector2(0f, 0.5f);
                sRt.anchoredPosition = new Vector2(14f, 0f);
                sRt.sizeDelta = new Vector2(56f, 56f);

                bool showColorBtn = sk.isCustomColor;
                bool showPreviewBtn = !equipped && !showColorBtn;
                float textRightAnchor = (showPreviewBtn || showColorBtn) ? 0.53f : 0.71f;

                var t = UIThemeConfig.CreateText(card.transform, "Title", sk.title.Get(), 20f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                t.rectTransform.anchorMin = new Vector2(0f, 0.52f);
                t.rectTransform.anchorMax = new Vector2(textRightAnchor, 0.94f);
                t.rectTransform.offsetMin = new Vector2(86f, 0f);
                t.rectTransform.offsetMax = Vector2.zero;

                var d = UIThemeConfig.CreateText(card.transform, "Desc", sk.description.Get(), 15f, UIThemeConfig.TextSecondary);
                d.rectTransform.anchorMin = new Vector2(0f, 0.08f);
                d.rectTransform.anchorMax = new Vector2(textRightAnchor, 0.52f);
                d.rectTransform.offsetMin = new Vector2(86f, 0f);
                d.rectTransform.offsetMax = Vector2.zero;

                if (showColorBtn)
                {
                    var colorBtn = UIThemeConfig.CreateButton(card.transform, "PickColorBtn", LocalizationService.T("color_picker_btn"), UIThemeConfig.TacticalCyan, Color.white, 15f, UIThemeConfig.TacticalCyan);
                    var cRt = colorBtn.button.GetComponent<RectTransform>();
                    cRt.anchorMin = new Vector2(0.55f, 0.14f);
                    cRt.anchorMax = new Vector2(0.715f, 0.86f);
                    cRt.offsetMin = Vector2.zero;
                    cRt.offsetMax = Vector2.zero;
                    colorBtn.button.onClick.AddListener(() =>
                    {
                        GameBootstrapper.Instance?.Audio?.PlayUiClick();
                        OpenColorPicker(sk);
                    });
                }
                else if (showPreviewBtn)
                {
                    string prevCaption = LocalizationService.T(isPreviewing ? "previewing_skin" : "preview_skin");
                    Color prevBg = isPreviewing ? UIThemeConfig.TacticalCyan : UIThemeConfig.SurfaceElevated;
                    Color prevFg = isPreviewing ? Color.white : UIThemeConfig.TextPrimary;
                    var prevBtn = UIThemeConfig.CreateButton(card.transform, "SkinPreview", prevCaption, prevBg, prevFg, 15f, isPreviewing ? UIThemeConfig.TacticalCyan : UIThemeConfig.BorderSubtle);
                    var pRt = prevBtn.button.GetComponent<RectTransform>();
                    pRt.anchorMin = new Vector2(0.55f, 0.14f);
                    pRt.anchorMax = new Vector2(0.715f, 0.86f);
                    pRt.offsetMin = Vector2.zero;
                    pRt.offsetMax = Vector2.zero;
                    prevBtn.button.onClick.AddListener(() =>
                    {
                        GameBootstrapper.Instance?.Audio?.PlayUiClick();
                        if (isPreviewing) run.Skins.ClearPreview();
                        else run.Skins.SetPreviewSkin(sk.skinId, sk.isCustomColor ? (Color?)run.Skins.CustomColor : null);
                    });
                }

                string caption = equipped
                    ? LocalizationService.T("equipped_skin")
                    : (owned ? LocalizationService.T("equip_skin") : (sk.unlockType == SkinUnlockType.Currency ? $"{LocalizationService.T("buy_btn")}\n{sk.scrapCost}" : LocalizationService.T("tab_shop")));

                Color btnBg = equipped ? UIThemeConfig.HpGreen : (owned ? UIThemeConfig.TacticalCyan : UIThemeConfig.ActionAmber);
                var btn = UIThemeConfig.CreateButton(card.transform, "SkinAction", caption, btnBg, Color.white, 16f);
                PlaceRowActionButton(btn.button.GetComponent<RectTransform>());
                btn.button.interactable = !equipped && (owned || sk.unlockType == SkinUnlockType.Currency || sk.unlockType == SkinUnlockType.YanIAP);
                btn.button.onClick.AddListener(() =>
                {
                    if (owned) run.Skins.EquipSkin(sk);
                    else if (sk.unlockType == SkinUnlockType.Currency) run.Skins.TryBuySkinWithScrap(sk);
                    else if (sk.unlockType == SkinUnlockType.YanIAP) SelectTab(HangarTab.Shop);
                    RebuildActiveTabContent();
                });
            }
        }

        private void BuildShopTab(RunSessionController run)
        {
            var shop = run.YandexShop;
            if (shop == null || !shop.IsShopAvailable || shop.VisibleItems.Count == 0)
            {
                var empty = CreateRowCard(96f, UIThemeConfig.BorderSubtle);
                var msg = UIThemeConfig.CreateText(empty.transform, "Empty", LocalizationService.T("shop_unavailable"), 19f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center);
                UIThemeConfig.StretchFull(msg.rectTransform, 16f, 10f, 16f, 10f);
                return;
            }

            for (int i = 0; i < shop.VisibleItems.Count; i++)
            {
                ShopItemViewModel item = shop.VisibleItems[i];
                if (item.Product == null) continue;

                var card = CreateRowCard(108f, item.IsOwnedPermanent ? UIThemeConfig.HpGreen : UIThemeConfig.ActionAmber);
                string title = !string.IsNullOrEmpty(item.SdkInfo.Title) ? item.SdkInfo.Title : item.Product.fallbackTitle.Get();
                string desc = !string.IsNullOrEmpty(item.SdkInfo.Description) ? item.SdkInfo.Description : item.Product.fallbackDescription.Get();

                var t = UIThemeConfig.CreateText(card.transform, "Title", title, 20f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                t.rectTransform.anchorMin = new Vector2(0f, 0.52f);
                t.rectTransform.anchorMax = new Vector2(0.70f, 0.94f);
                t.rectTransform.offsetMin = new Vector2(16f, 0f);
                t.rectTransform.offsetMax = Vector2.zero;

                var d = UIThemeConfig.CreateText(card.transform, "Desc", desc, 15f, UIThemeConfig.TextSecondary);
                d.rectTransform.anchorMin = new Vector2(0f, 0.08f);
                d.rectTransform.anchorMax = new Vector2(0.70f, 0.52f);
                d.rectTransform.offsetMin = new Vector2(16f, 0f);
                d.rectTransform.offsetMax = Vector2.zero;

                string priceLabel = item.IsOwnedPermanent
                    ? LocalizationService.T("purchased")
                    : $"{item.SdkInfo.PriceText} {(item.CurrencySprite == null ? item.SdkInfo.CurrencyCode : string.Empty)}".Trim();

                var btn = UIThemeConfig.CreateButton(card.transform, "BuyBtn", priceLabel, item.IsOwnedPermanent ? UIThemeConfig.SurfaceElevated : UIThemeConfig.HpGreen, item.IsOwnedPermanent ? UIThemeConfig.TextSecondary : Color.white, 18f);
                PlaceRowActionButton(btn.button.GetComponent<RectTransform>());
                btn.button.interactable = !item.IsOwnedPermanent;

                if (!item.IsOwnedPermanent && item.CurrencySprite != null)
                {
                    var curImg = UIThemeConfig.CreateIconImage(btn.button.transform, "YanIcon", item.CurrencySprite, Color.white, new Vector2(26f, 26f));
                    curImg.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                    curImg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                    curImg.rectTransform.pivot = new Vector2(1f, 0.5f);
                    curImg.rectTransform.anchoredPosition = new Vector2(-10f, 2f);
                    btn.label.rectTransform.offsetMax = new Vector2(-42f, -4f);
                }

                string prodId = item.Product.yandexPurchaseId;
                btn.button.onClick.AddListener(() => shop.Purchase(prodId));
            }
        }

        private void BuildLeaderboardTab()
        {
            var loadingCard = CreateRowCard(72f, UIThemeConfig.TacticalCyan);
            var status = UIThemeConfig.CreateText(loadingCard.transform, "Status", LocalizationService.T("lb_loading"), 19f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(status.rectTransform, 12f, 6f, 12f, 6f);

            GameBootstrapper.Instance?.Platform?.FetchLeaderboard("score", snap =>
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

                if (snap.TopPlayers == null) return;
                for (int i = 0; i < snap.TopPlayers.Length; i++)
                {
                    var entry = snap.TopPlayers[i];
                    var row = CreateRowCard(56f, i == 0 ? UIThemeConfig.ActionAmber : UIThemeConfig.BorderSubtle);
                    var nameT = UIThemeConfig.CreateText(row.transform, "Name", $"#{entry.Rank}   {entry.PlayerName}", 19f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                    nameT.rectTransform.anchorMin = new Vector2(0f, 0f);
                    nameT.rectTransform.anchorMax = new Vector2(0.70f, 1f);
                    nameT.rectTransform.offsetMin = new Vector2(16f, 4f);
                    nameT.rectTransform.offsetMax = Vector2.zero;

                    var scoreT = UIThemeConfig.CreateDigitsText(row.transform, "Score", entry.Score.ToString(), 20f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Right);
                    scoreT.rectTransform.anchorMin = new Vector2(0.70f, 0f);
                    scoreT.rectTransform.anchorMax = new Vector2(1f, 1f);
                    scoreT.rectTransform.offsetMin = Vector2.zero;
                    scoreT.rectTransform.offsetMax = new Vector2(-16f, 0f);
                }
                if (_contentParent != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentParent);
            }, 10);
        }

        private UnityEngine.UI.Image CreateRowCard(float height, Color outline)
        {
            var card = UIThemeConfig.CreatePanel(_contentParent, "Row", UIThemeConfig.SurfaceCard, outline, false);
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

        private void OnScrapChanged(ScrapChangedEvent e)
        {
            UIThemeConfig.SetDualText(_scrapText, LocalizationService.Format("scrap_currency", e.TotalScrap));
            if (_activeTab == HangarTab.Workshop || _activeTab == HangarTab.Skins) RebuildActiveTabContent();
        }

        private void OnSkinChanged(SkinChangedEvent e)
        {
            if (_activeTab == HangarTab.Skins) RebuildActiveTabContent();
        }
    }
}
