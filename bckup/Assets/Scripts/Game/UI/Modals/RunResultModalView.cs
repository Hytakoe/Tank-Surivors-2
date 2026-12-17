using Game.Core;
using Game.UI.Common;
using TMPro;
using UnityEngine;

namespace Game.UI.Modals
{
    /// <summary>
    /// Светлое окно итогов забега / предложения возрождения:
    /// статистика боя (слова Bulatov, цифры AtariFont), графический бейдж рекорда без текстовых звезд и добровольные Rewarded кнопки.
    /// </summary>
    public sealed class RunResultModalView : MonoBehaviour
    {
        private TMP_Text _titleText;
        private TMP_Text _statsText;
        private GameObject _recordPill;
        private TMP_Text _recordPillLabel;

        private UnityEngine.UI.Button _reviveAdBtn;
        private TMP_Text _reviveAdLabel;
        private UnityEngine.UI.Button _doubleScrapAdBtn;
        private TMP_Text _doubleScrapAdLabel;
        private UnityEngine.UI.Button _retryBtn;
        private TMP_Text _retryLabel;
        private UnityEngine.UI.Button _hangarBtn;
        private TMP_Text _hangarLabel;

        private bool _isReviveMode;
        private bool _isVictory;

        public void Build(Transform parent)
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "Backdrop", UIThemeConfig.ModalBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);

            var panel = UIThemeConfig.CreatePanel(backdrop.transform, "ResultPanel", UIThemeConfig.SurfaceDark, UIThemeConfig.BorderSubtle, true);
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(620f, 550f);

            _titleText = UIThemeConfig.CreateText(rt, "Title", "", 38f, UIThemeConfig.DangerRed, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _titleText.rectTransform.anchoredPosition = new Vector2(0f, -22f);
            _titleText.rectTransform.sizeDelta = new Vector2(0f, 52f);

            var statsCard = UIThemeConfig.CreatePanel(rt, "StatsCard", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false);
            statsCard.rectTransform.anchorMin = new Vector2(0.08f, 0.48f);
            statsCard.rectTransform.anchorMax = new Vector2(0.92f, 0.82f);
            statsCard.rectTransform.offsetMin = Vector2.zero;
            statsCard.rectTransform.offsetMax = Vector2.zero;

            _statsText = UIThemeConfig.CreateText(statsCard.transform, "Stats", "", 23f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_statsText.rectTransform, 16f, 12f, 16f, 12f);

            // Графический бейдж НОВЫЙ РЕКОРД со спрайтом звезды
            var rec = UIThemeConfig.CreatePanel(rt, "NewRecordPill", UIThemeConfig.ScrapBadgeBg, UIThemeConfig.ActionAmber, false, true);
            _recordPill = rec.gameObject;
            rec.rectTransform.anchorMin = new Vector2(0.5f, 0.41f);
            rec.rectTransform.anchorMax = new Vector2(0.5f, 0.41f);
            rec.rectTransform.sizeDelta = new Vector2(280f, 36f);

            var star = UIThemeConfig.CreateIconImage(rec.transform, "Star", UIThemeConfig.Assets.StarBadgeIcon, UIThemeConfig.ActionAmber, new Vector2(20f, 20f));
            star.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            star.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            star.rectTransform.pivot = new Vector2(0f, 0.5f);
            star.rectTransform.anchoredPosition = new Vector2(14f, 0f);

            _recordPillLabel = UIThemeConfig.CreateText(rec.transform, "RecText", "", 17f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_recordPillLabel.rectTransform, 36f, 2f, 12f, 2f);

            var revBtn = UIThemeConfig.CreateButton(rt, "ReviveAdBtn", LocalizationService.T("revive_ad_btn"), UIThemeConfig.HpGreen, Color.white, 21f);
            PlaceBtn(revBtn.button, 174f);
            _reviveAdBtn = revBtn.button;
            _reviveAdLabel = revBtn.label;
            _reviveAdBtn.onClick.AddListener(() => RunSessionController.Instance?.TryReviveViaRewardedAd());

            var dblBtn = UIThemeConfig.CreateButton(rt, "DoubleScrapBtn", "", UIThemeConfig.ActionAmber, Color.white, 21f);
            PlaceBtn(dblBtn.button, 174f);
            _doubleScrapAdBtn = dblBtn.button;
            _doubleScrapAdLabel = dblBtn.label;
            _doubleScrapAdBtn.onClick.AddListener(() => RunSessionController.Instance?.TryDoubleRunScrapViaRewardedAd(() => ShowResult(_isVictory)));

            var retry = UIThemeConfig.CreateButton(rt, "RetryBtn", LocalizationService.T("play_again_btn"), UIThemeConfig.TacticalCyan, Color.white, 22f);
            PlaceBtn(retry.button, 98f);
            _retryBtn = retry.button;
            _retryLabel = retry.label;
            _retryBtn.onClick.AddListener(() => RunSessionController.Instance?.StartSelectedOperation());

            var hangar = UIThemeConfig.CreateButton(rt, "HangarBtn", LocalizationService.T("hangar_return_btn"), UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, 21f, UIThemeConfig.BorderSubtle);
            PlaceBtn(hangar.button, 22f);
            _hangarBtn = hangar.button;
            _hangarLabel = hangar.label;
            _hangarBtn.onClick.AddListener(() =>
            {
                if (_isReviveMode) RunSessionController.Instance?.DeclineReviveAndFinish();
                else RunSessionController.Instance?.ReturnToHangar(true);
            });

            gameObject.SetActive(false);
        }

