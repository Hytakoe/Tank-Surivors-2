using Game.Core;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using YG;

namespace Game.UI.Modals
{
    /// <summary>Светлый дружелюбный стартовый туториал (пп. 2.2, 6.8) со шрифтами Bulatov + AtariFont.</summary>
    public sealed class TutorialOverlayView : MonoBehaviour
    {
        private TMP_Text _titleText;
        private TMP_Text _bodyText;
        private TMP_Text _okLabel;

        public void Build(Transform parent)
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "Backdrop", UIThemeConfig.ModalBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);

            var panel = UIThemeConfig.CreatePanel(backdrop.transform, "TutorialPanel", UIThemeConfig.SurfaceDark, UIThemeConfig.BorderSubtle, true);
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(720f, 470f);

            _titleText = UIThemeConfig.CreateText(rt, "Title", "", UITypography.Title, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _titleText.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            _titleText.rectTransform.sizeDelta = new Vector2(0f, 48f);

            var bodyCard = UIThemeConfig.CreatePanel(rt, "BodyCard", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false);
            bodyCard.rectTransform.anchorMin = new Vector2(0.06f, 0.23f);
            bodyCard.rectTransform.anchorMax = new Vector2(0.94f, 0.83f);
            bodyCard.rectTransform.offsetMin = Vector2.zero;
            bodyCard.rectTransform.offsetMax = Vector2.zero;

            _bodyText = UIThemeConfig.CreateText(bodyCard.transform, "Body", "", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.TopLeft);
            UIThemeConfig.StretchFull(_bodyText.rectTransform, 20f, 14f, 20f, 14f);

            var ok = UIThemeConfig.CreateButton(rt, "OkBtn", "", UIThemeConfig.HpGreen, Color.white, UITypography.Subtitle);
            var oRt = ok.button.GetComponent<RectTransform>();
            oRt.anchorMin = new Vector2(0.5f, 0f);
            oRt.anchorMax = new Vector2(0.5f, 0f);
            oRt.pivot = new Vector2(0.5f, 0f);
            oRt.anchoredPosition = new Vector2(0f, 20f);
            oRt.sizeDelta = new Vector2(280f, 68f);
            _okLabel = ok.label;
            ok.button.onClick.AddListener(() =>
            {
                if (YG2.saves != null) YG2.saves.tutorialCompleted = true;
                GameBootstrapper.Instance?.Platform?.SaveProgress(false);
                gameObject.SetActive(false);
                if (GameBootstrapper.Instance != null && GameBootstrapper.Instance.CurrentState == AppState.Paused)
                    GameBootstrapper.Instance.SetAppState(AppState.Playing);
            });

            gameObject.SetActive(false);
        }

        public void ShowIfNeeded()
        {
            // Базовое обучение перенесено в диалоговый формат (DialogueDirector + DialogueOverlayView),
            // чтобы не показывать два разных обучения одновременно.
            gameObject.SetActive(false);
            if (YG2.saves != null && YG2.saves.tutorialCompleted) return;
            RunSessionController.Instance?.TryStartTutorialDialogue();
        }

        public void RefreshLocalization()
        {
            if (_titleText == null) return;
            bool mobile = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsMobile;
            UIThemeConfig.SetDualText(_titleText, LocalizationService.T("tutorial_title"));
            UIThemeConfig.SetDualText(_bodyText, LocalizationService.T(mobile ? "tutorial_mobile" : "tutorial_desktop"));
            UIThemeConfig.SetDualText(_okLabel, LocalizationService.T("tutorial_ok"));
        }
    }
}
