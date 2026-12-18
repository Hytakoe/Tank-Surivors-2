using Game.Cosmetics;
using Game.Data;
using Game.Tank;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Meta
{
    /// <summary>
    /// 3D-подиум Ангара: демонстрирует собранный модульный танк игрока с активным скином.
    /// Поддерживает вращение свайпом/мышью и плавное автоматическое кружение.
    /// </summary>
    public sealed class HangarPodiumController3D : MonoBehaviour
    {
        [SerializeField] private Transform turntablePivot;
        [SerializeField] private ModularTankAssembler previewAssembler;
        [SerializeField] private float idleSpinDegPerSec = 18f;

        private bool _isVisible = true;
        private bool _dragging;
        private float _lastPointerX;

        public void Setup(GameCatalogDatabase catalog, SkinLoadoutService skins)
        {
            if (previewAssembler == null)
            {
                var go = new GameObject("HangarPreviewTank");
                go.transform.SetParent(turntablePivot != null ? turntablePivot : transform, false);
                previewAssembler = go.AddComponent<ModularTankAssembler>();
            }

            if (catalog != null)
            {
                previewAssembler.Assemble(
                    catalog.defaultHull,
                    catalog.defaultTurret,
                    catalog.defaultWeapon,
                    skins != null ? skins.DisplayedSkin : null,
                    skins != null ? (Color?)skins.DisplayedCustomColor : null);
            }
        }

        public void RefreshSkin(TankSkinData skin, Color? customColorOverride = null)
        {
            if (previewAssembler != null) previewAssembler.ApplySkin(skin, customColorOverride);
        }

        public void RefreshFromLoadout(SkinLoadoutService skins)
        {
            if (previewAssembler == null || skins == null) return;
            previewAssembler.ApplySkin(skins.DisplayedSkin, skins.DisplayedCustomColor);
        }

        public void SetHangarVisible(bool visible)
        {
            _isVisible = visible;
            gameObject.SetActive(visible);
        }

        private void Update()
        {
            if (!_isVisible) return;
            Transform pivot = turntablePivot != null ? turntablePivot : (previewAssembler != null ? previewAssembler.transform : transform);

            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            bool pointerOverUi = eventSystem != null && eventSystem.IsPointerOverGameObject();

            bool pointerDown = false;
            float pointerX = 0f;

            if (!pointerOverUi && Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                pointerDown = true;
                pointerX = Mouse.current.position.ReadValue().x;
            }
            else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            {
                int touchId = Touchscreen.current.primaryTouch.touchId.ReadValue();
                bool touchOverUi = pointerOverUi || (eventSystem != null && eventSystem.IsPointerOverGameObject(touchId));
                if (!touchOverUi)
                {
                    pointerDown = true;
                    pointerX = Touchscreen.current.primaryTouch.position.ReadValue().x;
                }
            }

            if (pointerDown)
            {
                if (!_dragging)
                {
                    _dragging = true;
                    _lastPointerX = pointerX;
                }
                else
                {
                    float dx = pointerX - _lastPointerX;
                    _lastPointerX = pointerX;
                    pivot.Rotate(0f, -dx * 0.4f, 0f, Space.World);
                }
            }
            else
            {
                _dragging = false;
                pivot.Rotate(0f, idleSpinDegPerSec * Time.unscaledDeltaTime, 0f, Space.World);
            }
        }
    }
}
