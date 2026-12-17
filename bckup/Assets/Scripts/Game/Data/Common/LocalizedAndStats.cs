using System;
using Game.Core;
using UnityEngine;

namespace Game.Data
{
    [Serializable]
    public struct LocalizedText
    {
        [TextArea(1, 3)] public string ru;
        [TextArea(1, 3)] public string en;
        [TextArea(1, 3)] public string tr;

        public LocalizedText(string ru, string en, string tr)
        {
            this.ru = ru;
            this.en = en;
            this.tr = tr;
        }

        public string Get()
        {
            return LocalizationService.Current switch
            {
                GameLanguage.En => string.IsNullOrEmpty(en) ? ru : en,
                GameLanguage.Tr => string.IsNullOrEmpty(tr) ? en : tr,
                _ => string.IsNullOrEmpty(ru) ? en : ru
            };
        }
    }

    [Serializable]
    public struct StatModifier
    {
        public StatType type;
        public float value;
        public bool isPercent;

        public bool DisplayAsPercent =>
            isPercent
            || type == StatType.Armor
            || type == StatType.CritChance
            || type == StatType.CritDamage
            || type == StatType.XpGain
            || type == StatType.ScrapGain;

        public string FormatValueSigned()
        {
            float shown = DisplayAsPercent ? value * 100f : value;
            string sign = value >= 0f ? "+" : "-";
            return sign + Mathf.Abs(shown).ToString("0.##") + (DisplayAsPercent ? "%" : string.Empty);
        }

        public static string GetStatDisplayName(StatType t)
        {
            return LocalizationService.T("stat_" + t);
        }
    }
}
