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

namespace Game.UI.Hangar
{
    /// <summary>
    /// Процедурное модальное окно «Отсек дронов» в Ангаре:
    /// - Список из 5 дронов с кэшированными портретами, акцентной рамкой и статусом.
    /// - Карточка выбранного дрона с полноростовым артом (preserveAspect = true),
    ///   характеристиками, прогресс-баром уровней 1..5 и блоком «Усиление танка (Ур. 5)».
    /// - Кнопки действия: Открыть / Награда 7-го дня / Улучшить / Усилить способность / МАКСИМУМ.
    /// - Предпросмотр 3D-модели выбранного дрона на подиуме Ангара.
    /// </summary>
    public sealed class DronesModalView : MonoBehaviour
    {
        // Таблицы отображения статов (синхронизированы с PlayerDroneController3D)
        private static readonly float[] MiraVampPct = { 3f, 4.5f, 6f, 8f, 10f, 12f };
        private static readonly float[] MiraVampCap = { 8f, 12f, 16f, 22f, 28f, 36f };
        private static readonly float[] KiraCooldown = { 1.35f, 1.22f, 1.10f, 0.98f, 0.85f };
        private static readonly float[] KiraBurnDps = { 5f, 8f, 12f, 17f, 24f };
        private static readonly float[] KiraTankBurnDps = { 8f, 12f, 17f, 23f, 30f, 38f };
        private static readonly float[] KiraTankBurnDur = { 2.5f, 2.9f, 3.3f, 3.7f, 4.2f, 4.8f };
        private static readonly float[] IrisCooldown = { 1.2f, 1.05f, 0.9f, 0.775f, 0.65f };
        private static readonly float[] IrisDamage = { 10f, 16f, 24f, 34f, 48f };
        private static readonly float[] IrisFreezeDur = { 1.3f, 1.65f, 2.0f, 2.4f, 2.9f };
        private static readonly float[] IrisSplashRadius = { 2.1f, 2.6f, 3.1f, 3.7f, 4.4f };
        private static readonly float[] IrisTankSlowPct = { 22f, 27f, 32f, 37f, 42f, 48f };
        private static readonly float[] IrisTankSlowDur = { 1.8f, 2.2f, 2.6f, 3.0f, 3.5f, 4.0f };
        private static readonly float[] NovaRechargeSec = { 5.6f, 4.6f, 3.68f, 2.88f, 2.2f };
        private static readonly float[] NovaFrontalArcDeg = { 60f, 71f, 82f, 93f, 104f, 115f };
        private static readonly float[] VoltaCooldown = { 1.65f, 1.48f, 1.32f, 1.15f, 0.98f };
        private static readonly int[] VoltaChainTargets = { 2, 3, 3, 4, 5 };
        private static readonly int[] VoltaTankChainTargets = { 2, 3, 3, 4, 4, 5 };

        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>(16, StringComparer.Ordinal);

