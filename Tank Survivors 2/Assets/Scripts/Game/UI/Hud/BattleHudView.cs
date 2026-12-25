using Game.Core;
using Game.Data;
using Game.Meta;
using Game.Tank;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Hud
{
    /// <summary>
    /// Воздушный дружелюбный боевой HUD без тяжёлых прямоугольных коробок:
    /// - Скруглённая полоса XP сверху и капсула HP + бейдж уровня слева сверху
    /// - Компактные вертикальные плашки 3 модулей танка с иконкой и цветом редкости
    /// - Лёгкая капсула таймера (Bulatov + AtariFont) и счёта по центру
    /// - Полоса Босса и сочная кнопка мифического навыка.
    /// </summary>
    public sealed class BattleHudView : MonoBehaviour
    {
        private GameObject _root;

        private UnityEngine.UI.Image _hpFill;
        private TMP_Text _hpText;
        private UnityEngine.UI.Image _xpFill;
        private TMP_Text _levelText;
        private TMP_Text _timerText;
        private TMP_Text _killsScoreText;

        private readonly BeveledBorder[] _slotOutlines = new BeveledBorder[3];
        private readonly UnityEngine.UI.Image[] _slotStrips = new UnityEngine.UI.Image[3];
        private readonly UnityEngine.UI.Image[] _slotIconBgs = new UnityEngine.UI.Image[3];
        private readonly UnityEngine.UI.Image[] _slotIcons = new UnityEngine.UI.Image[3];
        private readonly TMP_Text[] _slotLabels = new TMP_Text[3];

        private GameObject _bossBarRoot;
        private TMP_Text _bossNameText;
        private TMP_Text _bossTimerText;
        private UnityEngine.UI.Image _bossHpFill;
        private TMP_Text _bossCoresText;
        private readonly char[] _bossTimerChars = { '0', '0', ':', '0', '0' };
        private int _lastBossTimerSeconds = -1;
        private bool _bossTimerVisible;
        private bool _bossTimerUrgent;

        private GameObject _mythicBtnRoot;
        private UnityEngine.UI.Button _mythicBtn;
        private UnityEngine.UI.Image _mythicFill;
        private TMP_Text _mythicLabel;
        private int _lastMythicVisualState = -1;
        private int _lastMythicSeconds = -1;

        // Активная тактическая способность класса корпуса (Zero-Allocation в Update)
        private GameObject _hullAbilityRoot;
        private RectTransform _hullAbilityRt;
        private UnityEngine.UI.Button _hullAbilityBtn;
        private UnityEngine.UI.Image _hullAbilityBg;
        private BeveledBorder _hullAbilityBorder;
        private UnityEngine.UI.Image _hullAbilityCdOverlay;
        private UnityEngine.UI.Image _hullAbilityIcon;
        private TMP_Text _hullAbilityNameText;
        private TMP_Text _hullAbilityStatusText;
        private HullLocomotionType _displayedHullClass = (HullLocomotionType)(-1);
        private int _lastHullCdTenths = int.MinValue;
        private bool _lastHullAbilityReady;
        private bool _lastHullAbilityMobile;
        private readonly char[] _hullCdChars = new char[6];

        // Компактный бейдж серии убийств Kill Streak (Zero-Allocation в Update)
        private GameObject _streakRoot;
        private RectTransform _streakRt;
        private CanvasGroup _streakCg;
        private BeveledBorder _streakBorder;
        private TMP_Text _streakTitleText;
        private TMP_Text _streakCountText;
        private UnityEngine.UI.Image _streakTimerFill;
        private int _lastDisplayedStreak = -1;
        private int _lastDisplayedStreakTier = -1;
        private float _streakPulseTimer;
        private float _streakAlpha;
        private readonly char[] _streakChars = new char[8];

        private TMP_Text _pauseBtnText;

        // Компактный виджет динамических событий и стрелка-указатель на краю экрана
        private readonly MidRunEventHudModule _midRunEventHud = new MidRunEventHudModule();

        // Компактная плашка активного испытания (0 аллокаций в Update)
        private GameObject _challengeBadgeRoot;
        private RectTransform _challengeBadgeRt;
        private TMP_Text _challengeTitleText;
        private TMP_Text _challengeConditionText;
        private readonly char[] _challengeProgressChars = { '0', '/', '2' };

        // Микро-бейдж Уровня угрозы II / III рядом с таймером
        private GameObject _threatBadgeRoot;
        private RectTransform _threatBadgeRt;
        private BeveledBorder _threatBadgeBorder;
        private Image _threatBadgeBg;
        private TMP_Text _threatBadgeLabel;

        // Компактный ряд бейджей активных синергий сборки и ненавязчивый тост на 2.5с
        private const int MaxSynergyPills = (int)BuildSynergyId.Count;
        private RectTransform _synergyRowRt;
        private readonly GameObject[] _synergyPillRoots = new GameObject[MaxSynergyPills];
        private readonly RectTransform[] _synergyPillRts = new RectTransform[MaxSynergyPills];
        private readonly BeveledBorder[] _synergyPillBorders = new BeveledBorder[MaxSynergyPills];
        private readonly TMP_Text[] _synergyPillLabels = new TMP_Text[MaxSynergyPills];
        private GameObject _synergyToastRoot;
        private RectTransform _synergyToastRt;
        private CanvasGroup _synergyToastCg;
        private BeveledBorder _synergyToastBorder;
        private TMP_Text _synergyToastTitle;
        private TMP_Text _synergyToastBonus;
        private float _synergyToastTimer;
        private const float SynergyToastDuration = 2.5f;
        private const float SynergyToastFade = 0.45f;

        // Неблокирующая подсказка управления для 1-го боя (0 аллокаций в Update)
        private GameObject _tutHintRoot;
        private RectTransform _tutHintRt;
        private CanvasGroup _tutHintCg;
        private TMP_Text _tutHintControlsText;
        private TMP_Text _tutHintGoalText;
        private bool _tutHintActive;
        private float _tutHintElapsed;
        private bool _tutHintMoved;
        private float _tutHintFiredSeconds;
        private bool _tutHintEarlyFade;
        private float _tutHintFadeElapsed;
        private const float TutHintMaxDuration = 7.0f;
        private const float TutHintFadeDuration = 0.6f;
        private const float TutHintEarlyFireThreshold = 1.5f;

        private RectTransform _xpRt;
        private RectTransform _levelRt;
        private RectTransform _hpRt;
        private readonly RectTransform[] _slotRts = new RectTransform[3];
        private RectTransform _topCenterRt;
        private RectTransform _bossRt;
        private RectTransform _pauseRt;
        private RectTransform _mythicRt;

        public void Build(Transform parent)
        {
            _root = gameObject;

            // 1. Изящная полоса XP по верхнему краю
            var xpBar = UIThemeConfig.CreateBar(transform, "XpBar", UIThemeConfig.SliderTrack, UIThemeConfig.TacticalCyan);
            _xpRt = xpBar.bg.rectTransform;
            _xpRt.anchorMin = new Vector2(0f, 1f);
            _xpRt.anchorMax = new Vector2(1f, 1f);
            _xpRt.pivot = new Vector2(0.5f, 1f);
            _xpRt.anchoredPosition = new Vector2(0f, -6f);
            _xpRt.sizeDelta = new Vector2(-32f, 14f);
            _xpFill = xpBar.fill;

            // 2. Бейдж уровня + скруглённая капсула HP (слева сверху, без громоздкой коробки)
            var lvlPill = UIThemeConfig.CreatePanel(transform, "LevelPill", UIThemeConfig.HudPillBg, UIThemeConfig.TacticalCyan, false, true);
            _levelRt = lvlPill.rectTransform;
            _levelRt.anchorMin = new Vector2(0f, 1f);
            _levelRt.anchorMax = new Vector2(0f, 1f);
            _levelRt.pivot = new Vector2(0f, 1f);
            _levelRt.anchoredPosition = new Vector2(20f, -28f);
            _levelRt.sizeDelta = new Vector2(104f, 36f);

            _levelText = UIThemeConfig.CreateText(_levelRt, "LevelBadge", "УР. 1", UITypography.Body, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UITypography.ApplyAutoSize(_levelText, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_levelText.rectTransform, 6f, 2f, 6f, 2f);

            var hpBar = UIThemeConfig.CreateBar(transform, "HpBar", UIThemeConfig.SliderTrack, UIThemeConfig.HpGreen);
            _hpRt = hpBar.bg.rectTransform;
            _hpRt.anchorMin = new Vector2(0f, 1f);
            _hpRt.anchorMax = new Vector2(0f, 1f);
            _hpRt.pivot = new Vector2(0f, 1f);
            _hpRt.anchoredPosition = new Vector2(132f, -28f);
            _hpRt.sizeDelta = new Vector2(256f, 36f);
            _hpFill = hpBar.fill;

            _hpText = UIThemeConfig.CreateDigitsText(hpBar.bg.transform, "HpValue", "110 / 110", UITypography.Body, Color.white);
            UITypography.ApplyAutoSize(_hpText, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_hpText.rectTransform);

            // 3. Компактные воздушные капсулы 3 модулей (вертикально под полосой HP)
            for (int i = 0; i < 3; i++)
            {
                var pill = UIThemeConfig.CreatePanel(transform, "PartSlot_" + i, UIThemeConfig.HudPillBg, UIThemeConfig.BorderSubtle, false, true);
                var rt = pill.rectTransform;
                _slotRts[i] = rt;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(20f, -72f - i * 42f);
                rt.sizeDelta = new Vector2(248f, 36f);

                _slotOutlines[i] = pill.GetComponent<BeveledBorder>();
                _slotStrips[i] = UIThemeConfig.CreateRarityStrip(rt, UIThemeConfig.TextSecondary);

                var iconBg = UIThemeConfig.CreatePanel(rt, "IconPlate", UIThemeConfig.SurfaceElevated, UIThemeConfig.BorderSubtle, false, true);
                var ibRt = iconBg.rectTransform;
                ibRt.anchorMin = new Vector2(0f, 0.5f);
                ibRt.anchorMax = new Vector2(0f, 0.5f);
                ibRt.pivot = new Vector2(0f, 0.5f);
                ibRt.anchoredPosition = new Vector2(10f, 0f);
                ibRt.sizeDelta = new Vector2(32f, 32f);
                _slotIconBgs[i] = iconBg;

                var iconImg = UIThemeConfig.CreateIconImage(ibRt, "PartIcon", null, Color.white, new Vector2(30f, 30f));
                iconImg.preserveAspect = true;
                UIThemeConfig.StretchFull(iconImg.rectTransform, 1f, 1f, 1f, 1f);
                _slotIcons[i] = iconImg;

                var lbl = UIThemeConfig.CreateText(rt, "Label", "", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                UITypography.ApplyAutoSize(lbl, UITypography.Body, UITypography.Caption);
                lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                lbl.rectTransform.offsetMin = new Vector2(46f, 3f);
                lbl.rectTransform.offsetMax = new Vector2(-10f, -3f);
                _slotLabels[i] = lbl;
            }

            // 4. Верх центр: лёгкая полупрозрачная капсула Таймера и Счёта
            var topCenter = UIThemeConfig.CreatePanel(transform, "HudTopCenter", UIThemeConfig.HudPillBg, UIThemeConfig.BorderSubtle, false, true).rectTransform;
            _topCenterRt = topCenter;
            topCenter.anchorMin = new Vector2(0.5f, 1f);
            topCenter.anchorMax = new Vector2(0.5f, 1f);
            topCenter.pivot = new Vector2(0.5f, 1f);
            topCenter.anchoredPosition = new Vector2(0f, -28f);
            topCenter.sizeDelta = new Vector2(356f, 70f);

            _timerText = UIThemeConfig.CreateText(topCenter, "Timer", "07:30", UITypography.Subtitle, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _timerText.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_timerText, UITypography.Subtitle, UITypography.Body);
            _timerText.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            _timerText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _timerText.rectTransform.offsetMin = new Vector2(12f, 0f);
            _timerText.rectTransform.offsetMax = new Vector2(-12f, -4f);

            _killsScoreText = UIThemeConfig.CreateText(topCenter, "KillsScore", "0", UITypography.Body, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center);
            _killsScoreText.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_killsScoreText, UITypography.Body, UITypography.Caption);
            _killsScoreText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _killsScoreText.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            _killsScoreText.rectTransform.offsetMin = new Vector2(12f, 4f);
            _killsScoreText.rectTransform.offsetMax = new Vector2(-12f, 0f);

            // 4b. Микро-бейдж Уровня угрозы II / III рядом с таймером
            var threatPill = UIThemeConfig.CreatePanel(transform, "ThreatLevelMicroBadge", UIThemeConfig.HudPillBg, UIThemeConfig.ActionAmber, false, true);
            threatPill.raycastTarget = false;
            _threatBadgeRoot = threatPill.gameObject;
            _threatBadgeBg = threatPill;
            _threatBadgeBorder = threatPill.GetComponent<BeveledBorder>();
            _threatBadgeRt = threatPill.rectTransform;
            _threatBadgeRt.anchorMin = new Vector2(0.5f, 1f);
            _threatBadgeRt.anchorMax = new Vector2(0.5f, 1f);
            _threatBadgeRt.pivot = new Vector2(1f, 1f);
            _threatBadgeRt.anchoredPosition = new Vector2(-190f, -28f);
            _threatBadgeRt.sizeDelta = new Vector2(126f, 34f);

            _threatBadgeLabel = UIThemeConfig.CreateText(_threatBadgeRt, "ThreatLabel", "", UITypography.Caption, UIThemeConfig.ActionAmber, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _threatBadgeLabel.raycastTarget = false;
            _threatBadgeLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UIThemeConfig.StretchFull(_threatBadgeLabel.rectTransform, 8f, 2f, 8f, 2f);
            _threatBadgeRoot.SetActive(false);

            // 5. Полоса Финального босса под капсулой таймера
            var bossPanel = UIThemeConfig.CreatePanel(transform, "BossHealthBar", UIThemeConfig.SurfaceDark, UIThemeConfig.DangerRed, false);
            _bossBarRoot = bossPanel.gameObject;
            var bossRt = bossPanel.rectTransform;
            _bossRt = bossRt;
            bossRt.anchorMin = new Vector2(0.5f, 1f);
            bossRt.anchorMax = new Vector2(0.5f, 1f);
            bossRt.pivot = new Vector2(0.5f, 1f);
            bossRt.anchoredPosition = new Vector2(0f, -106f);
            bossRt.sizeDelta = new Vector2(540f, 64f);

            _bossNameText = UIThemeConfig.CreateText(bossRt, "BossName", "BOSS", UITypography.Body, UIThemeConfig.DangerRed, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _bossNameText.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_bossNameText, UITypography.Body, UITypography.Caption);
            _bossNameText.rectTransform.anchorMin = new Vector2(0f, 0.54f);
            _bossNameText.rectTransform.anchorMax = new Vector2(0.56f, 1f);
            _bossNameText.rectTransform.offsetMin = new Vector2(14f, 0f);
            _bossNameText.rectTransform.offsetMax = new Vector2(0f, -4f);

            _bossTimerText = UIThemeConfig.CreateDigitsText(bossRt, "BossTimer", "00:00", UITypography.Body, UIThemeConfig.ActionAmber, TextAlignmentOptions.Center);
            _bossTimerText.textWrappingMode = TextWrappingModes.NoWrap;
            _bossTimerText.rectTransform.anchorMin = new Vector2(0.56f, 0.54f);
            _bossTimerText.rectTransform.anchorMax = new Vector2(0.78f, 1f);
            _bossTimerText.rectTransform.offsetMin = Vector2.zero;
            _bossTimerText.rectTransform.offsetMax = new Vector2(0f, -4f);
            _bossTimerText.gameObject.SetActive(false);

            _bossCoresText = UIThemeConfig.CreateText(bossRt, "BossCores", "", UITypography.Caption, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Right, true, FontStyles.Bold);
            _bossCoresText.rectTransform.anchorMin = new Vector2(0.78f, 0.54f);
            _bossCoresText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _bossCoresText.rectTransform.offsetMin = Vector2.zero;
            _bossCoresText.rectTransform.offsetMax = new Vector2(-14f, -4f);

            var bossBar = UIThemeConfig.CreateBar(bossRt, "BossHpFill", UIThemeConfig.SliderTrack, UIThemeConfig.DangerRed);
            bossBar.bg.rectTransform.anchorMin = new Vector2(0f, 0f);
            bossBar.bg.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            bossBar.bg.rectTransform.offsetMin = new Vector2(14f, 8f);
            bossBar.bg.rectTransform.offsetMax = new Vector2(-14f, -2f);
            _bossHpFill = bossBar.fill;
            _bossBarRoot.SetActive(false);

            // 6. Кнопка Паузы справа сверху
            var pauseTuple = UIThemeConfig.CreateButton(transform, "PauseButton", LocalizationService.T("hud_pause"), UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderButton);
            UITypography.ApplyAutoSize(pauseTuple.label, UITypography.Body, UITypography.Caption);
            var pRt = pauseTuple.button.GetComponent<RectTransform>();
            _pauseRt = pRt;
            pRt.anchorMin = new Vector2(1f, 1f);
            pRt.anchorMax = new Vector2(1f, 1f);
            pRt.pivot = new Vector2(1f, 1f);
            pRt.anchoredPosition = new Vector2(-20f, -28f);
            pRt.sizeDelta = new Vector2(138f, 52f);
            _pauseBtnText = pauseTuple.label;
            pauseTuple.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                if (GameBootstrapper.Instance != null && GameBootstrapper.Instance.CurrentState == AppState.Playing)
                    GameBootstrapper.Instance.SetAppState(AppState.Paused);
            });

            // 6b. Компактная плашка активного испытания (справа под кнопкой Паузы, не перекрывает таймер, босс-бар и стики-баннеры)
            var chPanel = UIThemeConfig.CreatePanel(transform, "ActiveChallengePill", UIThemeConfig.HudPillBg, new Color(0.56f, 0.42f, 1.00f, 1f), false, true);
            _challengeBadgeRoot = chPanel.gameObject;
            _challengeBadgeRt = chPanel.rectTransform;
            _challengeBadgeRt.anchorMin = new Vector2(1f, 1f);
            _challengeBadgeRt.anchorMax = new Vector2(1f, 1f);
            _challengeBadgeRt.pivot = new Vector2(1f, 1f);
            _challengeBadgeRt.anchoredPosition = new Vector2(-20f, -90f);
            _challengeBadgeRt.sizeDelta = new Vector2(256f, 60f);

            var chStrip = UIThemeConfig.CreateRarityStrip(_challengeBadgeRt, new Color(0.68f, 0.52f, 1f, 1f), 5f, 3f);
            chStrip.gameObject.name = "ChallengeAccentStrip";

            _challengeTitleText = UIThemeConfig.CreateText(_challengeBadgeRt, "ChallengeTitle", "", UITypography.Caption, UIThemeConfig.ScrapGold, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _challengeTitleText.textWrappingMode = TextWrappingModes.NoWrap;
            _challengeTitleText.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            _challengeTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _challengeTitleText.rectTransform.offsetMin = new Vector2(14f, 0f);
            _challengeTitleText.rectTransform.offsetMax = new Vector2(-10f, -4f);

            _challengeConditionText = UIThemeConfig.CreateText(_challengeBadgeRt, "ChallengeProgress", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _challengeConditionText.textWrappingMode = TextWrappingModes.NoWrap;
            _challengeConditionText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _challengeConditionText.rectTransform.anchorMax = new Vector2(1f, 0.52f);
            _challengeConditionText.rectTransform.offsetMin = new Vector2(14f, 4f);
            _challengeConditionText.rectTransform.offsetMax = new Vector2(-10f, 0f);
            _challengeBadgeRoot.SetActive(false);

            // 7. Крупная кнопка мифического навыка справа снизу (поднята выше зоны нижнего стики-баннера)
            var mythTuple = UIThemeConfig.CreateButton(transform, "MythicActiveButton", LocalizationService.T("mythic_ready"), UIThemeConfig.DangerRed, Color.white, UITypography.Body);
            _mythicBtnRoot = mythTuple.button.gameObject;
            _mythicBtn = mythTuple.button;
            _mythicFill = mythTuple.bg;
            _mythicLabel = mythTuple.label;
            var mRt = _mythicBtnRoot.GetComponent<RectTransform>();
            _mythicRt = mRt;
            mRt.anchorMin = new Vector2(1f, 0f);
            mRt.anchorMax = new Vector2(1f, 0f);
            mRt.pivot = new Vector2(1f, 0f);
            mRt.anchoredPosition = new Vector2(-24f, 84f);
            mRt.sizeDelta = new Vector2(160f, 104f);
            _mythicBtn.onClick.AddListener(() => RunSessionController.Instance?.TriggerActiveMythicButton());
            _mythicBtnRoot.SetActive(false);

            BuildHullAbilityWidget();
            BuildKillStreakBadge();
            BuildSynergyWidgets();
            _midRunEventHud.Build(transform);

            // 8. Неблокирующая подсказка управления для 1-го боя (внизу по центру, raycastTarget = false)
            var tutPanel = UIThemeConfig.CreatePanel(transform, "NonBlockingTutorialHint", UIThemeConfig.HudPillBg, UIThemeConfig.TacticalCyan, false, true);
            tutPanel.raycastTarget = false;
            _tutHintRoot = tutPanel.gameObject;
            _tutHintRt = tutPanel.rectTransform;
            _tutHintRt.anchorMin = new Vector2(0.5f, 0f);
            _tutHintRt.anchorMax = new Vector2(0.5f, 0f);
            _tutHintRt.pivot = new Vector2(0.5f, 0f);
            _tutHintRt.anchoredPosition = new Vector2(0f, 108f);
            _tutHintRt.sizeDelta = new Vector2(680f, 80f);

            _tutHintCg = _tutHintRoot.AddComponent<CanvasGroup>();
            _tutHintCg.blocksRaycasts = false;
            _tutHintCg.interactable = false;
            _tutHintCg.alpha = 1f;

            _tutHintControlsText = UIThemeConfig.CreateText(_tutHintRt, "ControlsText", "", UITypography.Body, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _tutHintControlsText.raycastTarget = false;
            UITypography.ApplyAutoSize(_tutHintControlsText, UITypography.Body, UITypography.Caption);
            _tutHintControlsText.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            _tutHintControlsText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _tutHintControlsText.rectTransform.offsetMin = new Vector2(18f, 0f);
            _tutHintControlsText.rectTransform.offsetMax = new Vector2(-18f, -6f);

            _tutHintGoalText = UIThemeConfig.CreateText(_tutHintRt, "GoalText", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, false);
            _tutHintGoalText.raycastTarget = false;
            UITypography.ApplyAutoSize(_tutHintGoalText, UITypography.Caption, UITypography.Caption);
            _tutHintGoalText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _tutHintGoalText.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            _tutHintGoalText.rectTransform.offsetMin = new Vector2(18f, 6f);
            _tutHintGoalText.rectTransform.offsetMax = new Vector2(-18f, 0f);
            _tutHintRoot.SetActive(false);

            ApplyResponsiveLayout(Screen.width < Screen.height);

            EventBus.Subscribe<PlayerHpChangedEvent>(OnHpChanged);
            EventBus.Subscribe<XpChangedEvent>(OnXpChanged);
            EventBus.Subscribe<RunTimerSecondEvent>(OnTimerTick);
            EventBus.Subscribe<KillsScoreChangedEvent>(OnKillsScoreChanged);
            EventBus.Subscribe<BossStateEvent>(OnBossChanged);
            EventBus.Subscribe<PartsUpdatedEvent>(OnPartsChanged);
            EventBus.Subscribe<ChallengeProgressChangedEvent>(OnChallengeProgressChanged);
            EventBus.Subscribe<SynergiesChangedEvent>(OnSynergiesChanged);
            EventBus.Subscribe<SynergyTierUpEvent>(OnSynergyTierUp);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<PlayerHpChangedEvent>(OnHpChanged);
            EventBus.Unsubscribe<XpChangedEvent>(OnXpChanged);
            EventBus.Unsubscribe<RunTimerSecondEvent>(OnTimerTick);
            EventBus.Unsubscribe<KillsScoreChangedEvent>(OnKillsScoreChanged);
            EventBus.Unsubscribe<BossStateEvent>(OnBossChanged);
            EventBus.Unsubscribe<PartsUpdatedEvent>(OnPartsChanged);
            EventBus.Unsubscribe<ChallengeProgressChangedEvent>(OnChallengeProgressChanged);
            EventBus.Unsubscribe<SynergiesChangedEvent>(OnSynergiesChanged);
            EventBus.Unsubscribe<SynergyTierUpEvent>(OnSynergyTierUp);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
            if (!visible)
            {
                HideBossTimer();
                if (_bossBarRoot != null) _bossBarRoot.SetActive(false);
                HideTutorialHintImmediate();
                ResetKillStreakVisualImmediate();
                HideSynergyToastImmediate();
                _midRunEventHud.HideImmediate();
                _lastMythicVisualState = -1;
                _lastMythicSeconds = -1;
                return;
            }
            ApplyResponsiveLayout(Screen.width < Screen.height);
            RefreshParts();
            RefreshSynergyPills();
            RefreshHullAbilityVisual(forceRefresh: true);
            RefreshChallengeBadge();
            RefreshThreatBadge();
            RefreshTutorialHintVisibility();
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            if (_xpRt != null)
            {
                _xpRt.anchoredPosition = new Vector2(0f, -6f);
                _xpRt.sizeDelta = new Vector2(isPortrait ? -24f : -32f, 14f);
            }

            if (_levelRt != null)
            {
                _levelRt.anchoredPosition = new Vector2(isPortrait ? 16f : 20f, -28f);
                _levelRt.sizeDelta = new Vector2(isPortrait ? 92f : 104f, isPortrait ? 34f : 36f);
            }

            if (_hpRt != null)
            {
                _hpRt.anchoredPosition = new Vector2(isPortrait ? 114f : 132f, -28f);
                _hpRt.sizeDelta = new Vector2(isPortrait ? 204f : 256f, isPortrait ? 34f : 36f);
            }

            for (int i = 0; i < _slotRts.Length; i++)
            {
                if (_slotRts[i] == null) continue;
                _slotRts[i].anchoredPosition = new Vector2(isPortrait ? 16f : 20f, (isPortrait ? -70f : -72f) - i * (isPortrait ? 40f : 42f));
                _slotRts[i].sizeDelta = new Vector2(isPortrait ? 196f : 248f, isPortrait ? 34f : 36f);
            }

            if (_topCenterRt != null)
            {
                _topCenterRt.anchoredPosition = new Vector2(0f, -28f);
                _topCenterRt.sizeDelta = new Vector2(isPortrait ? 252f : 356f, isPortrait ? 66f : 70f);
            }

            if (_threatBadgeRt != null)
            {
                if (isPortrait)
                {
                    _threatBadgeRt.anchorMin = new Vector2(1f, 1f);
                    _threatBadgeRt.anchorMax = new Vector2(1f, 1f);
                    _threatBadgeRt.pivot = new Vector2(1f, 1f);
                    _threatBadgeRt.anchoredPosition = new Vector2(-16f, -154f);
                    _threatBadgeRt.sizeDelta = new Vector2(126f, 30f);
                }
                else
                {
                    _threatBadgeRt.anchorMin = new Vector2(0.5f, 1f);
                    _threatBadgeRt.anchorMax = new Vector2(0.5f, 1f);
                    _threatBadgeRt.pivot = new Vector2(1f, 1f);
                    _threatBadgeRt.anchoredPosition = new Vector2(-190f, -28f);
                    _threatBadgeRt.sizeDelta = new Vector2(126f, 34f);
                }
            }

            if (_bossRt != null)
            {
                _bossRt.anchoredPosition = new Vector2(0f, isPortrait ? -102f : -106f);
                _bossRt.sizeDelta = new Vector2(isPortrait ? 410f : 540f, isPortrait ? 60f : 64f);
            }

            if (_pauseRt != null)
            {
                _pauseRt.anchoredPosition = new Vector2(isPortrait ? -16f : -20f, -28f);
                _pauseRt.sizeDelta = new Vector2(isPortrait ? 120f : 138f, isPortrait ? 46f : 52f);
            }

            if (_challengeBadgeRt != null)
            {
                _challengeBadgeRt.anchoredPosition = new Vector2(isPortrait ? -16f : -20f, isPortrait ? -170f : -90f);
                _challengeBadgeRt.sizeDelta = new Vector2(isPortrait ? 216f : 256f, isPortrait ? 56f : 60f);
            }

            if (_mythicRt != null)
            {
                _mythicRt.anchoredPosition = new Vector2(isPortrait ? -18f : -24f, isPortrait ? 96f : 84f);
                _mythicRt.sizeDelta = new Vector2(isPortrait ? 152f : 160f, isPortrait ? 98f : 104f);
            }

            if (_tutHintRt != null)
            {
                _tutHintRt.anchoredPosition = new Vector2(0f, isPortrait ? 116f : 108f);
                _tutHintRt.sizeDelta = new Vector2(isPortrait ? 480f : 680f, isPortrait ? 88f : 80f);
            }

            ApplyHullAbilityAndStreakLayout(isPortrait);
            ApplySynergyLayout(isPortrait);
            _midRunEventHud.ApplyResponsiveLayout(isPortrait);
        }

        public void RefreshLocalization()
        {
            UIThemeConfig.SetDualText(_pauseBtnText, LocalizationService.T("hud_pause"));
            if (_streakTitleText != null) UIThemeConfig.SetDualText(_streakTitleText, LocalizationService.T("kill_streak_label"));
            RefreshParts();
            RefreshSynergyPills();
            RefreshHullAbilityVisual(forceRefresh: true);
            RefreshChallengeBadge();
            RefreshThreatBadge();
            _lastMythicVisualState = -1;
            _lastMythicSeconds = -1;
            _midRunEventHud.RefreshLocalization();
            if (_tutHintActive) RefreshTutorialHintTexts();
        }

        private void RefreshThreatBadge()
        {
            if (_threatBadgeRoot == null) return;
            var run = RunSessionController.Instance;
            int threat = run != null ? run.ActiveRunThreatLevel : 1;
            bool show = threat >= 2 && run != null && !run.HasActiveChallenge && (run.Waves == null || !run.Waves.IsEndlessMode);
            _threatBadgeRoot.SetActive(show);
            if (!show) return;

            bool isExtreme = threat >= 3;
            Color accent = isExtreme ? UIThemeConfig.DangerRed : UIThemeConfig.ActionAmber;
            if (_threatBadgeBorder != null) _threatBadgeBorder.effectColor = accent;
            if (_threatBadgeBg != null) _threatBadgeBg.color = new Color(accent.r * 0.22f, accent.g * 0.16f, accent.b * 0.12f, 0.92f);
            if (_threatBadgeLabel != null)
            {
                _threatBadgeLabel.color = accent;
                UIThemeConfig.SetDualText(_threatBadgeLabel, LocalizationService.T(isExtreme ? "hud_threat_3" : "hud_threat_2"));
            }
        }

        private void OnChallengeProgressChanged(ChallengeProgressChangedEvent e)
        {
            UpdateChallengeProgressDigits(e.Progress, e.Target);
        }

        private void RefreshChallengeBadge()
        {
            if (_challengeBadgeRoot == null) return;
            var run = RunSessionController.Instance;
            if (run == null || !run.TryGetActiveChallenge(out SpecialChallengeDefinition def))
            {
                _challengeBadgeRoot.SetActive(false);
                return;
            }

            _challengeBadgeRoot.SetActive(true);
            UIThemeConfig.SetDualText(_challengeTitleText, LocalizationService.T(def.TitleKey));
            if (def.TargetBossKills > 0)
            {
                UpdateChallengeProgressDigits(run.ActiveChallengeBossKills, def.TargetBossKills);
            }
            else
            {
                if (_challengeConditionText != null)
                {
                    if (UIThemeConfig.BulatovFont != null) _challengeConditionText.font = UIThemeConfig.BulatovFont;
                    _challengeConditionText.color = UIThemeConfig.TextPrimary;
                }
                UIThemeConfig.SetDualText(_challengeConditionText, LocalizationService.T(def.HudLabelKey));
            }
        }

        private void UpdateChallengeProgressDigits(int progress, int target)
        {
            if (_challengeConditionText == null || target <= 0) return;
            if (_challengeBadgeRoot != null && !_challengeBadgeRoot.activeSelf)
                _challengeBadgeRoot.SetActive(true);

            int p = Mathf.Clamp(progress, 0, 9);
            int t = Mathf.Clamp(target, 1, 9);
            _challengeProgressChars[0] = (char)('0' + p);
            _challengeProgressChars[1] = '/';
            _challengeProgressChars[2] = (char)('0' + t);

            if (UIThemeConfig.AtariFont != null) _challengeConditionText.font = UIThemeConfig.AtariFont;
            _challengeConditionText.color = p >= t ? UIThemeConfig.HpGreen : UIThemeConfig.ScrapGold;
            _challengeConditionText.SetCharArray(_challengeProgressChars, 0, 3);
        }

        private void Update()
        {
            if (_root == null || !_root.activeSelf) return;
            var run = RunSessionController.Instance;
            if (run == null) return;

            TickTutorialHint(run, Time.deltaTime);
            TickHullAbilityHud(run);
            TickKillStreakHud(run, Time.unscaledDeltaTime);
            TickSynergyToast(Time.unscaledDeltaTime);
            _midRunEventHud.Tick(run, Screen.width < Screen.height);

            if (_bossBarRoot != null && _bossBarRoot.activeSelf && run.HasActiveFinalBoss)
            {
                UpdateBossTimerDisplay(run.FinalBossRemainingTime, run.FinalBossTotalTime);
            }
            else if (_bossTimerVisible)
            {
                HideBossTimer();
            }

            if (run.Mythic == null) return;

            bool hasMythic = run.Mythic.HasActiveWeaponMythic;
            if (_mythicBtnRoot.activeSelf != hasMythic) _mythicBtnRoot.SetActive(hasMythic);
            if (!hasMythic) return;

            if (run.Mythic.IsBuffActive)
            {
                int sec = Mathf.CeilToInt(run.Mythic.BuffRemaining);
                if (_lastMythicVisualState != 1 || _lastMythicSeconds != sec)
                {
                    _lastMythicVisualState = 1;
                    _lastMythicSeconds = sec;
                    _mythicBtn.interactable = false;
                    UIThemeConfig.SetDualText(_mythicLabel, LocalizationService.Format("mythic_active", sec));
                    _mythicFill.color = UIThemeConfig.HpGreen;
                }
            }
            else if (run.Mythic.CanActivate)
            {
                if (_lastMythicVisualState != 2)
                {
                    _lastMythicVisualState = 2;
                    _lastMythicSeconds = 0;
                    _mythicBtn.interactable = true;
                    UIThemeConfig.SetDualText(_mythicLabel, LocalizationService.T("mythic_ready"));
                    _mythicFill.color = UIThemeConfig.DangerRed;
                }
            }
            else
            {
                int sec = Mathf.CeilToInt(run.Mythic.CooldownRemaining);
                if (_lastMythicVisualState != 3 || _lastMythicSeconds != sec)
                {
                    _lastMythicVisualState = 3;
                    _lastMythicSeconds = sec;
                    _mythicBtn.interactable = false;
                    UIThemeConfig.SetDualText(_mythicLabel, LocalizationService.Format("mythic_cd", sec));
                    _mythicFill.color = UIThemeConfig.SurfaceElevated;
                }
            }
        }

        private void OnHpChanged(PlayerHpChangedEvent e)
        {
            if (_hpFill != null && e.MaxHp > 0f)
                _hpFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(e.Hp / e.MaxHp), 1f, 1f);
            if (_hpText != null)
            {
                if (e.Shield >= 1f)
                    _hpText.text = $"{Mathf.CeilToInt(e.Hp)} <color=#38CFFF>+{Mathf.CeilToInt(e.Shield)}</color> / {Mathf.CeilToInt(e.MaxHp)}";
                else
                    _hpText.text = $"{Mathf.CeilToInt(e.Hp)} / {Mathf.CeilToInt(e.MaxHp)}";
            }
        }

        private void OnXpChanged(XpChangedEvent e)
        {
            if (_xpFill != null && e.RequiredXp > 0f)
                _xpFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(e.CurrentXp / e.RequiredXp), 1f, 1f);
            UIThemeConfig.SetDualText(_levelText, LocalizationService.Format("hud_level", e.Level));
        }

        private void OnTimerTick(RunTimerSecondEvent e)
        {
            if (_timerText == null) return;
            string raw;
            if (e.OperationDuration > 0f)
            {
                float rem = Mathf.Max(0f, e.OperationDuration - e.TotalSeconds);
                int rm = Mathf.FloorToInt(rem) / 60;
                int rs = Mathf.FloorToInt(rem) % 60;
                raw = LocalizationService.Format("hud_boss_in", rm, rs);
            }
            else
            {
                raw = LocalizationService.Format("hud_endless", e.Minutes, e.Seconds);
            }
            UIThemeConfig.SetDualText(_timerText, $"<mspace=0.6em>{raw}</mspace>");
        }

        private void OnKillsScoreChanged(KillsScoreChangedEvent e)
        {
            string kills = LocalizationService.Format("hud_kills", $"<mspace=0.6em>{e.Kills}</mspace>");
            string score = LocalizationService.Format("hud_score", $"<mspace=0.6em>{e.Score}</mspace>");
            UIThemeConfig.SetDualText(_killsScoreText, $"{kills}   /   {score}");
        }

        private void OnBossChanged(BossStateEvent e)
        {
            if (_bossBarRoot == null) return;
            _bossBarRoot.SetActive(e.IsActive);
            if (!e.IsActive)
            {
                HideBossTimer();
                return;
            }
            UIThemeConfig.SetDualText(_bossNameText, e.BossName);
            if (_bossHpFill != null && e.MaxHp > 0f)
                _bossHpFill.rectTransform.localScale = new Vector3(Mathf.Clamp01(e.Hp / e.MaxHp), 1f, 1f);
            bool hasCores = e.AliveCores > 0;
            if (_bossCoresText != null)
            {
                _bossCoresText.gameObject.SetActive(hasCores);
                if (hasCores) UIThemeConfig.SetDualText(_bossCoresText, LocalizationService.Format("cores_label", e.AliveCores));
            }
            UpdateBossTimerDisplay(e.RemainingTime, e.TotalTime);
        }

        private void UpdateBossTimerDisplay(float remainingTime, float totalTime)
        {
            if (_bossTimerText == null) return;
            if (totalTime <= 0f)
            {
                HideBossTimer();
                return;
            }

            if (!_bossTimerVisible)
            {
                _bossTimerVisible = true;
                _bossTimerText.gameObject.SetActive(true);
            }

            int sec = Mathf.Max(0, Mathf.CeilToInt(remainingTime));
            if (sec != _lastBossTimerSeconds)
            {
                _lastBossTimerSeconds = sec;
                int minutes = sec / 60;
                int seconds = sec % 60;
                if (minutes > 99) minutes = 99;
                _bossTimerChars[0] = (char)('0' + (minutes / 10));
                _bossTimerChars[1] = (char)('0' + (minutes % 10));
                _bossTimerChars[2] = ':';
                _bossTimerChars[3] = (char)('0' + (seconds / 10));
                _bossTimerChars[4] = (char)('0' + (seconds % 10));
                _bossTimerText.SetCharArray(_bossTimerChars, 0, 5);
            }

            bool urgent = sec <= 20;
            if (urgent != _bossTimerUrgent || _lastBossTimerSeconds == sec && _bossTimerText.color != (urgent ? UIThemeConfig.DangerRed : UIThemeConfig.ActionAmber))
            {
                _bossTimerUrgent = urgent;
                _bossTimerText.color = urgent ? UIThemeConfig.DangerRed : UIThemeConfig.ActionAmber;
                if (!urgent) _bossTimerText.rectTransform.localScale = Vector3.one;
            }

            if (urgent)
            {
                float pulse = 1f + 0.09f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8.5f));
                _bossTimerText.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            }
        }

        private void HideBossTimer()
        {
            _bossTimerVisible = false;
            _bossTimerUrgent = false;
            _lastBossTimerSeconds = -1;
            if (_bossTimerText != null)
            {
                _bossTimerText.rectTransform.localScale = Vector3.one;
                _bossTimerText.gameObject.SetActive(false);
            }
        }

        private void OnPartsChanged(PartsUpdatedEvent e) => RefreshParts();

        private void RefreshParts()
        {
            var run = RunSessionController.Instance;
            if (run == null || run.TankAssembler == null) return;
            ApplySlot(0, run.TankAssembler.HullData);
            ApplySlot(1, run.TankAssembler.TurretData);
            ApplySlot(2, run.TankAssembler.WeaponData);
            RefreshHullAbilityVisual(forceRefresh: false);
        }

        private void ApplySlot(int idx, TankPartData part)
        {
            if (idx < 0 || idx >= 3 || _slotLabels[idx] == null) return;
            if (part == null)
            {
                _slotLabels[idx].text = "-";
                if (_slotIcons[idx] != null) _slotIcons[idx].gameObject.SetActive(false);
                if (_slotIconBgs[idx] != null) _slotIconBgs[idx].color = UIThemeConfig.SurfaceElevated;
                return;
            }
            Color rCol = RarityStyles.GetUiColor(part.rarity);
            if (_slotOutlines[idx] != null) _slotOutlines[idx].effectColor = new Color(rCol.r, rCol.g, rCol.b, 0.6f);
            if (_slotStrips[idx] != null) _slotStrips[idx].color = rCol;
            if (_slotIconBgs[idx] != null)
            {
                _slotIconBgs[idx].color = new Color(rCol.r * 0.24f, rCol.g * 0.24f, rCol.b * 0.24f, 0.96f);
                var ib = _slotIconBgs[idx].GetComponent<BeveledBorder>();
                if (ib != null) ib.effectColor = new Color(rCol.r, rCol.g, rCol.b, 0.85f);
            }
            if (_slotIcons[idx] != null)
            {
                Sprite sp = PartIconProvider.GetIcon(part);
                _slotIcons[idx].sprite = sp;
                _slotIcons[idx].gameObject.SetActive(sp != null);
            }
            _slotLabels[idx].color = UIThemeConfig.TextPrimary;
            UIThemeConfig.SetDualText(_slotLabels[idx], part.title.Get());
        }

        private void RefreshTutorialHintVisibility()
        {
            var run = RunSessionController.Instance;
            if (run != null && run.IsTutorialHintActive && !_tutHintActive)
            {
                _tutHintActive = true;
                _tutHintElapsed = 0f;
                _tutHintMoved = false;
                _tutHintFiredSeconds = 0f;
                _tutHintEarlyFade = false;
                _tutHintFadeElapsed = 0f;
                if (_tutHintCg != null) _tutHintCg.alpha = 1f;
                RefreshTutorialHintTexts();
                if (_tutHintRoot != null) _tutHintRoot.SetActive(true);
            }
            else if (run == null || !run.IsTutorialHintActive)
            {
                HideTutorialHintImmediate();
            }
        }

        private void RefreshTutorialHintTexts()
        {
            var run = RunSessionController.Instance;
            bool isMobile = run != null ? run.ResolveIsMobileForTutorial() : (YG.YG2.envir != null && YG.YG2.envir.isMobile);
            bool isTwinStick = YG.YG2.saves != null && YG.YG2.saves.twinStickMode;
            string controlsKey = isMobile
                ? (isTwinStick ? "hud_tut_mobile_twinstick" : "hud_tut_mobile_autoaim")
                : (isTwinStick ? "hud_tut_desktop_twinstick" : "hud_tut_desktop_autoaim");

            UIThemeConfig.SetDualText(_tutHintControlsText, LocalizationService.T(controlsKey));
            UIThemeConfig.SetDualText(_tutHintGoalText, LocalizationService.T("hud_tut_goal"));
        }

        private void TickTutorialHint(RunSessionController run, float dt)
        {
            if (!_tutHintActive)
            {
                if (run.IsTutorialHintActive) RefreshTutorialHintVisibility();
                return;
            }

            if (!run.IsTutorialHintActive)
            {
                HideTutorialHintImmediate();
                return;
            }

            var boot = GameBootstrapper.Instance;
            if (boot == null || boot.CurrentState != AppState.Playing) return;

            _tutHintElapsed += dt;

            if (run.TankMovement != null && run.TankMovement.IsMoving)
            {
                _tutHintMoved = true;
            }
            if (run.TankAim != null && run.TankAim.IsFiringActive)
            {
                _tutHintFiredSeconds += dt;
            }

            if (!_tutHintEarlyFade && _tutHintMoved && _tutHintFiredSeconds >= TutHintEarlyFireThreshold)
            {
                _tutHintEarlyFade = true;
                _tutHintFadeElapsed = 0f;
            }

            if (_tutHintEarlyFade)
            {
                _tutHintFadeElapsed += dt;
                float a = 1f - Mathf.Clamp01(_tutHintFadeElapsed / TutHintFadeDuration);
                if (_tutHintCg != null) _tutHintCg.alpha = a;
                if (_tutHintFadeElapsed >= TutHintFadeDuration)
                {
                    CompleteAndHideTutorialHint(run);
                }
                return;
            }

            float remaining = TutHintMaxDuration - _tutHintElapsed;
            if (remaining <= TutHintFadeDuration)
            {
                float a = Mathf.Clamp01(remaining / TutHintFadeDuration);
                if (_tutHintCg != null) _tutHintCg.alpha = a;
            }

            if (_tutHintElapsed >= TutHintMaxDuration)
            {
                CompleteAndHideTutorialHint(run);
            }
        }

        private void CompleteAndHideTutorialHint(RunSessionController run)
        {
            HideTutorialHintImmediate();
            run?.CompleteNonBlockingTutorialHint();
        }

        private void HideTutorialHintImmediate()
        {
            _tutHintActive = false;
            _tutHintElapsed = 0f;
            _tutHintMoved = false;
            _tutHintFiredSeconds = 0f;
            _tutHintEarlyFade = false;
            _tutHintFadeElapsed = 0f;
            if (_tutHintCg != null) _tutHintCg.alpha = 1f;
            if (_tutHintRoot != null) _tutHintRoot.SetActive(false);
        }

        private static bool ResolveIsMobileHud()
        {
            var boot = GameBootstrapper.Instance;
            if (boot != null && boot.Platform != null && boot.Platform.IsMobile) return true;
            return YG.YG2.envir != null && YG.YG2.envir.isMobile;
        }

        private void BuildHullAbilityWidget()
        {
            var panel = UIThemeConfig.CreatePanel(transform, "HullTacticalAbilityBtn", UIThemeConfig.HudPillBg, UIThemeConfig.TacticalCyan, true, false);
            _hullAbilityRoot = panel.gameObject;
            _hullAbilityBg = panel;
            _hullAbilityBorder = panel.GetComponent<BeveledBorder>();
            _hullAbilityRt = panel.rectTransform;
            _hullAbilityRt.anchorMin = new Vector2(1f, 0f);
            _hullAbilityRt.anchorMax = new Vector2(1f, 0f);
            _hullAbilityRt.pivot = new Vector2(1f, 0f);

            _hullAbilityBtn = _hullAbilityRoot.AddComponent<Button>();
            _hullAbilityBtn.targetGraphic = panel;
            ColorBlock colors = _hullAbilityBtn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.96f, 0.98f, 1f, 1f);
            colors.pressedColor = new Color(0.82f, 0.88f, 0.94f, 1f);
            colors.disabledColor = new Color(0.75f, 0.78f, 0.84f, 0.85f);
            colors.fadeDuration = 0.08f;
            _hullAbilityBtn.colors = colors;
            _hullAbilityBtn.onClick.AddListener(() => RunSessionController.Instance?.TriggerHullTacticalAbilityButton());

            // Вертикальная заливка индикатора КД (обновляется через fillAmount без аллокаций)
            var cdGo = new GameObject("CooldownOverlay", typeof(RectTransform), typeof(Image));
            cdGo.transform.SetParent(_hullAbilityRt, false);
            _hullAbilityCdOverlay = cdGo.GetComponent<Image>();
            _hullAbilityCdOverlay.sprite = HullAbilityIconFactory.GetSolidWhiteSprite();
            _hullAbilityCdOverlay.type = Image.Type.Filled;
            _hullAbilityCdOverlay.fillMethod = Image.FillMethod.Vertical;
            _hullAbilityCdOverlay.fillOrigin = (int)Image.OriginVertical.Bottom;
            _hullAbilityCdOverlay.fillAmount = 0f;
            _hullAbilityCdOverlay.color = new Color(0.03f, 0.05f, 0.09f, 0.72f);
            _hullAbilityCdOverlay.raycastTarget = false;
            UIThemeConfig.StretchFull(_hullAbilityCdOverlay.rectTransform, 4f, 4f, 4f, 4f);

            // Иконка способности класса корпуса
            _hullAbilityIcon = UIThemeConfig.CreateIconImage(_hullAbilityRt, "AbilityIcon", HullAbilityIconFactory.GetIcon(HullLocomotionType.Tracked), UIThemeConfig.TacticalCyan, new Vector2(40f, 40f));
            _hullAbilityIcon.rectTransform.anchorMin = new Vector2(0.5f, 0.54f);
            _hullAbilityIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.54f);
            _hullAbilityIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _hullAbilityIcon.rectTransform.anchoredPosition = Vector2.zero;

            // Название способности сверху
            _hullAbilityNameText = UIThemeConfig.CreateText(_hullAbilityRt, "AbilityName", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _hullAbilityNameText.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_hullAbilityNameText, UITypography.Caption, UITypography.Caption);
            _hullAbilityNameText.rectTransform.anchorMin = new Vector2(0f, 0.76f);
            _hullAbilityNameText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _hullAbilityNameText.rectTransform.offsetMin = new Vector2(6f, 0f);
            _hullAbilityNameText.rectTransform.offsetMax = new Vector2(-6f, -4f);

            // Нижний бейдж: [SPACE] / РЫВОК или таймер КД (AtariFont через char[])
            _hullAbilityStatusText = UIThemeConfig.CreateText(_hullAbilityRt, "AbilityStatus", "", UITypography.Caption, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _hullAbilityStatusText.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_hullAbilityStatusText, UITypography.Body, UITypography.Caption);
            _hullAbilityStatusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _hullAbilityStatusText.rectTransform.anchorMax = new Vector2(1f, 0.30f);
            _hullAbilityStatusText.rectTransform.offsetMin = new Vector2(6f, 4f);
            _hullAbilityStatusText.rectTransform.offsetMax = new Vector2(-6f, 0f);
        }

        private void BuildKillStreakBadge()
        {
            var panel = UIThemeConfig.CreatePanel(transform, "KillStreakBadge", UIThemeConfig.HudPillBg, UIThemeConfig.TacticalCyan, false, true);
            panel.raycastTarget = false;
            _streakRoot = panel.gameObject;
            _streakRt = panel.rectTransform;
            _streakBorder = panel.GetComponent<BeveledBorder>();

            _streakCg = _streakRoot.AddComponent<CanvasGroup>();
            _streakCg.blocksRaycasts = false;
            _streakCg.interactable = false;
            _streakCg.alpha = 0f;

            _streakTitleText = UIThemeConfig.CreateText(_streakRt, "StreakLabel", LocalizationService.T("kill_streak_label"), UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _streakTitleText.textWrappingMode = TextWrappingModes.NoWrap;
            _streakTitleText.rectTransform.anchorMin = new Vector2(0f, 0.62f);
            _streakTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _streakTitleText.rectTransform.offsetMin = new Vector2(8f, 0f);
            _streakTitleText.rectTransform.offsetMax = new Vector2(-8f, -3f);

            _streakCountText = UIThemeConfig.CreateDigitsText(_streakRt, "StreakCount", "x5", UITypography.Subtitle, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center);
            UITypography.ApplyAutoSize(_streakCountText, UITypography.Subtitle, UITypography.Body);
            _streakCountText.rectTransform.anchorMin = new Vector2(0f, 0.16f);
            _streakCountText.rectTransform.anchorMax = new Vector2(1f, 0.68f);
            _streakCountText.rectTransform.offsetMin = new Vector2(8f, 0f);
            _streakCountText.rectTransform.offsetMax = new Vector2(-8f, 0f);

            var timerBar = UIThemeConfig.CreateBar(_streakRt, "StreakTimerBar", UIThemeConfig.SliderTrack, UIThemeConfig.TacticalCyan);
            RectTransform barRt = timerBar.bg.rectTransform;
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.anchoredPosition = new Vector2(0f, 4f);
            barRt.sizeDelta = new Vector2(-16f, 6f);
            _streakTimerFill = timerBar.fill;
            _streakTimerFill.rectTransform.offsetMin = new Vector2(1f, 1f);
            _streakTimerFill.rectTransform.offsetMax = new Vector2(-1f, -1f);

            _streakRoot.SetActive(false);
        }

        private void ApplyHullAbilityAndStreakLayout(bool isPortrait)
        {
            bool isMobile = ResolveIsMobileHud();
            _lastHullAbilityMobile = isMobile;

            if (_hullAbilityRt != null)
            {
                if (isPortrait)
                {
                    _hullAbilityRt.anchoredPosition = new Vector2(-18f, 208f);
                    _hullAbilityRt.sizeDelta = isMobile ? new Vector2(142f, 102f) : new Vector2(134f, 92f);
                }
                else if (isMobile)
                {
                    _hullAbilityRt.anchoredPosition = new Vector2(-24f, 202f);
                    _hullAbilityRt.sizeDelta = new Vector2(156f, 104f);
                }
                else
                {
                    // ПК альбом: компактная иконка/кнопка рядом с зоной Q без перекрытия
                    _hullAbilityRt.anchoredPosition = new Vector2(-198f, 84f);
                    _hullAbilityRt.sizeDelta = new Vector2(144f, 94f);
                }
            }

            if (_streakRt != null)
            {
                if (isPortrait)
                {
                    _streakRt.anchorMin = new Vector2(1f, 1f);
                    _streakRt.anchorMax = new Vector2(1f, 1f);
                    _streakRt.pivot = new Vector2(1f, 1f);
                    _streakRt.anchoredPosition = new Vector2(-16f, -84f);
                    _streakRt.sizeDelta = new Vector2(136f, 62f);
                }
                else
                {
                    _streakRt.anchorMin = new Vector2(0.5f, 1f);
                    _streakRt.anchorMax = new Vector2(0.5f, 1f);
                    _streakRt.pivot = new Vector2(0.5f, 1f);
                    _streakRt.anchoredPosition = new Vector2(264f, -28f);
                    _streakRt.sizeDelta = new Vector2(148f, 66f);
                }
            }
        }

        private void RefreshHullAbilityVisual(bool forceRefresh)
        {
            if (_hullAbilityRoot == null) return;
            var run = RunSessionController.Instance;
            HullLocomotionType hullClass = run != null && run.HullAbility != null
                ? run.HullAbility.CurrentHullClass
                : (run != null && run.TankAssembler != null ? run.TankAssembler.CurrentLocomotionType : HullLocomotionType.Tracked);

            if (!forceRefresh && hullClass == _displayedHullClass) return;
            _displayedHullClass = hullClass;

            Color accent = HullTacticalAbilityController3D.GetAccentColorForClass(hullClass);
            if (_hullAbilityIcon != null)
            {
                _hullAbilityIcon.sprite = HullAbilityIconFactory.GetIcon(hullClass);
                _hullAbilityIcon.color = accent;
            }
            if (_hullAbilityBorder != null)
            {
                _hullAbilityBorder.effectColor = accent;
            }
            string nameKey = hullClass switch
            {
                HullLocomotionType.Walker => "hull_ability_walker",
                HullLocomotionType.Hover => "hull_ability_hover",
                _ => "hull_ability_tracked"
            };
            UIThemeConfig.SetDualText(_hullAbilityNameText, LocalizationService.T(nameKey));

            // Форсируем обновление текста статуса (готовность / КД)
            _lastHullCdTenths = int.MinValue;
            _lastHullAbilityReady = false;
        }

        private void TickHullAbilityHud(RunSessionController run)
        {
            if (_hullAbilityRoot == null || run.HullAbility == null) return;

            HullTacticalAbilityController3D ability = run.HullAbility;
            if (ability.CurrentHullClass != _displayedHullClass)
            {
                RefreshHullAbilityVisual(forceRefresh: true);
            }

            bool isMobile = ResolveIsMobileHud();
            if (isMobile != _lastHullAbilityMobile)
            {
                ApplyHullAbilityAndStreakLayout(Screen.width < Screen.height);
                _lastHullCdTenths = int.MinValue;
            }

            Color accent = HullTacticalAbilityController3D.GetAccentColorForClass(ability.CurrentHullClass);
            float cdRem = ability.CooldownRemaining;
            float cdTotal = ability.CooldownTotal;
            bool isReady = ability.CanActivate;
            bool isActive = ability.IsAbilityActive;

            if (_hullAbilityCdOverlay != null)
            {
                float overlayFill = isActive ? 1f : (cdTotal > 0.001f ? Mathf.Clamp01(cdRem / cdTotal) : 0f);
                _hullAbilityCdOverlay.fillAmount = overlayFill;
                _hullAbilityCdOverlay.color = isActive
                    ? new Color(accent.r, accent.g, accent.b, 0.34f)
                    : new Color(0.03f, 0.05f, 0.09f, 0.72f);
            }

            if (_hullAbilityBtn != null)
            {
                _hullAbilityBtn.interactable = isReady;
            }

            if (_hullAbilityBg != null)
            {
                _hullAbilityBg.color = isReady
                    ? new Color(accent.r * 0.24f, accent.g * 0.24f, accent.b * 0.24f, 0.92f)
                    : UIThemeConfig.HudPillBg;
            }

            if (_hullAbilityIcon != null)
            {
                _hullAbilityIcon.color = isReady || isActive ? accent : UIThemeConfig.TextDisabled;
            }

            if (_hullAbilityStatusText == null) return;

            if (isReady || isActive)
            {
                if (!_lastHullAbilityReady || _lastHullCdTenths != 0)
                {
                    _lastHullAbilityReady = true;
                    _lastHullCdTenths = 0;
                    if (UIThemeConfig.BulatovFont != null) _hullAbilityStatusText.font = UIThemeConfig.BulatovFont;
                    _hullAbilityStatusText.color = accent;
                    UIThemeConfig.SetDualText(_hullAbilityStatusText, LocalizationService.T(isMobile ? "hull_ability_ready_mobile" : "hull_ability_hotkey_pc"));
                }
            }
            else
            {
                int tenths = Mathf.Max(1, Mathf.CeilToInt(cdRem * 10f));
                if (_lastHullAbilityReady || tenths != _lastHullCdTenths)
                {
                    _lastHullAbilityReady = false;
                    _lastHullCdTenths = tenths;
                    int whole = tenths / 10;
                    int frac = tenths % 10;
                    int len = 0;
                    if (whole >= 10)
                    {
                        _hullCdChars[len++] = (char)('0' + (whole / 10));
                        _hullCdChars[len++] = (char)('0' + (whole % 10));
                    }
                    else
                    {
                        _hullCdChars[len++] = (char)('0' + whole);
                    }
                    _hullCdChars[len++] = '.';
                    _hullCdChars[len++] = (char)('0' + frac);
                    if (UIThemeConfig.AtariFont != null) _hullAbilityStatusText.font = UIThemeConfig.AtariFont;
                    _hullAbilityStatusText.color = UIThemeConfig.TextPrimary;
                    _hullAbilityStatusText.SetCharArray(_hullCdChars, 0, len);
                }
            }
        }

        private void TickKillStreakHud(RunSessionController run, float dt)
        {
            if (_streakRoot == null) return;

            int streak = run.CurrentKillStreak;
            bool shouldShow = streak >= 5;

            if (shouldShow)
            {
                if (!_streakRoot.activeSelf)
                {
                    _streakRoot.SetActive(true);
                }
                _streakAlpha = Mathf.MoveTowards(_streakAlpha, 1f, dt * 8f);
                if (_streakCg != null) _streakCg.alpha = _streakAlpha;

                if (streak != _lastDisplayedStreak)
                {
                    _lastDisplayedStreak = streak;
                    WriteKillStreakChars(streak);
                }

                int tier = run.CurrentKillStreakTier;
                if (tier != _lastDisplayedStreakTier)
                {
                    if (tier > _lastDisplayedStreakTier && tier > 0)
                    {
                        _streakPulseTimer = 0.28f;
                    }
                    _lastDisplayedStreakTier = tier;
                    ApplyKillStreakTierColor(tier);
                }

                if (_streakTimerFill != null)
                {
                    _streakTimerFill.rectTransform.localScale = new Vector3(run.KillStreakTimerNormalized, 1f, 1f);
                }

                if (_streakPulseTimer > 0f)
                {
                    _streakPulseTimer -= dt;
                    if (_streakPulseTimer <= 0f)
                    {
                        _streakPulseTimer = 0f;
                        _streakRt.localScale = Vector3.one;
                    }
                    else
                    {
                        float p = _streakPulseTimer / 0.28f;
                        float s = 1f + 0.22f * Mathf.Sin(p * Mathf.PI);
                        _streakRt.localScale = new Vector3(s, s, 1f);
                    }
                }
            }
            else if (_streakRoot.activeSelf)
            {
                _streakAlpha = Mathf.MoveTowards(_streakAlpha, 0f, dt * 5f);
                if (_streakCg != null) _streakCg.alpha = _streakAlpha;
                if (_streakTimerFill != null)
                {
                    _streakTimerFill.rectTransform.localScale = new Vector3(0f, 1f, 1f);
                }
                if (_streakAlpha <= 0.01f)
                {
                    ResetKillStreakVisualImmediate();
                }
            }
        }

        private void WriteKillStreakChars(int streak)
        {
            if (_streakCountText == null) return;
            int val = Mathf.Clamp(streak, 0, 99999);
            int len = 0;
            _streakChars[len++] = 'x';
            if (val >= 10000) _streakChars[len++] = (char)('0' + ((val / 10000) % 10));
            if (val >= 1000) _streakChars[len++] = (char)('0' + ((val / 1000) % 10));
            if (val >= 100) _streakChars[len++] = (char)('0' + ((val / 100) % 10));
            if (val >= 10) _streakChars[len++] = (char)('0' + ((val / 10) % 10));
            _streakChars[len++] = (char)('0' + (val % 10));
            _streakCountText.SetCharArray(_streakChars, 0, len);
        }

        private void ApplyKillStreakTierColor(int tier)
        {
            Color col = tier switch
            {
                4 => new Color(1.00f, 0.23f, 0.42f, 1f), // 100+ Mythic crimson-magenta
                3 => new Color(0.98f, 0.45f, 0.12f, 1f), // 50+ Fiery orange
                2 => UIThemeConfig.ActionAmber,          // 25+ Amber
                1 => UIThemeConfig.TacticalLime,         // 10+ Lime
                _ => UIThemeConfig.TacticalCyan          // 5..9 Cyan
            };

            if (_streakBorder != null) _streakBorder.effectColor = col;
            if (_streakCountText != null) _streakCountText.color = col;
            if (_streakTimerFill != null) _streakTimerFill.color = col;
        }

        private void ResetKillStreakVisualImmediate()
        {
            _lastDisplayedStreak = -1;
            _lastDisplayedStreakTier = -1;
            _streakPulseTimer = 0f;
            _streakAlpha = 0f;
            if (_streakCg != null) _streakCg.alpha = 0f;
            if (_streakRt != null) _streakRt.localScale = Vector3.one;
            if (_streakRoot != null) _streakRoot.SetActive(false);
        }

        private void BuildSynergyWidgets()
        {
            var rowGo = new GameObject("SynergyPillsRow", typeof(RectTransform));
            rowGo.transform.SetParent(transform, false);
            _synergyRowRt = rowGo.GetComponent<RectTransform>();
            _synergyRowRt.anchorMin = new Vector2(0f, 1f);
            _synergyRowRt.anchorMax = new Vector2(0f, 1f);
            _synergyRowRt.pivot = new Vector2(0f, 1f);
            _synergyRowRt.anchoredPosition = new Vector2(20f, -200f);
            _synergyRowRt.sizeDelta = new Vector2(248f, 170f);

            for (int i = 0; i < MaxSynergyPills; i++)
            {
                var pill = UIThemeConfig.CreatePanel(_synergyRowRt, "SynergyPill_" + i, UIThemeConfig.HudPillBg, UIThemeConfig.TacticalCyan, false, true);
                pill.raycastTarget = false;
                _synergyPillRoots[i] = pill.gameObject;
                _synergyPillRts[i] = pill.rectTransform;
                _synergyPillBorders[i] = pill.GetComponent<BeveledBorder>();

                RectTransform pRt = pill.rectTransform;
                pRt.anchorMin = new Vector2(0f, 1f);
                pRt.anchorMax = new Vector2(0f, 1f);
                pRt.pivot = new Vector2(0f, 1f);
                pRt.anchoredPosition = new Vector2(0f, -i * 34f);
                pRt.sizeDelta = new Vector2(248f, 30f);

                TMP_Text lbl = UIThemeConfig.CreateText(pRt, "Label", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                lbl.raycastTarget = false;
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.overflowMode = TextOverflowModes.Ellipsis;
                UITypography.ApplyAutoSize(lbl, UITypography.Caption, UITypography.Caption * 0.72f);
                UIThemeConfig.StretchFull(lbl.rectTransform, 12f, 2f, 10f, 2f);
                _synergyPillLabels[i] = lbl;

                _synergyPillRoots[i].SetActive(false);
            }

            // Ненавязчивый тост активации / апгрейда синергии (2.5с, без паузы игры)
            var toastPanel = UIThemeConfig.CreatePanel(transform, "SynergyToast", UIThemeConfig.HudPillBg, UIThemeConfig.TacticalCyan, false, true);
            toastPanel.raycastTarget = false;
            _synergyToastRoot = toastPanel.gameObject;
            _synergyToastRt = toastPanel.rectTransform;
            _synergyToastBorder = toastPanel.GetComponent<BeveledBorder>();
            _synergyToastRt.anchorMin = new Vector2(0.5f, 1f);
            _synergyToastRt.anchorMax = new Vector2(0.5f, 1f);
            _synergyToastRt.pivot = new Vector2(0.5f, 1f);
            _synergyToastRt.anchoredPosition = new Vector2(0f, -182f);
            _synergyToastRt.sizeDelta = new Vector2(440f, 56f);

            _synergyToastCg = _synergyToastRoot.AddComponent<CanvasGroup>();
            _synergyToastCg.blocksRaycasts = false;
            _synergyToastCg.interactable = false;
            _synergyToastCg.alpha = 0f;

            _synergyToastTitle = UIThemeConfig.CreateText(_synergyToastRt, "ToastTitle", "", UITypography.Body, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _synergyToastTitle.raycastTarget = false;
            _synergyToastTitle.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_synergyToastTitle, UITypography.Body, UITypography.Caption);
            _synergyToastTitle.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            _synergyToastTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _synergyToastTitle.rectTransform.offsetMin = new Vector2(14f, 0f);
            _synergyToastTitle.rectTransform.offsetMax = new Vector2(-14f, -4f);

            _synergyToastBonus = UIThemeConfig.CreateText(_synergyToastRt, "ToastBonus", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, false);
            _synergyToastBonus.raycastTarget = false;
            _synergyToastBonus.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_synergyToastBonus, UITypography.Caption, UITypography.Caption);
            _synergyToastBonus.rectTransform.anchorMin = new Vector2(0f, 0f);
            _synergyToastBonus.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            _synergyToastBonus.rectTransform.offsetMin = new Vector2(14f, 4f);
            _synergyToastBonus.rectTransform.offsetMax = new Vector2(-14f, 0f);

            _synergyToastRoot.SetActive(false);
        }

        private void ApplySynergyLayout(bool isPortrait)
        {
            if (_synergyRowRt != null)
            {
                _synergyRowRt.anchoredPosition = new Vector2(isPortrait ? 16f : 20f, isPortrait ? -194f : -200f);
                _synergyRowRt.sizeDelta = new Vector2(isPortrait ? 220f : 248f, isPortrait ? 160f : 170f);
            }

            if (_synergyToastRt != null)
            {
                _synergyToastRt.anchoredPosition = new Vector2(0f, isPortrait ? -172f : -180f);
                _synergyToastRt.sizeDelta = new Vector2(isPortrait ? 380f : 460f, 56f);
            }

            RefreshSynergyPills();
        }

        private void OnSynergiesChanged(SynergiesChangedEvent e)
        {
            RefreshSynergyPills();
        }

        private void OnSynergyTierUp(SynergyTierUpEvent e)
        {
            if (_synergyToastRoot == null) return;
            BuildSynergyId id = (BuildSynergyId)e.SynergyId;
            Color accent = e.Tier >= 2 ? UIThemeConfig.ScrapGold : BuildSynergyEvaluator.GetAccentColor(id);
            string synName = LocalizationService.T(BuildSynergyEvaluator.GetNameLocKey(id));
            string bonus = LocalizationService.T(BuildSynergyEvaluator.GetBonusLocKey(id, e.Tier));
            string titleKey = e.Tier >= 2 ? "syn_toast_upgraded" : "syn_toast_activated";

            if (_synergyToastBorder != null) _synergyToastBorder.effectColor = accent;
            if (_synergyToastTitle != null)
            {
                _synergyToastTitle.color = accent;
                UIThemeConfig.SetDualText(_synergyToastTitle, LocalizationService.Format(titleKey, synName, e.MatchCount));
            }
            if (_synergyToastBonus != null)
            {
                UIThemeConfig.SetDualText(_synergyToastBonus, bonus);
            }

            _synergyToastTimer = SynergyToastDuration;
            if (_synergyToastCg != null) _synergyToastCg.alpha = 1f;
            _synergyToastRoot.SetActive(true);
        }

        private void RefreshSynergyPills()
        {
            if (_synergyRowRt == null) return;
            var run = RunSessionController.Instance;
            if (run == null || run.Synergies == null)
            {
                for (int i = 0; i < MaxSynergyPills; i++)
                {
                    if (_synergyPillRoots[i] != null) _synergyPillRoots[i].SetActive(false);
                }
                return;
            }

            bool isPortrait = Screen.width < Screen.height;
            float pillW = isPortrait ? 220f : 248f;
            float pillH = isPortrait ? 28f : 30f;
            float gapY = 4f;

            int visibleIdx = 0;
            for (int i = 0; i < MaxSynergyPills; i++)
            {
                BuildSynergyState state = run.Synergies.GetStateByIndex(i);
                if (state.Tier <= 0) continue;
                if (visibleIdx >= MaxSynergyPills) break;

                GameObject root = _synergyPillRoots[visibleIdx];
                RectTransform rt = _synergyPillRts[visibleIdx];
                BeveledBorder border = _synergyPillBorders[visibleIdx];
                TMP_Text lbl = _synergyPillLabels[visibleIdx];

                Color accent = state.Tier >= 2 ? UIThemeConfig.ScrapGold : BuildSynergyEvaluator.GetAccentColor(state.Id);
                if (border != null) border.effectColor = accent;
                if (lbl != null)
                {
                    lbl.color = state.Tier >= 2 ? UIThemeConfig.ScrapGold : UIThemeConfig.TextPrimary;
                    string synName = LocalizationService.T(BuildSynergyEvaluator.GetNameLocKey(state.Id));
                    UIThemeConfig.SetDualText(lbl, $"{synName}  {state.MatchCount}/3");
                }

                rt.anchoredPosition = new Vector2(0f, -visibleIdx * (pillH + gapY));
                rt.sizeDelta = new Vector2(pillW, pillH);
                root.SetActive(true);
                visibleIdx++;
            }

            for (int i = visibleIdx; i < MaxSynergyPills; i++)
            {
                if (_synergyPillRoots[i] != null) _synergyPillRoots[i].SetActive(false);
            }
        }

        private void TickSynergyToast(float dt)
        {
            if (_synergyToastTimer <= 0f || _synergyToastRoot == null) return;
            _synergyToastTimer -= dt;
            if (_synergyToastTimer <= 0f)
            {
                HideSynergyToastImmediate();
                return;
            }
            if (_synergyToastCg != null)
            {
                float a = _synergyToastTimer < SynergyToastFade
                    ? Mathf.Clamp01(_synergyToastTimer / SynergyToastFade)
                    : 1f;
                _synergyToastCg.alpha = a;
            }
        }

        private void HideSynergyToastImmediate()
        {
            _synergyToastTimer = 0f;
            if (_synergyToastCg != null) _synergyToastCg.alpha = 0f;
            if (_synergyToastRoot != null) _synergyToastRoot.SetActive(false);
        }
    }
}
