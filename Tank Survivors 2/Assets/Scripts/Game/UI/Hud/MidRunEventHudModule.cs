using Game.Core;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Hud
{
    /// <summary>
    /// Виджет активного динамического события, крупная анимированная стрелка-указатель на краю экрана
    /// и яркий баннер-предупреждение о старте события и его награде.
    /// Строгий Zero-Allocation в Update: кэширует Camera/Canvas, char[] + SetCharArray.
    /// </summary>
    public sealed class MidRunEventHudModule
    {
        private const float AlertBannerDuration = 4.8f;
        private const float AlertBannerFadeTime = 0.55f;

        private static Sprite _cachedArrowSprite;
        private static Sprite _cachedHaloSprite;

        // Compact top status widget
        private GameObject _panelRoot;
        private RectTransform _panelRt;
        private BeveledBorder _panelBorder;
        private Image _accentStrip;
        private TMP_Text _titleText;
        private TMP_Text _goalText;
        private TMP_Text _valueText;
        private Image _progressFill;

        // Enlarged animated off-screen arrow
        private GameObject _arrowRoot;
        private RectTransform _arrowContainerRt;
        private RectTransform _arrowHaloRt;
        private Image _arrowHalo;
        private RectTransform _arrowIconRt;
        private Image _arrowIcon;
        private BeveledBorder _distPillBorder;
        private TMP_Text _distValueText;
        private TMP_Text _distUnitText;

        // Prominent event alert & reward callout banner
        private GameObject _alertRoot;
        private RectTransform _alertRt;
        private CanvasGroup _alertCg;
        private BeveledBorder _alertBorder;
        private Image _alertStripL;
        private Image _alertStripR;
        private Image _alertBadgeBg;
        private TMP_Text _alertBadgeText;
        private TMP_Text _alertActionText;
        private TMP_Text _alertRewardText;
        private float _alertTimer;
        private Color _alertAccent;
        private int _lastAlertSequence;

        private RectTransform _parentRt;
        private Canvas _rootCanvas;
        private Camera _cachedCam;

        private readonly char[] _valueChars = new char[16];
        private readonly char[] _distChars = new char[8];

        private MidRunEventType _lastType = MidRunEventType.None;
        private MidRunEventPhase _lastPhase = MidRunEventPhase.Inactive;
        private bool _lastInsideZone;
        private int _lastPercent = -1;
        private int _lastSeconds = -1;
        private int _lastMeters = -1;
        private bool _lastBossActive;
        private bool _lastPortrait;
        private string _cachedUnit = "m";

        public void Build(Transform parent)
        {
            _parentRt = parent as RectTransform;
            _rootCanvas = parent != null ? parent.GetComponentInParent<Canvas>() : null;

            BuildTopWidget(parent);
            BuildAlertBanner(parent);
            BuildOffscreenArrow(parent);
            RefreshLocalization();
            HideImmediate();
        }

        private void BuildTopWidget(Transform parent)
        {
            var panel = UIThemeConfig.CreatePanel(parent, "MidRunEventWidget", UIThemeConfig.HudPillBg, MidRunEventPalette.DropZonePrimary, false, true);
            panel.raycastTarget = false;
            _panelRoot = panel.gameObject;
            _panelRt = panel.rectTransform;
            _panelBorder = panel.GetComponent<BeveledBorder>();
            _panelRt.anchorMin = new Vector2(0.5f, 1f);
            _panelRt.anchorMax = new Vector2(0.5f, 1f);
            _panelRt.pivot = new Vector2(0.5f, 1f);
            _panelRt.anchoredPosition = new Vector2(0f, -106f);
            _panelRt.sizeDelta = new Vector2(364f, 68f);

            _accentStrip = UIThemeConfig.CreateRarityStrip(_panelRt, MidRunEventPalette.DropZonePrimary, 6f, 3f);

            _titleText = UIThemeConfig.CreateText(_panelRt, "EventTitle", "", UITypography.Body, MidRunEventPalette.DropZonePrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _titleText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleText.raycastTarget = false;
            UITypography.ApplyAutoSize(_titleText, UITypography.Body, UITypography.Caption);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 0.54f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.offsetMin = new Vector2(16f, 0f);
            _titleText.rectTransform.offsetMax = new Vector2(-12f, -4f);

            _goalText = UIThemeConfig.CreateText(_panelRt, "EventGoal", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _goalText.textWrappingMode = TextWrappingModes.NoWrap;
            _goalText.raycastTarget = false;
            _goalText.rectTransform.anchorMin = new Vector2(0f, 0.18f);
            _goalText.rectTransform.anchorMax = new Vector2(0.65f, 0.56f);
            _goalText.rectTransform.offsetMin = new Vector2(16f, 0f);
            _goalText.rectTransform.offsetMax = Vector2.zero;

            _valueText = UIThemeConfig.CreateDigitsText(_panelRt, "EventValue", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Right);
            _valueText.textWrappingMode = TextWrappingModes.NoWrap;
            _valueText.raycastTarget = false;
            _valueText.rectTransform.anchorMin = new Vector2(0.64f, 0.18f);
            _valueText.rectTransform.anchorMax = new Vector2(1f, 0.56f);
            _valueText.rectTransform.offsetMin = Vector2.zero;
            _valueText.rectTransform.offsetMax = new Vector2(-12f, 0f);

            var bar = UIThemeConfig.CreateBar(_panelRt, "EventProgressBar", UIThemeConfig.SliderTrack, MidRunEventPalette.DropZonePrimary);
            RectTransform barRt = bar.bg.rectTransform;
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.anchoredPosition = new Vector2(0f, 4f);
            barRt.sizeDelta = new Vector2(-24f, 7f);
            _progressFill = bar.fill;
            _progressFill.rectTransform.offsetMin = new Vector2(1f, 1f);
            _progressFill.rectTransform.offsetMax = new Vector2(-1f, -1f);
        }

        private void BuildAlertBanner(Transform parent)
        {
            var bg = UIThemeConfig.CreatePanel(parent, "MidRunEventAlertBanner", new Color(0.055f, 0.082f, 0.125f, 0.95f), MidRunEventPalette.DropZonePrimary, false, false);
            bg.raycastTarget = false;
            _alertRoot = bg.gameObject;
            _alertRt = bg.rectTransform;
            _alertBorder = bg.GetComponent<BeveledBorder>();
            _alertRt.anchorMin = new Vector2(0.5f, 1f);
            _alertRt.anchorMax = new Vector2(0.5f, 1f);
            _alertRt.pivot = new Vector2(0.5f, 1f);
            _alertRt.anchoredPosition = new Vector2(0f, -184f);
            _alertRt.sizeDelta = new Vector2(640f, 96f);

            _alertCg = _alertRoot.AddComponent<CanvasGroup>();
            _alertCg.blocksRaycasts = false;
            _alertCg.interactable = false;
            _alertCg.alpha = 0f;

            _alertStripL = UIThemeConfig.CreateRarityStrip(_alertRt, MidRunEventPalette.DropZonePrimary, 9f, 3f);

            _alertStripR = UIThemeConfig.CreateRarityStrip(_alertRt, MidRunEventPalette.DropZonePrimary, 9f, 3f);
            _alertStripR.rectTransform.anchorMin = new Vector2(1f, 0f);
            _alertStripR.rectTransform.anchorMax = new Vector2(1f, 1f);
            _alertStripR.rectTransform.pivot = new Vector2(1f, 0.5f);
            _alertStripR.rectTransform.offsetMin = new Vector2(-12f, 4f);
            _alertStripR.rectTransform.offsetMax = new Vector2(-3f, -4f);

            // Top mini pill badge ("СОБЫТИЕ!" / "ТРЕВОГА!")
            _alertBadgeBg = UIThemeConfig.CreatePanel(_alertRt, "AlertBadge", MidRunEventPalette.DropZonePrimary, null, false, true);
            _alertBadgeBg.raycastTarget = false;
            RectTransform bRt = _alertBadgeBg.rectTransform;
            bRt.anchorMin = new Vector2(0.5f, 1f);
            bRt.anchorMax = new Vector2(0.5f, 1f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(0f, 2f);
            bRt.sizeDelta = new Vector2(148f, 26f);

            _alertBadgeText = UIThemeConfig.CreateText(bRt, "AlertBadgeText", "", UITypography.Caption, UIThemeConfig.TextOnLight, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _alertBadgeText.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_alertBadgeText.rectTransform, 6f, 2f, 6f, 2f);

            _alertActionText = UIThemeConfig.CreateText(_alertRt, "AlertActionText", "", UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _alertActionText.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_alertActionText, UITypography.Subtitle, UITypography.Body);
            _alertActionText.rectTransform.anchorMin = new Vector2(0f, 0.46f);
            _alertActionText.rectTransform.anchorMax = new Vector2(1f, 0.88f);
            _alertActionText.rectTransform.offsetMin = new Vector2(22f, 0f);
            _alertActionText.rectTransform.offsetMax = new Vector2(-22f, 0f);

            _alertRewardText = UIThemeConfig.CreateText(_alertRt, "AlertRewardText", "", UITypography.Body, UIThemeConfig.ScrapGold, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _alertRewardText.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_alertRewardText, UITypography.Body, UITypography.Caption);
            _alertRewardText.rectTransform.anchorMin = new Vector2(0f, 0.08f);
            _alertRewardText.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            _alertRewardText.rectTransform.offsetMin = new Vector2(22f, 0f);
            _alertRewardText.rectTransform.offsetMax = new Vector2(-22f, 0f);

            _alertRoot.SetActive(false);
        }

        private void BuildOffscreenArrow(Transform parent)
        {
            var container = UIThemeConfig.CreateRect(parent, "MidRunEventArrow");
            _arrowRoot = container.gameObject;
            _arrowContainerRt = container;
            container.anchorMin = new Vector2(0.5f, 0.5f);
            container.anchorMax = new Vector2(0.5f, 0.5f);
            container.pivot = new Vector2(0.5f, 0.5f);
            container.sizeDelta = new Vector2(116f, 116f);

            // Pulsing glowing radar halo behind the arrow for unmistakable peripheral visibility
            _arrowHalo = UIThemeConfig.CreateIconImage(container, "ArrowHalo", GetOrBuildHaloSprite(), MidRunEventPalette.DropZonePrimary, new Vector2(96f, 96f));
            _arrowHalo.raycastTarget = false;
            _arrowHaloRt = _arrowHalo.rectTransform;
            _arrowHaloRt.anchorMin = new Vector2(0.5f, 0.5f);
            _arrowHaloRt.anchorMax = new Vector2(0.5f, 0.5f);
            _arrowHaloRt.pivot = new Vector2(0.5f, 0.5f);
            _arrowHaloRt.anchoredPosition = new Vector2(0f, 16f);

            // Large bold double-chevron arrow with dark contrast rim
            _arrowIcon = UIThemeConfig.CreateIconImage(container, "ArrowChevron", GetOrBuildArrowSprite(), MidRunEventPalette.DropZonePrimary, new Vector2(72f, 72f));
            _arrowIcon.raycastTarget = false;
            _arrowIconRt = _arrowIcon.rectTransform;
            _arrowIconRt.anchorMin = new Vector2(0.5f, 0.5f);
            _arrowIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            _arrowIconRt.pivot = new Vector2(0.5f, 0.5f);
            _arrowIconRt.anchoredPosition = new Vector2(0f, 16f);

            var distPill = UIThemeConfig.CreatePanel(container, "DistPill", new Color(0.055f, 0.082f, 0.125f, 0.94f), MidRunEventPalette.DropZonePrimary, false, true);
            distPill.raycastTarget = false;
            _distPillBorder = distPill.GetComponent<BeveledBorder>();
            RectTransform dRt = distPill.rectTransform;
            dRt.anchorMin = new Vector2(0.5f, 0.5f);
            dRt.anchorMax = new Vector2(0.5f, 0.5f);
            dRt.pivot = new Vector2(0.5f, 0.5f);
            dRt.anchoredPosition = new Vector2(0f, -34f);
            dRt.sizeDelta = new Vector2(88f, 30f);

            _distValueText = UIThemeConfig.CreateDigitsText(dRt, "DistVal", "0", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.Right);
            _distValueText.raycastTarget = false;
            _distValueText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _distValueText.rectTransform.anchorMax = new Vector2(0.66f, 1f);
            _distValueText.rectTransform.offsetMin = new Vector2(5f, 0f);
            _distValueText.rectTransform.offsetMax = Vector2.zero;

            _distUnitText = UIThemeConfig.CreateText(dRt, "DistUnit", "m", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _distUnitText.textWrappingMode = TextWrappingModes.NoWrap;
            _distUnitText.raycastTarget = false;
            _distUnitText.rectTransform.anchorMin = new Vector2(0.68f, 0f);
            _distUnitText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _distUnitText.rectTransform.offsetMin = new Vector2(2f, 0f);
            _distUnitText.rectTransform.offsetMax = new Vector2(-5f, 0f);
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            _lastPortrait = isPortrait;
            UpdatePanelPlacement(isPortrait, _lastBossActive);
        }

        public void RefreshLocalization()
        {
            _cachedUnit = LocalizationService.T("event_dist_unit");
            if (_distUnitText != null)
            {
                UIThemeConfig.SetDualText(_distUnitText, _cachedUnit);
            }
            _lastType = MidRunEventType.None;
            _lastPhase = MidRunEventPhase.Inactive;
            _lastPercent = -1;
            _lastSeconds = -1;
            _lastMeters = -1;
        }

        public void HideImmediate()
        {
            _lastType = MidRunEventType.None;
            _lastPhase = MidRunEventPhase.Inactive;
            _lastPercent = -1;
            _lastSeconds = -1;
            _lastMeters = -1;
            _alertTimer = 0f;
            if (_panelRoot != null && _panelRoot.activeSelf) _panelRoot.SetActive(false);
            if (_arrowRoot != null && _arrowRoot.activeSelf) _arrowRoot.SetActive(false);
            if (_alertRoot != null && _alertRoot.activeSelf) _alertRoot.SetActive(false);
            if (_alertCg != null) _alertCg.alpha = 0f;
        }

        public void Tick(RunSessionController run, bool isPortrait)
        {
            if (_panelRoot == null) return;

            TickAlertBanner(Time.unscaledDeltaTime);

            MidRunEventController3D events = run != null ? run.MidRunEvents : null;
            if (events == null || !events.IsEventActive)
            {
                if (_panelRoot.activeSelf || (_arrowRoot != null && _arrowRoot.activeSelf))
                {
                    _lastType = MidRunEventType.None;
                    _lastPhase = MidRunEventPhase.Inactive;
                    _lastPercent = -1;
                    _lastSeconds = -1;
                    _lastMeters = -1;
                    _panelRoot.SetActive(false);
                    if (_arrowRoot != null) _arrowRoot.SetActive(false);
                }
                return;
            }

            MidRunEventHudSnapshot snap = events.CurrentSnapshot;
            if (!_panelRoot.activeSelf) _panelRoot.SetActive(true);

            bool bossActive = run.HasActiveFinalBoss;
            if (bossActive != _lastBossActive || isPortrait != _lastPortrait)
            {
                _lastBossActive = bossActive;
                _lastPortrait = isPortrait;
                UpdatePanelPlacement(isPortrait, bossActive);
            }

            if (snap.AlertSequence != _lastAlertSequence && snap.AlertKind != MidRunEventAlertKind.None)
            {
                _lastAlertSequence = snap.AlertSequence;
                ShowAlertBanner(in snap);
            }

            bool phaseOrStateChanged =
                snap.EventType != _lastType ||
                snap.Phase != _lastPhase ||
                snap.PlayerInsideZone != _lastInsideZone;

            if (phaseOrStateChanged)
            {
                _lastType = snap.EventType;
                _lastPhase = snap.Phase;
                _lastInsideZone = snap.PlayerInsideZone;
                _lastPercent = -1;
                _lastSeconds = -1;
                ApplyEventStaticLabels(in snap);
            }

            if (_progressFill != null)
            {
                _progressFill.rectTransform.localScale = new Vector3(snap.Progress01, 1f, 1f);
                _progressFill.color = snap.AccentColor;
            }

            if (snap.PercentInt != _lastPercent || snap.RemainingSecondsInt != _lastSeconds)
            {
                _lastPercent = snap.PercentInt;
                _lastSeconds = snap.RemainingSecondsInt;
                WriteStatusValueChars(in snap);
            }

            UpdateOffscreenArrow(run, in snap);
        }

        private void ShowAlertBanner(in MidRunEventHudSnapshot snap)
        {
            if (_alertRoot == null) return;
            Color accent = snap.AccentColor;
            _alertAccent = accent;
            _alertTimer = AlertBannerDuration;

            if (_alertBorder != null) _alertBorder.effectColor = accent;
            if (_alertStripL != null) _alertStripL.color = accent;
            if (_alertStripR != null) _alertStripR.color = accent;
            if (_alertBadgeBg != null) _alertBadgeBg.color = accent;
            if (_alertBadgeText != null)
            {
                float lum = accent.r * 0.299f + accent.g * 0.587f + accent.b * 0.114f;
                _alertBadgeText.color = lum > 0.52f ? UIThemeConfig.TextOnLight : UIThemeConfig.TextPrimary;
            }

            bool isOverloadStarted = snap.AlertKind == MidRunEventAlertKind.OverloadStarted;
            UIThemeConfig.SetDualText(_alertBadgeText, LocalizationService.T(isOverloadStarted ? "event_alert_overload_badge" : "event_alert_badge"));

            string actionKey;
            string rewardKey;
            ResolveAlertKeys(in snap, out actionKey, out rewardKey);

            UIThemeConfig.SetDualText(_alertActionText, LocalizationService.T(actionKey));
            UIThemeConfig.SetDualText(_alertRewardText, LocalizationService.T(rewardKey));
            if (_alertRewardText != null)
            {
                _alertRewardText.color = isOverloadStarted ? MidRunEventPalette.OverloadOrange : UIThemeConfig.ScrapGold;
            }

            if (_alertCg != null) _alertCg.alpha = 1f;
            if (_alertRt != null) _alertRt.localScale = new Vector3(1.14f, 1.14f, 1f);
            _alertRoot.SetActive(true);
        }

        private static void ResolveAlertKeys(in MidRunEventHudSnapshot snap, out string actionKey, out string rewardKey)
        {
            switch (snap.AlertKind)
            {
                case MidRunEventAlertKind.DropZoneSpawn:
                    actionKey = "event_alert_dz_action";
                    rewardKey = snap.RewardIsStockTank
                        ? "event_alert_dz_reward_stock"
                        : (snap.RewardIsEpicPlus ? "event_alert_dz_reward_epic" : "event_alert_dz_reward_rare");
                    break;

                case MidRunEventAlertKind.CourierSpawn:
                    actionKey = "event_alert_cr_action";
                    if (!snap.RewardDronesUnlocked)
                    {
                        rewardKey = snap.RewardNoRepairs ? "event_alert_cr_reward_noshards_noheal" : "event_alert_cr_reward_noshards";
                    }
                    else if (snap.RewardIsHighTierShards)
                    {
                        rewardKey = snap.RewardNoRepairs ? "event_alert_cr_reward_shards_high_noheal" : "event_alert_cr_reward_shards_high";
                    }
                    else
                    {
                        rewardKey = snap.RewardNoRepairs ? "event_alert_cr_reward_shards_low_noheal" : "event_alert_cr_reward_shards_low";
                    }
                    break;

                case MidRunEventAlertKind.OverloadStarted:
                    actionKey = "event_alert_ov_started_action";
                    rewardKey = snap.RewardIsStockTank ? "event_alert_ov_started_reward_stock" : "event_alert_ov_started_reward";
                    break;

                default:
                    actionKey = "event_alert_ov_action";
                    rewardKey = snap.RewardIsStockTank ? "event_alert_ov_reward_stock" : "event_alert_ov_reward_epic";
                    break;
            }
        }

        private void TickAlertBanner(float dt)
        {
            if (_alertTimer <= 0f || _alertRoot == null || !_alertRoot.activeSelf) return;
            _alertTimer -= dt;
            if (_alertTimer <= 0f)
            {
                _alertTimer = 0f;
                _alertRoot.SetActive(false);
                if (_alertCg != null) _alertCg.alpha = 0f;
                return;
            }

            float elapsed = AlertBannerDuration - _alertTimer;
            if (_alertRt != null)
            {
                float s = elapsed < 0.24f ? Mathf.Lerp(1.14f, 1.0f, elapsed / 0.24f) : 1.0f;
                _alertRt.localScale = new Vector3(s, s, 1f);
            }

            if (_alertBorder != null)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(elapsed * 9.0f);
                _alertBorder.effectColor = new Color(_alertAccent.r, _alertAccent.g, _alertAccent.b, pulse);
            }

            if (_alertCg != null)
            {
                _alertCg.alpha = _alertTimer < AlertBannerFadeTime ? Mathf.Clamp01(_alertTimer / AlertBannerFadeTime) : 1f;
            }
        }

        private void UpdatePanelPlacement(bool isPortrait, bool bossActive)
        {
            if (_panelRt != null)
            {
                float y = bossActive
                    ? (isPortrait ? -170f : -178f)
                    : (isPortrait ? -102f : -106f);
                _panelRt.anchoredPosition = new Vector2(0f, y);
                _panelRt.sizeDelta = new Vector2(isPortrait ? 316f : 364f, isPortrait ? 62f : 68f);
            }

            if (_alertRt != null)
            {
                float ay = bossActive
                    ? (isPortrait ? -246f : -262f)
                    : (isPortrait ? -180f : -190f);
                _alertRt.anchoredPosition = new Vector2(0f, ay);
                _alertRt.sizeDelta = new Vector2(isPortrait ? 464f : 640f, isPortrait ? 92f : 96f);
            }
        }

        private void ApplyEventStaticLabels(in MidRunEventHudSnapshot snap)
        {
            Color c = snap.AccentColor;
            if (_panelBorder != null) _panelBorder.effectColor = c;
            if (_accentStrip != null) _accentStrip.color = c;
            if (_titleText != null) _titleText.color = c;
            if (_arrowIcon != null) _arrowIcon.color = c;
            if (_distPillBorder != null) _distPillBorder.effectColor = c;

            string titleKey;
            string goalKey;
            switch (snap.EventType)
            {
                case MidRunEventType.DropZone:
                    titleKey = "event_dropzone_title";
                    goalKey = snap.PlayerInsideZone ? "event_dropzone_hold_status" : "event_dropzone_status";
                    break;
                case MidRunEventType.LootCourier:
                    titleKey = "event_courier_title";
                    goalKey = "event_courier_status";
                    break;
                default:
                    titleKey = "event_overload_title";
                    goalKey = snap.Phase == MidRunEventPhase.OverloadRunning
                        ? "event_overload_active_status"
                        : (snap.PlayerInsideZone ? "event_overload_arm_status" : "event_overload_wait_status");
                    break;
            }

            UIThemeConfig.SetDualText(_titleText, LocalizationService.T(titleKey));
            UIThemeConfig.SetDualText(_goalText, StripFormatPlaceholders(LocalizationService.T(goalKey)));
        }

        private static string StripFormatPlaceholders(string template)
        {
            if (string.IsNullOrEmpty(template)) return string.Empty;
            int colon = template.IndexOf(':');
            if (colon > 0) return template.Substring(0, colon);
            return template;
        }

        private void WriteStatusValueChars(in MidRunEventHudSnapshot snap)
        {
            if (_valueText == null) return;
            int len = 0;

            if (snap.EventType == MidRunEventType.DropZone ||
                (snap.EventType == MidRunEventType.OverloadTerminal && snap.Phase == MidRunEventPhase.OverloadWaiting && snap.PlayerInsideZone))
            {
                AppendInt(_valueChars, ref len, snap.PercentInt);
                _valueChars[len++] = '%';
                if (snap.EventType == MidRunEventType.DropZone)
                {
                    _valueChars[len++] = ' ';
                    _valueChars[len++] = ' ';
                    AppendMmSs(_valueChars, ref len, snap.RemainingSecondsInt);
                }
            }
            else if (snap.EventType == MidRunEventType.OverloadTerminal && snap.Phase == MidRunEventPhase.OverloadRunning)
            {
                _valueChars[len++] = 'x';
                _valueChars[len++] = '2';
                _valueChars[len++] = ' ';
                AppendMmSs(_valueChars, ref len, snap.RemainingSecondsInt);
            }
            else
            {
                AppendMmSs(_valueChars, ref len, snap.RemainingSecondsInt);
            }

            _valueText.SetCharArray(_valueChars, 0, len);
        }

        private static void AppendMmSs(char[] buf, ref int len, int totalSeconds)
        {
            if (totalSeconds < 0) totalSeconds = 0;
            int m = totalSeconds / 60;
            if (m > 99) m = 99;
            int s = totalSeconds % 60;
            buf[len++] = (char)('0' + (m / 10));
            buf[len++] = (char)('0' + (m % 10));
            buf[len++] = ':';
            buf[len++] = (char)('0' + (s / 10));
            buf[len++] = (char)('0' + (s % 10));
        }

        private void UpdateOffscreenArrow(RunSessionController run, in MidRunEventHudSnapshot snap)
        {
            if (_arrowRoot == null || _parentRt == null) return;

            if (_cachedCam == null)
            {
                _cachedCam = run.CameraRig != null ? run.CameraRig.CameraComponent : null;
            }
            if (_cachedCam == null)
            {
                if (_arrowRoot.activeSelf) _arrowRoot.SetActive(false);
                return;
            }

            Vector3 targetWorld = snap.WorldPosition;
            targetWorld.y = 1.6f;
            Vector3 screenPos = _cachedCam.WorldToScreenPoint(targetWorld);
            Rect pxRect = _cachedCam.pixelRect;

            bool isBehind = screenPos.z < 0f;
            if (isBehind)
            {
                float cx = pxRect.xMin + pxRect.width * 0.5f;
                float cy = pxRect.yMin + pxRect.height * 0.5f;
                screenPos.x = cx - (screenPos.x - cx);
                screenPos.y = cy - (screenPos.y - cy);
            }

            const float visMargin = 20f;
            bool onScreen = !isBehind &&
                            screenPos.x >= pxRect.xMin + visMargin &&
                            screenPos.x <= pxRect.xMax - visMargin &&
                            screenPos.y >= pxRect.yMin + visMargin &&
                            screenPos.y <= pxRect.yMax - visMargin;

            if (onScreen)
            {
                if (_arrowRoot.activeSelf) _arrowRoot.SetActive(false);
                return;
            }

            if (!_arrowRoot.activeSelf) _arrowRoot.SetActive(true);

            float centerX = pxRect.xMin + pxRect.width * 0.5f;
            float centerY = pxRect.yMin + pxRect.height * 0.5f;
            float dx = screenPos.x - centerX;
            float dy = screenPos.y - centerY;
            if (dx * dx + dy * dy < 0.0001f) dy = 1f;

            float padSide = 74f;
            float padTop = 88f;
            float padBottom = 118f;
            float minX = pxRect.xMin + padSide;
            float maxX = pxRect.xMax - padSide;
            float minY = pxRect.yMin + padBottom;
            float maxY = pxRect.yMax - padTop;

            float halfW = Mathf.Max(20f, (maxX - minX) * 0.5f);
            float halfH = Mathf.Max(20f, (maxY - minY) * 0.5f);
            float midX = (minX + maxX) * 0.5f;
            float midY = (minY + maxY) * 0.5f;

            float rx = Mathf.Abs(dx) > 0.0001f ? halfW / Mathf.Abs(dx) : float.MaxValue;
            float ry = Mathf.Abs(dy) > 0.0001f ? halfH / Mathf.Abs(dy) : float.MaxValue;
            float t = Mathf.Min(rx, ry);

            float dirLen = Mathf.Sqrt(dx * dx + dy * dy);
            float ndx = dx / dirLen;
            float ndy = dy / dirLen;
            float bob = Mathf.Sin(Time.unscaledTime * 7.5f) * 6.0f;

            Vector2 clampedScreen = new Vector2(
                Mathf.Clamp(midX + dx * t + ndx * bob, minX - 6f, maxX + 6f),
                Mathf.Clamp(midY + dy * t + ndy * bob, minY - 6f, maxY + 6f));

            Camera uiCam = (_rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? _rootCanvas.worldCamera
                : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_parentRt, clampedScreen, uiCam, out Vector2 localPt))
            {
                _arrowContainerRt.anchoredPosition = localPt;
            }

            float pulse = 1.0f + 0.14f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f));
            if (_arrowIconRt != null)
            {
                float angleDeg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                _arrowIconRt.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
                _arrowIconRt.localScale = new Vector3(pulse, pulse, 1f);
            }
            if (_arrowHaloRt != null && _arrowHalo != null)
            {
                float haloScale = 0.92f + 0.28f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f));
                _arrowHaloRt.localScale = new Vector3(haloScale, haloScale, 1f);
                Color ac = snap.AccentColor;
                _arrowHalo.color = new Color(ac.r, ac.g, ac.b, 0.26f + 0.16f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f)));
            }

            Transform playerTr = run.TankMovement != null ? run.TankMovement.transform : null;
            if (playerTr != null && _distValueText != null)
            {
                Vector3 delta = snap.WorldPosition - playerTr.position;
                delta.y = 0f;
                int meters = Mathf.Max(0, Mathf.RoundToInt(delta.magnitude));
                if (meters != _lastMeters)
                {
                    _lastMeters = meters;
                    int dLen = 0;
                    AppendInt(_distChars, ref dLen, meters);
                    _distValueText.SetCharArray(_distChars, 0, dLen);
                }
            }
        }

        private static void AppendInt(char[] buf, ref int len, int val)
        {
            if (val < 0) val = 0;
            if (val >= 1000) buf[len++] = (char)('0' + ((val / 1000) % 10));
            if (val >= 100) buf[len++] = (char)('0' + ((val / 100) % 10));
            if (val >= 10) buf[len++] = (char)('0' + ((val / 10) % 10));
            buf[len++] = (char)('0' + (val % 10));
        }

        private static Sprite GetOrBuildArrowSprite()
        {
            if (_cachedArrowSprite != null) return _cachedArrowSprite;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[s * s];

            // High-contrast double-chevron arrow pointing RIGHT (+X) with dark outline
            for (int y = 0; y < s; y++)
            {
                float ny = (y / (float)(s - 1)) * 2f - 1f;
                float ay = Mathf.Abs(ny);
                for (int x = 0; x < s; x++)
                {
                    float nx = (x / (float)(s - 1)) * 2f - 1f;

                    bool outerHead = nx <= 0.90f && nx >= -0.45f && ay <= (0.90f - nx) * 0.62f;
                    bool innerNotch = nx < 0.08f && ay <= (0.08f - nx) * 0.72f;
                    bool primary = outerHead && !innerNotch;

                    // Secondary trailing chevron
                    bool secOuter = nx <= 0.05f && nx >= -0.88f && ay <= (0.05f - nx) * 0.62f;
                    bool secNotch = nx < -0.35f && ay <= (-0.35f - nx) * 0.75f;
                    bool secondary = secOuter && !secNotch && !primary;

                    // Dark contrast outline around primary chevron
                    bool outlineHead = nx <= 0.98f && nx >= -0.55f && ay <= (0.98f - nx) * 0.64f;
                    bool outlineNotch = nx < -0.02f && ay <= (-0.02f - nx) * 0.74f;
                    bool outline = outlineHead && !outlineNotch;

                    if (primary)
                    {
                        px[y * s + x] = new Color32(255, 255, 255, 255);
                    }
                    else if (secondary)
                    {
                        px[y * s + x] = new Color32(255, 255, 255, 195);
                    }
                    else if (outline)
                    {
                        px[y * s + x] = new Color32(10, 14, 22, 235);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _cachedArrowSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return _cachedArrowSprite;
        }

        private static Sprite GetOrBuildHaloSprite()
        {
            if (_cachedHaloSprite != null) return _cachedHaloSprite;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y / (float)(s - 1)) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x / (float)(s - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    if (d <= 1f)
                    {
                        float a = Mathf.Clamp01(1f - d);
                        float ringBoost = (d >= 0.72f && d <= 0.96f) ? 0.55f : 0f;
                        byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(a * a * 0.75f + ringBoost * (1f - Mathf.Abs(d - 0.84f) / 0.14f)) * 255f);
                        px[y * s + x] = new Color32(255, 255, 255, alpha);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _cachedHaloSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return _cachedHaloSprite;
        }
    }
}
