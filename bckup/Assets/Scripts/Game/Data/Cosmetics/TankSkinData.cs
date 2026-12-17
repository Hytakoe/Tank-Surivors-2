using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Cosmetics/Tank Skin", fileName = "TankSkin")]
    public sealed class TankSkinData : ScriptableObject
    {
        public string skinId;
        public LocalizedText title;
        public LocalizedText description;
        public Sprite previewIcon;

        [Header("Visual Override (Zero Extra Draw Calls)")]
        public SkinUnlockType unlockType = SkinUnlockType.DefaultFree;
        public int scrapCost = 0;
        public string yandexProductId;
        public Color primaryArmorTint = Color.white;
        public Color secondaryAccentColor = new Color(0.2f, 0.85f, 1f);
        public Texture2D optionalPaletteOverride;
    }
}
