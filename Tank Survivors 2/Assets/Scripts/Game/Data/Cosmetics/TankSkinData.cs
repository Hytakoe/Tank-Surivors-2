using System;
using UnityEngine;

namespace Game.Data
{
    [Serializable]
    public struct HullSideFitSettings
    {
        public GameObject prefab;
        public float baseLength;
        public float lengthFactor;
        public float xInset;
        public float yHeight;
        public float zOffset;

        public static HullSideFitSettings Default => new HullSideFitSettings
        {
            baseLength = 2.90f,
            lengthFactor = 0.92f,
            xInset = 0.03f,
            yHeight = 0.34f,
            zOffset = 0f
        };
    }

    [Serializable]
    public struct HullFrontFitSettings
    {
        public GameObject prefab;
        public float baseWidth;
        public float widthFactor;
        public float frontInset;
        public float yHeight;

        public static HullFrontFitSettings Default => new HullFrontFitSettings
        {
            baseWidth = 1.45f,
            widthFactor = 0.66f,
            frontInset = 0.12f,
            yHeight = 0.29f
        };
    }

    [Serializable]
    public struct HullRearFitSettings
    {
        public GameObject prefab;
        public float baseWidth;
        public float widthFactor;
        public float rearInset;
        public float yHeight;

        public static HullRearFitSettings Default => new HullRearFitSettings
        {
            baseWidth = 1.68f,
            widthFactor = 0.88f,
            rearInset = 0.10f,
            yHeight = 0.31f
        };
    }

    [Serializable]
    public struct TurretCrownFitSettings
    {
        public GameObject prefab;
        public float topOffsetY;
        public float forwardOffsetZ;

        public static TurretCrownFitSettings Default => new TurretCrownFitSettings
        {
            topOffsetY = -0.05f,
            forwardOffsetZ = 0f
        };
    }

    [Serializable]
    public struct TurretSideOrRearFitSettings
    {
        public TurretRearAttachmentMode mode;
        public GameObject prefab;

        [Header("TwinSide (x2)")]
        public float xWidthFactor;
        public float minAbsX;
        public float rearInsetZ;
        public float topOffsetY;
        public float leanOutDeg;
        public float yawOutDeg;

        [Header("SingleRear (x1)")]
        public float baseWidth;
        public float widthFactor;
        public float minScaleX;
        public float minHeightY;

        public static TurretSideOrRearFitSettings DefaultTwin => new TurretSideOrRearFitSettings
        {
            mode = TurretRearAttachmentMode.TwinSide,
            xWidthFactor = 0.76f,
            minAbsX = 0.58f,
            rearInsetZ = 0.16f,
            topOffsetY = -0.18f,
            leanOutDeg = 18f,
            yawOutDeg = 14f,
            baseWidth = 1.16f,
            widthFactor = 0.82f,
            minScaleX = 0.75f,
            minHeightY = 0.16f
        };

        public static TurretSideOrRearFitSettings DefaultSingleRear => new TurretSideOrRearFitSettings
        {
            mode = TurretRearAttachmentMode.SingleRear,
            xWidthFactor = 0f,
            minAbsX = 0f,
            rearInsetZ = 0.10f,
            topOffsetY = -0.21f,
            leanOutDeg = 0f,
            yawOutDeg = 0f,
            baseWidth = 1.16f,
            widthFactor = 0.82f,
            minScaleX = 0.75f,
            minHeightY = 0.16f
        };
    }

    [Serializable]
    public struct BarrelShroudFitSettings
    {
        public GameObject prefab;
        public float innerBaseWidth;
        public float innerBaseHeight;
        public float widthPadding;
        public float heightPadding;
        public float forwardOffsetZ;
        public float minScaleY;

        public static BarrelShroudFitSettings Default => new BarrelShroudFitSettings
        {
            innerBaseWidth = 0.50f,
            innerBaseHeight = 0.16f,
            widthPadding = 0.04f,
            heightPadding = 0.025f,
            forwardOffsetZ = 0.56f,
            minScaleY = 1.0f
        };
    }

    [CreateAssetMenu(menuName = "TS2/Cosmetics/Tank Skin", fileName = "TankSkin")]
    public sealed class TankSkinData : ScriptableObject
    {
        public string skinId;
        public LocalizedText title;
        public LocalizedText description;
        public Sprite previewIcon;

        [Header("Unlock & Shop")]
        public SkinUnlockType unlockType = SkinUnlockType.DefaultFree;
        public int scrapCost = 0;
        public string yandexProductId;
        public string secretCode;
        public bool hideUntilUnlocked;

        [Header("Color Tint (MaterialPropertyBlock)")]
        public bool isCustomColor;
        public Color baseTintColor = Color.white;
        public Color primaryArmorTint = Color.white;
        public Color secondaryAccentColor = new Color(0.2f, 0.85f, 1f);
        public Texture2D optionalPaletteOverride;

        [Header("3D Modular Attachments (6 Slots)")]
        public HullSideFitSettings hullSide = HullSideFitSettings.Default;
        public HullFrontFitSettings hullFront = HullFrontFitSettings.Default;
        public HullRearFitSettings hullRear = HullRearFitSettings.Default;
        public TurretCrownFitSettings turretCrown = TurretCrownFitSettings.Default;
        public TurretSideOrRearFitSettings turretSideOrRear = TurretSideOrRearFitSettings.DefaultTwin;
        public BarrelShroudFitSettings barrelShroud = BarrelShroudFitSettings.Default;

        public bool Has3DAttachments =>
            hullSide.prefab != null ||
            hullFront.prefab != null ||
            hullRear.prefab != null ||
            turretCrown.prefab != null ||
            (turretSideOrRear.mode != TurretRearAttachmentMode.None && turretSideOrRear.prefab != null) ||
            barrelShroud.prefab != null;

        public Color GetEffectiveBaseTint(Color customColorOverride, bool useCustomOverride)
        {
            if (isCustomColor && useCustomOverride) return customColorOverride;
            if (baseTintColor.a > 0.001f) return baseTintColor;
            return primaryArmorTint.a > 0.001f ? primaryArmorTint : Color.white;
        }
    }
}
