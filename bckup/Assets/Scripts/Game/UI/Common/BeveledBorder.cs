using UnityEngine;

namespace Game.UI.Common
{
    /// <summary>
    /// Запечённая скошенная рамка (отдельный дочерний Image со спрайтом-контуром) вместо uGUI Outline.
    /// API совместим с Outline (effectColor / effectDistance), чтобы экраны могли менять цвет рамки по редкости.
    /// </summary>
    public sealed class BeveledBorder : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image borderImage;

        public UnityEngine.UI.Image BorderImage
        {
            get => borderImage;
            set => borderImage = value;
        }

        public Color effectColor
        {
            get => borderImage != null ? borderImage.color : Color.clear;
            set { if (borderImage != null) borderImage.color = value; }
        }

        // Толщина рамки запечена в спрайт; оставлено для совместимости вызовов.
        public Vector2 effectDistance { get; set; }
    }
}
