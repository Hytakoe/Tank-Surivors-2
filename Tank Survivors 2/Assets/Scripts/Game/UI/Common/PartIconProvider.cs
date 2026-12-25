using System;
using System.Collections.Generic;
using Game.Data;
using UnityEngine;

namespace Game.UI.Common
{
    /// <summary>
    /// Единый лёгкий кэширующий загрузчик 3D-иконок деталей танка из Assets/Resources/Icons/Parts/.
    /// Разрешает иконку по имени prefab3D, partId (без суффикса редкости) или переданному ключу,
    /// с безопасным fallback на part.icon / null без ошибок и повторных Resources.Load.
    /// </summary>
    public static class PartIconProvider
    {
        public const string ResourcesFolderPrefix = "Icons/Parts/";

        private static readonly string[] RaritySuffixes =
        {
            "_Common",
            "_Uncommon",
            "_Rare",
            "_Epic",
            "_Legendary",
            "_Mythic"
        };

        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>(48, StringComparer.OrdinalIgnoreCase);

        public static Sprite GetIcon(TankPartData part)
        {
            if (part == null) return null;

            if (part.prefab3D != null)
            {
                Sprite fromPrefab = GetIconByKey(part.prefab3D.name);
                if (fromPrefab != null) return fromPrefab;
            }

            if (!string.IsNullOrEmpty(part.partId))
            {
                Sprite fromId = GetIconByKey(part.partId);
                if (fromId != null) return fromId;

                string stripped = StripRaritySuffix(part.partId);
                if (!string.Equals(stripped, part.partId, StringComparison.OrdinalIgnoreCase))
                {
                    Sprite fromStripped = GetIconByKey(stripped);
                    if (fromStripped != null) return fromStripped;
                }
            }

            if (!string.IsNullOrEmpty(part.archetypeId))
            {
                Sprite fromArch = GetIconByKey(part.archetypeId);
                if (fromArch != null) return fromArch;
            }

            return part.icon;
        }

        public static Sprite GetIconByKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;

            if (SpriteCache.TryGetValue(key, out Sprite cached))
            {
                return cached;
            }

            string path = ResourcesFolderPrefix + key;
            Sprite loaded = Resources.Load<Sprite>(path);
            if (loaded == null)
            {
                Sprite[] subSprites = Resources.LoadAll<Sprite>(path);
                if (subSprites != null && subSprites.Length > 0)
                {
                    loaded = subSprites[0];
                }
            }
            if (loaded == null)
            {
                // Безопасный fallback, если PNG ещё импортирован как Default, а не Sprite.
                Texture2D tex = Resources.Load<Texture2D>(path);
                if (tex != null)
                {
                    loaded = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }
            }

            SpriteCache[key] = loaded;
            return loaded;
        }

        public static void ClearCache()
        {
            SpriteCache.Clear();
        }

        private static string StripRaritySuffix(string partId)
        {
            for (int i = 0; i < RaritySuffixes.Length; i++)
            {
                if (partId.EndsWith(RaritySuffixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return partId.Substring(0, partId.Length - RaritySuffixes[i].Length);
                }
            }
            return partId;
        }
    }
}
