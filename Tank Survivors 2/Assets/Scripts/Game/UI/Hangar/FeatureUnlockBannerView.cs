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
    /// Компактное процедурное уведомление «Новая возможность открыта!» в стиле ангара.
    /// Без Update-цикла и аллокаций в кадре.
    /// </summary>
    public sealed class FeatureUnlockBannerView : MonoBehaviour
    {
        private RectTransform _panelRt;
        private TMP_Text _headerLabel;
        private TMP_Text _queueStepLabel;
        private TMP_Text _featureNameLabel;
        private TMP_Text _featureDescLabel;
        private TMP_Text _okBtnLabel;
        private Button _okBtn;
        private Image _badgeIcon;

        private bool _isBuilt;
        private GameFeatureId _currentFeature;
        private int _queueIndex;
        private int _queueTotal;
        private Action _onClosed;

        public bool IsShowing => gameObject.activeSelf;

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
            backdrop.color = new Color(0.027f, 0.043f, 0.071f, 0.45f);
            backdrop.raycastTarget = true;

            var panel = UIThemeConfig.CreatePanel(transform, "Panel", UIThemeConfig.SurfaceDark, UIThemeConfig.ScrapGold, true);
            _panelRt = panel.rectTransform;
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(560f, 320f);

            // Верхняя золотая акцентная полоска
            var topStrip = new GameObject("TopAccentStrip", typeof(RectTransform), typeof(Image));
            topStrip.transform.SetParent(_panelRt, false);
            var stripImg = topStrip.GetComponent<Image>();
            stripImg.color = UIThemeConfig.ScrapGold;
            stripImg.raycastTarget = false;
            var stripRt = stripImg.rectTransform;
            stripRt.anchorMin = new Vector2(0f, 1f);
            stripRt.anchorMax = new Vector2(1f, 1f);
            stripRt.pivot = new Vector2(0.5f, 1f);
            stripRt.offsetMin = new Vector2(18f, -6f);
            stripRt.offsetMax = new Vector2(-18f, -2f);

            // Компактный индикатор очереди (показывается только при 2+ открытых фичах подряд, например после Миссии 1)
            _queueStepLabel = UIThemeConfig.CreateText(_panelRt, "QueueStep", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Right, true, FontStyles.Bold);
            _queueStepLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _queueStepLabel.rectTransform.anchorMin = new Vector2(1f, 1f);
            _queueStepLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _queueStepLabel.rectTransform.pivot = new Vector2(1f, 1f);
            _queueStepLabel.rectTransform.anchoredPosition = new Vector2(-18f, -16f);
            _queueStepLabel.rectTransform.sizeDelta = new Vector2(88f, 24f);
            _queueStepLabel.gameObject.SetActive(false);

            // Бейдж-иконка сверху
            var badgeBg = UIThemeConfig.CreatePanel(_panelRt, "BadgeCircle", UIThemeConfig.ScrapBadgeBg, UIThemeConfig.ScrapGold, false, true);
            var badgeBgRt = badgeBg.rectTransform;
            badgeBgRt.anchorMin = new Vector2(0.5f, 1f);
            badgeBgRt.anchorMax = new Vector2(0.5f, 1f);
            badgeBgRt.pivot = new Vector2(0.5f, 1f);
            badgeBgRt.anchoredPosition = new Vector2(0f, -22f);
            badgeBgRt.sizeDelta = new Vector2(64f, 64f);

            Sprite badgeSprite = UIThemeConfig.Assets.StarBadgeIcon != null
                ? UIThemeConfig.Assets.StarBadgeIcon
                : UIThemeConfig.Assets.CheckIcon;
            if (badgeSprite != null)
            {
                _badgeIcon = UIThemeConfig.CreateIconImage(badgeBg.transform, "Icon", badgeSprite, UIThemeConfig.ScrapGold, new Vector2(36f, 36f));
                _badgeIcon.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                _badgeIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                _badgeIcon.rectTransform.anchoredPosition = Vector2.zero;
            }

            _headerLabel = UIThemeConfig.CreateText(_panelRt, "Header", "", UITypography.Body, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_headerLabel, UITypography.Body, UITypography.Caption);
            _headerLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _headerLabel.rectTransform.anchorMin = new Vector2(0.06f, 1f);
            _headerLabel.rectTransform.anchorMax = new Vector2(0.94f, 1f);
            _headerLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _headerLabel.rectTransform.anchoredPosition = new Vector2(0f, -96f);
            _headerLabel.rectTransform.sizeDelta = new Vector2(0f, 34f);

            _featureNameLabel = UIThemeConfig.CreateText(_panelRt, "FeatureName", "", UITypography.Title, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_featureNameLabel, UITypography.Title, UITypography.Body);
            _featureNameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _featureNameLabel.rectTransform.anchorMin = new Vector2(0.06f, 1f);
            _featureNameLabel.rectTransform.anchorMax = new Vector2(0.94f, 1f);
            _featureNameLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _featureNameLabel.rectTransform.anchoredPosition = new Vector2(0f, -132f);
            _featureNameLabel.rectTransform.sizeDelta = new Vector2(0f, 44f);

            _featureDescLabel = UIThemeConfig.CreateText(_panelRt, "FeatureDesc", "", UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, false);
            UITypography.ApplyAutoSize(_featureDescLabel, UITypography.Body, UITypography.Caption);
            _featureDescLabel.rectTransform.anchorMin = new Vector2(0.08f, 1f);
            _featureDescLabel.rectTransform.anchorMax = new Vector2(0.92f, 1f);
            _featureDescLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _featureDescLabel.rectTransform.anchoredPosition = new Vector2(0f, -180f);
            _featureDescLabel.rectTransform.sizeDelta = new Vector2(0f, 54f);

            var ok = UIThemeConfig.CreateButton(_panelRt, "OkBtn", "", UIThemeConfig.HpGreen, Color.white, UITypography.Body);
            var okRt = ok.button.GetComponent<RectTransform>();
            okRt.anchorMin = new Vector2(0.5f, 0f);
            okRt.anchorMax = new Vector2(0.5f, 0f);
            okRt.pivot = new Vector2(0.5f, 0f);
            okRt.anchoredPosition = new Vector2(0f, 20f);
            okRt.sizeDelta = new Vector2(240f, 56f);
            _okBtn = ok.button;
            _okBtnLabel = ok.label;
            _okBtn.onClick.AddListener(Close);

            gameObject.SetActive(false);
            ApplyResponsiveLayout(Screen.width < Screen.height);
        }

        public void Show(GameFeatureId feature, Action onClosed = null)
        {
            Show(feature, onClosed, 0, 0);
        }

        public void Show(GameFeatureId feature, Action onClosed, int queueIndex, int queueTotal)
        {
            _currentFeature = feature;
            _onClosed = onClosed;
            _queueIndex = queueIndex;
            _queueTotal = queueTotal;
            RefreshLocalization();
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            ApplyResponsiveLayout(Screen.width < Screen.height);
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            GameBootstrapper.Instance?.Audio?.PlayUiClick();
            gameObject.SetActive(false);
            Action cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        public void RefreshLocalization()
        {
            if (!_isBuilt) return;
            var unlocks = RunSessionController.Instance?.FeatureUnlocks;
            UIThemeConfig.SetDualText(_headerLabel, LocalizationService.T("feature_unlock_banner_title"));
            UIThemeConfig.SetDualText(_okBtnLabel, LocalizationService.T("feature_unlock_ok_btn"));
            if (_queueStepLabel != null)
            {
                bool showQueue = _queueTotal > 1 && _queueIndex > 0;
                _queueStepLabel.gameObject.SetActive(showQueue);
                if (showQueue)
                {
                    UIThemeConfig.SetDualText(_queueStepLabel, $"{_queueIndex} / {_queueTotal}");
                }
            }
            if (unlocks != null)
            {
                UIThemeConfig.SetDualText(_featureNameLabel, unlocks.GetFeatureNameLocalized(_currentFeature));
                UIThemeConfig.SetDualText(_featureDescLabel, unlocks.GetFeatureDescriptionLocalized(_currentFeature));
            }
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            if (_panelRt == null) return;
            _panelRt.sizeDelta = isPortrait
                ? new Vector2(Mathf.Min(500f, Screen.width * 0.9f), 320f)
                : new Vector2(560f, 320f);
        }
    }
}
