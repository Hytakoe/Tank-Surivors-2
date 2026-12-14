using Game.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.UI.Common
{
    /// <summary>
    /// Круглый полупрозрачный сенсорный джойстик для мобильных устройств (п. 1.6.1.5).
    /// </summary>
    public sealed class FloatingJoystick3D : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float MaxRadiusPx = 92f;

        private RectTransform _bg;
        private RectTransform _knob;
        private bool _activeTouch;

        public void BuildVisuals(Canvas parentCanvas)
        {
            var hitArea = gameObject.AddComponent<UnityEngine.UI.Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f);
            hitArea.raycastTarget = true;

            var ringImg = UIThemeConfig.CreateIconImage(transform, "JoystickBg", UIThemeConfig.Assets.CircleSprite, new Color(1f, 1f, 1f, 0.42f), new Vector2(180f, 180f));
            var ringOl = ringImg.gameObject.AddComponent<UnityEngine.UI.Outline>();
            ringOl.effectColor = new Color(0.12f, 0.49f, 0.90f, 0.65f);
            ringOl.effectDistance = new Vector2(2f, -2f);
            _bg = ringImg.rectTransform;
            _bg.gameObject.SetActive(false);

            var knobImg = UIThemeConfig.CreateIconImage(_bg, "Knob", UIThemeConfig.Assets.CircleSprite, new Color(0.13f, 0.50f, 0.90f, 0.85f), new Vector2(76f, 76f));
            _knob = knobImg.rectTransform;
        }

        private void OnDisable() => ResetJoystick();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_bg == null || _knob == null) return;
            _activeTouch = true;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
            {
                _bg.anchoredPosition = localPt;
                _knob.anchoredPosition = Vector2.zero;
                _bg.gameObject.SetActive(true);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_activeTouch || _bg == null || _knob == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_bg, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
            {
                Vector2 clamped = Vector2.ClampMagnitude(localPt, MaxRadiusPx);
                _knob.anchoredPosition = clamped;
                RunSessionController.Instance?.TankMovement?.SetJoystickInput(clamped / MaxRadiusPx);
            }
        }

        public void OnPointerUp(PointerEventData eventData) => ResetJoystick();

        private void ResetJoystick()
        {
            _activeTouch = false;
            if (_bg != null) _bg.gameObject.SetActive(false);
            if (_knob != null) _knob.anchoredPosition = Vector2.zero;
            RunSessionController.Instance?.TankMovement?.SetJoystickInput(Vector2.zero);
        }
    }
}
