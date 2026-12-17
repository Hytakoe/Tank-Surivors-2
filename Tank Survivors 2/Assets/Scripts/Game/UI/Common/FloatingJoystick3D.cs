using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.UI.Common
{
    /// <summary>
    /// Круглый полупрозрачный сенсорный джойстик с поддержкой мультитача (по pointerId)
    /// и защитой от обрезания при ресайзе/повороте экрана.
    /// </summary>
    public sealed class FloatingJoystick3D : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float MaxRadiusPx = 92f;
        private const float BgDiameterPx = 180f;
        private const float BgClampMarginPx = 94f;

        private RectTransform _areaRect;
        private RectTransform _bg;
        private RectTransform _knob;
        private bool _activeTouch;
        private int _activePointerId = int.MinValue;
        private Action<Vector2> _onInputChanged;

        public Vector2 CurrentInput { get; private set; }

        public void SetInputHandler(Action<Vector2> onInputChanged)
        {
            _onInputChanged = onInputChanged;
        }

        public void BuildVisuals(Canvas parentCanvas)
        {
            BuildVisuals(parentCanvas, new Color(0.13f, 0.50f, 0.90f, 0.85f));
        }

        public void BuildVisuals(Canvas parentCanvas, Color accentColor)
        {
            _areaRect = (RectTransform)transform;

            var hitArea = gameObject.AddComponent<UnityEngine.UI.Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f);
            hitArea.raycastTarget = true;

            var ringImg = UIThemeConfig.CreateIconImage(transform, "JoystickBg", UIThemeConfig.Assets.CircleSprite, new Color(1f, 1f, 1f, 0.42f), new Vector2(BgDiameterPx, BgDiameterPx));
            var ringOl = ringImg.gameObject.AddComponent<UnityEngine.UI.Outline>();
            ringOl.effectColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.65f);
            ringOl.effectDistance = new Vector2(2f, -2f);
            _bg = ringImg.rectTransform;
            _bg.gameObject.SetActive(false);

            var knobImg = UIThemeConfig.CreateIconImage(_bg, "Knob", UIThemeConfig.Assets.CircleSprite, accentColor, new Vector2(76f, 76f));
            _knob = knobImg.rectTransform;
        }

        private void OnDisable() => ResetJoystick();

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetJoystick();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_activeTouch && _bg != null && _areaRect != null)
            {
                _bg.anchoredPosition = ClampToArea(_bg.anchoredPosition);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_bg == null || _knob == null || _activeTouch) return;
            if (_areaRect == null) _areaRect = (RectTransform)transform;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_areaRect, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
            {
                _activeTouch = true;
                _activePointerId = eventData.pointerId;
                _bg.anchoredPosition = ClampToArea(localPt);
                _knob.anchoredPosition = Vector2.zero;
                _bg.gameObject.SetActive(true);
                EmitInput(Vector2.zero);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_activeTouch || eventData.pointerId != _activePointerId || _bg == null || _knob == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_bg, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
            {
                Vector2 clamped = Vector2.ClampMagnitude(localPt, MaxRadiusPx);
                _knob.anchoredPosition = clamped;
                EmitInput(clamped / MaxRadiusPx);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_activeTouch || eventData.pointerId != _activePointerId) return;
            ResetJoystick();
        }

        public void ResetJoystick()
        {
            _activeTouch = false;
            _activePointerId = int.MinValue;
            if (_bg != null) _bg.gameObject.SetActive(false);
            if (_knob != null) _knob.anchoredPosition = Vector2.zero;
            EmitInput(Vector2.zero);
        }

        private Vector2 ClampToArea(Vector2 localPt)
        {
            if (_areaRect == null) return localPt;
            Rect r = _areaRect.rect;
            float minX = Mathf.Min(r.xMin + BgClampMarginPx, r.center.x);
            float maxX = Mathf.Max(r.xMax - BgClampMarginPx, r.center.x);
            float minY = Mathf.Min(r.yMin + BgClampMarginPx, r.center.y);
            float maxY = Mathf.Max(r.yMax - BgClampMarginPx, r.center.y);
            return new Vector2(Mathf.Clamp(localPt.x, minX, maxX), Mathf.Clamp(localPt.y, minY, maxY));
        }

        private void EmitInput(Vector2 value)
        {
            CurrentInput = value;
            _onInputChanged?.Invoke(value);
        }
    }
}
