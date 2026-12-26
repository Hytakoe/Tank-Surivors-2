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
        private GameObject _contractsBanner;
        private TMP_Text _contractsBannerLabel;
        private GameObject _passXpBanner;
        private TMP_Text _passXpBannerLabel;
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

        // Блок «Разбор урона» (DPS Breakdown) — предвыделенные 5 строк без аллокаций в Update
        private const int MaxDmgRows = (int)DamageSourceCategory.Count;
        private GameObject _dpsBlock;
        private RectTransform _dpsBlockRt;
        private TMP_Text _dpsHeaderText;
        private readonly GameObject[] _dpsRowRoots = new GameObject[MaxDmgRows];
        private readonly RectTransform[] _dpsRowRts = new RectTransform[MaxDmgRows];
        private readonly TMP_Text[] _dpsRowNames = new TMP_Text[MaxDmgRows];
        private readonly Image[] _dpsRowFills = new Image[MaxDmgRows];
        private readonly TMP_Text[] _dpsRowValues = new TMP_Text[MaxDmgRows];
        private readonly int[] _dpsSortOrder = new int[MaxDmgRows];
        private readonly float[] _dpsSortValues = new float[MaxDmgRows];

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

            // Компактная 1-строчная плашка выполненных за забег контрактов
            var ctBanner = UIThemeConfig.CreatePanel(rt, "ContractsCompletedBanner", new Color(0.06f, 0.22f, 0.26f, 0.96f), UIThemeConfig.TacticalCyan, false, true);
            _contractsBanner = ctBanner.gameObject;
            var ctRt = ctBanner.rectTransform;
            ctRt.anchorMin = new Vector2(0.08f, 1f);
            ctRt.anchorMax = new Vector2(0.92f, 1f);
            ctRt.pivot = new Vector2(0.5f, 1f);
            ctRt.anchoredPosition = new Vector2(0f, -280f);
            ctRt.sizeDelta = new Vector2(0f, 38f);

            _contractsBannerLabel = UIThemeConfig.CreateText(ctBanner.transform, "ContractsBannerText", "", UITypography.Caption, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_contractsBannerLabel, UITypography.Body, UITypography.Caption);
            _contractsBannerLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_contractsBannerLabel.rectTransform, 14f, 2f, 14f, 2f);
            _contractsBanner.SetActive(false);

            // Компактная 1-строчная подпись XP Пропуска Командира
            var passBanner = UIThemeConfig.CreatePanel(rt, "PassXpBanner", new Color(0.08f, 0.16f, 0.22f, 0.94f), CommanderPassService.FrameAccentColor, false, true);
            _passXpBanner = passBanner.gameObject;
            var pxRt = passBanner.rectTransform;
            pxRt.anchorMin = new Vector2(0.08f, 1f);
            pxRt.anchorMax = new Vector2(0.92f, 1f);
            pxRt.pivot = new Vector2(0.5f, 1f);
            pxRt.anchoredPosition = new Vector2(0f, -280f);
            pxRt.sizeDelta = new Vector2(0f, 34f);

            _passXpBannerLabel = UIThemeConfig.CreateText(passBanner.transform, "PassXpBannerText", "", UITypography.Caption, CommanderPassService.FrameAccentColor, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_passXpBannerLabel, UITypography.Body, UITypography.Caption);
            _passXpBannerLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_passXpBannerLabel.rectTransform, 14f, 2f, 14f, 2f);
            _passXpBanner.SetActive(false);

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

            BuildDpsBreakdownBlock(rt);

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

            bool showDpsBreakdown = !isOfferMode && run.DamageStats != null && run.DamageStats.TotalDamage > 0.5f;
            int visibleDpsRows = showDpsBreakdown ? PrepareDpsBreakdownRows(run) : 0;
            if (visibleDpsRows <= 0) showDpsBreakdown = false;

            bool isPortrait = Screen.width < Screen.height;
            bool twoColumnDps = showDpsBreakdown && showDroneQuote && !isPortrait;
            float dpsBlockHeight = showDpsBreakdown ? (38f + visibleDpsRows * 26f) : 0f;

            float topContentBottomY = 262f; // title (-22..-74) + statsCard (-86..-262)
            if (_statsCardRt != null)
            {
                _statsCardRt.sizeDelta = new Vector2(0f, 176f);
            }

            if (_challengeBanner != null)
            {
                _challengeBanner.SetActive(showChallengeBanner);
                if (showChallengeBanner && SpecialChallengeService.TryGetById(run.LastRunCompletedChallengeId, out chDef))
                {
                    var cbRt = _challengeBanner.GetComponent<RectTransform>();
                    if (cbRt != null)
                    {
                        cbRt.anchoredPosition = new Vector2(0f, -topContentBottomY - 10f);
                        cbRt.sizeDelta = new Vector2(0f, 58f);
                    }
                    topContentBottomY += 68f;

                    string bannerText = run.LastRunChallengeNewlyCompleted
                        ? LocalizationService.Format("ch_result_banner_new", LocalizationService.T(chDef.TitleKey))
                        : LocalizationService.Format("ch_result_banner_repeat", LocalizationService.T(chDef.TitleKey));
                    UIThemeConfig.SetDualText(_challengeBannerLabel, bannerText);
                }
            }

            bool contractsUnlocked = run.FeatureUnlocks != null && run.FeatureUnlocks.IsUnlocked(GameFeatureId.DailyContracts);
            int completedContractsCount = (!isOfferMode && contractsUnlocked && run.DailyContracts != null)
                ? run.DailyContracts.LastRunNewlyCompletedCount
                : 0;
            bool showContractsBanner = completedContractsCount > 0;
            if (_contractsBanner != null)
            {
                _contractsBanner.SetActive(showContractsBanner);
                if (showContractsBanner)
                {
                    var ctRt = _contractsBanner.GetComponent<RectTransform>();
                    if (ctRt != null)
                    {
                        ctRt.anchoredPosition = new Vector2(0f, -topContentBottomY - 8f);
                        ctRt.sizeDelta = new Vector2(0f, 38f);
                    }
                    topContentBottomY += 46f;
                    UIThemeConfig.SetDualText(_contractsBannerLabel, LocalizationService.Format("result_contracts_completed_banner", completedContractsCount));
                }
            }

            bool passUnlocked = run.FeatureUnlocks != null && run.FeatureUnlocks.IsUnlocked(GameFeatureId.CommanderPass);
            int passXpEarned = (!isOfferMode && passUnlocked && run.CommanderPass != null) ? run.CommanderPass.LastRunXpEarned : 0;
            bool showPassXpBanner = passXpEarned > 0;
            if (_passXpBanner != null)
            {
                _passXpBanner.SetActive(showPassXpBanner);
                if (showPassXpBanner)
                {
                    var pxRt = _passXpBanner.GetComponent<RectTransform>();
                    if (pxRt != null)
                    {
                        pxRt.anchoredPosition = new Vector2(0f, -topContentBottomY - 8f);
                        pxRt.sizeDelta = new Vector2(0f, 34f);
                    }
                    topContentBottomY += 42f;
                    bool leveledUp = run.CommanderPass.LastRunLeveledUp;
                    UIThemeConfig.SetDualText(_passXpBannerLabel, leveledUp
                        ? LocalizationService.Format("result_pass_xp_levelup", passXpEarned, run.CommanderPass.LastRunNewLevel)
                        : LocalizationService.Format("result_pass_xp", passXpEarned));
                    _passXpBannerLabel.color = leveledUp ? CommanderPassService.FrameGoldAccent : CommanderPassService.FrameAccentColor;
                }
            }

            float midRowTopY = topContentBottomY + 10f;
            if (twoColumnDps)
            {
                float droneH = 136f;
                float rowH = Mathf.Max(dpsBlockHeight, droneH);
                if (_dpsBlock != null && _dpsBlockRt != null)
                {
                    _dpsBlock.SetActive(true);
                    _dpsBlockRt.anchorMin = new Vector2(0.05f, 1f);
                    _dpsBlockRt.anchorMax = new Vector2(0.51f, 1f);
                    _dpsBlockRt.pivot = new Vector2(0.5f, 1f);
                    _dpsBlockRt.anchoredPosition = new Vector2(0f, -midRowTopY);
                    _dpsBlockRt.sizeDelta = new Vector2(0f, rowH);
                }
                if (_droneQuoteBlock != null)
                {
                    var dqRt = _droneQuoteBlock.GetComponent<RectTransform>();
                    if (dqRt != null)
                    {
                        dqRt.anchorMin = new Vector2(0.53f, 1f);
                        dqRt.anchorMax = new Vector2(0.95f, 1f);
                        dqRt.pivot = new Vector2(0.5f, 1f);
                        dqRt.anchoredPosition = new Vector2(0f, -midRowTopY);
                        dqRt.sizeDelta = new Vector2(0f, rowH);
                    }
                }
                topContentBottomY = midRowTopY + rowH;
            }
            else
            {
                if (_dpsBlock != null && _dpsBlockRt != null)
                {
                    _dpsBlock.SetActive(showDpsBreakdown);
                    if (showDpsBreakdown)
                    {
                        _dpsBlockRt.anchorMin = new Vector2(0.06f, 1f);
                        _dpsBlockRt.anchorMax = new Vector2(0.94f, 1f);
                        _dpsBlockRt.pivot = new Vector2(0.5f, 1f);
                        _dpsBlockRt.anchoredPosition = new Vector2(0f, -midRowTopY);
                        _dpsBlockRt.sizeDelta = new Vector2(0f, dpsBlockHeight);
                        midRowTopY += dpsBlockHeight + 10f;
                        topContentBottomY = midRowTopY - 10f;
                    }
                }
                if (_droneQuoteBlock != null)
                {
                    var dqRt = _droneQuoteBlock.GetComponent<RectTransform>();
                    if (dqRt != null)
                    {
                        dqRt.anchorMin = new Vector2(0.06f, 1f);
                        dqRt.anchorMax = new Vector2(0.94f, 1f);
                        dqRt.pivot = new Vector2(0.5f, 1f);
                        dqRt.anchoredPosition = new Vector2(0f, -midRowTopY);
                        dqRt.sizeDelta = new Vector2(0f, 134f);
                    }
                    if (showDroneQuote)
                    {
                        topContentBottomY = midRowTopY + 134f;
                    }
                }
            }

            bool showRecord = run.IsNewRecord && !isOfferMode;
            float buttonsAreaH = isOfferMode ? 172f : 246f;
            float recordH = showRecord ? 42f : 0f;
            float panelWidth = twoColumnDps ? 960f : (showDroneQuote ? 660f : 620f);
            float panelHeight = Mathf.Max(550f, topContentBottomY + 16f + recordH + buttonsAreaH);
            if (_panelRt != null)
            {
                _panelRt.sizeDelta = new Vector2(panelWidth, panelHeight);
            }

            if (_droneQuoteBlock != null)
            {
                _droneQuoteBlock.SetActive(showDroneQuote);
                if (showDroneQuote)
                {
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

            _recordPill.SetActive(showRecord);
            if (showRecord) UIThemeConfig.SetDualText(_recordPillLabel, LocalizationService.T("new_record_badge"));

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

        private void BuildDpsBreakdownBlock(Transform parent)
        {
            var box = UIThemeConfig.CreatePanel(parent, "DpsBreakdownBlock", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false);
            _dpsBlock = box.gameObject;
            _dpsBlockRt = box.rectTransform;
            _dpsBlockRt.anchorMin = new Vector2(0.06f, 1f);
            _dpsBlockRt.anchorMax = new Vector2(0.94f, 1f);
            _dpsBlockRt.pivot = new Vector2(0.5f, 1f);
            _dpsBlockRt.anchoredPosition = new Vector2(0f, -276f);
            _dpsBlockRt.sizeDelta = new Vector2(0f, 168f);

            _dpsHeaderText = UIThemeConfig.CreateText(_dpsBlockRt, "DpsHeader", "", UITypography.Body, UIThemeConfig.ScrapGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _dpsHeaderText.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_dpsHeaderText, UITypography.Body, UITypography.Caption);
            _dpsHeaderText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _dpsHeaderText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _dpsHeaderText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _dpsHeaderText.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            _dpsHeaderText.rectTransform.sizeDelta = new Vector2(-24f, 24f);

            for (int i = 0; i < MaxDmgRows; i++)
            {
                var rowGo = new GameObject("DpsRow_" + i, typeof(RectTransform));
                rowGo.transform.SetParent(_dpsBlockRt, false);
                var rRt = rowGo.GetComponent<RectTransform>();
                rRt.anchorMin = new Vector2(0f, 1f);
                rRt.anchorMax = new Vector2(1f, 1f);
                rRt.pivot = new Vector2(0.5f, 1f);
                rRt.anchoredPosition = new Vector2(0f, -34f - i * 26f);
                rRt.sizeDelta = new Vector2(-24f, 22f);

                _dpsRowRoots[i] = rowGo;
                _dpsRowRts[i] = rRt;

                var nameTxt = UIThemeConfig.CreateText(rRt, "Name", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
                UITypography.ApplyAutoSize(nameTxt, UITypography.Caption, UITypography.Caption);
                nameTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.36f, 1f);
                nameTxt.rectTransform.offsetMin = Vector2.zero;
                nameTxt.rectTransform.offsetMax = new Vector2(-6f, 0f);
                _dpsRowNames[i] = nameTxt;

                var bar = UIThemeConfig.CreateBar(rRt, "ShareBar", UIThemeConfig.SliderTrack, UIThemeConfig.TacticalCyan);
                bar.bg.rectTransform.anchorMin = new Vector2(0.37f, 0.22f);
                bar.bg.rectTransform.anchorMax = new Vector2(0.71f, 0.78f);
                bar.bg.rectTransform.offsetMin = Vector2.zero;
                bar.bg.rectTransform.offsetMax = Vector2.zero;
                _dpsRowFills[i] = bar.fill;

                var valTxt = UIThemeConfig.CreateDigitsText(rRt, "Value", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Right);
                valTxt.textWrappingMode = TextWrappingModes.NoWrap;
                UITypography.ApplyAutoSize(valTxt, UITypography.Caption, UITypography.Caption);
                valTxt.rectTransform.anchorMin = new Vector2(0.72f, 0f);
                valTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
                valTxt.rectTransform.offsetMin = new Vector2(4f, 0f);
                valTxt.rectTransform.offsetMax = Vector2.zero;
                _dpsRowValues[i] = valTxt;

                rowGo.SetActive(false);
            }

            _dpsBlock.SetActive(false);
        }

        private int PrepareDpsBreakdownRows(RunSessionController run)
        {
            RunDamageStats ds = run.DamageStats;
            float total = ds.TotalDamage;
            float activeSeconds = Mathf.Max(1f, run.RunTime);
            float avgDps = total / activeSeconds;

            UIThemeConfig.SetDualText(_dpsHeaderText,
                LocalizationService.Format("dps_breakdown_header", FormatCompactNumber(total), FormatCompactNumber(avgDps)));

            int count = 0;
            for (int i = 0; i < MaxDmgRows; i++)
            {
                float v = ds.GetByIndex(i);
                if (v <= 0.5f) continue;
                _dpsSortOrder[count] = i;
                _dpsSortValues[count] = v;
                count++;
            }

            // Простая сортировка вставками по убыванию (5 элементов, 0 аллокаций)
            for (int i = 1; i < count; i++)
            {
                int keyCat = _dpsSortOrder[i];
                float keyVal = _dpsSortValues[i];
                int j = i - 1;
                while (j >= 0 && _dpsSortValues[j] < keyVal)
                {
                    _dpsSortOrder[j + 1] = _dpsSortOrder[j];
                    _dpsSortValues[j + 1] = _dpsSortValues[j];
                    j--;
                }
                _dpsSortOrder[j + 1] = keyCat;
                _dpsSortValues[j + 1] = keyVal;
            }

            for (int i = 0; i < MaxDmgRows; i++)
            {
                if (i >= count)
                {
                    _dpsRowRoots[i].SetActive(false);
                    continue;
                }

                DamageSourceCategory cat = (DamageSourceCategory)_dpsSortOrder[i];
                float val = _dpsSortValues[i];
                float share = total > 0f ? Mathf.Clamp01(val / total) : 0f;
                int pct = Mathf.RoundToInt(share * 100f);
                Color barColor = GetDamageSourceColor(cat);

                UIThemeConfig.SetDualText(_dpsRowNames[i], LocalizationService.T(GetDamageSourceLocKey(cat)));
                _dpsRowFills[i].color = barColor;
                _dpsRowFills[i].rectTransform.localScale = new Vector3(Mathf.Max(0.02f, share), 1f, 1f);
                _dpsRowValues[i].color = barColor;
                _dpsRowValues[i].text = $"{pct}%  {FormatCompactNumber(val)}";
                _dpsRowRts[i].anchoredPosition = new Vector2(0f, -34f - i * 26f);
                _dpsRowRoots[i].SetActive(true);
            }

            return count;
        }

        private static string FormatCompactNumber(float value)
        {
            if (value >= 1000000f) return (value / 1000000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "M";
            if (value >= 1000f) return (value / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "K";
            return Mathf.RoundToInt(value).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string GetDamageSourceLocKey(DamageSourceCategory cat)
        {
            return cat switch
            {
                DamageSourceCategory.MainWeapon => "dmg_src_main_weapon",
                DamageSourceCategory.TacticalTurret => "dmg_src_tactical_turret",
                DamageSourceCategory.Drone => "dmg_src_drone",
                DamageSourceCategory.MechanicalCards => "dmg_src_mech_cards",
                DamageSourceCategory.AbilitiesAndMythic => "dmg_src_abilities_mythic",
                _ => "dmg_src_main_weapon"
            };
        }

        private static Color GetDamageSourceColor(DamageSourceCategory cat)
        {
            return cat switch
            {
                DamageSourceCategory.MainWeapon => UIThemeConfig.TacticalCyan,
                DamageSourceCategory.TacticalTurret => UIThemeConfig.ActionAmber,
                DamageSourceCategory.Drone => new Color(0.68f, 0.44f, 1.00f, 1f),
                DamageSourceCategory.MechanicalCards => UIThemeConfig.TacticalLime,
                DamageSourceCategory.AbilitiesAndMythic => UIThemeConfig.DangerRed,
                _ => UIThemeConfig.TacticalCyan
            };
        }
    }
}
