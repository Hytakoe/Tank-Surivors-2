using Game.Core;
using Game.Data;
using Game.Meta;
using Game.UI.Common;
using Game.UI.Hangar;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
        private GameObject _droneQuoteBlock;
        private Image _droneQuoteBorderImg;
        private BeveledBorder _droneQuoteBorder;
        private Image _droneAvatarFrame;
        private Image _droneAvatarImg;
        private TMP_Text _droneNameLabel;
        private TMP_Text _droneLineLabel;
        private string _lastQuotedDroneId = string.Empty;
        private int _lastVictoryLineIndex = -1;
        private int _lastDefeatLineIndex = -1;
        private string _cachedDroneLineText = string.Empty;
        private bool _hasCachedLineForCurrentShow;

        private UnityEngine.UI.Button _reviveAdBtn;
        private TMP_Text _reviveAdLabel;
        private UnityEngine.UI.Button _doubleScrapAdBtn;
        private TMP_Text _doubleScrapAdLabel;
        private UnityEngine.UI.Button _retryBtn;
        private TMP_Text _retryLabel;
        private UnityEngine.UI.Button _hangarBtn;
        private TMP_Text _hangarLabel;

        private bool _isReviveMode;
        private bool _isBossOvertimeMode;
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

            _titleText = UIThemeConfig.CreateText(rt, "Title", "", UITypography.Title, UIThemeConfig.DangerRed, TextAlignmentOptions.Center, true, FontStyles.Bold);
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

            _statsText = UIThemeConfig.CreateText(statsCard.transform, "Stats", "", UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_statsText, UITypography.Subtitle, UITypography.Body);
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

            _challengeBannerLabel = UIThemeConfig.CreateText(chBanner.transform, "ChallengeBannerText", "", UITypography.Body, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_challengeBannerLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_challengeBannerLabel.rectTransform, 46f, 4f, 14f, 4f);
            _challengeBanner.SetActive(false);

            // Компактный блок реплики экипированного дрона
            var quote = UIThemeConfig.CreatePanel(rt, "DroneQuoteBlock", new Color(0.08f, 0.11f, 0.19f, 0.96f), UIThemeConfig.TacticalCyan, false);
            _droneQuoteBlock = quote.gameObject;
            _droneQuoteBorderImg = quote;
            _droneQuoteBorder = quote.GetComponent<BeveledBorder>();
            var dqRt = quote.rectTransform;
            dqRt.anchorMin = new Vector2(0.06f, 1f);
            dqRt.anchorMax = new Vector2(0.94f, 1f);
            dqRt.pivot = new Vector2(0.5f, 1f);
            dqRt.anchoredPosition = new Vector2(0f, -280f);
            dqRt.sizeDelta = new Vector2(0f, 144f);

            var avFrame = UIThemeConfig.CreatePanel(dqRt, "AvatarFrame", new Color(0.06f, 0.09f, 0.15f, 1f), UIThemeConfig.TacticalCyan, false);
            _droneAvatarFrame = avFrame;
            var afRt = avFrame.rectTransform;
            afRt.anchorMin = new Vector2(0f, 0.5f);
            afRt.anchorMax = new Vector2(0f, 0.5f);
            afRt.pivot = new Vector2(0f, 0.5f);
            afRt.anchoredPosition = new Vector2(12f, 0f);
            afRt.sizeDelta = new Vector2(124f, 124f);

            var avGo = new GameObject("Avatar", typeof(RectTransform), typeof(Image));
            avGo.transform.SetParent(avFrame.transform, false);
            _droneAvatarImg = avGo.GetComponent<Image>();
            _droneAvatarImg.preserveAspect = true;
            _droneAvatarImg.raycastTarget = false;
            UIThemeConfig.StretchFull(_droneAvatarImg.rectTransform, 3f, 3f, 3f, 3f);

            _droneNameLabel = UIThemeConfig.CreateText(dqRt, "DroneName", "", UITypography.Subtitle, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _droneNameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_droneNameLabel, UITypography.Subtitle, UITypography.Body);
            _droneNameLabel.rectTransform.anchorMin = new Vector2(0f, 0.68f);
            _droneNameLabel.rectTransform.anchorMax = new Vector2(1f, 0.94f);
            _droneNameLabel.rectTransform.offsetMin = new Vector2(150f, 0f);
            _droneNameLabel.rectTransform.offsetMax = new Vector2(-14f, 0f);

            _droneLineLabel = UIThemeConfig.CreateText(dqRt, "DroneLine", "", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.TopLeft, false);
            UITypography.ApplyAutoSize(_droneLineLabel, UITypography.Body, UITypography.Caption);
            _droneLineLabel.rectTransform.anchorMin = new Vector2(0f, 0.08f);
            _droneLineLabel.rectTransform.anchorMax = new Vector2(1f, 0.68f);
            _droneLineLabel.rectTransform.offsetMin = new Vector2(150f, 0f);
            _droneLineLabel.rectTransform.offsetMax = new Vector2(-14f, 0f);
            _droneQuoteBlock.SetActive(false);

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

            _recordPillLabel = UIThemeConfig.CreateText(rec.transform, "RecText", "", UITypography.Body, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_recordPillLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_recordPillLabel.rectTransform, 36f, 2f, 12f, 2f);

            var revBtn = UIThemeConfig.CreateButton(rt, "ReviveAdBtn", LocalizationService.T("revive_ad_btn"), UIThemeConfig.HpGreen, Color.white, UITypography.Body);
            PlaceBtn(revBtn.button, 174f);
            _reviveAdBtn = revBtn.button;
            _reviveAdLabel = revBtn.label;
            _reviveAdBtn.onClick.AddListener(() =>
            {
                if (_isBossOvertimeMode) RunSessionController.Instance?.TryBossOvertimeViaRewardedAd();
                else RunSessionController.Instance?.TryReviveViaRewardedAd();
            });

            var dblBtn = UIThemeConfig.CreateButton(rt, "DoubleScrapBtn", "", UIThemeConfig.ActionAmber, Color.white, UITypography.Body);
            PlaceBtn(dblBtn.button, 174f);
            _doubleScrapAdBtn = dblBtn.button;
            _doubleScrapAdLabel = dblBtn.label;
            _doubleScrapAdBtn.onClick.AddListener(() => RunSessionController.Instance?.TryDoubleRunRewardsViaRewardedAd(() => ShowResult(_isVictory)));

            var retry = UIThemeConfig.CreateButton(rt, "RetryBtn", LocalizationService.T("play_again_btn"), UIThemeConfig.TacticalCyan, Color.white, UITypography.Subtitle);
            PlaceBtn(retry.button, 98f);
            _retryBtn = retry.button;
            _retryLabel = retry.label;
            _retryBtn.onClick.AddListener(() => RunSessionController.Instance?.RetryLastOrStartSelectedOperation());

            var hangar = UIThemeConfig.CreateButton(rt, "HangarBtn", LocalizationService.T("hangar_return_btn"), UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderSubtle);
            PlaceBtn(hangar.button, 22f);
            _hangarBtn = hangar.button;
            _hangarLabel = hangar.label;
            _hangarBtn.onClick.AddListener(() =>
            {
                if (_isBossOvertimeMode) RunSessionController.Instance?.DeclineBossOvertimeAndFinish();
                else if (_isReviveMode) RunSessionController.Instance?.DeclineReviveAndFinish();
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
            _isBossOvertimeMode = false;
            _hasCachedLineForCurrentShow = false;
            _reviveAdBtn.gameObject.SetActive(true);
            _doubleScrapAdBtn.gameObject.SetActive(false);
            _retryBtn.gameObject.SetActive(false);
            RefreshLocalization();
            gameObject.SetActive(true);
        }

        public void ShowBossOvertimeOffer()
        {
            _isReviveMode = false;
            _isBossOvertimeMode = true;
            _hasCachedLineForCurrentShow = false;
            _reviveAdBtn.gameObject.SetActive(true);
            _doubleScrapAdBtn.gameObject.SetActive(false);
            _retryBtn.gameObject.SetActive(false);
            RefreshLocalization();
            gameObject.SetActive(true);
        }

        public void ShowResult(bool victory)
        {
            _isReviveMode = false;
            _isBossOvertimeMode = false;
            _isVictory = victory;
            _hasCachedLineForCurrentShow = false;
            _reviveAdBtn.gameObject.SetActive(false);
            var run = RunSessionController.Instance;
            bool showDouble = run != null && !run.DoubleScrapClaimedThisRun && (run.RunScrapEarned > 0 || run.RunDroneShardsEarned > 0);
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

            bool isOfferMode = _isReviveMode || _isBossOvertimeMode;
            string titleKey = _isBossOvertimeMode
                ? "boss_overtime_title"
                : (_isReviveMode ? "defeat_title" : (_isVictory ? "victory_title" : "defeat_title"));
            UIThemeConfig.SetDualText(_titleText, LocalizationService.T(titleKey));
            _titleText.color = _isVictory ? UIThemeConfig.HpGreen : (_isBossOvertimeMode ? UIThemeConfig.ActionAmber : UIThemeConfig.DangerRed);

            int min = Mathf.FloorToInt(run.RunTime) / 60;
            int sec = Mathf.FloorToInt(run.RunTime) % 60;
            string rewardLine = $"<color=#CC7705>{LocalizationService.T("scrap_label_only")} +{run.RunScrapEarned}</color>";
            if (run.RunDroneShardsEarned > 0)
            {
                rewardLine += $"   /   <color=#B89CFF>{LocalizationService.Format("drones_result_shards", run.RunDroneShardsEarned)}</color>";
            }
            string streakLine = run.MaxKillStreakThisRun >= 10
                ? $"\n<color=#FBBF24>{LocalizationService.Format("result_best_streak", run.MaxKillStreakThisRun)}</color>"
                : string.Empty;
            UIThemeConfig.SetDualText(_statsText,
                $"{min:00}:{sec:00}   /   {LocalizationService.Format("hud_level", run.RunLevel)}\n" +
                $"{LocalizationService.Format("hud_kills", run.Kills)}   /   {LocalizationService.Format("hud_score", run.Score)}" +
                streakLine + "\n" +
                rewardLine);

            bool showChallengeBanner = !isOfferMode &&
                                       _isVictory &&
                                       !string.IsNullOrEmpty(run.LastRunCompletedChallengeId) &&
                                       SpecialChallengeService.TryGetById(run.LastRunCompletedChallengeId, out SpecialChallengeDefinition chDef);

            DroneData equippedDrone = (!isOfferMode && run.DroneParticipatedThisRun) ? run.RunActiveDroneData : null;
            bool showDroneQuote = equippedDrone != null;

            float panelHeight = 570f;
            if (showChallengeBanner) panelHeight += 74f;
            if (showDroneQuote) panelHeight += 154f;
            if (_panelRt != null)
            {
                _panelRt.sizeDelta = new Vector2(showDroneQuote ? 680f : 620f, panelHeight);
            }

            float nextTopY = -280f;
            if (_challengeBanner != null)
            {
                _challengeBanner.SetActive(showChallengeBanner);
                if (showChallengeBanner && SpecialChallengeService.TryGetById(run.LastRunCompletedChallengeId, out chDef))
                {
                    var cbRt = _challengeBanner.GetComponent<RectTransform>();
                    if (cbRt != null) cbRt.anchoredPosition = new Vector2(0f, nextTopY);
                    nextTopY -= 74f;

                    string bannerText = run.LastRunChallengeNewlyCompleted
                        ? LocalizationService.Format("ch_result_banner_new", LocalizationService.T(chDef.TitleKey))
                        : LocalizationService.Format("ch_result_banner_repeat", LocalizationService.T(chDef.TitleKey));
                    UIThemeConfig.SetDualText(_challengeBannerLabel, bannerText);
                }
            }

            if (_droneQuoteBlock != null)
            {
                _droneQuoteBlock.SetActive(showDroneQuote);
                if (showDroneQuote)
                {
                    var dqRt = _droneQuoteBlock.GetComponent<RectTransform>();
                    if (dqRt != null) dqRt.anchoredPosition = new Vector2(0f, nextTopY);
                    if (_droneQuoteBorder != null) _droneQuoteBorder.effectColor = equippedDrone.accentColor;
                    if (_droneAvatarFrame != null)
                    {
                        var afBorder = _droneAvatarFrame.GetComponent<BeveledBorder>();
                        if (afBorder != null) afBorder.effectColor = equippedDrone.accentColor;
                    }

                    Sprite portrait = DronesModalView.LoadCachedSprite(equippedDrone.portraitResourcePath);
                    if (portrait != null)
                    {
                        _droneAvatarImg.sprite = portrait;
                        _droneAvatarImg.color = Color.white;
                    }
                    else
                    {
                        _droneAvatarImg.sprite = null;
                        _droneAvatarImg.color = equippedDrone.accentColor;
                    }

                    _droneNameLabel.color = equippedDrone.accentColor;
                    UIThemeConfig.SetDualText(_droneNameLabel, equippedDrone.displayName.Get());

                    if (!_hasCachedLineForCurrentShow || _lastQuotedDroneId != equippedDrone.id)
                    {
                        _cachedDroneLineText = PickNonRepeatingLine(equippedDrone, _isVictory);
                        _lastQuotedDroneId = equippedDrone.id;
                        _hasCachedLineForCurrentShow = true;
                    }
                    UIThemeConfig.SetDualText(_droneLineLabel, _cachedDroneLineText);
                }
            }

            _recordPill.SetActive(run.IsNewRecord && !isOfferMode);
            if (run.IsNewRecord) UIThemeConfig.SetDualText(_recordPillLabel, LocalizationService.T("new_record_badge"));

            UIThemeConfig.SetDualText(_reviveAdLabel, LocalizationService.T(_isBossOvertimeMode ? "boss_overtime_ad_btn" : "revive_ad_btn"));
            if (run.RunScrapEarned > 0 && run.RunDroneShardsEarned > 0)
            {
                UIThemeConfig.SetDualText(_doubleScrapAdLabel, LocalizationService.Format("double_rewards_ad_btn", run.RunScrapEarned, run.RunDroneShardsEarned));
            }
            else if (run.RunDroneShardsEarned > 0)
            {
                UIThemeConfig.SetDualText(_doubleScrapAdLabel, LocalizationService.Format("double_shards_ad_btn", run.RunDroneShardsEarned));
            }
            else
            {
                UIThemeConfig.SetDualText(_doubleScrapAdLabel, LocalizationService.Format("double_scrap_ad_btn", run.RunScrapEarned));
            }
            UIThemeConfig.SetDualText(_retryLabel, LocalizationService.T("play_again_btn"));
            UIThemeConfig.SetDualText(_hangarLabel, _isBossOvertimeMode
                ? LocalizationService.T("boss_overtime_decline_btn")
                : (_isReviveMode ? LocalizationService.T("close_btn") : LocalizationService.T("hangar_return_btn")));
        }

        private string PickNonRepeatingLine(DroneData drone, bool victory)
        {
            LocalizedText[] pool = victory ? drone.victoryLines : drone.defeatLines;
            if (pool == null || pool.Length == 0) return string.Empty;
            if (pool.Length == 1) return pool[0].Get();

            int lastIdx = victory ? _lastVictoryLineIndex : _lastDefeatLineIndex;
            int idx = Random.Range(0, pool.Length);
            if (idx == lastIdx)
            {
                idx = (idx + 1) % pool.Length;
            }
            if (victory) _lastVictoryLineIndex = idx;
            else _lastDefeatLineIndex = idx;
            return pool[idx].Get();
        }
    }
}
