using Game.Core;
using Game.Data;
using Game.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.UI.Modals
{
    /// <summary>
    /// Светлое дружелюбное окно радиосвязи с портретом персонажа, Bulatov для речи и AtariFont для цифр.
    /// </summary>
    public sealed class DialogueOverlayView : MonoBehaviour
    {
        private UnityEngine.UI.Image _boxBg;
        private BeveledBorder _boxOutline;
        private UnityEngine.UI.Image _portraitBg;
        private TMP_Text _speakerName;
        private TMP_Text _speakerRole;
        private TMP_Text _bodyText;
        private TMP_Text _nextBtnLabel;
        private TMP_Text _skipBtnLabel;

        private string _rawFullLine = string.Empty;
        private int _visibleChars;
        private float _typeTimer;

        public void Build(Transform parent)
        {
            _boxBg = UIThemeConfig.CreatePanel(transform, "DialogueBox", UIThemeConfig.SurfaceDark, UIThemeConfig.TacticalCyan, true);
            _boxOutline = _boxBg.GetComponent<BeveledBorder>();
            var rt = _boxBg.rectTransform;
            rt.anchorMin = new Vector2(0.08f, 0.03f);
            rt.anchorMax = new Vector2(0.92f, 0.29f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _portraitBg = UIThemeConfig.CreatePanel(_boxBg.transform, "Portrait", UIThemeConfig.SurfaceElevated, UIThemeConfig.TacticalCyan, false);
            var pRt = _portraitBg.rectTransform;
            pRt.anchorMin = new Vector2(0f, 0.12f);
            pRt.anchorMax = new Vector2(0f, 0.88f);
            pRt.pivot = new Vector2(0f, 0.5f);
            pRt.anchoredPosition = new Vector2(18f, 0f);
            pRt.sizeDelta = new Vector2(136f, 0f);

            var emblem = UIThemeConfig.CreateText(_portraitBg.transform, "Callsign", "РАДИО", 22f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Center, true, FontStyles.Bold);
            UIThemeConfig.StretchFull(emblem.rectTransform);

            _speakerName = UIThemeConfig.CreateText(_boxBg.transform, "SpeakerName", "Commander", 25f, UIThemeConfig.TacticalCyan, TextAlignmentOptions.Left, true, FontStyles.Bold);
            _speakerName.rectTransform.anchorMin = new Vector2(0f, 0.72f);
            _speakerName.rectTransform.anchorMax = new Vector2(0.65f, 0.94f);
            _speakerName.rectTransform.offsetMin = new Vector2(174f, 0f);
            _speakerName.rectTransform.offsetMax = Vector2.zero;

            _speakerRole = UIThemeConfig.CreateText(_boxBg.transform, "SpeakerRole", "", 17f, UIThemeConfig.TextSecondary, TextAlignmentOptions.Right);
            _speakerRole.rectTransform.anchorMin = new Vector2(0.65f, 0.72f);
            _speakerRole.rectTransform.anchorMax = new Vector2(0.98f, 0.94f);
            _speakerRole.rectTransform.offsetMin = Vector2.zero;
            _speakerRole.rectTransform.offsetMax = new Vector2(-18f, 0f);

            _bodyText = UIThemeConfig.CreateText(_boxBg.transform, "LineBody", "", 21f, UIThemeConfig.TextPrimary, TextAlignmentOptions.TopLeft);
            _bodyText.rectTransform.anchorMin = new Vector2(0f, 0.28f);
            _bodyText.rectTransform.anchorMax = new Vector2(1f, 0.72f);
            _bodyText.rectTransform.offsetMin = new Vector2(174f, 4f);
            _bodyText.rectTransform.offsetMax = new Vector2(-18f, -4f);

            var nextBtn = UIThemeConfig.CreateButton(_boxBg.transform, "NextBtn", LocalizationService.T("dialogue_next"), UIThemeConfig.TacticalCyan, Color.white, 19f);
            var nRt = nextBtn.button.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(1f, 0f);
            nRt.anchorMax = new Vector2(1f, 0f);
            nRt.pivot = new Vector2(1f, 0f);
            nRt.anchoredPosition = new Vector2(-18f, 12f);
            nRt.sizeDelta = new Vector2(236f, 52f);
            _nextBtnLabel = nextBtn.label;
            nextBtn.button.onClick.AddListener(HandleNextClick);

            var skipBtn = UIThemeConfig.CreateButton(_boxBg.transform, "SkipBtn", LocalizationService.T("dialogue_skip"), UIThemeConfig.SurfaceCard, UIThemeConfig.TextSecondary, 18f, UIThemeConfig.BorderSubtle);
            var sRt = skipBtn.button.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1f, 0f);
            sRt.anchorMax = new Vector2(1f, 0f);
            sRt.pivot = new Vector2(1f, 0f);
            sRt.anchoredPosition = new Vector2(-268f, 12f);
            sRt.sizeDelta = new Vector2(170f, 52f);
            _skipBtnLabel = skipBtn.label;
            skipBtn.button.onClick.AddListener(() => RunSessionController.Instance?.Dialogues?.SkipAll());

            gameObject.SetActive(false);
        }

        public void ShowLine(DialogueSequenceData seq, int lineIndex)
        {
            if (seq == null || seq.lines == null || lineIndex < 0 || lineIndex >= seq.lines.Length)
            {
                Hide();
                return;
            }

            DialogueLineData line = seq.lines[lineIndex];
            if (line.speaker != null)
            {
                UIThemeConfig.SetDualText(_speakerName, line.speaker.speakerName.Get());
                UIThemeConfig.SetDualText(_speakerRole, line.speaker.speakerRole.Get());
                Color accent = UIThemeConfig.TacticalCyan;
                if (line.speaker.characterId == "char_hive") accent = UIThemeConfig.DangerRed;
                else if (line.speaker.characterId == "char_engineer") accent = UIThemeConfig.ScrapGold;
                else if (line.speaker.characterId == "char_valkyrie") accent = UIThemeConfig.HpGreen;
                _speakerName.color = accent;
                if (_boxOutline != null) _boxOutline.effectColor = accent;
            }

            _rawFullLine = line.text.Get() ?? string.Empty;
            _visibleChars = 0;
            _typeTimer = 0f;
            _bodyText.text = string.Empty;
            UIThemeConfig.SetDualText(_nextBtnLabel, LocalizationService.T("dialogue_next"));
            UIThemeConfig.SetDualText(_skipBtnLabel, LocalizationService.T("dialogue_skip"));
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void HandleNextClick()
        {
            if (_visibleChars < _rawFullLine.Length)
            {
                _visibleChars = _rawFullLine.Length;
                UIThemeConfig.SetDualText(_bodyText, _rawFullLine);
                return;
            }
            RunSessionController.Instance?.Dialogues?.AdvanceLine();
        }

        private void Update()
        {
            if (!gameObject.activeSelf) return;

            if (_visibleChars < _rawFullLine.Length)
            {
                _typeTimer += Time.unscaledDeltaTime * 64f;
                int nextCount = Mathf.Min(_rawFullLine.Length, Mathf.FloorToInt(_typeTimer));
                if (nextCount != _visibleChars)
                {
                    _visibleChars = nextCount;
                    UIThemeConfig.SetDualText(_bodyText, _rawFullLine.Substring(0, _visibleChars));
                }
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            {
                HandleNextClick();
            }
        }
    }
}
