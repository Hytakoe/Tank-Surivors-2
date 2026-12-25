using Game.Core;
using Game.Data;
using Game.Meta;
using Game.UI.Common;
using TMPro;
using UnityEngine;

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

        private TMP_Text _pauseBtnText;

        // Компактная плашка активного испытания (0 аллокаций в Update)
        private GameObject _challengeBadgeRoot;
        private RectTransform _challengeBadgeRt;
        private TMP_Text _challengeTitleText;
        private TMP_Text _challengeConditionText;
        private readonly char[] _challengeProgressChars = { '0', '/', '2' };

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
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
            if (!visible)
            {
                HideBossTimer();
                if (_bossBarRoot != null) _bossBarRoot.SetActive(false);
                HideTutorialHintImmediate();
                return;
            }
            ApplyResponsiveLayout(Screen.width < Screen.height);
            RefreshParts();
            RefreshChallengeBadge();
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
        }

        public void RefreshLocalization()
        {
            UIThemeConfig.SetDualText(_pauseBtnText, LocalizationService.T("hud_pause"));
            RefreshParts();
            RefreshChallengeBadge();
            if (_tutHintActive) RefreshTutorialHintTexts();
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
                _mythicBtn.interactable = false;
                UIThemeConfig.SetDualText(_mythicLabel, LocalizationService.Format("mythic_active", Mathf.CeilToInt(run.Mythic.BuffRemaining)));
                _mythicFill.color = UIThemeConfig.HpGreen;
            }
            else if (run.Mythic.CanActivate)
            {
                _mythicBtn.interactable = true;
                UIThemeConfig.SetDualText(_mythicLabel, LocalizationService.T("mythic_ready"));
                _mythicFill.color = UIThemeConfig.DangerRed;
            }
            else
            {
                _mythicBtn.interactable = false;
                UIThemeConfig.SetDualText(_mythicLabel, LocalizationService.Format("mythic_cd", Mathf.CeilToInt(run.Mythic.CooldownRemaining)));
                _mythicFill.color = UIThemeConfig.SurfaceElevated;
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
    }
}
