using Game.Core;
using Game.Data;
using Game.Tank;
using Game.UI.Common;
using Game.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YG;

namespace Game.UI.Modals
{
    /// <summary>
    /// Светлое дружелюбное окно паузы с двумя раздельными ползунками громкости («Музыка» и «Звуки», по умолчанию 15%),
    /// динамическими иконками звука, процентами в AtariFont, тумблером автоприцела и сменой языка.
    /// </summary>
    public sealed class PauseModalView : MonoBehaviour
    {
        private TMP_Text _titleText;
        private TMP_Text _resumeLabel;
        private Slider _musicSlider;
        private TMP_Text _musicTitleLabel;
        private TMP_Text _musicPctLabel;
        private Image _musicIcon;

        private Slider _sfxSlider;
        private TMP_Text _sfxTitleLabel;
        private TMP_Text _sfxPctLabel;
        private Image _sfxIcon;

        private TMP_Text _aimLabel;
        private Image _aimBg;
        private BeveledBorder _aimBorder;
        private Button _autoFireBtn;
        private TMP_Text _autoFireLabel;
        private Image _autoFireBg;
        private TMP_Text _shakeLabel;
        private Image _shakeBg;
        private BeveledBorder _shakeBorder;
        private TMP_Text _langLabel;
        private TMP_Text _hangarLabel;
        private TMP_Text _synergyHeaderText;
        private TMP_Text _synergyBodyText;

        public void Build(Transform parent)
        {
            var backdrop = UIThemeConfig.CreatePanel(transform, "Backdrop", UIThemeConfig.ModalBackdrop, null, true);
            backdrop.sprite = null;
            UIThemeConfig.StretchFull(backdrop.rectTransform);

            var panel = UIThemeConfig.CreatePanel(backdrop.transform, "PausePanel", UIThemeConfig.SurfaceDark, UIThemeConfig.BorderSubtle, true);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(640f, 848f);

            _titleText = UIThemeConfig.CreateText(pRt, "Title", LocalizationService.T("pause_title"), UITypography.Title, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _titleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _titleText.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            _titleText.rectTransform.sizeDelta = new Vector2(0f, 48f);

            var resume = UIThemeConfig.CreateButton(pRt, "ResumeBtn", LocalizationService.T("resume_btn"), UIThemeConfig.ActionAmber, UIThemeConfig.TextOnLight, UITypography.Subtitle);
            PlaceRow(resume.button.GetComponent<RectTransform>(), -84f, 64f);
            _resumeLabel = resume.label;
            resume.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                GameBootstrapper.Instance?.SetAppState(AppState.Playing);
            });

            // Ползунок 1: Музыка (по умолчанию 15%)
            float initMusic = YG2.saves != null ? YG2.saves.musicVolume : 0.15f;
            var mRow = UIThemeConfig.CreateVolumeSliderRow(pRt, "MusicSliderRow", LocalizationService.T("music_vol"), initMusic, UIThemeConfig.TacticalCyan, v =>
            {
                if (YG2.saves != null)
                {
                    YG2.saves.musicVolume = v;
                    if (v > 0.005f) YG2.saves.isMuted = false;
                }
                GameBootstrapper.Instance?.Audio?.ApplyVolumes();
                GameBootstrapper.Instance?.YandexPlatform?.RefreshAudioSettings();
                GameBootstrapper.Instance?.Platform?.SaveProgress(false);
            });
            PlaceRow((RectTransform)mRow.slider.transform.parent, -162f, 58f);
            _musicSlider = mRow.slider;
            _musicTitleLabel = mRow.titleLabel;
            _musicPctLabel = mRow.percentLabel;
            _musicIcon = mRow.soundIcon;

            // Ползунок 2: Звуки эффектов (по умолчанию 15%)
            float initSfx = YG2.saves != null ? YG2.saves.sfxVolume : 0.15f;
            var sRow = UIThemeConfig.CreateVolumeSliderRow(pRt, "SfxSliderRow", LocalizationService.T("sfx_vol"), initSfx, UIThemeConfig.HpGreen, v =>
            {
                if (YG2.saves != null)
                {
                    YG2.saves.sfxVolume = v;
                    if (v > 0.005f) YG2.saves.isMuted = false;
                }
                GameBootstrapper.Instance?.Audio?.ApplyVolumes();
                GameBootstrapper.Instance?.YandexPlatform?.RefreshAudioSettings();
                GameBootstrapper.Instance?.Platform?.SaveProgress(false);
            });
            PlaceRow((RectTransform)sRow.slider.transform.parent, -232f, 58f);
            _sfxSlider = sRow.slider;
            _sfxTitleLabel = sRow.titleLabel;
            _sfxPctLabel = sRow.percentLabel;
            _sfxIcon = sRow.soundIcon;

