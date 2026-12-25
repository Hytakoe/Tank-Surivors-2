using System;
using System.Collections.Generic;
using Game.Data;
using UnityEngine;

namespace Game.UI.Common
{
    /// <summary>
    /// Лёгкий Zero-Allocation кэширующий загрузчик одноцветных белых векторных иконок
    /// боевых улучшений танка из Assets/Resources/Icons/Upgrades/.
    /// Ищет иконку в порядке: card.icon -> upgradeId -> основной StatType карточки -> upgrade_default.
    /// </summary>
    public static class UpgradeIconProvider
    {
        public const string ResourcesFolderPrefix = "Icons/Upgrades/";
        public const string DefaultIconKey = "upgrade_default";

        private static readonly Dictionary<string, Sprite> KeyCache =
            new Dictionary<string, Sprite>(32, StringComparer.OrdinalIgnoreCase);

        private static readonly string[] StatIconKeys =
        {
            "upgrade_hp",        // 0  MaxHp
            "upgrade_speed",     // 1  MoveSpeed
            "upgrade_armor",     // 2  Armor
            "upgrade_regen",     // 3  Regen
            "upgrade_dmg",       // 4  Damage
            "upgrade_rate",      // 5  FireRate
            "upgrade_pspeed",    // 6  ProjectileSpeed
            "upgrade_proj",      // 7  Projectiles
            "upgrade_pierce",    // 8  Pierce
            "upgrade_crit",      // 9  CritChance
            "upgrade_crit_dmg",  // 10 CritDamage
            "upgrade_xp",        // 11 XpGain
            "upgrade_magnet",    // 12 MagnetRadius
            "upgrade_turn",      // 13 TurnSpeed
            "upgrade_blast",     // 14 BlastRadius
            "upgrade_scrap"      // 15 ScrapGain
        };

        private static readonly Sprite[] StatCache = new Sprite[StatIconKeys.Length];
        private static readonly bool[] StatLoaded = new bool[StatIconKeys.Length];

        private static Sprite _defaultSprite;
        private static bool _defaultLoaded;

        public static Sprite GetIcon(UpgradeCardData card)
        {
            if (card == null) return GetDefaultIcon();

            if (card.icon != null)
            {
                return card.icon;
            }

            if (!string.IsNullOrEmpty(card.iconKeyOverride))
            {
                Sprite byOverride = GetIconByKey(card.iconKeyOverride);
                if (byOverride != null) return byOverride;
            }

            if (!string.IsNullOrEmpty(card.upgradeId))
            {
                Sprite byId = GetIconByKey(card.upgradeId);
                if (byId != null) return byId;
            }

            if (card.mods != null && card.mods.Count > 0)
            {
                Sprite byStat = GetIconByStat(card.mods[0].type);
                if (byStat != null) return byStat;
            }

            return GetDefaultIcon();
        }

        public static Sprite GetIconByStat(StatType statType)
        {
            int idx = (int)statType;
            if (idx < 0 || idx >= StatIconKeys.Length)
            {
                return GetDefaultIcon();
            }

            if (!StatLoaded[idx])
            {
                StatCache[idx] = GetIconByKey(StatIconKeys[idx]);
                StatLoaded[idx] = true;
            }

            return StatCache[idx] != null ? StatCache[idx] : GetDefaultIcon();
        }

        public static Sprite GetDefaultIcon()
        {
            if (!_defaultLoaded)
            {
                _defaultSprite = GetIconByKey(DefaultIconKey);
                _defaultLoaded = true;
            }
            return _defaultSprite;
        }

        public static Sprite GetIconByKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;

            if (KeyCache.TryGetValue(key, out Sprite cached))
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
                // Безопасный fallback, если PNG ещё не переимпортирован как Sprite.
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

            KeyCache[key] = loaded;
            return loaded;
        }

        public static void ClearCache()
        {
            KeyCache.Clear();
            Array.Clear(StatCache, 0, StatCache.Length);
            Array.Clear(StatLoaded, 0, StatLoaded.Length);
            _defaultSprite = null;
            _defaultLoaded = false;
        }
    }
}
