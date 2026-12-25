using System.Collections.Generic;
using Game.Core;
using Game.Meta;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Hangar
{
    /// <summary>
    /// Компактный оверлей выбора звания для лидерборда внутри окна достижений.
    /// Показывает «Без звания» и все открытые игроком звания (секретные и мастер-звание со спец-цветами).
    /// Смена звания мгновенно сохраняется в YG2.saves без сетевых запросов getEntries().
    /// </summary>
    public sealed class TitlePickerOverlayView : MonoBehaviour
    {
        private static readonly Color EquippedBg = new Color(0.06f, 0.28f, 0.22f, 0.96f);
        private static readonly Color NormalBg = new Color(0.118f, 0.157f, 0.212f, 0.96f);

        private RectTransform _panelRt;
        private ScrollRect _scrollRect;
        private RectTransform _contentRt;
        private TMP_Text _titleLabel;
        private TMP_Text _countLabel;
        private TMP_Text _closeLabel;
        private readonly List<GameObject> _rows = new List<GameObject>(20);
        private bool _isBuilt;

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
            backdrop.color = new Color(0.02f, 0.03f, 0.06f, 0.72f);
            backdrop.raycastTarget = true;

            var panel = UIThemeConfig.CreatePanel(transform, "PickerPanel", UIThemeConfig.SurfaceDark, UIThemeConfig.ScrapGold, true);
            _panelRt = panel.rectTransform;
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(620f, 520f);

            _titleLabel = UIThemeConfig.CreateText(_panelRt, "Title", "", UITypography.Title, UIThemeConfig.ScrapGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_titleLabel, UITypography.Title, UITypography.Body);
            _titleLabel.rectTransform.anchorMin = new Vector2(0.04f, 1f);
            _titleLabel.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            _titleLabel.rectTransform.pivot = new Vector2(0f, 1f);
            _titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            _titleLabel.rectTransform.sizeDelta = new Vector2(0f, 40f);

            _countLabel = UIThemeConfig.CreateText(_panelRt, "Count", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Right, true, FontStyles.Bold);
            _countLabel.rectTransform.anchorMin = new Vector2(0.58f, 1f);
            _countLabel.rectTransform.anchorMax = new Vector2(0.89f, 1f);
            _countLabel.rectTransform.pivot = new Vector2(1f, 1f);
            _countLabel.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            _countLabel.rectTransform.sizeDelta = new Vector2(0f, 30f);

            var xBtn = UIThemeConfig.CreateButton(_panelRt, "CloseXBtn", "X", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderSubtle);
            var xRt = xBtn.button.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 1f);
            xRt.anchorMax = new Vector2(1f, 1f);
            xRt.pivot = new Vector2(1f, 1f);
            xRt.anchoredPosition = new Vector2(-14f, -14f);
            xRt.sizeDelta = new Vector2(40f, 38f);
            xBtn.button.onClick.AddListener(Hide);

            var scrollGo = new GameObject("TitlesScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_panelRt, false);
            var sImg = scrollGo.GetComponent<Image>();
            sImg.color = new Color(0.05f, 0.08f, 0.13f, 0.55f);
            sImg.raycastTarget = true;
            if (UIThemeConfig.Assets.RoundedPanelSprite != null)
            {
                sImg.sprite = UIThemeConfig.Assets.RoundedPanelSprite;
                sImg.type = Image.Type.Sliced;
            }
            var sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.04f, 0f);
            sRt.anchorMax = new Vector2(0.96f, 1f);
            sRt.offsetMin = new Vector2(0f, 76f);
            sRt.offsetMax = new Vector2(0f, -62f);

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

            var closeBtn = UIThemeConfig.CreateButton(_panelRt, "CloseBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderSubtle);
            var clRt = closeBtn.button.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.5f, 0f);
            clRt.anchorMax = new Vector2(0.5f, 0f);
            clRt.pivot = new Vector2(0.5f, 0f);
            clRt.anchoredPosition = new Vector2(0f, 14f);
            clRt.sizeDelta = new Vector2(220f, 48f);
            _closeLabel = closeBtn.label;
            closeBtn.button.onClick.AddListener(Hide);

            ApplyResponsiveLayout(Screen.width < Screen.height);
            gameObject.SetActive(false);
        }

        public void Show()
        {
            if (!_isBuilt) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ApplyResponsiveLayout(Screen.width < Screen.height);
            Refresh();
            if (_scrollRect != null)
            {
                _scrollRect.StopMovement();
                _scrollRect.verticalNormalizedPosition = 1f;
            }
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
                _panelRt.anchorMin = new Vector2(0.05f, 0.10f);
                _panelRt.anchorMax = new Vector2(0.95f, 0.90f);
                _panelRt.offsetMin = Vector2.zero;
                _panelRt.offsetMax = Vector2.zero;
                _panelRt.sizeDelta = Vector2.zero;
            }
            else
            {
                _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
                _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
                _panelRt.sizeDelta = new Vector2(620f, 520f);
                _panelRt.anchoredPosition = Vector2.zero;
            }
        }

        public void Refresh()
        {
            if (!_isBuilt) return;
            ClearRows();

            var ach = RunSessionController.Instance?.Achievements;
            if (ach == null) return;

            UIThemeConfig.SetDualText(_titleLabel, LocalizationService.T("ach_title_picker_title"));
            UIThemeConfig.SetDualText(_countLabel, LocalizationService.Format("ach_title_picker_count", ach.UnlockedTitleCount, AchievementCatalog.TitleCount));
            UIThemeConfig.SetDualText(_closeLabel, LocalizationService.T("close_btn"));

            string equipped = ach.EquippedTitleId;
            CreateTitleRow(string.Empty, LocalizationService.T("ach_no_title"), UIThemeConfig.TextSecondary, string.IsNullOrEmpty(equipped));

            // Все открытые звания (мастер-звание идёт первым в каталоге)
            for (int i = 0; i < AchievementCatalog.TitleCount; i++)
            {
                ref readonly TitleDefinition def = ref AchievementCatalog.GetTitleByIndex(i);
                if (!ach.IsTitleUnlocked(def.Id)) continue;
                bool active = string.Equals(equipped, def.Id, System.StringComparison.Ordinal);
                CreateTitleRow(def.Id, LocalizationService.T(def.NameKey), def.AccentColor, active);
            }

            if (_contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_contentRt);
        }

        private void CreateTitleRow(string titleId, string displayText, Color accent, bool isEquipped)
        {
            Color border = isEquipped ? UIThemeConfig.HpGreen : (string.IsNullOrEmpty(titleId) ? UIThemeConfig.BorderSubtle : accent);
            var row = UIThemeConfig.CreatePanel(_contentRt, "TitleRow_" + (string.IsNullOrEmpty(titleId) ? "none" : titleId), isEquipped ? EquippedBg : NormalBg, border, true, true);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 64f;
            le.minHeight = 64f;
            _rows.Add(row.gameObject);

            if (!string.IsNullOrEmpty(titleId)) UIThemeConfig.CreateRarityStrip(row.transform, accent, 6f, 3f);

            var lbl = UIThemeConfig.CreateText(row.transform, "Name", displayText, UITypography.Body, accent, TextAlignmentOptions.MidlineLeft, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(lbl, UITypography.Body, UITypography.Caption);
            lbl.textWrappingMode = TextWrappingModes.Normal;
            lbl.maxVisibleLines = 2;
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.70f, 1f);
            lbl.rectTransform.offsetMin = new Vector2(18f, 4f);
            lbl.rectTransform.offsetMax = new Vector2(-6f, -4f);

            var status = UIThemeConfig.CreateText(row.transform, "State", isEquipped ? LocalizationService.T("selected_short") : LocalizationService.T("select_short"), UITypography.Caption, isEquipped ? UIThemeConfig.HpGreen : UIThemeConfig.TextSecondary, TextAlignmentOptions.Right, true, FontStyles.Bold);
            status.rectTransform.anchorMin = new Vector2(0.70f, 0f);
            status.rectTransform.anchorMax = new Vector2(1f, 1f);
            status.rectTransform.offsetMin = Vector2.zero;
            status.rectTransform.offsetMax = new Vector2(-16f, 0f);

            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = row;
            string capturedId = titleId;
            btn.onClick.AddListener(() => OnPickTitle(capturedId, displayText, accent));
        }

        private void OnPickTitle(string titleId, string displayText, Color accent)
        {
            var ach = RunSessionController.Instance?.Achievements;
            if (ach == null) return;
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            if (ach.EquipTitle(titleId))
            {
                string msg = string.IsNullOrEmpty(titleId)
                    ? LocalizationService.T("ach_title_cleared_toast")
                    : LocalizationService.Format("ach_title_equipped_toast", displayText);
                EventBus.Publish(new ToastEvent { Message = msg, AccentColor = string.IsNullOrEmpty(titleId) ? UIThemeConfig.TacticalCyan : accent });
                Hide();
            }
        }

        private void ClearRows()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i] == null) continue;
                _rows[i].SetActive(false);
                _rows[i].transform.SetParent(null, false);
                Destroy(_rows[i]);
            }
            _rows.Clear();
        }
    }
}
