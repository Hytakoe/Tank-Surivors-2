using Game.Core;
using Game.Data;
using Game.Dialogue;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI.Modals
{
    /// <summary>
    /// Тактическое окно радиосвязи и досье боссов с квадратным портретом (preserveAspect),
    /// адаптивной вёрсткой (широкий экран / мобильный портрет) и Zero-Allocation печатью текста через maxVisibleCharacters.
    /// </summary>
    public sealed class DialogueOverlayView : MonoBehaviour
    {
        private const float TypeSpeedCharsPerSec = 68f;

        private Image _boxBg;
        private BeveledBorder _boxOutline;
        private RectTransform _boxRt;

        private Image _portraitFrame;
        private BeveledBorder _portraitOutline;
        private RectTransform _portraitRt;
        private Image _portraitImage;
        private TMP_Text _portraitFallbackLabel;

        private TMP_Text _speakerName;
        private TMP_Text _speakerRole;
        private TMP_Text _stepCounter;
        private TMP_Text _bodyText;

        private RectTransform _nextBtnRt;
        private RectTransform _skipBtnRt;
        private TMP_Text _nextBtnLabel;
        private TMP_Text _skipBtnLabel;
        private Image _nextBtnBg;
        private TMP_Text _nextBtnCaptionTarget;

        private RuntimeDialogueLine _activeLine;
        private int _activeLineIndex;
        private int _activeTotalLines = 1;
        private bool _hasActiveLine;
        private bool _isPortraitLayout;

        private string _rawFullLine = string.Empty;
        private int _visibleChars;
        private int _totalVisibleChars;
        private float _typeTimer;
        private int _lastAdvanceFrame = -1;

        public void Build(Transform parent)
        {
            _boxBg = UIThemeConfig.CreatePanel(transform, "DialogueBox", UIThemeConfig.SurfaceDark, UIThemeConfig.TacticalCyan, true);
            _boxOutline = _boxBg.GetComponent<BeveledBorder>();
            _boxRt = _boxBg.rectTransform;

            // Клик по самой рамке диалога тоже листает/ускоряет реплику (удобно на мобильных)
            var boxBtn = _boxBg.gameObject.AddComponent<Button>();
            boxBtn.targetGraphic = _boxBg;
            boxBtn.transition = Selectable.Transition.None;
            boxBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            boxBtn.onClick.AddListener(HandleNextClick);

            // Квадратная рамка портрета с защитным фоном и скошенной кромкой
            _portraitFrame = UIThemeConfig.CreatePanel(_boxBg.transform, "PortraitFrame", UIThemeConfig.SliderTrack, UIThemeConfig.TacticalCyan, false);
            _portraitOutline = _portraitFrame.GetComponent<BeveledBorder>();
            _portraitRt = _portraitFrame.rectTransform;

            var portraitImgGo = new GameObject("PortraitImage", typeof(RectTransform), typeof(Image));
            portraitImgGo.transform.SetParent(_portraitFrame.transform, false);
            _portraitImage = portraitImgGo.GetComponent<Image>();
            _portraitImage.preserveAspect = true;
            _portraitImage.raycastTarget = false;
            _portraitImage.color = Color.white;
            UIThemeConfig.StretchFull(_portraitImage.rectTransform, 6f, 6f, 6f, 6f);
            _portraitImage.gameObject.SetActive(false);

            _portraitFallbackLabel = UIThemeConfig.CreateText(
                _portraitFrame.transform,
                "CallsignFallback",
                LocalizationService.T("dialogue_radio_fallback"),
                UITypography.Body,
                UIThemeConfig.TacticalCyan,
                TextAlignmentOptions.Center,
                true,
                FontStyles.Bold);
            UITypography.ApplyAutoSize(_portraitFallbackLabel, UITypography.Body, UITypography.Caption);
            UIThemeConfig.StretchFull(_portraitFallbackLabel.rectTransform, 8f, 8f, 8f, 8f);

            // Шапка: имя/позывной, роль и счётчик реплик
            _speakerName = UIThemeConfig.CreateText(_boxBg.transform, "SpeakerName", "", UITypography.Subtitle, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _speakerName.textWrappingMode = TextWrappingModes.NoWrap;
            UITypography.ApplyAutoSize(_speakerName, UITypography.Subtitle, UITypography.Body);

            _speakerRole = UIThemeConfig.CreateText(_boxBg.transform, "SpeakerRole", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Right);
            _speakerRole.textWrappingMode = TextWrappingModes.NoWrap;

            _stepCounter = UIThemeConfig.CreateDigitsText(_boxBg.transform, "StepCounter", "", UITypography.Caption, UIThemeConfig.TextSecondary, TextAlignmentOptions.Left, FontStyles.Bold);
            _stepCounter.gameObject.SetActive(false);

            // Основной текст реплики (авторазмер + Zero-Allocation печать через maxVisibleCharacters)
            _bodyText = UIThemeConfig.CreateText(_boxBg.transform, "LineBody", "", UITypography.Body, UIThemeConfig.TextPrimary, TextAlignmentOptions.TopLeft);
            UITypography.ApplyAutoSize(_bodyText, UITypography.Body, UITypography.Caption);

            // Кнопки управления диалогом
            var nextBtn = UIThemeConfig.CreateButton(_boxBg.transform, "NextBtn", LocalizationService.T("dialogue_next"), UIThemeConfig.TacticalCyan, Color.white, UITypography.Body);
            _nextBtnRt = nextBtn.button.GetComponent<RectTransform>();
            _nextBtnLabel = nextBtn.label;
            _nextBtnCaptionTarget = nextBtn.label;
            _nextBtnBg = nextBtn.bg;
            UITypography.ApplyAutoSize(_nextBtnLabel, UITypography.Body, UITypography.Caption);
            nextBtn.button.navigation = new Navigation { mode = Navigation.Mode.None };
            nextBtn.button.onClick.AddListener(HandleNextClick);

            var skipBtn = UIThemeConfig.CreateButton(_boxBg.transform, "SkipBtn", LocalizationService.T("dialogue_skip"), UIThemeConfig.SurfaceCard, UIThemeConfig.TextSecondary, UITypography.Body, UIThemeConfig.BorderSubtle);
            _skipBtnRt = skipBtn.button.GetComponent<RectTransform>();
            _skipBtnLabel = skipBtn.label;
            UITypography.ApplyAutoSize(_skipBtnLabel, UITypography.Body, UITypography.Caption);
            skipBtn.button.navigation = new Navigation { mode = Navigation.Mode.None };
            skipBtn.button.onClick.AddListener(() => RunSessionController.Instance?.Dialogues?.SkipAll());

            ApplyResponsiveLayout(ResolveIsPortrait());
            gameObject.SetActive(false);
        }

        private bool ResolveIsPortrait()
        {
            RectTransform parentRt = transform.parent as RectTransform;
            if (parentRt != null)
            {
                Rect r = parentRt.rect;
                if (r.width > 1f && r.height > 1f)
                {
                    return r.width < r.height;
                }
            }
            return Screen.width < Screen.height;
        }

        public void ApplyResponsiveLayout(bool isPortrait)
        {
            if (_boxRt == null) return;
            _isPortraitLayout = isPortrait;

            if (isPortrait)
            {
                // Портретный экран телефона: приподнимаем выше нижнего края / стики-баннера и даём тексту всю ширину под портретом
                _boxRt.anchorMin = new Vector2(0.03f, 0.06f);
                _boxRt.anchorMax = new Vector2(0.97f, 0.06f);
                _boxRt.pivot = new Vector2(0.5f, 0f);
                _boxRt.offsetMin = Vector2.zero;
                _boxRt.offsetMax = Vector2.zero;
                _boxRt.sizeDelta = new Vector2(0f, 326f);

                _portraitRt.anchorMin = new Vector2(0f, 1f);
                _portraitRt.anchorMax = new Vector2(0f, 1f);
                _portraitRt.pivot = new Vector2(0f, 1f);
                _portraitRt.anchoredPosition = new Vector2(16f, -14f);
                _portraitRt.sizeDelta = new Vector2(112f, 112f);

                _speakerName.rectTransform.anchorMin = new Vector2(0f, 1f);
                _speakerName.rectTransform.anchorMax = new Vector2(1f, 1f);
                _speakerName.rectTransform.pivot = new Vector2(0.5f, 1f);
                _speakerName.rectTransform.offsetMin = new Vector2(142f, -62f);
                _speakerName.rectTransform.offsetMax = new Vector2(-18f, -20f);
                _speakerName.alignment = TextAlignmentOptions.Left;

                _speakerRole.rectTransform.anchorMin = new Vector2(0f, 1f);
                _speakerRole.rectTransform.anchorMax = new Vector2(1f, 1f);
                _speakerRole.rectTransform.pivot = new Vector2(0.5f, 1f);
                _speakerRole.rectTransform.offsetMin = new Vector2(142f, -94f);
                _speakerRole.rectTransform.offsetMax = new Vector2(-18f, -62f);
                _speakerRole.alignment = TextAlignmentOptions.Left;

                _stepCounter.rectTransform.anchorMin = new Vector2(0f, 1f);
                _stepCounter.rectTransform.anchorMax = new Vector2(1f, 1f);
                _stepCounter.rectTransform.pivot = new Vector2(0.5f, 1f);
                _stepCounter.rectTransform.offsetMin = new Vector2(142f, -124f);
                _stepCounter.rectTransform.offsetMax = new Vector2(-18f, -96f);
                _stepCounter.alignment = TextAlignmentOptions.Left;

                _bodyText.rectTransform.anchorMin = new Vector2(0f, 0f);
                _bodyText.rectTransform.anchorMax = new Vector2(1f, 1f);
                _bodyText.rectTransform.offsetMin = new Vector2(18f, 70f);
                _bodyText.rectTransform.offsetMax = new Vector2(-18f, -134f);

                _skipBtnRt.anchorMin = new Vector2(0.04f, 0f);
                _skipBtnRt.anchorMax = new Vector2(0.46f, 0f);
                _skipBtnRt.pivot = new Vector2(0.5f, 0f);
                _skipBtnRt.offsetMin = new Vector2(0f, 14f);
                _skipBtnRt.offsetMax = new Vector2(0f, 62f);

                _nextBtnRt.anchorMin = new Vector2(0.49f, 0f);
                _nextBtnRt.anchorMax = new Vector2(0.96f, 0f);
                _nextBtnRt.pivot = new Vector2(0.5f, 0f);
                _nextBtnRt.offsetMin = new Vector2(0f, 14f);
                _nextBtnRt.offsetMax = new Vector2(0f, 62f);
            }
            else
            {
                // Широкий экран / горизонтальный планшет: фиксированная высота 226px, строгий квадратный портрет 176x176
                _boxRt.anchorMin = new Vector2(0.06f, 0.05f);
                _boxRt.anchorMax = new Vector2(0.94f, 0.05f);
                _boxRt.pivot = new Vector2(0.5f, 0f);
                _boxRt.offsetMin = Vector2.zero;
                _boxRt.offsetMax = Vector2.zero;
                _boxRt.sizeDelta = new Vector2(0f, 226f);

                _portraitRt.anchorMin = new Vector2(0f, 0.5f);
                _portraitRt.anchorMax = new Vector2(0f, 0.5f);
                _portraitRt.pivot = new Vector2(0f, 0.5f);
                _portraitRt.anchoredPosition = new Vector2(22f, 0f);
                _portraitRt.sizeDelta = new Vector2(176f, 176f);

                _speakerName.rectTransform.anchorMin = new Vector2(0f, 1f);
                _speakerName.rectTransform.anchorMax = new Vector2(0.62f, 1f);
                _speakerName.rectTransform.pivot = new Vector2(0f, 1f);
                _speakerName.rectTransform.offsetMin = new Vector2(218f, -54f);
                _speakerName.rectTransform.offsetMax = new Vector2(-8f, -14f);
                _speakerName.alignment = TextAlignmentOptions.Left;

                _speakerRole.rectTransform.anchorMin = new Vector2(0.62f, 1f);
                _speakerRole.rectTransform.anchorMax = new Vector2(1f, 1f);
                _speakerRole.rectTransform.pivot = new Vector2(1f, 1f);
                _speakerRole.rectTransform.offsetMin = new Vector2(0f, -54f);
                _speakerRole.rectTransform.offsetMax = new Vector2(-22f, -14f);
                _speakerRole.alignment = TextAlignmentOptions.Right;

                _bodyText.rectTransform.anchorMin = new Vector2(0f, 0f);
                _bodyText.rectTransform.anchorMax = new Vector2(1f, 1f);
                _bodyText.rectTransform.offsetMin = new Vector2(218f, 66f);
                _bodyText.rectTransform.offsetMax = new Vector2(-22f, -56f);

                _stepCounter.rectTransform.anchorMin = new Vector2(0f, 0f);
                _stepCounter.rectTransform.anchorMax = new Vector2(0f, 0f);
                _stepCounter.rectTransform.pivot = new Vector2(0f, 0f);
                _stepCounter.rectTransform.offsetMin = new Vector2(218f, 14f);
                _stepCounter.rectTransform.offsetMax = new Vector2(320f, 56f);
                _stepCounter.alignment = TextAlignmentOptions.Left;

                _nextBtnRt.anchorMin = new Vector2(1f, 0f);
                _nextBtnRt.anchorMax = new Vector2(1f, 0f);
                _nextBtnRt.pivot = new Vector2(1f, 0f);
                _nextBtnRt.offsetMin = Vector2.zero;
                _nextBtnRt.offsetMax = Vector2.zero;
                _nextBtnRt.anchoredPosition = new Vector2(-20f, 12f);
                _nextBtnRt.sizeDelta = new Vector2(246f, 46f);

                _skipBtnRt.anchorMin = new Vector2(1f, 0f);
                _skipBtnRt.anchorMax = new Vector2(1f, 0f);
                _skipBtnRt.pivot = new Vector2(1f, 0f);
                _skipBtnRt.offsetMin = Vector2.zero;
                _skipBtnRt.offsetMax = Vector2.zero;
                _skipBtnRt.anchoredPosition = new Vector2(-280f, 12f);
                _skipBtnRt.sizeDelta = new Vector2(168f, 46f);
            }
        }

        public void ShowLine(DialogueSequenceData seq, int lineIndex)
        {
            if (seq == null || seq.lines == null || lineIndex < 0 || lineIndex >= seq.lines.Length)
            {
                Hide();
                return;
            }

            DialogueLineData line = seq.lines[lineIndex];
            CharacterProfileData sp = line.speaker;
            string charId = sp != null ? sp.characterId : null;
            string explicitKey = !string.IsNullOrEmpty(line.portraitKey)
                ? line.portraitKey
                : (sp != null ? sp.portraitKey : null);
            string portraitKey = DialoguePortraitProvider.ResolveForAssetLine(seq.sequenceId, charId, explicitKey);

            Color accent = UIThemeConfig.TacticalCyan;
            if (sp != null)
            {
                if (charId == "char_hive") accent = UIThemeConfig.DangerRed;
                else if (charId == "char_engineer") accent = UIThemeConfig.ScrapGold;
                else if (charId == "char_valkyrie") accent = UIThemeConfig.HpGreen;
                else if (portraitKey == DialoguePortraitProvider.CommanderAlert) accent = UIThemeConfig.DangerRed;
            }

            var resolved = new RuntimeDialogueLine
            {
                DirectSpeakerName = sp != null ? sp.speakerName.Get() : string.Empty,
                DirectSpeakerRole = sp != null ? sp.speakerRole.Get() : string.Empty,
                DirectText = line.text.Get() ?? string.Empty,
                PortraitKey = portraitKey,
                OverrideSprite = sp != null ? sp.portraitSprite : null,
                AccentColor = accent
            };

            ShowResolvedLine(resolved, lineIndex, seq.lines.Length);
        }

        public void ShowResolvedLine(RuntimeDialogueLine line, int lineIndex, int totalCount)
        {
            _activeLine = line;
            _activeLineIndex = lineIndex;
            _activeTotalLines = Mathf.Max(1, totalCount);
            _hasActiveLine = true;

            bool currentPortrait = ResolveIsPortrait();
            if (currentPortrait != _isPortraitLayout)
            {
                ApplyResponsiveLayout(currentPortrait);
            }

            ApplyLineContent(line, lineIndex, _activeTotalLines, restartTypewriter: true);
        }

        public void RefreshLocalization()
        {
            if (!_hasActiveLine || !gameObject.activeSelf) return;

            var dialogues = RunSessionController.Instance?.Dialogues;
            if (dialogues != null && dialogues.TryGetCurrentResolvedLine(out RuntimeDialogueLine updated))
            {
                _activeLine = updated;
                _activeLineIndex = dialogues.CurrentLineIndex;
                _activeTotalLines = Mathf.Max(1, dialogues.TotalLineCount);
            }

            bool finishedTyping = _visibleChars >= _totalVisibleChars;
            ApplyLineContent(_activeLine, _activeLineIndex, _activeTotalLines, restartTypewriter: !finishedTyping);
        }

        public void Hide()
        {
            _hasActiveLine = false;
            gameObject.SetActive(false);
        }

        private void ApplyLineContent(RuntimeDialogueLine line, int lineIndex, int totalCount, bool restartTypewriter)
        {
            Color accent = line.AccentColor.a > 0.05f ? line.AccentColor : UIThemeConfig.TacticalCyan;

            string speakerName = !string.IsNullOrEmpty(line.SpeakerNameLocKey)
                ? LocalizationService.T(line.SpeakerNameLocKey)
                : (line.DirectSpeakerName ?? string.Empty);

            string speakerRole = !string.IsNullOrEmpty(line.SpeakerRoleLocKey)
                ? LocalizationService.T(line.SpeakerRoleLocKey)
                : (line.DirectSpeakerRole ?? string.Empty);

            string body;
            if (!string.IsNullOrEmpty(line.TextLocKey))
            {
                body = !string.IsNullOrEmpty(line.TextFormatArg0)
                    ? LocalizationService.Format(line.TextLocKey, line.TextFormatArg0)
                    : LocalizationService.T(line.TextLocKey);
            }
            else
            {
                body = line.DirectText ?? string.Empty;
            }

            UIThemeConfig.SetDualText(_speakerName, speakerName);
            UIThemeConfig.SetDualText(_speakerRole, speakerRole);
            _speakerName.color = accent;
            if (_boxOutline != null) _boxOutline.effectColor = accent;
            if (_portraitOutline != null) _portraitOutline.effectColor = accent;
            if (_portraitFallbackLabel != null) _portraitFallbackLabel.color = accent;

            // Кэшированная загрузка портрета с безопасным фоллбэком (без ошибок при отсутствии спрайта)
            Sprite portrait = line.OverrideSprite != null
                ? line.OverrideSprite
                : DialoguePortraitProvider.GetPortrait(line.PortraitKey);

            bool hasPortrait = portrait != null;
            if (_portraitImage != null)
            {
                _portraitImage.sprite = portrait;
                _portraitImage.enabled = hasPortrait;
                _portraitImage.gameObject.SetActive(hasPortrait);
            }
            if (_portraitFallbackLabel != null)
            {
                UIThemeConfig.SetDualText(_portraitFallbackLabel, LocalizationService.T("dialogue_radio_fallback"));
                _portraitFallbackLabel.gameObject.SetActive(!hasPortrait);
            }

            if (_stepCounter != null)
            {
                bool showCounter = totalCount > 1;
                _stepCounter.gameObject.SetActive(showCounter);
                if (showCounter)
                {
                    _stepCounter.text = $"{lineIndex + 1} / {totalCount}";
                }
            }

            // Кнопка Далее / Готово (без упоминания [Пробел]/[Space] на мобильных)
            bool isLast = lineIndex >= totalCount - 1;
            bool isMobile = GameBootstrapper.Instance != null &&
                            GameBootstrapper.Instance.Platform != null &&
                            GameBootstrapper.Instance.Platform.IsMobile;

            string nextCaption = isLast
                ? LocalizationService.T("dialogue_done")
                : LocalizationService.T(isMobile ? "dialogue_next_mobile" : "dialogue_next");
            UIThemeConfig.SetDualText(_nextBtnLabel, nextCaption);
            UIThemeConfig.SetDualText(_skipBtnLabel, LocalizationService.T("dialogue_skip"));

            if (_nextBtnBg != null)
            {
                _nextBtnBg.color = accent;
                float lum = accent.r * 0.299f + accent.g * 0.587f + accent.b * 0.114f;
                if (_nextBtnCaptionTarget != null)
                {
                    _nextBtnCaptionTarget.color = lum > 0.6f ? UIThemeConfig.TextOnLight : Color.white;
                }
            }

            _rawFullLine = body ?? string.Empty;
            UIThemeConfig.SetDualText(_bodyText, _rawFullLine);

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            _bodyText.ForceMeshUpdate(true, true);
            int charCount = _bodyText.textInfo != null ? _bodyText.textInfo.characterCount : 0;
            if (charCount == 0 && _rawFullLine.Length > 0)
            {
                charCount = _rawFullLine.Length;
            }
            _totalVisibleChars = charCount;

            if (restartTypewriter)
            {
                _visibleChars = 0;
                _typeTimer = 0f;
                _bodyText.maxVisibleCharacters = 0;
            }
            else
            {
                _visibleChars = _totalVisibleChars;
                _bodyText.maxVisibleCharacters = int.MaxValue;
            }
        }

        private void HandleNextClick()
        {
            if (!_hasActiveLine || Time.frameCount == _lastAdvanceFrame) return;
            _lastAdvanceFrame = Time.frameCount;

            if (_visibleChars < _totalVisibleChars)
            {
                _visibleChars = _totalVisibleChars;
                _bodyText.maxVisibleCharacters = int.MaxValue;
                return;
            }

            RunSessionController.Instance?.Dialogues?.AdvanceLine();
        }

        private void Update()
        {
            if (!gameObject.activeSelf) return;

            if (_visibleChars < _totalVisibleChars)
            {
                _typeTimer += Time.unscaledDeltaTime * TypeSpeedCharsPerSec;
                int nextCount = Mathf.Min(_totalVisibleChars, Mathf.FloorToInt(_typeTimer));
                if (nextCount != _visibleChars)
                {
                    _visibleChars = nextCount;
                    _bodyText.maxVisibleCharacters = nextCount;
                }
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                HandleNextClick();
            }
        }
    }
}