            var aim = UIThemeConfig.CreateButton(pRt, "ControlModeBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderButton);
            PlaceRow(aim.button.GetComponent<RectTransform>(), -304f, 54f);
            _aimLabel = aim.label;
            _aimBg = aim.bg;
            _aimBorder = aim.button.GetComponent<BeveledBorder>();
            aim.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                if (YG2.saves != null) YG2.saves.twinStickMode = !YG2.saves.twinStickMode;
                GameBootstrapper.Instance?.Platform?.SaveProgress(true);
                RefreshLocalization();
            });

            var autoFire = UIThemeConfig.CreateButton(pRt, "TwinStickAutoFireBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderButton);
            PlaceRow(autoFire.button.GetComponent<RectTransform>(), -366f, 54f);
            _autoFireBtn = autoFire.button;
            _autoFireLabel = autoFire.label;
            _autoFireBg = autoFire.bg;
            autoFire.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                if (YG2.saves != null) YG2.saves.twinStickAutoFire = !YG2.saves.twinStickAutoFire;
                GameBootstrapper.Instance?.Platform?.SaveProgress(true);
                RefreshLocalization();
            });

            var shake = UIThemeConfig.CreateButton(pRt, "ScreenShakeBtn", "", UIThemeConfig.TacticalLime, UIThemeConfig.TextOnLight, UITypography.Body, UIThemeConfig.TacticalLime);
            PlaceRow(shake.button.GetComponent<RectTransform>(), -432f, 58f);
            _shakeLabel = shake.label;
            _shakeBg = shake.bg;
            _shakeBorder = shake.button.GetComponent<BeveledBorder>();
            shake.button.onClick.AddListener(() =>
            {
                GameBootstrapper.Instance?.Audio?.PlayUiClick();
                TopDownCameraRig3D camRig = RunSessionController.Instance != null ? RunSessionController.Instance.CameraRig : null;
                bool current = camRig != null ? camRig.IsScreenShakeEnabled : TopDownCameraRig3D.LoadScreenShakePref();
                bool next = !current;
                if (camRig != null)
                {
                    camRig.SetScreenShakeEnabled(next);
                }
                else
                {
                    PlayerPrefs.SetInt("ts2_screen_shake_enabled", next ? 1 : 0);
                    PlayerPrefs.Save();
                }
                RefreshLocalization();
            });

            var lang = UIThemeConfig.CreateButton(pRt, "LangBtn", "", UIThemeConfig.SurfaceElevated, UIThemeConfig.TextPrimary, UITypography.Body, UIThemeConfig.BorderButton);
            PlaceRow(lang.button.GetComponent<RectTransform>(), -502f, 58f);
            _langLabel = lang.label;
            if (UIThemeConfig.WorldIcon != null)
            {
                var wImg = UIThemeConfig.CreateIconImage(lang.button.transform, "Globe", UIThemeConfig.WorldIcon, UIThemeConfig.TacticalCyan, new Vector2(26f, 26f));
                wImg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                wImg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                wImg.rectTransform.pivot = new Vector2(0f, 0.5f);
                wImg.rectTransform.anchoredPosition = new Vector2(18f, 0f);
            }
            lang.button.onClick.AddListener(() => LocalizationService.CycleLanguage(GameBootstrapper.Instance?.Platform));

            // Компактный блок «Активные синергии» (помогает видеть, какую деталь искать в ящиках)
            var synBox = UIThemeConfig.CreatePanel(pRt, "SynergiesBox", UIThemeConfig.SurfaceCard, UIThemeConfig.BorderSubtle, false);
            PlaceRow(synBox.rectTransform, -572f, 166f);

            _synergyHeaderText = UIThemeConfig.CreateText(synBox.rectTransform, "SynHeader", LocalizationService.T("pause_synergies_title"), UITypography.Body, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _synergyHeaderText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _synergyHeaderText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _synergyHeaderText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _synergyHeaderText.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            _synergyHeaderText.rectTransform.sizeDelta = new Vector2(-24f, 26f);

            _synergyBodyText = UIThemeConfig.CreateText(synBox.rectTransform, "SynBody", "", UITypography.Caption, UIThemeConfig.TextPrimary, TextAlignmentOptions.TopLeft, false);
            UITypography.ApplyAutoSize(_synergyBodyText, UITypography.Caption, UITypography.Caption);
            _synergyBodyText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _synergyBodyText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _synergyBodyText.rectTransform.offsetMin = new Vector2(12f, 8f);
            _synergyBodyText.rectTransform.offsetMax = new Vector2(-12f, -34f);

            var hangar = UIThemeConfig.CreateButton(pRt, "HangarBtn", LocalizationService.T("hangar_return_btn"), UIThemeConfig.DangerRed, Color.white, UITypography.Subtitle);
            UITypography.ApplyAutoSize(hangar.label, UITypography.Subtitle, UITypography.Body);
            PlaceRow(hangar.button.GetComponent<RectTransform>(), -754f, 64f);
            _hangarLabel = hangar.label;
            hangar.button.onClick.AddListener(() => RunSessionController.Instance?.ReturnToHangar(true));

            RefreshLocalization();
            gameObject.SetActive(false);
        }

        private static void PlaceRow(RectTransform rt, float y, float height)
        {
            rt.anchorMin = new Vector2(0.08f, 1f);
            rt.anchorMax = new Vector2(0.92f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, height);
        }

        public void Show()
        {
            SyncSlidersFromSave();
            RefreshLocalization();
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void SyncSlidersFromSave()
        {
            if (YG2.saves == null) return;
            float mv = Mathf.Clamp01(YG2.saves.musicVolume);
            float sv = Mathf.Clamp01(YG2.saves.sfxVolume);
            if (_musicSlider != null)
            {
                _musicSlider.SetValueWithoutNotify(mv);
                _musicPctLabel.text = $"{Mathf.RoundToInt(mv * 100f)}%";
                Sprite sp = UIThemeConfig.GetSoundIcon(mv, false);
                if (sp != null && _musicIcon != null) _musicIcon.sprite = sp;
            }
            if (_sfxSlider != null)
            {
                _sfxSlider.SetValueWithoutNotify(sv);
                _sfxPctLabel.text = $"{Mathf.RoundToInt(sv * 100f)}%";
                Sprite sp = UIThemeConfig.GetSoundIcon(sv, false);
                if (sp != null && _sfxIcon != null) _sfxIcon.sprite = sp;
            }
        }

        public void RefreshLocalization()
        {
            if (_titleText == null) return;
            UIThemeConfig.SetDualText(_titleText, LocalizationService.T("pause_title"));
            UIThemeConfig.SetDualText(_resumeLabel, LocalizationService.T("resume_btn"));
            UIThemeConfig.SetDualText(_musicTitleLabel, LocalizationService.T("music_vol"));
            UIThemeConfig.SetDualText(_sfxTitleLabel, LocalizationService.T("sfx_vol"));

            bool twinStick = YG2.saves != null && YG2.saves.twinStickMode;
            string modeWord = LocalizationService.T(twinStick ? "control_mode_twinstick" : "control_mode_autoaim");
            UIThemeConfig.SetDualText(_aimLabel, $"{LocalizationService.T("control_mode_label")}: {modeWord}");
            if (_aimBg != null)
                _aimBg.color = twinStick ? UIThemeConfig.TacticalCyan : UIThemeConfig.SurfaceElevated;
            if (_aimLabel != null)
                _aimLabel.color = twinStick ? UIThemeConfig.TextOnLight : UIThemeConfig.TextPrimary;
            if (_aimBorder != null && _aimBorder.BorderImage != null)
                _aimBorder.BorderImage.color = twinStick ? UIThemeConfig.TacticalCyan : UIThemeConfig.BorderButton;

            bool isMobile = GameBootstrapper.Instance != null && GameBootstrapper.Instance.Platform != null && GameBootstrapper.Instance.Platform.IsMobile;
            bool autoFire = YG2.saves != null && YG2.saves.twinStickAutoFire;
            string autoFireWord = LocalizationService.T(autoFire ? "on_short" : "off_short");
            UIThemeConfig.SetDualText(_autoFireLabel, $"{LocalizationService.T("twinstick_autofire_label")}: {autoFireWord}");
            if (_autoFireBtn != null)
                _autoFireBtn.interactable = twinStick && !isMobile;
            if (_autoFireBg != null)
                _autoFireBg.color = (twinStick && !isMobile && autoFire) ? UIThemeConfig.TacticalLime : UIThemeConfig.SurfaceElevated;
            if (_autoFireLabel != null)
                _autoFireLabel.color = (twinStick && !isMobile) ? (autoFire ? UIThemeConfig.TextOnLight : UIThemeConfig.TextPrimary) : UIThemeConfig.TextSecondary;

            TopDownCameraRig3D camRig = RunSessionController.Instance != null ? RunSessionController.Instance.CameraRig : null;
            bool shakeOn = camRig != null ? camRig.IsScreenShakeEnabled : TopDownCameraRig3D.LoadScreenShakePref();
            string shakeStateWord = LocalizationService.T(shakeOn ? "on_short" : "off_short");
            UIThemeConfig.SetDualText(_shakeLabel, $"{LocalizationService.T("screen_shake_label")}: {shakeStateWord}");
            if (_shakeBg != null)
            {
                _shakeBg.color = shakeOn ? UIThemeConfig.TacticalLime : UIThemeConfig.SurfaceElevated;
            }
            if (_shakeLabel != null)
            {
                _shakeLabel.color = shakeOn ? UIThemeConfig.TextOnLight : UIThemeConfig.TextPrimary;
            }
            if (_shakeBorder != null && _shakeBorder.BorderImage != null)
            {
                _shakeBorder.BorderImage.color = shakeOn ? UIThemeConfig.ButtonInnerContour : UIThemeConfig.BorderButton;
            }

            UIThemeConfig.SetDualText(_langLabel, $"{LocalizationService.T("language_label")} {LocalizationService.GetNativeName()}");
            UIThemeConfig.SetDualText(_hangarLabel, LocalizationService.T("hangar_return_btn"));
            RefreshSynergiesBlock();
        }

        private void RefreshSynergiesBlock()
        {
            if (_synergyHeaderText == null || _synergyBodyText == null) return;
            UIThemeConfig.SetDualText(_synergyHeaderText, LocalizationService.T("pause_synergies_title"));

            var run = RunSessionController.Instance;
            if (run == null || run.Synergies == null)
            {
                UIThemeConfig.SetDualText(_synergyBodyText, LocalizationService.T("pause_synergies_none"));
                return;
            }

            var sb = new System.Text.StringBuilder(320);
            int shown = 0;
            // Сначала активные (3/3 и 2/3), затем частичные (1/3) если активных нет
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1 && shown > 0) break;
                for (int i = 0; i < BuildSynergyEvaluator.SynergyCount; i++)
                {
                    BuildSynergyState s = run.Synergies.GetStateByIndex(i);
                    bool match = pass == 0 ? s.Tier > 0 : s.MatchCount == 1;
                    if (!match) continue;

                    if (shown > 0) sb.Append('\n');
                    string name = LocalizationService.T(BuildSynergyEvaluator.GetNameLocKey(s.Id));
                    string colorHex = s.Tier >= 2 ? "FBBF24" : (s.Tier == 1 ? "38BDF8" : "94A3B8");
                    sb.Append("<color=#").Append(colorHex).Append("><b>").Append(name).Append(" ").Append(s.MatchCount).Append("/3</b></color>");

                    BuildSynergyEvaluator.GetComponentLocKeys(s.Id, out string kA, out string kB, out string kD);
                    sb.Append("  (");
                    AppendComp(sb, LocalizationService.T(kA), s.HasSlotA);
                    sb.Append(", ");
                    AppendComp(sb, LocalizationService.T(kB), s.HasSlotB);
                    sb.Append(", ");
                    AppendComp(sb, LocalizationService.T(kD), s.HasDrone);
                    sb.Append(')');

                    if (s.Tier > 0)
                    {
                        sb.Append('\n').Append("<color=#10B981>").Append(LocalizationService.T(BuildSynergyEvaluator.GetBonusLocKey(s.Id, s.Tier))).Append("</color>");
                    }
                    shown++;
                }
            }

            if (shown == 0)
            {
                UIThemeConfig.SetDualText(_synergyBodyText, LocalizationService.T("pause_synergies_none"));
            }
            else
            {
                UIThemeConfig.SetDualText(_synergyBodyText, sb.ToString());
            }
        }

        private static void AppendComp(System.Text.StringBuilder sb, string label, bool active)
        {
            if (active) sb.Append("<color=#F8FAFC>").Append(label).Append("</color>");
            else sb.Append("<color=#64748B>").Append(label).Append("</color>");
        }
    }
}
