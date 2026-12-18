using Game.Core;
using TMPro;
using UnityEngine;

namespace Game.UI.Common
{
    /// <summary>Светлое скруглённое уведомление-тост со шрифтами Bulatov + AtariFont.</summary>
    public sealed class ToastNotificationView : MonoBehaviour
    {
        private UnityEngine.UI.Image _bg;
        private BeveledBorder _outline;
        private TMP_Text _text;
        private CanvasGroup _group;
        private float _timer;

        public void Build(Transform parent)
        {
            _bg = UIThemeConfig.CreatePanel(parent, "ToastBanner", UIThemeConfig.SurfaceCard, UIThemeConfig.TacticalCyan, false, true);
            _outline = _bg.GetComponent<BeveledBorder>();
            _group = _bg.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.alpha = 0f;

            var rt = _bg.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -112f);
            rt.sizeDelta = new Vector2(540f, 52f);

            _text = UIThemeConfig.CreateText(_bg.transform, "ToastText", string.Empty, 21f, UIThemeConfig.TextPrimary, TextAlignmentOptions.Center, true, FontStyles.Bold);
            _text.enableAutoSizing = true;
            _text.fontSizeMin = 14f;
            _text.fontSizeMax = 21f;
            UIThemeConfig.StretchFull(_text.rectTransform, 18f, 6f, 18f, 6f);
            _bg.gameObject.SetActive(false);

            EventBus.Subscribe<ToastEvent>(OnToast);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<ToastEvent>(OnToast);
        }

        private void OnToast(ToastEvent evt)
        {
            if (_bg == null || _text == null) return;
            UIThemeConfig.SetDualText(_text, evt.Message);
            if (_outline != null) _outline.effectColor = evt.AccentColor;
            _timer = 3.2f;
            _group.alpha = 1f;
            _bg.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (_timer <= 0f || _bg == null || !_bg.gameObject.activeSelf) return;
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0.4f) _group.alpha = Mathf.Clamp01(_timer / 0.4f);
            if (_timer <= 0f) _bg.gameObject.SetActive(false);
        }
    }
}
