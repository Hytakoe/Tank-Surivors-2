using Game.Data;
using UnityEngine;

namespace Game.UI.Hud
{
    /// <summary>
    /// Генерирует и кэширует один раз 3 чёткие процедурные иконки 64x64 для тактических способностей корпусов
    /// (Таранный щит, Сейсмический скачок, Фазовый дэш) + сплошной белый спрайт для заливки КД.
    /// Zero-Allocation после первого обращения.
    /// </summary>
    public static class HullAbilityIconFactory
    {
        private static Sprite _trackedSprite;
        private static Sprite _walkerSprite;
        private static Sprite _hoverSprite;
        private static Sprite _solidWhiteSprite;

        public static Sprite GetSolidWhiteSprite()
        {
            if (_solidWhiteSprite != null) return _solidWhiteSprite;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _solidWhiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            return _solidWhiteSprite;
        }

        public static Sprite GetIcon(HullLocomotionType hullClass)
        {
            switch (hullClass)
            {
                case HullLocomotionType.Walker:
                    if (_walkerSprite == null) _walkerSprite = BuildWalkerLeapIcon();
                    return _walkerSprite;

                case HullLocomotionType.Hover:
                    if (_hoverSprite == null) _hoverSprite = BuildHoverPhaseIcon();
                    return _hoverSprite;

                default:
                    if (_trackedSprite == null) _trackedSprite = BuildTrackedShieldIcon();
                    return _trackedSprite;
            }
        }

        private static Sprite BuildTrackedShieldIcon()
        {
            const int s = 64;
            Color32[] px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y / (float)(s - 1)) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x / (float)(s - 1)) * 2f - 1f;
                    float ax = Mathf.Abs(nx);
                    // Щит с таранным шевроном внутри
                    float halfW = ny > 0.1f ? 0.72f : Mathf.Lerp(0.05f, 0.72f, Mathf.Clamp01((ny + 0.85f) / 0.95f));
                    bool inOuter = ny <= 0.78f && ny >= -0.84f && ax <= halfW;
                    float innerW = halfW - 0.15f;
                    bool inInner = ny <= 0.62f && ny >= -0.64f && ax <= innerW;
                    // Шеврон вперёд (вверх)
                    float chevY = ny - (0.30f - ax * 0.68f);
                    bool inChev = ax <= 0.44f && chevY >= -0.14f && chevY <= 0.08f;

                    if ((inOuter && !inInner) || inChev)
                    {
                        px[y * s + x] = new Color32(255, 255, 255, 255);
                    }
                    else if (inInner)
                    {
                        px[y * s + x] = new Color32(255, 255, 255, 70);
                    }
                }
            }
            return CreateSpriteFromPixels(px, s);
        }

        private static Sprite BuildWalkerLeapIcon()
        {
            const int s = 64;
            Color32[] px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y / (float)(s - 1)) * 2f - 1f;
                for (int x = 0; x < s; x++)
                {
                    float nx = (x / (float)(s - 1)) * 2f - 1f;
                    // Нижнее ударное кольцо (эллипс)
                    float ex = nx / 0.80f;
                    float ey = (ny + 0.56f) / 0.24f;
                    float er = Mathf.Sqrt(ex * ex + ey * ey);
                    bool ring = er >= 0.66f && er <= 1.0f;
                    bool core = er <= 0.36f;

                    // Стрелка-скачок вниз по центру
                    bool shaft = Mathf.Abs(nx) <= 0.12f && ny >= -0.20f && ny <= 0.76f;
                    float headW = Mathf.Clamp01((ny + 0.32f) / 0.40f) * 0.44f;
                    bool head = ny >= -0.34f && ny <= 0.08f && Mathf.Abs(nx) <= headW;

                    if (ring || core || shaft || head)
                    {
                        px[y * s + x] = new Color32(255, 255, 255, 255);
                    }
                }
            }
            return CreateSpriteFromPixels(px, s);
        }

        private static Sprite BuildHoverPhaseIcon()
        {
            const int s = 64;
            Color32[] px = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                float ny = (y / (float)(s - 1)) * 2f - 1f;
                float ay = Mathf.Abs(ny);
                for (int x = 0; x < s; x++)
                {
                    float nx = (x / (float)(s - 1)) * 2f - 1f;
                    // Двойной фазовый шеврон вправо + шлейф скорости
                    float c1 = nx - (0.58f - ay * 0.85f);
                    bool chev1 = ay <= 0.74f && c1 >= -0.22f && c1 <= 0.08f;

                    float c2 = nx - (0.04f - ay * 0.85f);
                    bool chev2 = ay <= 0.66f && c2 >= -0.20f && c2 <= 0.06f;

                    bool trail = nx >= -0.84f && nx <= -0.26f && (Mathf.Abs(ny - 0.26f) <= 0.07f || Mathf.Abs(ny + 0.26f) <= 0.07f || Mathf.Abs(ny) <= 0.07f);

                    if (chev1)
                    {
                        px[y * s + x] = new Color32(255, 255, 255, 255);
                    }
                    else if (chev2)
                    {
                        px[y * s + x] = new Color32(255, 255, 255, 195);
                    }
                    else if (trail)
                    {
                        px[y * s + x] = new Color32(255, 255, 255, 130);
                    }
                }
            }
            return CreateSpriteFromPixels(px, s);
        }

        private static Sprite CreateSpriteFromPixels(Color32[] pixels, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
