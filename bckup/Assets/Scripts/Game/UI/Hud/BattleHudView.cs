using System.Collections.Generic;
using Game.Core;
using Game.Data;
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
        private readonly TMP_Text[] _slotLabels = new TMP_Text[3];

        private const int MaxBossBars = 3;

        private sealed class BossBarSlot
        {
            public GameObject Root;
            public RectTransform Rect;
            public BeveledBorder Border;
            public TMP_Text NameText;
            public TMP_Text CoresText;
            public TMP_Text TimerText;
            public UnityEngine.UI.Image HpFill;
        }

        private RectTransform _bossStackRt;
        private readonly BossBarSlot[] _bossSlots = new BossBarSlot[MaxBossBars];
        private readonly List<BossStateEvent> _activeBosses = new List<BossStateEvent>(4);
        private bool _isPortrait;

        private GameObject _mythicBtnRoot;
        private UnityEngine.UI.Button _mythicBtn;
        private UnityEngine.UI.Image _mythicFill;
        private TMP_Text _mythicLabel;

        private TMP_Text _pauseBtnText;

        private RectTransform _xpRt;
        private RectTransform _levelRt;
        private RectTransform _hpRt;
        private readonly RectTransform[] _slotRts = new RectTransform[3];
        private RectTransform _topCenterRt;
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

            _levelText = UIThemeConfig.CreateText(_levelRt, "LevelBadge", "УР. 1", 19f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(_levelText.rectTransform, 6f, 2f, 6f, 2f);

            var hpBar = UIThemeConfig.CreateBar(transform, "HpBar", UIThemeConfig.SliderTrack, UIThemeConfig.HpGreen);
            _hpRt = hpBar.bg.rectTransform;
            _hpRt.anchorMin = new Vector2(0f, 1f);
            _hpRt.anchorMax = new Vector2(0f, 1f);
            _hpRt.pivot = new Vector2(0f, 1f);
            _hpRt.anchoredPosition = new Vector2(132f, -28f);
            _hpRt.sizeDelta = new Vector2(256f, 36f);
            _hpFill = hpBar.fill;

            _hpText = UIThemeConfig.CreateDigitsText(hpBar.bg.transform, "HpValue", "110 / 110", 18f, Color.white);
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

                var lbl = UIThemeConfig.CreateText(rt, "Label", "", 16f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Left, true, FontStyles.Bold);
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 11f;
                lbl.fontSizeMax = 16f;
                lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                lbl.rectTransform.offsetMin = new Vector2(16f, 3f);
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

            _timerText = UIThemeConfig.CreateText(topCenter, "Timer", "20:00", 25f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _timerText.textWrappingMode = TextWrappingModes.NoWrap;
            _timerText.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            _timerText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _timerText.rectTransform.offsetMin = new Vector2(12f, 0f);
            _timerText.rectTransform.offsetMax = new Vector2(-12f, -4f);

            _killsScoreText = UIThemeConfig.CreateText(topCenter, "KillsScore", "0", 16f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Center);
            _killsScoreText.textWrappingMode = TextWrappingModes.NoWrap;
            _killsScoreText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _killsScoreText.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            _killsScoreText.rectTransform.offsetMin = new Vector2(12f, 4f);
            _killsScoreText.rectTransform.offsetMax = new Vector2(-12f, 0f);

            // 5. Стек полос боссов (финальный + мини-боссы) под капсулой таймера
            _bossStackRt = UIThemeConfig.CreateRect(transform, "BossBarsStack");
            _bossStackRt.anchorMin = new Vector2(0.5f, 1f);
            _bossStackRt.anchorMax = new Vector2(0.5f, 1f);
            _bossStackRt.pivot = new Vector2(0.5f, 1f);
            _bossStackRt.anchoredPosition = new Vector2(0f, -106f);
            _bossStackRt.sizeDelta = new Vector2(540f, 200f);

            for (int i = 0; i < MaxBossBars; i++)
            {
                var bossPanel = UIThemeConfig.CreatePanel(_bossStackRt, "BossHealthBar_" + i, UIThemeConfig.SurfaceDark, UIThemeConfig.DangerRed, false);
                var bossRt = bossPanel.rectTransform;
                bossRt.anchorMin = new Vector2(0.5f, 1f);
                bossRt.anchorMax = new Vector2(0.5f, 1f);
                bossRt.pivot = new Vector2(0.5f, 1f);
                bossRt.anchoredPosition = new Vector2(0f, -i * 64f);
                bossRt.sizeDelta = new Vector2(540f, 58f);

                var nameTxt = UIThemeConfig.CreateText(bossRt, "BossName", "BOSS", 18f, UIThemeConfig.DangerRed, TextAlignmentOptions.Left, true, FontStyles.Bold);
                nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
                nameTxt.enableAutoSizing = true;
                nameTxt.fontSizeMin = 12f;
                nameTxt.fontSizeMax = 18f;
                nameTxt.rectTransform.anchorMin = new Vector2(0f, 0.54f);
                nameTxt.rectTransform.anchorMax = new Vector2(0.56f, 1f);
                nameTxt.rectTransform.offsetMin = new Vector2(14f, 0f);
                nameTxt.rectTransform.offsetMax = new Vector2(0f, -4f);

                var coresTxt = UIThemeConfig.CreateText(bossRt, "BossCores", "", 15f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Right, true, FontStyles.Bold);
                coresTxt.textWrappingMode = TextWrappingModes.NoWrap;
                coresTxt.enableAutoSizing = true;
                coresTxt.fontSizeMin = 11f;
                coresTxt.fontSizeMax = 15f;
                coresTxt.rectTransform.anchorMin = new Vector2(0.56f, 0.54f);
                coresTxt.rectTransform.anchorMax = new Vector2(0.80f, 1f);
                coresTxt.rectTransform.offsetMin = Vector2.zero;
                coresTxt.rectTransform.offsetMax = new Vector2(-4f, -4f);

                var timerTxt = UIThemeConfig.CreateText(bossRt, "BossTimer", "00:00", 17f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Right, true, FontStyles.Bold);
                timerTxt.textWrappingMode = TextWrappingModes.NoWrap;
                timerTxt.rectTransform.anchorMin = new Vector2(0.80f, 0.54f);
                timerTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
                timerTxt.rectTransform.offsetMin = Vector2.zero;
                timerTxt.rectTransform.offsetMax = new Vector2(-14f, -4f);

                var bossBar = UIThemeConfig.CreateBar(bossRt, "BossHpFill", UIThemeConfig.SliderTrack, UIThemeConfig.DangerRed);
                bossBar.bg.rectTransform.anchorMin = new Vector2(0f, 0f);
                bossBar.bg.rectTransform.anchorMax = new Vector2(1f, 0.50f);
                bossBar.bg.rectTransform.offsetMin = new Vector2(14f, 7f);
                bossBar.bg.rectTransform.offsetMax = new Vector2(-14f, -2f);

                bossPanel.gameObject.SetActive(false);
                _bossSlots[i] = new BossBarSlot
                {
                    Root = bossPanel.gameObject,
                    Rect = bossRt,
                    Border = bossPanel.GetComponent<BeveledBorder>(),
                    NameText = nameTxt,
                    CoresText = coresTxt,
                    TimerText = timerTxt,
                    HpFill = bossBar.fill
                };
            }

            // 6. Кнопка Паузы справа сверху
            var pauseTuple = UIThemeConfig.CreateButton(transform, "PauseButton", LocalizationService.T("hud_pause"), UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, 19f, UIThemeConfig.BorderButton);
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

            // 7. Крупная кнопка мифического навыка справа снизу (поднята выше зоны нижнего стики-баннера)
            var mythTuple = UIThemeConfig.CreateButton(transform, "MythicActiveButton", LocalizationService.T("mythic_ready"), UIThemeConfig.DangerRed, Color.white, 20f);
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

            ApplyResponsiveLayout(Screen.width < Screen.height);

            EventBus.Subscribe<PlayerHpChangedEvent>(OnHpChanged);
            EventBus.Subscribe<XpChangedEvent>(OnXpChanged);
            EventBus.Subscribe<RunTimerSecondEvent>(OnTimerTick);
            EventBus.Subscribe<KillsScoreChangedEvent>(OnKillsScoreChanged);
            EventBus.Subscribe<BossStateEvent>(OnBossChanged);
            EventBus.Subscribe<PartsUpdatedEvent>(OnPartsChanged);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<PlayerHpChangedEvent>(OnHpChanged);
            EventBus.Unsubscribe<XpChangedEvent>(OnXpChanged);
            EventBus.Unsubscribe<RunTimerSecondEvent>(OnTimerTick);
            EventBus.Unsubscribe<KillsScoreChangedEvent>(OnKillsScoreChanged);
            EventBus.Unsubscribe<BossStateEvent>(OnBossChanged);
            EventBus.Unsubscribe<PartsUpdatedEvent>(OnPartsChanged);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
            if (visible)
            {
                ApplyResponsiveLayout(Screen.width < Screen.height);
                RefreshParts();
            }
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            _isPortrait = isPortrait;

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

            if (_bossStackRt != null)
            {
                _bossStackRt.anchoredPosition = new Vector2(0f, isPortrait ? -102f : -106f);
                _bossStackRt.sizeDelta = new Vector2(isPortrait ? 380f : 540f, 200f);
                LayoutBossSlots();
            }

            if (_pauseRt != null)
            {
                _pauseRt.anchoredPosition = new Vector2(isPortrait ? -16f : -20f, -28f);
                _pauseRt.sizeDelta = new Vector2(isPortrait ? 120f : 138f, isPortrait ? 46f : 52f);
            }

            if (_mythicRt != null)
            {
                _mythicRt.anchoredPosition = new Vector2(isPortrait ? -18f : -24f, isPortrait ? 96f : 84f);
                _mythicRt.sizeDelta = new Vector2(isPortrait ? 152f : 160f, isPortrait ? 98f : 104f);
            }
        }

        public void RefreshLocalization()
        {
            UIThemeConfig.SetDualText(_pauseBtnText, LocalizationService.T("hud_pause"));
            RefreshParts();
            RefreshBossBars();
        }

        private void Update()
        {
            if (_root == null || !_root.activeSelf) return;
            var run = RunSessionController.Instance;
            if (run == null || run.Mythic == null) return;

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
                _hpText.text = $"{Mathf.CeilToInt(e.Hp)} / {Mathf.CeilToInt(e.MaxHp)}";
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
            if (e.BossInstanceId == 0 && !e.IsActive)
            {
                _activeBosses.Clear();
                RefreshBossBars();
                return;
            }

            int idx = -1;
            for (int i = 0; i < _activeBosses.Count; i++)
            {
                if (_activeBosses[i].BossInstanceId == e.BossInstanceId)
                {
                    idx = i;
                    break;
                }
            }

            if (!e.IsActive)
            {
                if (idx >= 0) _activeBosses.RemoveAt(idx);
            }
            else
            {
                if (idx >= 0) _activeBosses[idx] = e;
                else _activeBosses.Add(e);

                // Финальный босс всегда отображается первым в стеке
                _activeBosses.Sort((a, b) => b.IsFinalBoss.CompareTo(a.IsFinalBoss));
            }

            RefreshBossBars();
        }

        private void RefreshBossBars()
        {
            for (int i = 0; i < MaxBossBars; i++)
            {
                BossBarSlot slot = _bossSlots[i];
                if (slot == null || slot.Root == null) continue;

                if (i >= _activeBosses.Count)
                {
                    slot.Root.SetActive(false);
                    continue;
                }

                BossStateEvent data = _activeBosses[i];
                slot.Root.SetActive(true);

                Color accent = (data.IsFinalBoss || data.IsEnraged) ? UIThemeConfig.DangerRed : UIThemeConfig.ActionAmber;
                if (slot.Border != null) slot.Border.effectColor = accent;
                if (slot.HpFill != null)
                {
                    slot.HpFill.color = accent;
                    slot.HpFill.rectTransform.localScale = new Vector3(
                        data.MaxHp > 0f ? Mathf.Clamp01(data.Hp / data.MaxHp) : 0f, 1f, 1f);
                }

                string title = data.IsEnraged
                    ? $"{data.BossName} [{LocalizationService.T("boss_enrage_tag")}]"
                    : data.BossName;
                slot.NameText.color = accent;
                UIThemeConfig.SetDualText(slot.NameText, title);

                if (data.IsFinalBoss && data.AliveCores >= 0)
                {
                    UIThemeConfig.SetDualText(slot.CoresText, LocalizationService.Format("cores_label", data.AliveCores));
                }
                else
                {
                    slot.CoresText.text = string.Empty;
                }

                int totalSec = Mathf.Max(0, Mathf.CeilToInt(data.TimeRemaining));
                int mm = totalSec / 60;
                int ss = totalSec % 60;
                slot.TimerText.color = (data.IsEnraged || totalSec <= 15)
                    ? UIThemeConfig.DangerRed
                    : (totalSec <= 30 ? UIThemeConfig.ActionAmber : UIThemeConfig.TextPrimary);
                UIThemeConfig.SetDualText(slot.TimerText, $"<mspace=0.6em>{mm:00}:{ss:00}</mspace>");
            }

            LayoutBossSlots();
        }

        private void LayoutBossSlots()
        {
            float width = _isPortrait ? 380f : 540f;
            float height = _isPortrait ? 54f : 58f;
            float spacing = 6f;

            for (int i = 0; i < MaxBossBars; i++)
            {
                BossBarSlot slot = _bossSlots[i];
                if (slot == null || slot.Rect == null) continue;
                slot.Rect.anchoredPosition = new Vector2(0f, -i * (height + spacing));
                slot.Rect.sizeDelta = new Vector2(width, height);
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
                return;
            }
            Color rCol = RarityStyles.GetUiColor(part.rarity);
            if (_slotOutlines[idx] != null) _slotOutlines[idx].effectColor = new Color(rCol.r, rCol.g, rCol.b, 0.6f);
            if (_slotStrips[idx] != null) _slotStrips[idx].color = rCol;
            _slotLabels[idx].color = UIThemeConfig.TextPrimary;
            UIThemeConfig.SetDualText(_slotLabels[idx], part.title.Get());
        }
    }
}
