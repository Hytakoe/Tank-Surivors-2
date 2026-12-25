using Game.Core;
using Game.Cosmetics;
using Game.Data;
using Game.Meta;
using Game.Platform;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI.Hangar
{
    /// <summary>
    /// Перехватчик перетаскивания по RawImage 3D-превью для ручного вращения танка на подиуме лидерборда.
    /// </summary>
    internal sealed class LeaderboardPreviewDragSurface : MonoBehaviour, IDragHandler, IPointerDownHandler
    {
        public System.Action<float> OnDragDeltaX;

        public void OnPointerDown(PointerEventData eventData)
        {
            // Принимаем событие нажатия, чтобы Unity корректно присылал OnDrag
        }

        public void OnDrag(PointerEventData eventData)
        {
            OnDragDeltaX?.Invoke(eventData.delta.x);
        }
    }

    /// <summary>
    /// Держит плашку иконки детали строго квадратной (1:1 на всю высоту строки)
    /// и сдвигает текстовые подписи ровно от её фактической ширины.
    /// Zero-Allocation (без Update).
    /// </summary>
    internal sealed class LeaderboardPartRowSizer : MonoBehaviour
    {
        public RectTransform IconPlate;
        public RectTransform SlotLabel;
        public RectTransform ValueLabel;
        public float LeftPad = 11f;
        public float VerticalPad = 2f;
        public float TextGap = 10f;

        private float _lastHeight = -1f;

        private void OnEnable()
        {
            Sync(force: true);
        }

        private void OnRectTransformDimensionsChange()
        {
            Sync(force: false);
        }

        public void Sync(bool force)
        {
            if (IconPlate == null) return;
            var rt = transform as RectTransform;
            if (rt == null) return;

            float h = rt.rect.height;
            if (h <= 1f) return;
            if (!force && Mathf.Abs(h - _lastHeight) <= 0.5f) return;
            _lastHeight = h;

            float iconSize = Mathf.Max(24f, h - VerticalPad * 2f);
            float rightEdge = LeftPad + iconSize;
            float textLeft = rightEdge + TextGap;

            IconPlate.anchorMin = new Vector2(0f, 0f);
            IconPlate.anchorMax = new Vector2(0f, 1f);
            IconPlate.pivot = new Vector2(0f, 0.5f);
            IconPlate.offsetMin = new Vector2(LeftPad, VerticalPad);
            IconPlate.offsetMax = new Vector2(rightEdge, -VerticalPad);

            if (SlotLabel != null)
            {
                SlotLabel.offsetMin = new Vector2(textLeft, SlotLabel.offsetMin.y);
            }
            if (ValueLabel != null)
            {
                ValueLabel.offsetMin = new Vector2(textLeft, ValueLabel.offsetMin.y);
            }
        }
    }

    /// <summary>
    /// Адаптивная панель 3D-превью и карточки сборки игрока для окна Лидерборд 2.0.
    /// - На широком десктоп-экране отображается справа от списка (зеркально HangarDockPanel).
    /// - На узком/мобильном экране открывается как компактный оверлей поверх списка с кнопкой закрытия.
    /// - Переиспользует единственный LeaderboardTankPreview3D (1 RenderTexture 512x512).
    /// - При закрытии полностью выключает 3D-стенд и его камеру.
    /// </summary>
    public sealed class LeaderboardPreviewPanelView : MonoBehaviour
    {
        private LeaderboardTankPreview3D _preview3D;

        private Image _backdropImg;
        private Image _panelBg;
        private BeveledBorder _panelBorder;
        private RectTransform _panelRt;

        private TMP_Text _headerTitle;
        private TMP_Text _playerNameText;
        private TMP_Text _scoreText;
        private GameObject _titlePillObj;
        private Image _titlePillBg;
        private BeveledBorder _titlePillBorder;
        private TMP_Text _titlePillLabel;
        private Button _closeBtn;

        private Image _viewportBorderImg;
        private RawImage _previewRawImage;
        private GameObject _dragHintObj;
        private TMP_Text _dragHintLabel;
        private GameObject _legacyOverlayObj;
        private TMP_Text _legacyOverlayLabel;

        private ScrollRect _infoScrollRect;
        private RectTransform _infoContentRt;

        private struct PartRowRefs
        {
            public Image CardBg;
            public BeveledBorder CardBorder;
            public Image RarityStrip;
            public Image IconPlate;
            public Image IconImg;
            public TMP_Text SlotLabel;
            public TMP_Text ValueLabel;
            public TMP_Text RarityLabel;
        }

        private PartRowRefs _hullRow;
        private PartRowRefs _turretRow;
        private PartRowRefs _weaponRow;

        private Image _skinSwatchImg;
        private TMP_Text _skinSlotLabel;
        private TMP_Text _skinValueLabel;
        private TMP_Text _skinHexLabel;

        private Image _droneAvatarFrame;
        private Image _droneAvatarImg;
        private TMP_Text _droneSlotLabel;
        private TMP_Text _droneValueLabel;

        private LeaderboardEntryInfo _currentEntry;
        private bool _hasEntry;
        private GameCatalogDatabase _catalog;
        private SkinLoadoutService _skins;
        private bool _isBuilt;
        private int _baseSiblingIndex = -1;

        public void SetBaseSiblingIndex(int index)
        {
            _baseSiblingIndex = index;
        }

        public bool IsShowing => gameObject.activeSelf;
        public bool IsInspectingCurrentPlayer => _hasEntry && _currentEntry.IsCurrentPlayer;
        public string InspectedUniqueId => _hasEntry ? _currentEntry.UniqueId : string.Empty;
        public int InspectedRank => _hasEntry ? _currentEntry.Rank : -1;

        public void Build(Transform parent)
        {
            if (_isBuilt) return;
            _isBuilt = true;

            if (transform.parent != parent) transform.SetParent(parent, false);
            var rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            UIThemeConfig.StretchFull(rootRt);

            _backdropImg = gameObject.GetComponent<Image>();
            if (_backdropImg == null) _backdropImg = gameObject.AddComponent<Image>();
            _backdropImg.color = new Color(0.02f, 0.03f, 0.06f, 0.72f);
            _backdropImg.raycastTarget = true;

            var backdropBtn = gameObject.GetComponent<Button>();
            if (backdropBtn == null) backdropBtn = gameObject.AddComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(Hide);

            // Создаём контроллер изолированного 3D-стенда на отдельном дочернем объекте (активность стенда управляется отдельно!)
            var rigGo = new GameObject("LeaderboardTankPreview3D_Host");
            rigGo.transform.SetParent(parent, false);
            _preview3D = rigGo.AddComponent<LeaderboardTankPreview3D>();
            _preview3D.SetPreviewActive(false);

            _panelBg = UIThemeConfig.CreatePanel(transform, "LbPreviewCard", UIThemeConfig.SurfaceDark, UIThemeConfig.TacticalCyan, true);
            _panelBorder = _panelBg.GetComponent<BeveledBorder>();
            _panelRt = _panelBg.rectTransform;

            // Шапка панели
            _headerTitle = UIThemeConfig.CreateText(_panelRt, "HeaderTitle", LocalizationService.T("lb_build_title"), UITypography.Caption, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _headerTitle.textWrappingMode = TextWrappingModes.NoWrap;
            _headerTitle.rectTransform.anchorMin = new Vector2(0.04f, 1f);
            _headerTitle.rectTransform.anchorMax = new Vector2(0.65f, 1f);
            _headerTitle.rectTransform.pivot = new Vector2(0f, 1f);
            _headerTitle.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            _headerTitle.rectTransform.sizeDelta = new Vector2(0f, 22f);

            var closeTuple = UIThemeConfig.CreateButton(_panelRt, "ClosePreviewBtn", "X", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderSubtle);
            _closeBtn = closeTuple.button;
            var clRt = _closeBtn.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 1f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-12f, -12f);
            clRt.sizeDelta = new Vector2(38f, 36f);
            _closeBtn.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                Hide();
            });

            _playerNameText = UIThemeConfig.CreateText(_panelRt, "PlayerName", string.Empty, UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _playerNameText.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_playerNameText, UITypography.Subtitle, UITypography.Body);
            _playerNameText.rectTransform.anchorMin = new Vector2(0.04f, 1f);
            _playerNameText.rectTransform.anchorMax = new Vector2(0.68f, 1f);
            _playerNameText.rectTransform.pivot = new Vector2(0f, 1f);
            _playerNameText.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            _playerNameText.rectTransform.sizeDelta = new Vector2(0f, 32f);

            _scoreText = UIThemeConfig.CreateDigitsText(_panelRt, "PlayerScore", "0", UITypography.Subtitle, UIThemeConfig.ScrapGold, TextAlignmentOptions.Right);
            _scoreText.rectTransform.anchorMin = new Vector2(0.66f, 1f);
            _scoreText.rectTransform.anchorMax = new Vector2(0.96f, 1f);
            _scoreText.rectTransform.pivot = new Vector2(1f, 1f);
            _scoreText.rectTransform.anchoredPosition = new Vector2(-46f, -34f);
            _scoreText.rectTransform.sizeDelta = new Vector2(0f, 30f);

            // Пилюля звания под ником
            var titlePill = UIThemeConfig.CreatePanel(_panelRt, "PreviewTitlePill", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            _titlePillObj = titlePill.gameObject;
            _titlePillBg = titlePill;
            _titlePillBorder = titlePill.GetComponent<BeveledBorder>();
            var tpRt = titlePill.rectTransform;
            tpRt.anchorMin = new Vector2(0.04f, 1f);
            tpRt.anchorMax = new Vector2(0.62f, 1f);
            tpRt.pivot = new Vector2(0f, 1f);
            tpRt.anchoredPosition = new Vector2(0f, -68f);
            tpRt.sizeDelta = new Vector2(0f, 28f);

            _titlePillLabel = UIThemeConfig.CreateText(tpRt, "Label", string.Empty, UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _titlePillLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_titlePillLabel.rectTransform, 6f, 1f, 6f, 1f);
            _titlePillObj.SetActive(false);

            // 3D Viewport (RawImage + IDragHandler + Legacy Overlay)
            _viewportBorderImg = UIThemeConfig.CreatePanel(_panelRt, "ViewportFrame", new Color(0.055f, 0.082f, 0.130f, 1f), UIThemeConfig.BorderSubtle, true);
            var vfRt = _viewportBorderImg.rectTransform;
            vfRt.anchorMin = new Vector2(0.04f, 0.44f);
            vfRt.anchorMax = new Vector2(0.96f, 1f);
            vfRt.offsetMin = Vector2.zero;
            vfRt.offsetMax = new Vector2(0f, -102f);

            var rawGo = new GameObject("PreviewRawImage", typeof(RectTransform), typeof(RawImage), typeof(LeaderboardPreviewDragSurface));
            rawGo.transform.SetParent(vfRt, false);
            _previewRawImage = rawGo.GetComponent<RawImage>();
            _previewRawImage.raycastTarget = true;
            _previewRawImage.color = Color.white;
            UIThemeConfig.StretchFull(_previewRawImage.rectTransform, 3f, 3f, 3f, 3f);

            var dragSurface = rawGo.GetComponent<LeaderboardPreviewDragSurface>();
            dragSurface.OnDragDeltaX = deltaX => _preview3D?.RotateByDragDelta(deltaX);

            // Подсказка вращения
            var hintBg = UIThemeConfig.CreatePanel(vfRt, "DragHintPill", new Color(0.055f, 0.082f, 0.130f, 0.72f), null, false, true);
            _dragHintObj = hintBg.gameObject;
            var hRt = hintBg.rectTransform;
            hRt.anchorMin = new Vector2(0.5f, 0f);
            hRt.anchorMax = new Vector2(0.5f, 0f);
            hRt.pivot = new Vector2(0.5f, 0f);
            hRt.anchoredPosition = new Vector2(0f, 8f);
            hRt.sizeDelta = new Vector2(264f, 28f);
            _dragHintLabel = UIThemeConfig.CreateText(hRt, "Label", LocalizationService.T("lb_drag_hint"), UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, false);
            _dragHintLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_dragHintLabel.rectTransform, 6f, 2f, 6f, 2f);

            // Заглушка для старой записи v1 без сборки
            var legGo = UIThemeConfig.CreatePanel(vfRt, "LegacyBuildOverlay", new Color(0.055f, 0.082f, 0.130f, 0.96f), UIThemeConfig.BorderSubtle, false);
            _legacyOverlayObj = legGo.gameObject;
            UIThemeConfig.StretchFull(legGo.rectTransform, 4f, 4f, 4f, 4f);
            _legacyOverlayLabel = UIThemeConfig.CreateText(legGo.transform, "LegacyText", LocalizationService.T("lb_legacy_build"), UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_legacyOverlayLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_legacyOverlayLabel.rectTransform, 20f, 16f, 20f, 16f);
            _legacyOverlayObj.SetActive(false);

            // Компактная прокручиваемая карточка характеристик сборки (безопасна на мобильных экранах)
            var infoScrollGo = new GameObject("BuildInfoScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            infoScrollGo.transform.SetParent(_panelRt, false);
            var isImg = infoScrollGo.GetComponent<Image>();
            isImg.color = new Color(0.05f, 0.08f, 0.13f, 0.42f);
            isImg.raycastTarget = true;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                isImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                isImg.type = Image.Type.Sliced;
            }
            var isRt = infoScrollGo.GetComponent<RectTransform>();
            isRt.anchorMin = new Vector2(0.04f, 0.025f);
            isRt.anchorMax = new Vector2(0.96f, 0.425f);
            isRt.offsetMin = Vector2.zero;
            isRt.offsetMax = Vector2.zero;

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            vpGo.transform.SetParent(infoScrollGo.transform, false);
            var vpImg = vpGo.GetComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.001f);
            vpImg.raycastTarget = true;
            var vpRt = vpGo.GetComponent<RectTransform>();
            UIThemeConfig.StretchFull(vpRt, 0f, 0f, 10f, 0f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpGo.transform, false);
            _infoContentRt = contentGo.GetComponent<RectTransform>();
            _infoContentRt.anchorMin = new Vector2(0f, 1f);
            _infoContentRt.anchorMax = new Vector2(1f, 1f);
            _infoContentRt.pivot = new Vector2(0.5f, 1f);
            _infoContentRt.offsetMin = Vector2.zero;
            _infoContentRt.offsetMax = Vector2.zero;

            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 6f;
            vl.padding = new RectOffset(6, 6, 6, 6);
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _infoScrollRect = infoScrollGo.GetComponent<ScrollRect>();
            _infoScrollRect.viewport = vpRt;
            _infoScrollRect.content = _infoContentRt;
            UIThemeConfig.ConfigureScrollRect(_infoScrollRect, ScrollRect.MovementType.Clamped);
            UIThemeConfig.AttachVerticalScrollbar(_infoScrollRect, infoScrollGo.transform, 6f, 3f, 4f, 4f, autoHide: true);

            _hullRow = CreatePartRow(_infoContentRt, "HullRow");
            _turretRow = CreatePartRow(_infoContentRt, "TurretRow");
            _weaponRow = CreatePartRow(_infoContentRt, "WeaponRow");
            CreateSkinRow(_infoContentRt);
            CreateDroneRow(_infoContentRt);

            ApplyResponsiveLayout(Screen.width < Screen.height, false);
            gameObject.SetActive(false);
        }

        private static PartRowRefs CreatePartRow(Transform parent, string name)
        {
            var card = UIThemeConfig.CreatePanel(parent, name, UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false, true);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 60f;
            le.minHeight = 60f;

            var strip = UIThemeConfig.CreateRarityStrip(card.transform, UIThemeConfig.BorderSubtle, 5f, 3f);

            var iconPlate = UIThemeConfig.CreatePanel(card.transform, "IconPlate", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            var ipRt = iconPlate.rectTransform;
            ipRt.anchorMin = new Vector2(0f, 0f);
            ipRt.anchorMax = new Vector2(0f, 1f);
            ipRt.pivot = new Vector2(0f, 0.5f);
            ipRt.offsetMin = new Vector2(11f, 2f);
            ipRt.offsetMax = new Vector2(67f, -2f);

            var iconImg = UIThemeConfig.CreateIconImage(ipRt, "PartIcon", null, Color.white, new Vector2(52f, 52f));
            iconImg.preserveAspect = true;
            UIThemeConfig.StretchFull(iconImg.rectTransform, 2f, 2f, 2f, 2f);

            var slot = UIThemeConfig.CreateText(card.transform, "Slot", string.Empty, UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, false);
            slot.textWrappingMode = TextWrappingModes.NoWrap;
            slot.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            slot.rectTransform.anchorMax = new Vector2(0.70f, 1f);
            slot.rectTransform.offsetMin = new Vector2(76f, 0f);
            slot.rectTransform.offsetMax = new Vector2(-4f, -3f);

            var val = UIThemeConfig.CreateText(card.transform, "Value", string.Empty, UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            val.textWrappingMode = TextWrappingModes.NoWrap;
            val.rectTransform.anchorMin = new Vector2(0f, 0f);
            val.rectTransform.anchorMax = new Vector2(0.70f, 0.56f);
            val.rectTransform.offsetMin = new Vector2(76f, 3f);
            val.rectTransform.offsetMax = new Vector2(-4f, 0f);

            var rowSizer = card.gameObject.AddComponent<LeaderboardPartRowSizer>();
            rowSizer.IconPlate = ipRt;
            rowSizer.SlotLabel = slot.rectTransform;
            rowSizer.ValueLabel = val.rectTransform;
            rowSizer.Sync(force: true);

            var rar = UIThemeConfig.CreateText(card.transform, "Rarity", string.Empty, UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Right, true, FontStyles.Bold);
            rar.textWrappingMode = TextWrappingModes.NoWrap;
            rar.rectTransform.anchorMin = new Vector2(0.70f, 0f);
            rar.rectTransform.anchorMax = new Vector2(1f, 1f);
            rar.rectTransform.offsetMin = Vector2.zero;
            rar.rectTransform.offsetMax = new Vector2(-10f, 0f);

            return new PartRowRefs
            {
                CardBg = card,
                CardBorder = card.GetComponent<BeveledBorder>(),
                RarityStrip = strip,
                IconPlate = iconPlate,
                IconImg = iconImg,
                SlotLabel = slot,
                ValueLabel = val,
                RarityLabel = rar
            };
        }

        private void CreateSkinRow(Transform parent)
        {
            var card = UIThemeConfig.CreatePanel(parent, "SkinRow", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false, true);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 66f;
            le.minHeight = 66f;

            _skinSwatchImg = UIThemeConfig.CreatePanel(card.transform, "SkinSwatch", Color.white, UIThemeConfig.BorderSubtle, false, true);
            var swRt = _skinSwatchImg.rectTransform;
            swRt.anchorMin = new Vector2(0f, 0f);
            swRt.anchorMax = new Vector2(0f, 1f);
            swRt.pivot = new Vector2(0f, 0.5f);
            swRt.offsetMin = new Vector2(11f, 2f);
            swRt.offsetMax = new Vector2(67f, -2f);

            _skinSlotLabel = UIThemeConfig.CreateText(card.transform, "Slot", string.Empty, UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, false);
            _skinSlotLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _skinSlotLabel.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            _skinSlotLabel.rectTransform.anchorMax = new Vector2(0.76f, 1f);
            _skinSlotLabel.rectTransform.offsetMin = new Vector2(76f, 0f);
            _skinSlotLabel.rectTransform.offsetMax = new Vector2(-4f, -3f);

            _skinValueLabel = UIThemeConfig.CreateText(card.transform, "Value", string.Empty, UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _skinValueLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_skinValueLabel, UITypography.Body, UITypography.Caption);
            _skinValueLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _skinValueLabel.rectTransform.anchorMax = new Vector2(0.76f, 0.56f);
            _skinValueLabel.rectTransform.offsetMin = new Vector2(76f, 3f);
            _skinValueLabel.rectTransform.offsetMax = new Vector2(-4f, 0f);

            _skinHexLabel = UIThemeConfig.CreateDigitsText(card.transform, "Hex", string.Empty, UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Right);
            _skinHexLabel.rectTransform.anchorMin = new Vector2(0.76f, 0f);
            _skinHexLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _skinHexLabel.rectTransform.offsetMin = Vector2.zero;
            _skinHexLabel.rectTransform.offsetMax = new Vector2(-10f, 0f);

            var skinRowSizer = card.gameObject.AddComponent<LeaderboardPartRowSizer>();
            skinRowSizer.IconPlate = swRt;
            skinRowSizer.SlotLabel = _skinSlotLabel.rectTransform;
            skinRowSizer.ValueLabel = _skinValueLabel.rectTransform;
            skinRowSizer.Sync(force: true);
        }

        private void CreateDroneRow(Transform parent)
        {
            var card = UIThemeConfig.CreatePanel(parent, "DroneRow", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false, true);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 120f;
            le.minHeight = 120f;

            _droneAvatarFrame = UIThemeConfig.CreatePanel(card.transform, "DroneAvatarFrame", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
            var afRt = _droneAvatarFrame.rectTransform;
            afRt.anchorMin = new Vector2(0f, 0.5f);
            afRt.anchorMax = new Vector2(0f, 0.5f);
            afRt.pivot = new Vector2(0f, 0.5f);
            afRt.anchoredPosition = new Vector2(10f, 0f);
            afRt.sizeDelta = new Vector2(104f, 104f);

            _droneAvatarImg = UIThemeConfig.CreateIconImage(afRt, "DronePortrait", null, Color.white, new Vector2(96f, 96f));
            UIThemeConfig.StretchFull(_droneAvatarImg.rectTransform, 4f, 4f, 4f, 4f);

            _droneSlotLabel = UIThemeConfig.CreateText(card.transform, "Slot", string.Empty, UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, false);
            _droneSlotLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _droneSlotLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _droneSlotLabel.rectTransform.anchorMax = new Vector2(0.42f, 1f);
            _droneSlotLabel.rectTransform.offsetMin = new Vector2(124f, 2f);
            _droneSlotLabel.rectTransform.offsetMax = new Vector2(-4f, -2f);

            _droneValueLabel = UIThemeConfig.CreateText(card.transform, "Value", string.Empty, UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _droneValueLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_droneValueLabel, UITypography.Body, UITypography.Caption);
            _droneValueLabel.rectTransform.anchorMin = new Vector2(0.42f, 0f);
            _droneValueLabel.rectTransform.anchorMax = new Vector2(0.98f, 1f);
            _droneValueLabel.rectTransform.offsetMin = new Vector2(2f, 2f);
            _droneValueLabel.rectTransform.offsetMax = new Vector2(-10f, -2f);
        }

        public void ShowEntry(
            in LeaderboardEntryInfo entry,
            GameCatalogDatabase catalog,
            SkinLoadoutService skins,
            bool isPortrait,
            bool isMobile)
        {
            if (!_isBuilt) return;

            _currentEntry = entry;
            _hasEntry = true;
            _catalog = catalog;
            _skins = skins;

            gameObject.SetActive(true);
            bool useOverlayMode = isPortrait || (isMobile && Screen.width < 1100);
            if (useOverlayMode)
            {
                transform.SetAsLastSibling();
            }
            ApplyResponsiveLayout(isPortrait, isMobile);

            if (_preview3D != null)
            {
                _preview3D.SetPreviewActive(true);
                _previewRawImage.texture = _preview3D.PreviewTexture;
                bool hasModel = _preview3D.ShowBuild(in entry.Build, catalog, resetRotation: true);
                _previewRawImage.gameObject.SetActive(hasModel);
                _dragHintObj.SetActive(hasModel);
                _legacyOverlayObj.SetActive(!hasModel);
            }

            RefreshEntryDetails();
        }

        public void UpdateCurrentEntryFrame(string frameId)
        {
            if (!_hasEntry) return;
            _currentEntry.FrameId = frameId;
            ApplyFrameAccentVisual(frameId);
        }

        public void UpdateCurrentEntryTitle(string titleId)
        {
            if (!_hasEntry) return;
            _currentEntry.TitleId = titleId;
            ApplyTitlePillVisual(titleId);
        }

        public void Hide()
        {
            if (_preview3D != null)
            {
                _preview3D.SetPreviewActive(false);
            }
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        public void ApplyResponsiveLayout(bool isPortrait, bool isMobile)
        {
            if (!_isBuilt || _panelRt == null) return;

            bool useOverlayMode = isPortrait || (isMobile && Screen.width < 1100);
            if (_backdropImg != null)
            {
                _backdropImg.enabled = useOverlayMode;
                _backdropImg.raycastTarget = useOverlayMode;
            }
            var backdropBtn = gameObject.GetComponent<Button>();
            if (backdropBtn != null) backdropBtn.interactable = useOverlayMode;

            if (useOverlayMode)
            {
                transform.SetAsLastSibling();
                if (isPortrait)
                {
                    _panelRt.anchorMin = new Vector2(0.04f, 0.04f);
                    _panelRt.anchorMax = new Vector2(0.96f, 0.89f);
                }
                else
                {
                    _panelRt.anchorMin = new Vector2(0.18f, 0.04f);
                    _panelRt.anchorMax = new Vector2(0.96f, 0.88f);
                }
                _panelRt.offsetMin = Vector2.zero;
                _panelRt.offsetMax = Vector2.zero;
                if (_closeBtn != null) _closeBtn.gameObject.SetActive(true);
            }
            else
            {
                if (_baseSiblingIndex >= 0 && transform.parent != null)
                {
                    int clamped = Mathf.Clamp(_baseSiblingIndex, 0, transform.parent.childCount - 1);
                    if (transform.GetSiblingIndex() != clamped) transform.SetSiblingIndex(clamped);
                }
                // Зеркально HangarDockPanel справа — не перекрывает список строк и остаётся в зоне <= 2:1
                _panelRt.anchorMin = new Vector2(0.515f, 0.03f);
                _panelRt.anchorMax = new Vector2(0.982f, 0.87f);
                _panelRt.offsetMin = Vector2.zero;
                _panelRt.offsetMax = Vector2.zero;
                if (_closeBtn != null) _closeBtn.gameObject.SetActive(true);
            }
        }

        public void RefreshLocalization()
        {
            if (!_isBuilt) return;
            UIThemeConfig.SetDualText(_headerTitle, LocalizationService.T("lb_build_title"));
            UIThemeConfig.SetDualText(_dragHintLabel, LocalizationService.T("lb_drag_hint"));
            UIThemeConfig.SetDualText(_legacyOverlayLabel, LocalizationService.T("lb_legacy_build"));
            if (_hasEntry) RefreshEntryDetails();
        }

        private void RefreshEntryDetails()
        {
            UIThemeConfig.SetDualText(_headerTitle, LocalizationService.T("lb_build_title"));
            UIThemeConfig.SetDualText(_dragHintLabel, LocalizationService.T("lb_drag_hint"));
            UIThemeConfig.SetDualText(_legacyOverlayLabel, LocalizationService.T("lb_legacy_build"));

            string rankAndName = $"#{_currentEntry.Rank}  {_currentEntry.PlayerName}";
            UIThemeConfig.SetDualText(_playerNameText, rankAndName);
            _playerNameText.color = _currentEntry.IsCurrentPlayer ? UIThemeConfig.TacticalCyan : UIThemeConfig.TextPrimary;
            if (_scoreText != null) _scoreText.text = _currentEntry.Score.ToString();

            ApplyTitlePillVisual(_currentEntry.TitleId);
            ApplyFrameAccentVisual(_currentEntry.FrameId);

            bool hasBuild = _currentEntry.Build.HasBuild && _catalog != null;
            if (_infoScrollRect != null) _infoScrollRect.gameObject.SetActive(hasBuild);
            if (!hasBuild) return;

            LeaderboardBuildData b = _currentEntry.Build;

            // Корпус
            TankHullData hull = !string.IsNullOrEmpty(b.HullId) ? _catalog.FindHullByIdOrArchetype(b.HullId) : null;
            Rarity hullRarity = (Rarity)Mathf.Clamp(b.HullRarity, 0, (int)Rarity.Mythic);
            ApplyPartRow(_hullRow, LocalizationService.T("lb_slot_hull"), hull, hull != null ? hull.title.Get() : LocalizationService.T("lb_unknown_part"), hullRarity);

            // Башня
            TankTurretData turret = !string.IsNullOrEmpty(b.TurretId) ? _catalog.FindTurretByIdOrArchetype(b.TurretId) : null;
            Rarity turretRarity = (Rarity)Mathf.Clamp(b.TurretRarity, 0, (int)Rarity.Mythic);
            ApplyPartRow(_turretRow, LocalizationService.T("lb_slot_turret"), turret, turret != null ? turret.title.Get() : LocalizationService.T("lb_unknown_part"), turretRarity);

            // Оружие
            TankWeaponData weapon = !string.IsNullOrEmpty(b.WeaponId) ? _catalog.FindWeaponByIdOrArchetype(b.WeaponId) : null;
            Rarity weaponRarity = (Rarity)Mathf.Clamp(b.WeaponRarity, 0, (int)Rarity.Mythic);
            ApplyPartRow(_weaponRow, LocalizationService.T("lb_slot_weapon"), weapon, weapon != null ? weapon.title.Get() : LocalizationService.T("lb_unknown_part"), weaponRarity);

            // Скин
            TankSkinData skin = !string.IsNullOrEmpty(b.SkinId) ? _catalog.FindSkinExact(b.SkinId) : null;
            UIThemeConfig.SetDualText(_skinSlotLabel, LocalizationService.T("lb_slot_skin"));
            string skinTitle = skin != null ? skin.title.Get() : LocalizationService.T("lb_default_skin");
            UIThemeConfig.SetDualText(_skinValueLabel, skinTitle);

            Color swatchCol = Color.white;
            string hexText = string.Empty;
            if (skin != null && skin.isCustomColor && LeaderboardExtraDataHelper.TryParseHexColor(b.CustomColorHex, out Color parsedCustom))
            {
                swatchCol = parsedCustom;
                hexText = "#" + b.CustomColorHex;
            }
            else if (skin != null)
            {
                swatchCol = skin.GetEffectiveBaseTint(Color.white, false);
            }
            if (_skinSwatchImg != null) _skinSwatchImg.color = swatchCol;
            if (_skinHexLabel != null) _skinHexLabel.text = hexText;

            // Дрон
            UIThemeConfig.SetDualText(_droneSlotLabel, LocalizationService.T("lb_slot_drone"));
            DroneData drone = !string.IsNullOrEmpty(b.DroneId) ? _catalog.FindDroneById(b.DroneId) : null;
            if (drone != null)
            {
                UIThemeConfig.SetDualText(_droneValueLabel, drone.displayName.Get());
                _droneValueLabel.color = drone.accentColor.a > 0.01f ? drone.accentColor : UIThemeConfig.TextPrimary;
                Sprite portrait = DronesModalView.LoadCachedSprite(drone.portraitResourcePath);
                if (_droneAvatarImg != null)
                {
                    _droneAvatarImg.gameObject.SetActive(portrait != null);
                    _droneAvatarImg.sprite = portrait;
                }
                var afBorder = _droneAvatarFrame != null ? _droneAvatarFrame.GetComponent<BeveledBorder>() : null;
                if (afBorder != null) afBorder.effectColor = drone.accentColor.a > 0.01f ? drone.accentColor : UIThemeConfig.BorderSubtle;
            }
            else
            {
                UIThemeConfig.SetDualText(_droneValueLabel, LocalizationService.T("lb_no_drone"));
                _droneValueLabel.color = UIThemeConfig.TextSecondary;
                if (_droneAvatarImg != null) _droneAvatarImg.gameObject.SetActive(false);
                var afBorder = _droneAvatarFrame != null ? _droneAvatarFrame.GetComponent<BeveledBorder>() : null;
                if (afBorder != null) afBorder.effectColor = UIThemeConfig.BorderSubtle;
            }

            if (_infoContentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_infoContentRt);
            if (_infoScrollRect != null)
            {
                _infoScrollRect.StopMovement();
                _infoScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private static void ApplyPartRow(PartRowRefs row, string slotName, TankPartData part, string partName, Rarity rarity)
        {
            Color rarColor = RarityStyles.GetUiColor(rarity);
            if (row.RarityStrip != null) row.RarityStrip.color = rarColor;
            if (row.CardBorder != null) row.CardBorder.effectColor = new Color(rarColor.r, rarColor.g, rarColor.b, 0.55f);
            if (row.CardBg != null) row.CardBg.color = Color.Lerp(UIThemeConfig.SurfaceCard, rarColor, 0.08f);
            if (row.IconPlate != null)
            {
                row.IconPlate.color = new Color(rarColor.r * 0.22f, rarColor.g * 0.22f, rarColor.b * 0.22f, 0.96f);
                var border = row.IconPlate.GetComponent<BeveledBorder>();
                if (border != null) border.effectColor = rarColor;
            }
            if (row.IconImg != null)
            {
                Sprite sp = PartIconProvider.GetIcon(part);
                row.IconImg.sprite = sp;
                row.IconImg.gameObject.SetActive(sp != null);
            }
            UIThemeConfig.SetDualText(row.SlotLabel, slotName);
            UIThemeConfig.SetDualText(row.ValueLabel, partName);
            UIThemeConfig.SetDualText(row.RarityLabel, LocalizationService.T("rarity_" + rarity));
            if (row.RarityLabel != null) row.RarityLabel.color = rarColor;
        }

        private void ApplyTitlePillVisual(string titleId)
        {
            if (_titlePillObj == null) return;
            TitleDefinition resolved = default;
            bool hasTitle = !string.IsNullOrEmpty(titleId) && AchievementCatalog.TryGetTitle(titleId, out resolved);
            _titlePillObj.SetActive(hasTitle);
            if (!hasTitle) return;

            Color accent = resolved.AccentColor;
            if (_titlePillBg != null) _titlePillBg.color = new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 0.94f);
            if (_titlePillBorder != null) _titlePillBorder.effectColor = accent;
            if (_titlePillLabel != null)
            {
                _titlePillLabel.color = accent;
                UIThemeConfig.SetDualText(_titlePillLabel, LocalizationService.T(resolved.NameKey));
            }
        }

        private void ApplyFrameAccentVisual(string frameId)
        {
            Color accent = UIThemeConfig.TacticalCyan;
            if (!string.IsNullOrEmpty(frameId))
            {
                TankSkinData frameSkin = _skins != null ? _skins.ResolveLeaderboardFrameSkin(frameId) : null;
                if (frameSkin != null)
                {
                    accent = SkinLoadoutService.GetFrameAccentColor(frameSkin);
                }
                else if (CommanderPassService.IsPassFrameId(frameId))
                {
                    accent = CommanderPassService.FrameAccentColor;
                }
            }

            if (_panelBorder != null) _panelBorder.effectColor = accent;
            if (_panelBg != null) _panelBg.color = Color.Lerp(UIThemeConfig.SurfaceDark, accent, 0.06f);
            var vpBorder = _viewportBorderImg != null ? _viewportBorderImg.GetComponent<BeveledBorder>() : null;
            if (vpBorder != null) vpBorder.effectColor = new Color(accent.r, accent.g, accent.b, 0.65f);
        }

        private void LateUpdate()
        {
            if (!_isBuilt || _preview3D == null || _previewRawImage == null || !_preview3D.IsPreviewActive) return;
            Rect r = _previewRawImage.rectTransform.rect;
            if (r.height > 1f && r.width > 1f)
            {
                _preview3D.SetViewportAspect(r.width / r.height);
            }
        }

        private void OnDisable()
        {
            if (_preview3D != null) _preview3D.SetPreviewActive(false);
        }

        private void OnDestroy()
        {
            if (_preview3D != null)
            {
                _preview3D.SetPreviewActive(false);
                Destroy(_preview3D.gameObject);
                _preview3D = null;
            }
        }
    }
}