        private static void PlaceBtn(UnityEngine.UI.Button btn, float yBottom)
        {
            var rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, yBottom);
            rt.sizeDelta = new Vector2(500f, 64f);
        }

        public void ShowReviveOffer()
        {
            _isReviveMode = true;
            _reviveAdBtn.gameObject.SetActive(true);
            _doubleScrapAdBtn.gameObject.SetActive(false);
            _retryBtn.gameObject.SetActive(false);
            RefreshLocalization();
            gameObject.SetActive(true);
        }

        public void ShowResult(bool victory)
        {
            _isReviveMode = false;
            _isVictory = victory;
            _reviveAdBtn.gameObject.SetActive(false);
            var run = RunSessionController.Instance;
            bool showDouble = run != null && !run.DoubleScrapClaimedThisRun && run.RunScrapEarned > 0;
            _doubleScrapAdBtn.gameObject.SetActive(showDouble);
            _retryBtn.gameObject.SetActive(true);
            RefreshLocalization();
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        public void RefreshLocalization()
        {
            if (_titleText == null) return;
            var run = RunSessionController.Instance;
            if (run == null) return;

            string defeatTitle = run.LastRunBossTimedOut
                ? LocalizationService.T("defeat_boss_timeout_title")
                : LocalizationService.T("defeat_title");
            UIThemeConfig.SetDualText(_titleText, _isReviveMode
                ? defeatTitle
                : (_isVictory ? LocalizationService.T("victory_title") : defeatTitle));
            _titleText.color = _isVictory ? UIThemeConfig.HpGreen : UIThemeConfig.DangerRed;

            int min = Mathf.FloorToInt(run.RunTime) / 60;
            int sec = Mathf.FloorToInt(run.RunTime) % 60;
            UIThemeConfig.SetDualText(_statsText,
                $"{min:00}:{sec:00}   /   {LocalizationService.Format("hud_level", run.RunLevel)}\n" +
                $"{LocalizationService.Format("hud_kills", run.Kills)}   /   {LocalizationService.Format("hud_score", run.Score)}\n" +
                $"<color=#CC7705>{LocalizationService.T("scrap_label_only")} +{run.RunScrapEarned}</color>");

            _recordPill.SetActive(run.IsNewRecord && !_isReviveMode);
            if (run.IsNewRecord) UIThemeConfig.SetDualText(_recordPillLabel, LocalizationService.T("new_record_badge"));

            UIThemeConfig.SetDualText(_reviveAdLabel, LocalizationService.T("revive_ad_btn"));
            UIThemeConfig.SetDualText(_doubleScrapAdLabel, LocalizationService.Format("double_scrap_ad_btn", run.RunScrapEarned));
            UIThemeConfig.SetDualText(_retryLabel, LocalizationService.T("play_again_btn"));
            UIThemeConfig.SetDualText(_hangarLabel, _isReviveMode ? LocalizationService.T("close_btn") : LocalizationService.T("hangar_return_btn"));
        }
    }
}