        public static Sprite LoadCachedSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (SpriteCache.TryGetValue(resourcePath, out Sprite cached)) return cached;

            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(resourcePath);
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Bilinear;
                    sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
            }
            SpriteCache[resourcePath] = sp;
            return sp;
        }

        private sealed class DroneListItemRefs
        {
            public string DroneId;
            public Button Button;
            public Image Bg;
            public BeveledBorder Border;
            public Image AvatarFrame;
            public Image AvatarImg;
            public TMP_Text NameLabel;
            public TMP_Text StatusLabel;
            public GameObject BadgeDot;
        }

        private Action _onOpenDailyRewards;
        private Action<ShopFocusSection> _onOpenShopSection;
        private bool _actionOpensShop;
        private GameObject _shardsPlusBadge;
        private Button _shardsPillBtn;
        private RectTransform _panelRt;
        private RectTransform _bodyRt;
        private RectTransform _listRt;
        private ScrollRect _listScrollRect;
        private RectTransform _listContentRt;
        private LayoutGroup _listLayout;
        private RectTransform _detailRt;

        private TMP_Text _titleLabel;
        private TMP_Text _shardsLabel;
        private Button _freeShardsAdBtn;
        private Image _freeShardsAdBg;
        private BeveledBorder _freeShardsAdBorder;
        private TMP_Text _freeShardsAdLabel;

        // Детали выбранного дрона
        private Image _detailBg;
        private BeveledBorder _detailBorder;
        private RectTransform _artContainerRt;
        private Image _fullArtImg;
        private Image _artFallbackBg;
        private TMP_Text _nameLabel;
        private TMP_Text _roleLabel;
        private TMP_Text _descLabel;
        private TMP_Text _levelHeaderLabel;
        private Image[] _levelPips;
        private TMP_Text _statsHeaderLabel;
        private TMP_Text _statsValueLabel;
        private Image _abilityCardBg;
        private BeveledBorder _abilityCardBorder;
        private TMP_Text _abilityHeaderLabel;
        private TMP_Text _abilityMasteryLabel;
        private TMP_Text _abilityNameLabel;
        private TMP_Text _abilityDescLabel;
        private TMP_Text _abilityStatLabel;

        private Button _equipBtn;
        private Image _equipBtnBg;
        private TMP_Text _equipBtnLabel;
        private Button _actionBtn;
        private Image _actionBtnBg;
        private TMP_Text _actionBtnLabel;
        private GameObject _maxBadge;
        private TMP_Text _maxBadgeLabel;

        private readonly List<DroneListItemRefs> _items = new List<DroneListItemRefs>(5);
        private string _selectedDroneId = string.Empty;
        private bool _isBuilt;
        private bool _isPortrait;

        public void Build(Transform parent, Action onOpenDailyRewards = null, Action<ShopFocusSection> onOpenShopSection = null)
        {
            if (_isBuilt) return;
            _isBuilt = true;
            _onOpenDailyRewards = onOpenDailyRewards;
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
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(1240f, 760f);

            BuildHeader();

            _bodyRt = UIThemeConfig.CreateRect(_panelRt, "Body");
            UIThemeConfig.StretchFull(_bodyRt, 18f, 18f, 18f, 74f);

            BuildDroneList();
            BuildDetailCard();

            EventBus.Subscribe<DroneShardsChangedEvent>(OnShardsOrStateChanged);
            EventBus.Subscribe<DroneStateChangedEvent>(OnDroneStateChanged);
            EventBus.Subscribe<DroneEquippedChangedEvent>(OnDroneEquippedChanged);

            ApplyResponsiveLayout(Screen.width < Screen.height);
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<DroneShardsChangedEvent>(OnShardsOrStateChanged);
            EventBus.Unsubscribe<DroneStateChangedEvent>(OnDroneStateChanged);
            EventBus.Unsubscribe<DroneEquippedChangedEvent>(OnDroneEquippedChanged);
        }

        private void OnShardsOrStateChanged(DroneShardsChangedEvent e)
        {
            if (gameObject.activeSelf) RefreshView();
        }

        private void OnDroneStateChanged(DroneStateChangedEvent e)
        {
            if (gameObject.activeSelf) RefreshView();
        }

        private void OnDroneEquippedChanged(DroneEquippedChangedEvent e)
        {
            if (gameObject.activeSelf) RefreshView();
        }

        private void BuildHeader()
        {
            var headerRule = new GameObject("HeaderRule", typeof(RectTransform), typeof(Image));
            headerRule.transform.SetParent(_panelRt, false);
            var hrImg = headerRule.GetComponent<Image>();
            hrImg.color = UITheme.DividerLine;
            hrImg.raycastTarget = false;
            var hrRt = hrImg.rectTransform;
            hrRt.anchorMin = new Vector2(0f, 1f);
            hrRt.anchorMax = new Vector2(1f, 1f);
            hrRt.pivot = new Vector2(0.5f, 1f);
            hrRt.offsetMin = new Vector2(18f, -66f);
            hrRt.offsetMax = new Vector2(-18f, -64.5f);

            _titleLabel = UIThemeConfig.CreateText(_panelRt, "Title", "", UITypography.Title, UITheme.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_titleLabel, UITypography.Title, UITypography.Body);
            _titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _titleLabel.rectTransform.anchorMin = new Vector2(0.03f, 1f);
            _titleLabel.rectTransform.anchorMax = new Vector2(0.46f, 1f);
            _titleLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            _titleLabel.rectTransform.sizeDelta = new Vector2(0f, 44f);

            var shardsPill = UIThemeConfig.CreatePanel(_panelRt, "ShardsPill", UITheme.AccentShardBg, UITheme.AccentShardBorder, false, true);
            shardsPill.rectTransform.anchorMin = new Vector2(0.48f, 1f);
            shardsPill.rectTransform.anchorMax = new Vector2(0.68f, 1f);
            shardsPill.rectTransform.pivot = new Vector2(0.5f, 1f);
            shardsPill.rectTransform.anchoredPosition = new Vector2(0f, -15f);
            shardsPill.rectTransform.sizeDelta = new Vector2(0f, 42f);
            _shardsLabel = UIThemeConfig.CreateText(shardsPill.transform, "ShardsVal", "0", UITypography.Body, UITheme.AccentShardLight, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_shardsLabel, UITypography.Body, UITypography.Caption);
            _shardsLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_shardsLabel.rectTransform, 14f, 4f, 44f, 4f);

            var plusBg = UIThemeConfig.CreatePanel(shardsPill.transform, "PlusBadge", UITheme.AccentShard, null, false, true);
            plusBg.raycastTarget = false;
            var pRt = plusBg.rectTransform;
            pRt.anchorMin = new Vector2(1f, 0.5f);
            pRt.anchorMax = new Vector2(1f, 0.5f);
            pRt.pivot = new Vector2(1f, 0.5f);
            pRt.anchoredPosition = new Vector2(-7f, 0f);
            pRt.sizeDelta = new Vector2(26f, 26f);
            var pTxt = UIThemeConfig.CreateDigitsText(pRt, "PlusTxt", "+", UITypography.Body, UITheme.TextOnAccent, TextAlignmentOptions.Center);
            pTxt.raycastTarget = false;
            UIThemeConfig.StretchFull(pTxt.rectTransform);
            _shardsPlusBadge = plusBg.gameObject;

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

            var rvBtn = UIThemeConfig.CreateButton(_panelRt, "FreeShardsAdBtn", "", UITheme.AccentShard, UITheme.TextOnAccent, UITypography.Caption, UITheme.AccentShardBorder);
            UITypography.ApplyAutoSize(rvBtn.label, UITypography.Body, UITypography.Caption);
            rvBtn.label.textWrappingMode = TextWrappingModes.NoWrap;
            var rvRt = rvBtn.button.GetComponent<RectTransform>();
            rvRt.anchorMin = new Vector2(0.695f, 1f);
            rvRt.anchorMax = new Vector2(0.93f, 1f);
            rvRt.pivot = new Vector2(0.5f, 1f);
            rvRt.anchoredPosition = new Vector2(0f, -15f);
            rvRt.sizeDelta = new Vector2(0f, 42f);
            _freeShardsAdBtn = rvBtn.button;
            _freeShardsAdBg = rvBtn.bg;
            _freeShardsAdBorder = rvBtn.button.GetComponent<BeveledBorder>();
            _freeShardsAdLabel = rvBtn.label;
            _freeShardsAdBtn.onClick.AddListener(OnFreeShardsAdClicked);

            var xBtn = UIThemeConfig.CreateButton(_panelRt, "CloseXBtn", "X", UITheme.NavBtnBg, UITheme.TextPrimary, UITypography.Body, UITheme.NavBtnBorder);
            var xRt = xBtn.button.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 1f);
            xRt.anchorMax = new Vector2(1f, 1f);
            xRt.pivot = new Vector2(1f, 1f);
            xRt.anchoredPosition = new Vector2(-18f, -15f);
            xRt.sizeDelta = new Vector2(46f, 42f);
            xBtn.button.onClick.AddListener(Hide);
        }

        private void BuildDroneList()
        {
            var scrollGo = new GameObject("DroneListScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_bodyRt, false);
            var sImg = scrollGo.GetComponent<Image>();
            sImg.color = new Color(0.059f, 0.090f, 0.165f, 0.50f);
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                sImg.type = Image.Type.Sliced;
            }
            _listRt = scrollGo.GetComponent<RectTransform>();

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            vpGo.transform.SetParent(scrollGo.transform, false);
            vpGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.001f);
            var vpRt = vpGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt, 6f, 6f, 6f, 6f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpGo.transform, false);
            _listContentRt = contentGo.GetComponent<RectTransform>();
            _listContentRt.anchorMin = new Vector2(0f, 1f);
            _listContentRt.anchorMax = new Vector2(1f, 1f);
            _listContentRt.pivot = new Vector2(0.5f, 1f);
            _listContentRt.offsetMin = Vector2.zero;
            _listContentRt.offsetMax = Vector2.zero;

            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 8f;
            vl.padding = new RectOffset(4, 4, 4, 4);
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            _listLayout = vl;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _listScrollRect = scrollGo.GetComponent<ScrollRect>();
            _listScrollRect.viewport = vpRt;
            _listScrollRect.content = _listContentRt;
            UIThemeConfig.ConfigureScrollRect(_listScrollRect, ScrollRect.MovementType.Elastic);
        }

        private void BuildDetailCard()
        {
            var card = UIThemeConfig.CreatePanel(_bodyRt, "DetailCard", UITheme.BgCard, UITheme.BorderStrong, false);
            _detailBg = card;
            _detailBorder = card.GetComponent<BeveledBorder>();
            _detailRt = card.rectTransform;

            // Левая зона: полноростовой арт 3:4 с preserveAspect = true
            _artContainerRt = UIThemeConfig.CreateRect(_detailRt, "ArtContainer");
            _artContainerRt.anchorMin = new Vector2(0.015f, 0.02f);
            _artContainerRt.anchorMax = new Vector2(0.49f, 0.98f);
            _artContainerRt.offsetMin = Vector2.zero;
            _artContainerRt.offsetMax = Vector2.zero;

            var artBg = UIThemeConfig.CreatePanel(_artContainerRt, "ArtBg", UITheme.BgInset, UITheme.BorderNeutral, false);
            _artFallbackBg = artBg;
            UIThemeConfig.StretchFull(artBg.rectTransform);

            var artGo = new GameObject("FullArt", typeof(RectTransform), typeof(Image));
            artGo.transform.SetParent(_artContainerRt, false);
            _fullArtImg = artGo.GetComponent<Image>();
            _fullArtImg.preserveAspect = true;
            _fullArtImg.raycastTarget = false;
            UIThemeConfig.StretchFull(_fullArtImg.rectTransform, 2f, 2f, 2f, 2f);

            // Правая зона: инфо + прогресс-бар 1..5 + карточка способности ур. 5 + кнопки
            var info = UIThemeConfig.CreateRect(_detailRt, "InfoArea");
            info.anchorMin = new Vector2(0.51f, 0.03f);
            info.anchorMax = new Vector2(0.985f, 0.97f);
            info.offsetMin = Vector2.zero;
            info.offsetMax = Vector2.zero;

            _nameLabel = UIThemeConfig.CreateText(info, "DroneName", "", UITypography.Title, Color.white, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_nameLabel, UITypography.Title, UITypography.Body);
            _nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _nameLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _nameLabel.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            _nameLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _nameLabel.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            _nameLabel.rectTransform.sizeDelta = new Vector2(0f, 38f);

            var equipBtn = UIThemeConfig.CreateButton(info, "EquipBtn", "", UIThemeConfig.TacticalCyan, Color.white, UITypography.Caption);
            var eqRt = equipBtn.button.GetComponent<RectTransform>();
            eqRt.anchorMin = new Vector2(0.64f, 1f);
            eqRt.anchorMax = new Vector2(1f, 1f);
            eqRt.pivot = new Vector2(1f, 1f);
            eqRt.anchoredPosition = new Vector2(0f, -2f);
            eqRt.sizeDelta = new Vector2(0f, 40f);
            _equipBtn = equipBtn.button;
            _equipBtnBg = equipBtn.bg;
            _equipBtnLabel = equipBtn.label;
            _equipBtn.onClick.AddListener(OnEquipClicked);

            _roleLabel = UIThemeConfig.CreateText(info, "DroneRole", "", UITypography.Body, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_roleLabel, UITypography.Body, UITypography.Caption);
            _roleLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _roleLabel.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            _roleLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _roleLabel.rectTransform.anchoredPosition = new Vector2(0f, -38f);
            _roleLabel.rectTransform.sizeDelta = new Vector2(0f, 24f);

            _descLabel = UIThemeConfig.CreateText(info, "DroneDesc", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.TopLeft, false);
            _descLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _descLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _descLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _descLabel.rectTransform.anchoredPosition = new Vector2(0f, -66f);
            _descLabel.rectTransform.sizeDelta = new Vector2(0f, 54f);

            // Прогресс-бар уровней 1..5
            _levelHeaderLabel = UIThemeConfig.CreateText(info, "LevelHeader", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _levelHeaderLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            _levelHeaderLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _levelHeaderLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _levelHeaderLabel.rectTransform.anchoredPosition = new Vector2(0f, -124f);
            _levelHeaderLabel.rectTransform.sizeDelta = new Vector2(0f, 22f);

            var pipsRow = UIThemeConfig.CreateRect(info, "LevelPips");
            pipsRow.anchorMin = new Vector2(0f, 1f);
            pipsRow.anchorMax = new Vector2(1f, 1f);
            pipsRow.pivot = new Vector2(0.5f, 1f);
            pipsRow.anchoredPosition = new Vector2(0f, -148f);
            pipsRow.sizeDelta = new Vector2(0f, 16f);
            var hl = pipsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 6f;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;
            _levelPips = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                var pip = UIThemeConfig.CreatePanel(pipsRow, "Pip_" + i, UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false);
                _levelPips[i] = pip;
            }

            // Блок численных характеристик
            var statsBox = UIThemeConfig.CreatePanel(info, "StatsBox", UITheme.BgInset, UITheme.BorderNeutral, false);
            var sbRt = statsBox.rectTransform;
            sbRt.anchorMin = new Vector2(0f, 1f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(0.5f, 1f);
            sbRt.anchoredPosition = new Vector2(0f, -172f);
            sbRt.sizeDelta = new Vector2(0f, 64f);

            _statsHeaderLabel = UIThemeConfig.CreateText(sbRt, "StatsHeader", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _statsHeaderLabel.rectTransform.anchorMin = new Vector2(0f, 0.56f);
            _statsHeaderLabel.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            _statsHeaderLabel.rectTransform.offsetMin = new Vector2(12f, 0f);
            _statsHeaderLabel.rectTransform.offsetMax = new Vector2(-12f, 0f);

            _statsValueLabel = UIThemeConfig.CreateText(sbRt, "StatsValue", "", UITypography.Caption, Color.white, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _statsValueLabel.rectTransform.anchorMin = new Vector2(0f, 0.06f);
            _statsValueLabel.rectTransform.anchorMax = new Vector2(1f, 0.58f);
            _statsValueLabel.rectTransform.offsetMin = new Vector2(12f, 0f);
            _statsValueLabel.rectTransform.offsetMax = new Vector2(-12f, 0f);

            // Карточка «Усиление танка (Ур. 5)»
            var abCard = UIThemeConfig.CreatePanel(info, "AbilityCard", UITheme.BgInset, UITheme.BorderNeutral, false);
            _abilityCardBg = abCard;
            _abilityCardBorder = abCard.GetComponent<BeveledBorder>();
            var abRt = abCard.rectTransform;
            abRt.anchorMin = new Vector2(0f, 0f);
            abRt.anchorMax = new Vector2(1f, 1f);
            abRt.offsetMin = new Vector2(0f, 68f);
            abRt.offsetMax = new Vector2(0f, -246f);

            _abilityHeaderLabel = UIThemeConfig.CreateText(abRt, "AbilityHeader", "", UITypography.Caption, UITheme.AccentAmberSoft, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _abilityHeaderLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_abilityHeaderLabel, UITypography.Caption, UITypography.Caption);
            _abilityHeaderLabel.rectTransform.anchorMin = new Vector2(0f, 0.78f);
            _abilityHeaderLabel.rectTransform.anchorMax = new Vector2(0.62f, 0.98f);
            _abilityHeaderLabel.rectTransform.offsetMin = new Vector2(12f, 0f);
            _abilityHeaderLabel.rectTransform.offsetMax = new Vector2(-4f, 0f);

            _abilityMasteryLabel = UIThemeConfig.CreateText(abRt, "AbilityMastery", "", UITypography.Caption, UITheme.TextSecondary, TextAlignmentOptions.Right, true, FontStyles.Bold);
            _abilityMasteryLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_abilityMasteryLabel, UITypography.Caption, UITypography.Caption);
            _abilityMasteryLabel.rectTransform.anchorMin = new Vector2(0.62f, 0.78f);
            _abilityMasteryLabel.rectTransform.anchorMax = new Vector2(1f, 0.98f);
            _abilityMasteryLabel.rectTransform.offsetMin = new Vector2(4f, 0f);
            _abilityMasteryLabel.rectTransform.offsetMax = new Vector2(-12f, 0f);

            _abilityNameLabel = UIThemeConfig.CreateText(abRt, "AbilityName", "", UITypography.Body, Color.white, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_abilityNameLabel, UITypography.Body, UITypography.Caption);
            _abilityNameLabel.rectTransform.anchorMin = new Vector2(0f, 0.58f);
            _abilityNameLabel.rectTransform.anchorMax = new Vector2(1f, 0.80f);
            _abilityNameLabel.rectTransform.offsetMin = new Vector2(12f, 0f);
            _abilityNameLabel.rectTransform.offsetMax = new Vector2(-12f, 0f);

            _abilityDescLabel = UIThemeConfig.CreateText(abRt, "AbilityDesc", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.TopLeft, false);
            _abilityDescLabel.rectTransform.anchorMin = new Vector2(0f, 0.24f);
            _abilityDescLabel.rectTransform.anchorMax = new Vector2(1f, 0.58f);
            _abilityDescLabel.rectTransform.offsetMin = new Vector2(12f, 0f);
            _abilityDescLabel.rectTransform.offsetMax = new Vector2(-12f, 0f);

            _abilityStatLabel = UIThemeConfig.CreateText(abRt, "AbilityStat", "", UITypography.Caption, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _abilityStatLabel.rectTransform.anchorMin = new Vector2(0f, 0.02f);
            _abilityStatLabel.rectTransform.anchorMax = new Vector2(1f, 0.24f);
            _abilityStatLabel.rectTransform.offsetMin = new Vector2(12f, 0f);
            _abilityStatLabel.rectTransform.offsetMax = new Vector2(-12f, 0f);

            // Кнопка основного действия внизу карточки
            var act = UIThemeConfig.CreateButton(info, "ActionBtn", "", UIThemeConfig.ActionAmber, Color.white, UITypography.Body);
            var actRt = act.button.GetComponent<RectTransform>();
            actRt.anchorMin = new Vector2(0f, 0f);
            actRt.anchorMax = new Vector2(1f, 0f);
            actRt.pivot = new Vector2(0.5f, 0f);
            actRt.anchoredPosition = Vector2.zero;
            actRt.sizeDelta = new Vector2(0f, 56f);
            _actionBtn = act.button;
            _actionBtnBg = act.bg;
            _actionBtnLabel = act.label;
            UITypography.ApplyAutoSize(_actionBtnLabel, UITypography.Body, UITypography.Caption);
            _actionBtn.onClick.AddListener(OnActionClicked);

            var maxPill = UIThemeConfig.CreatePanel(info, "MaxBadge", UITheme.BtnDisabledBg, UITheme.BtnDisabledBorder, false, true);
            var mpRt = maxPill.rectTransform;
            mpRt.anchorMin = new Vector2(0f, 0f);
            mpRt.anchorMax = new Vector2(1f, 0f);
            mpRt.pivot = new Vector2(0.5f, 0f);
            mpRt.anchoredPosition = Vector2.zero;
            mpRt.sizeDelta = new Vector2(0f, 56f);
            _maxBadgeLabel = UIThemeConfig.CreateText(mpRt, "MaxLabel", "", UITypography.Body, UITheme.AccentEmeraldLight, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_maxBadgeLabel.rectTransform);
            _maxBadge = maxPill.gameObject;
            _maxBadge.SetActive(false);
        }

        public void Show()
        {
            if (!_isBuilt) return;
            EnsureListItemsBuilt();
            var drones = RunSessionController.Instance?.Drones;
            if (drones != null && string.IsNullOrEmpty(_selectedDroneId))
            {
                DroneData eq = drones.GetEquippedDrone();
                if (eq != null) _selectedDroneId = eq.id;
                else
                {
                    var all = drones.GetAllDrones();
                    if (all.Count > 0 && all[0] != null) _selectedDroneId = all[0].id;
                }
            }
            gameObject.SetActive(true);
            RefreshView();
            ApplyPreviewOnPodium();
        }

        public void Hide()
        {
            RunSessionController.Instance?.HangarPodium?.ClearPreviewDrone();
            gameObject.SetActive(false);
        }

        public void RefreshLocalization()
        {
            if (_isBuilt && gameObject.activeSelf) RefreshView();
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            _isPortrait = isPortrait;
            if (_panelRt == null || _listRt == null || _detailRt == null) return;

            if (isPortrait)
            {
                _panelRt.anchorMin = new Vector2(0.03f, 0.04f);
                _panelRt.anchorMax = new Vector2(0.97f, 0.96f);
                _panelRt.offsetMin = Vector2.zero;
                _panelRt.offsetMax = Vector2.zero;
                _panelRt.sizeDelta = Vector2.zero;

                _listRt.anchorMin = new Vector2(0f, 0.78f);
                _listRt.anchorMax = new Vector2(1f, 1f);
                _listRt.offsetMin = Vector2.zero;
                _listRt.offsetMax = Vector2.zero;

                _detailRt.anchorMin = new Vector2(0f, 0f);
                _detailRt.anchorMax = new Vector2(1f, 0.76f);
                _detailRt.offsetMin = Vector2.zero;
                _detailRt.offsetMax = Vector2.zero;
            }
            else
            {
                _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
                _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
                _panelRt.pivot = new Vector2(0.5f, 0.5f);
                _panelRt.sizeDelta = new Vector2(1240f, 760f);

                _listRt.anchorMin = new Vector2(0f, 0f);
                _listRt.anchorMax = new Vector2(0.30f, 1f);
                _listRt.offsetMin = Vector2.zero;
                _listRt.offsetMax = Vector2.zero;

                _detailRt.anchorMin = new Vector2(0.315f, 0f);
                _detailRt.anchorMax = new Vector2(1f, 1f);
                _detailRt.offsetMin = Vector2.zero;
                _detailRt.offsetMax = Vector2.zero;
            }
        }

        private void EnsureListItemsBuilt()
        {
            if (_items.Count > 0) return;
            var drones = RunSessionController.Instance?.Drones;
            if (drones == null) return;
            var all = drones.GetAllDrones();
            for (int i = 0; i < all.Count; i++)
            {
                DroneData data = all[i];
                if (data == null) continue;
                string capturedId = data.id;

                var itemPanel = UIThemeConfig.CreatePanel(_listContentRt, "DroneItem_" + capturedId, UIThemeConfig.SurfaceCard, data.accentColor, true);
                var le = itemPanel.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 128f;
                le.minHeight = 128f;
                var btn = itemPanel.gameObject.AddComponent<Button>();
                btn.targetGraphic = itemPanel;
                var navColors = btn.colors;
                navColors.normalColor = Color.white;
                navColors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
                navColors.pressedColor = new Color(0.90f, 0.92f, 0.98f, 1f);
                navColors.selectedColor = Color.white;
                btn.colors = navColors;
                btn.onClick.AddListener(() =>
                {
                    GameBootstrapper.Instance?.Audio?.PlayUiClick();
                    _selectedDroneId = capturedId;
                    RefreshView();
                    ApplyPreviewOnPodium();
                });

                var avFrame = UIThemeConfig.CreatePanel(itemPanel.transform, "AvatarFrame", new Color(0.08f, 0.11f, 0.18f, 0.95f), data.accentColor, false);
                var afRt = avFrame.rectTransform;
                afRt.anchorMin = new Vector2(0f, 0.5f);
                afRt.anchorMax = new Vector2(0f, 0.5f);
                afRt.pivot = new Vector2(0f, 0.5f);
                afRt.anchoredPosition = new Vector2(10f, 0f);
                afRt.sizeDelta = new Vector2(108f, 108f);

                var avGo = new GameObject("Avatar", typeof(RectTransform), typeof(Image));
                avGo.transform.SetParent(avFrame.transform, false);
                var avImg = avGo.GetComponent<Image>();
                avImg.preserveAspect = true;
                avImg.raycastTarget = false;
                Sprite portrait = LoadCachedSprite(data.portraitResourcePath);
                if (portrait != null)
                {
                    avImg.sprite = portrait;
                    avImg.color = Color.white;
                }
                else
                {
                    avImg.color = data.accentColor;
                }
                UIThemeConfig.StretchFull(avImg.rectTransform, 3f, 3f, 3f, 3f);

                var nameTxt = UIThemeConfig.CreateText(itemPanel.transform, "Name", "", UITypography.Subtitle, Color.white, TextAlignmentOptions.Left, true, FontStyles.Bold);
                nameTxt.raycastTarget = false;
                UITypography.ApplyAutoSize(nameTxt, UITypography.Subtitle, UITypography.Body);
                nameTxt.rectTransform.anchorMin = new Vector2(0f, 0.50f);
                nameTxt.rectTransform.anchorMax = new Vector2(1f, 0.90f);
                nameTxt.rectTransform.offsetMin = new Vector2(128f, 0f);
                nameTxt.rectTransform.offsetMax = new Vector2(-10f, 0f);

                var statusTxt = UIThemeConfig.CreateText(itemPanel.transform, "Status", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                statusTxt.raycastTarget = false;
                statusTxt.rectTransform.anchorMin = new Vector2(0f, 0.12f);
                statusTxt.rectTransform.anchorMax = new Vector2(1f, 0.50f);
                statusTxt.rectTransform.offsetMin = new Vector2(128f, 0f);
                statusTxt.rectTransform.offsetMax = new Vector2(-10f, 0f);

                var badgeGo = new GameObject("BadgeDot", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                badgeGo.transform.SetParent(itemPanel.transform, false);
                badgeGo.GetComponent<LayoutElement>().ignoreLayout = true;
                var bImg = badgeGo.GetComponent<Image>();
                bImg.color = UIThemeConfig.HpGreen;
                bImg.raycastTarget = false;
                if (UIThemeConfig.Assets.CircleSprite != null) bImg.sprite = UIThemeConfig.Assets.CircleSprite;
                var bOutline = badgeGo.AddComponent<Outline>();
                bOutline.effectColor = Color.white;
                bOutline.effectDistance = new Vector2(1.5f, -1.5f);
                var bRt = bImg.rectTransform;
                bRt.anchorMin = new Vector2(1f, 1f);
                bRt.anchorMax = new Vector2(1f, 1f);
                bRt.pivot = new Vector2(0.5f, 0.5f);
                bRt.anchoredPosition = new Vector2(-10f, -10f);
                bRt.sizeDelta = new Vector2(16f, 16f);
                badgeGo.SetActive(false);

                _items.Add(new DroneListItemRefs
                {
                    DroneId = capturedId,
                    Button = btn,
                    Bg = itemPanel,
                    Border = itemPanel.GetComponent<BeveledBorder>(),
                    AvatarFrame = avFrame,
                    AvatarImg = avImg,
                    NameLabel = nameTxt,
                    StatusLabel = statusTxt,
                    BadgeDot = badgeGo
                });
            }
        }

        private void RefreshView()
        {
            var drones = RunSessionController.Instance?.Drones;
            if (drones == null) return;

            UIThemeConfig.SetDualText(_titleLabel, LocalizationService.T("drones_modal_title"));
            UIThemeConfig.SetDualText(_shardsLabel, LocalizationService.Format("drones_shards_short", drones.DroneShardsBalance));
            RefreshFreeShardsAdButton();

            string equippedId = drones.EquippedDroneId;

            for (int i = 0; i < _items.Count; i++)
            {
                DroneListItemRefs r = _items[i];
                DroneData data = drones.GetDroneData(r.DroneId);
                if (data == null) continue;

                bool unlocked = drones.IsDroneUnlocked(r.DroneId);
                bool equipped = r.DroneId == equippedId;
                bool selected = r.DroneId == _selectedDroneId;
                DroneProgressEntry prog = drones.GetProgress(r.DroneId);

                UIThemeConfig.SetDualText(r.NameLabel, data.displayName.Get());
                r.NameLabel.color = unlocked ? Color.white : UIThemeConfig.TextSecondary;

                if (equipped)
                {
                    UIThemeConfig.SetDualText(r.StatusLabel, LocalizationService.T("drones_status_equipped"));
                    r.StatusLabel.color = UIThemeConfig.HpGreen;
                }
                else if (unlocked)
                {
                    UIThemeConfig.SetDualText(r.StatusLabel, LocalizationService.Format("drones_status_unlocked_lvl", prog.level));
                    r.StatusLabel.color = data.accentColor;
                }
                else
                {
                    UIThemeConfig.SetDualText(r.StatusLabel, LocalizationService.T("drones_status_locked"));
                    r.StatusLabel.color = UIThemeConfig.TextSecondary;
                }

                r.Bg.color = selected
                    ? UITheme.BgCardSelected
                    : (unlocked ? UITheme.BgCard : UITheme.BtnDisabledBg);
                if (r.Border != null)
                {
                    r.Border.effectColor = selected ? data.accentColor : UITheme.BorderNeutral;
                }
                bool canAct = drones.CanUnlockDrone(r.DroneId) || drones.CanUpgradeDroneLevel(r.DroneId) || drones.CanUpgradeDroneMastery(r.DroneId);
                r.BadgeDot.SetActive(canAct);
            }

            DroneData selData = drones.GetDroneData(_selectedDroneId);
            if (selData == null) return;

            bool selUnlocked = drones.IsDroneUnlocked(selData.id);
            bool selEquipped = selData.id == equippedId;
            DroneProgressEntry selProg = drones.GetProgress(selData.id);
            int level = selUnlocked ? Mathf.Clamp(selProg.level, 1, selData.maxLevel) : 1;
            int mastery = selUnlocked && level >= selData.maxLevel ? Mathf.Clamp(selProg.masteryLevel, 0, selData.maxAbilityMasteryLevel) : 0;

            if (_detailBorder != null) _detailBorder.effectColor = UITheme.BorderStrong;
            if (_artFallbackBg != null) _artFallbackBg.color = new Color(selData.accentColor.r * 0.14f, selData.accentColor.g * 0.14f, selData.accentColor.b * 0.14f, 0.92f);

            Sprite fullArt = LoadCachedSprite(selData.fullArtResourcePath);
            if (fullArt != null)
            {
                _fullArtImg.sprite = fullArt;
                _fullArtImg.color = selUnlocked ? Color.white : new Color(0.65f, 0.68f, 0.76f, 0.92f);
                _fullArtImg.gameObject.SetActive(true);
            }
            else
            {
                _fullArtImg.gameObject.SetActive(false);
            }

            UIThemeConfig.SetDualText(_nameLabel, selData.displayName.Get());
            _nameLabel.color = selData.accentColor;
            UIThemeConfig.SetDualText(_roleLabel, selData.roleTitle.Get());
            UIThemeConfig.SetDualText(_descLabel, selData.description.Get());

            // Кнопка «Выбрать» / «Экипирован»
            _equipBtn.gameObject.SetActive(selUnlocked);
            if (selUnlocked)
            {
                _equipBtn.interactable = !selEquipped;
                _equipBtnBg.color = selEquipped ? UITheme.BtnDisabledBg : UITheme.AccentCyan;
                _equipBtnLabel.color = selEquipped ? UITheme.AccentEmeraldLight : UITheme.TextOnAccent;
                var eqBorder = _equipBtn.GetComponent<BeveledBorder>();
                if (eqBorder != null) eqBorder.effectColor = selEquipped ? UITheme.BtnDisabledBorder : UITheme.AccentCyanBorder;
                UIThemeConfig.SetDualText(_equipBtnLabel, LocalizationService.T(selEquipped ? "drones_equipped_btn" : "drones_equip_btn"));
            }

            // Прогресс-бар уровней 1..5
            UIThemeConfig.SetDualText(_levelHeaderLabel, LocalizationService.Format("drones_level_header", selUnlocked ? level : 0, selData.maxLevel));
            for (int i = 0; i < _levelPips.Length; i++)
            {
                bool filled = selUnlocked && i < level;
                _levelPips[i].color = filled ? selData.accentColor : UIThemeConfig.SurfaceElevated;
            }

            UIThemeConfig.SetDualText(_statsHeaderLabel, LocalizationService.T("drones_stats_header"));
            UIThemeConfig.SetDualText(_statsValueLabel, FormatDroneStatsText(selData, level, selUnlocked && level < selData.maxLevel));

            // Карточка усиления танка (ур. 5)
            bool abilityUnlocked = selUnlocked && level >= selData.maxLevel;
            UIThemeConfig.SetDualText(_abilityHeaderLabel, LocalizationService.T("drones_ability_header"));
            if (_abilityMasteryLabel != null)
            {
                _abilityMasteryLabel.gameObject.SetActive(abilityUnlocked);
                if (abilityUnlocked)
                {
                    string masteryRaw = LocalizationService.Format("drones_mastery_label", mastery, selData.maxAbilityMasteryLevel).Replace(" / ", "/");
                    UIThemeConfig.SetDualText(_abilityMasteryLabel, masteryRaw);
                    _abilityMasteryLabel.color = mastery >= selData.maxAbilityMasteryLevel ? UITheme.AccentEmeraldLight : UITheme.TextSecondary;
                }
            }
            UIThemeConfig.SetDualText(_abilityNameLabel, selData.abilityName.Get());
            UIThemeConfig.SetDualText(_abilityDescLabel, selData.abilityDescription.Get());
            UIThemeConfig.SetDualText(_abilityStatLabel, abilityUnlocked
                ? FormatAbilityStatsText(selData, mastery, mastery < selData.maxAbilityMasteryLevel)
                : LocalizationService.T("drones_ability_locked_hint"));
            _abilityStatLabel.color = abilityUnlocked ? selData.accentColor : UITheme.TextSecondary;
            if (_abilityCardBorder != null)
            {
                _abilityCardBorder.effectColor = abilityUnlocked ? new Color(selData.accentColor.r, selData.accentColor.g, selData.accentColor.b, 0.55f) : UITheme.BorderNeutral;
            }

            // Кнопка действия внизу карточки
            _actionBtn.gameObject.SetActive(true);
            _maxBadge.SetActive(false);
            _actionOpensShop = false;

            bool isTv = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsTV;
            bool canRedirectToShop = !isTv && _onOpenShopSection != null;
            if (_shardsPlusBadge != null) _shardsPlusBadge.SetActive(canRedirectToShop);
            if (_shardsPillBtn != null) _shardsPillBtn.interactable = canRedirectToShop;

            if (!selUnlocked)
            {
                if (selData.unlockType == DroneUnlockType.DailyReward)
                {
                    _actionBtn.interactable = _onOpenDailyRewards != null;
                    _actionBtnBg.color = new Color(0.32f, 0.25f, 0.52f, 1f);
                    UIThemeConfig.SetDualText(_actionBtnLabel, LocalizationService.T("drones_daily_reward_lock"));
                }
                else
                {
                    int cost = Mathf.Max(0, selData.unlockShardCost);
                    bool canBuy = drones.CanUnlockDrone(selData.id);
                    if (canBuy || !canRedirectToShop)
                    {
                        _actionBtn.interactable = canBuy;
                        _actionBtnBg.color = canBuy ? UIThemeConfig.HpGreen : UIThemeConfig.SurfaceElevated;
                        UIThemeConfig.SetDualText(_actionBtnLabel, LocalizationService.Format("drones_unlock_btn", cost));
                    }
                    else
                    {
                        int deficit = Mathf.Max(1, cost - drones.DroneShardsBalance);
                        _actionOpensShop = true;
                        _actionBtn.interactable = true;
                        _actionBtnBg.color = new Color(0.28f, 0.19f, 0.48f, 1f);
                        UIThemeConfig.SetDualText(_actionBtnLabel, LocalizationService.Format("deficit_shards_to_shop", deficit));
                    }
                }
            }
            else if (level < selData.maxLevel)
            {
                int cost = selData.GetUpgradeCostForNextLevel(level);
                bool canUp = drones.CanUpgradeDroneLevel(selData.id);
                if (canUp || !canRedirectToShop)
                {
                    _actionBtn.interactable = canUp;
                    _actionBtnBg.color = canUp ? UIThemeConfig.ActionAmber : UIThemeConfig.SurfaceElevated;
                    UIThemeConfig.SetDualText(_actionBtnLabel, LocalizationService.Format("drones_upgrade_btn", level, level + 1, cost));
                }
                else
                {
                    int deficit = Mathf.Max(1, cost - drones.DroneShardsBalance);
                    _actionOpensShop = true;
                    _actionBtn.interactable = true;
                    _actionBtnBg.color = new Color(0.28f, 0.19f, 0.48f, 1f);
                    UIThemeConfig.SetDualText(_actionBtnLabel, LocalizationService.Format("deficit_shards_to_shop", deficit));
                }
            }
            else if (mastery < selData.maxAbilityMasteryLevel)
            {
                int cost = selData.GetMasteryUpgradeCostForNextLevel(mastery);
                bool canUp = drones.CanUpgradeDroneMastery(selData.id);
                if (canUp || !canRedirectToShop)
                {
                    _actionBtn.interactable = canUp;
                    _actionBtnBg.color = canUp ? new Color(0.56f, 0.42f, 1f, 1f) : UIThemeConfig.SurfaceElevated;
                    UIThemeConfig.SetDualText(_actionBtnLabel, LocalizationService.Format("drones_mastery_btn", mastery, mastery + 1, cost));
                }
                else
                {
                    int deficit = Mathf.Max(1, cost - drones.DroneShardsBalance);
                    _actionOpensShop = true;
                    _actionBtn.interactable = true;
                    _actionBtnBg.color = new Color(0.28f, 0.19f, 0.48f, 1f);
                    UIThemeConfig.SetDualText(_actionBtnLabel, LocalizationService.Format("deficit_shards_to_shop", deficit));
                }
            }
            else
            {
                _actionBtn.gameObject.SetActive(false);
                _maxBadge.SetActive(true);
                UIThemeConfig.SetDualText(_maxBadgeLabel, LocalizationService.T("drones_max_badge"));
            }
        }

        private void RefreshFreeShardsAdButton()
        {
            if (_freeShardsAdBtn == null) return;
            var upgrades = RunSessionController.Instance?.HangarUpgrades;
            int remaining = upgrades != null ? upgrades.GetFreeShardsAdRemainingToday() : 0;
            bool canClaim = upgrades != null && upgrades.CanClaimFreeShardsAd();
            _freeShardsAdBtn.gameObject.SetActive(true);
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
                        AccentColor = new Color(0.56f, 0.42f, 1f, 1f)
                    });
                }
                RefreshView();
            });
        }

        private void ApplyPreviewOnPodium()
        {
            var drones = RunSessionController.Instance?.Drones;
            DroneData data = drones != null ? drones.GetDroneData(_selectedDroneId) : null;
            RunSessionController.Instance?.HangarPodium?.SetPreviewDrone(data);
        }

        private void OnEquipClicked()
        {
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            var drones = RunSessionController.Instance?.Drones;
            if (drones != null && drones.EquipDrone(_selectedDroneId))
            {
                RefreshView();
                ApplyPreviewOnPodium();
            }
        }

        private void OnActionClicked()
        {
            if (_actionOpensShop && _onOpenShopSection != null)
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                Hide();
                _onOpenShopSection.Invoke(ShopFocusSection.Shards);
                return;
            }

            var drones = RunSessionController.Instance?.Drones;
            if (drones == null) return;
            DroneData data = drones.GetDroneData(_selectedDroneId);
            if (data == null) return;

            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            if (!drones.IsDroneUnlocked(data.id))
            {
                if (data.unlockType == DroneUnlockType.DailyReward)
                {
                    Hide();
                    _onOpenDailyRewards?.Invoke();
                    return;
                }
                if (!drones.UnlockDrone(data.id))
                {
                    EventBus.Publish(new ToastEvent { Message = LocalizationService.T("drones_not_enough_shards"), AccentColor = UIThemeConfig.DangerRed });
                }
            }
            else
            {
                DroneProgressEntry p = drones.GetProgress(data.id);
                if (p.level < data.maxLevel)
                {
                    drones.UpgradeDroneLevel(data.id);
                }
                else if (p.masteryLevel < data.maxAbilityMasteryLevel)
                {
                    drones.UpgradeDroneMastery(data.id);
                }
            }
            RefreshView();
            ApplyPreviewOnPodium();
        }

        private static string FormatDroneStatsText(DroneData d, int level, bool showNext)
        {
            int i0 = Mathf.Clamp(level - 1, 0, 4);
            int i1 = Mathf.Clamp(level, 0, 4);
            float p0 = d.GetDroneEffectPower(level);
            float p1 = d.GetDroneEffectPower(level + 1);

            switch (d.droneType)
            {
                case DroneType.Healer:
                    return showNext
                        ? LocalizationService.Format("drone_stat_mira_heal_next", p0, p1)
                        : LocalizationService.Format("drone_stat_mira_heal", p0);
                case DroneType.Flamer:
                    return showNext
                        ? string.Format(LocalizationService.T("drone_stat_kira_dmg_next"), p0, p1, KiraBurnDps[i0], KiraBurnDps[i1], KiraCooldown[i0], KiraCooldown[i1])
                        : LocalizationService.Format("drone_stat_kira_dmg", p0, KiraBurnDps[i0], KiraCooldown[i0]);
                case DroneType.Cryo:
                    return showNext
                        ? string.Format(LocalizationService.T("drone_stat_iris_dmg_next"), IrisDamage[i0], IrisDamage[i1], IrisFreezeDur[i0], IrisFreezeDur[i1], IrisSplashRadius[i0], IrisSplashRadius[i1], IrisCooldown[i0], IrisCooldown[i1])
                        : string.Format(LocalizationService.T("drone_stat_iris_dmg"), IrisDamage[i0], IrisFreezeDur[i0], IrisSplashRadius[i0], IrisCooldown[i0]);
                case DroneType.Shield:
                    return showNext
                        ? LocalizationService.Format("drone_stat_nova_shield_next", NovaRechargeSec[i0], NovaRechargeSec[i1])
                        : LocalizationService.Format("drone_stat_nova_shield", NovaRechargeSec[i0]);
                case DroneType.Storm:
                    return showNext
                        ? string.Format(LocalizationService.T("drone_stat_volta_chain_next"), p0, p1, VoltaChainTargets[i0], VoltaChainTargets[i1], VoltaCooldown[i0], VoltaCooldown[i1])
                        : LocalizationService.Format("drone_stat_volta_chain", p0, VoltaChainTargets[i0], VoltaCooldown[i0]);
                default:
                    return string.Empty;
            }
        }

        private static string FormatAbilityStatsText(DroneData d, int mastery, bool showNext)
        {
            int m0 = Mathf.Clamp(mastery, 0, 5);
            int m1 = Mathf.Clamp(mastery + 1, 0, 5);

            switch (d.droneType)
            {
                case DroneType.Healer:
                    return showNext
                        ? string.Format(LocalizationService.T("drone_stat_mira_mastery_next"), MiraVampPct[m0], MiraVampPct[m1], MiraVampCap[m0], MiraVampCap[m1])
                        : LocalizationService.Format("drone_stat_mira_mastery", MiraVampPct[m0], MiraVampCap[m0]);
                case DroneType.Flamer:
                    return showNext
                        ? string.Format(LocalizationService.T("drone_stat_kira_mastery_next"), KiraTankBurnDps[m0], KiraTankBurnDps[m1], KiraTankBurnDur[m0], KiraTankBurnDur[m1])
                        : LocalizationService.Format("drone_stat_kira_mastery", KiraTankBurnDps[m0], KiraTankBurnDur[m0]);
                case DroneType.Cryo:
                    return showNext
                        ? string.Format(LocalizationService.T("drone_stat_iris_mastery_next"), IrisTankSlowPct[m0], IrisTankSlowPct[m1], IrisTankSlowDur[m0], IrisTankSlowDur[m1])
                        : LocalizationService.Format("drone_stat_iris_mastery", IrisTankSlowPct[m0], IrisTankSlowDur[m0]);
                case DroneType.Shield:
                    return showNext
                        ? LocalizationService.Format("drone_stat_nova_mastery_next", NovaFrontalArcDeg[m0], NovaFrontalArcDeg[m1])
                        : LocalizationService.Format("drone_stat_nova_mastery", NovaFrontalArcDeg[m0]);
                case DroneType.Storm:
                    return showNext
                        ? LocalizationService.Format("drone_stat_volta_mastery_next", VoltaTankChainTargets[m0], VoltaTankChainTargets[m1])
                        : LocalizationService.Format("drone_stat_volta_mastery", VoltaTankChainTargets[m0]);
                default:
                    return string.Empty;
            }
        }
    }
}
