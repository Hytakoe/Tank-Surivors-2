using Game.Core;
using Game.Meta;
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
        private RectTransform _panelRt;
        private RectTransform _statsCardRt;
        private TMP_Text _titleText;
        private TMP_Text _statsText;
        private GameObject _recordPill;
        private TMP_Text _recordPillLabel;
        private GameObject _challengeBanner;
        private TMP_Text _challengeBannerLabel;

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
            _panelRt = rt;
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
            _statsCardRt = statsCard.rectTransform;
            _statsCardRt.anchorMin = new Vector2(0.08f, 1f);
            _statsCardRt.anchorMax = new Vector2(0.92f, 1f);
            _statsCardRt.pivot = new Vector2(0.5f, 1f);
            _statsCardRt.anchoredPosition = new Vector2(0f, -86f);
            _statsCardRt.sizeDelta = new Vector2(0f, 184f);

            _statsText = UIThemeConfig.CreateText(statsCard.transform, "Stats", "", 23f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_statsText.rectTransform, 16f, 12f, 16f, 12f);

            // Баннер успешного прохождения особого испытания
            var chBanner = UIThemeConfig.CreatePanel(rt, "ChallengeCompletedBanner", new Color(0.14f, 0.09f, 0.25f, 0.96f), UIThemeConfig.ScrapGold, false, true);
            _challengeBanner = chBanner.gameObject;
            var cbRt = chBanner.rectTransform;
            cbRt.anchorMin = new Vector2(0.08f, 1f);
            cbRt.anchorMax = new Vector2(0.92f, 1f);
            cbRt.pivot = new Vector2(0.5f, 1f);
            cbRt.anchoredPosition = new Vector2(0f, -280f);
            cbRt.sizeDelta = new Vector2(0f, 64f);

            if (UIThemeConfig.Assets.StarBadgeIcon != null)
            {
                var chStar = UIThemeConfig.CreateIconImage(chBanner.transform, "ChallengeStar", UIThemeConfig.Assets.StarBadgeIcon, UIThemeConfig.ScrapGold, new Vector2(26f, 26f));
                chStar.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                chStar.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                chStar.rectTransform.pivot = new Vector2(0f, 0.5f);
                chStar.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            }

            _challengeBannerLabel = UIThemeConfig.CreateText(chBanner.transform, "ChallengeBannerText", "", 17f, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _challengeBannerLabel.enableAutoSizing = true;
            _challengeBannerLabel.fontSizeMin = 12f;
            _challengeBannerLabel.fontSizeMax = 18f;
            UIThemeConfig.StretchFull(_challengeBannerLabel.rectTransform, 46f, 4f, 14f, 4f);
            _challengeBanner.SetActive(false);

            // Графический бейдж НОВЫЙ РЕКОРД со спрайтом звезды
            var rec = UIThemeConfig.CreatePanel(rt, "NewRecordPill", UIThemeConfig.ScrapBadgeBg, UIThemeConfig.ActionAmber, false, true);
            _recordPill = rec.gameObject;
            rec.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            rec.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            rec.rectTransform.pivot = new Vector2(0.5f, 0f);
            rec.rectTransform.anchoredPosition = new Vector2(0f, 248f);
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
            _retryBtn.onClick.AddListener(() => RunSessionController.Instance?.RetryLastOrStartSelectedOperation());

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

            UIThemeConfig.SetDualText(_titleText, _isReviveMode
                ? LocalizationService.T("defeat_title")
                : (_isVictory ? LocalizationService.T("victory_title") : LocalizationService.T("defeat_title")));
            _titleText.color = _isVictory ? UIThemeConfig.HpGreen : UIThemeConfig.DangerRed;

            int min = Mathf.FloorToInt(run.RunTime) / 60;
            int sec = Mathf.FloorToInt(run.RunTime) % 60;
            UIThemeConfig.SetDualText(_statsText,
                $"{min:00}:{sec:00}   /   {LocalizationService.Format("hud_level", run.RunLevel)}\n" +
                $"{LocalizationService.Format("hud_kills", run.Kills)}   /   {LocalizationService.Format("hud_score", run.Score)}\n" +
                $"<color=#CC7705>{LocalizationService.T("scrap_label_only")} +{run.RunScrapEarned}</color>");

            bool showChallengeBanner = !_isReviveMode &&
                                       _isVictory &&
                                       !string.IsNullOrEmpty(run.LastRunCompletedChallengeId) &&
                                       SpecialChallengeService.TryGetById(run.LastRunCompletedChallengeId, out SpecialChallengeDefinition chDef);

            if (_panelRt != null)
            {
                _panelRt.sizeDelta = new Vector2(620f, showChallengeBanner ? 644f : 570f);
            }

            if (_challengeBanner != null)
            {
                _challengeBanner.SetActive(showChallengeBanner);
                if (showChallengeBanner && SpecialChallengeService.TryGetById(run.LastRunCompletedChallengeId, out chDef))
                {
                    string bannerText = run.LastRunChallengeNewlyCompleted
                        ? LocalizationService.Format("ch_result_banner_new", LocalizationService.T(chDef.TitleKey))
                        : LocalizationService.Format("ch_result_banner_repeat", LocalizationService.T(chDef.TitleKey));
                    UIThemeConfig.SetDualText(_challengeBannerLabel, bannerText);
                }
            }

            _recordPill.SetActive(run.IsNewRecord && !_isReviveMode);
            if (run.IsNewRecord) UIThemeConfig.SetDualText(_recordPillLabel, LocalizationService.T("new_record_badge"));

            UIThemeConfig.SetDualText(_reviveAdLabel, LocalizationService.T("revive_ad_btn"));
            UIThemeConfig.SetDualText(_doubleScrapAdLabel, LocalizationService.Format("double_scrap_ad_btn", run.RunScrapEarned));
            UIThemeConfig.SetDualText(_retryLabel, LocalizationService.T("play_again_btn"));
            UIThemeConfig.SetDualText(_hangarLabel, _isReviveMode ? LocalizationService.T("close_btn") : LocalizationService.T("hangar_return_btn"));
        }
    }
}
