using System.Collections.Generic;
using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Upgrades/Run Upgrade Card", fileName = "UpgradeCard")]
    public sealed class UpgradeCardData : ScriptableObject
    {
        public string upgradeId;
        public Rarity rarity;
        public LocalizedText title;
        public LocalizedText description;
        public Sprite icon;
        public int maxStacks = 6;
        public List<StatModifier> mods = new List<StatModifier>();

        [Header("Mechanical Run Modifier")]
        public bool isMechanicalCard;
        public RunMechanicId mechanicId = RunMechanicId.None;
        public string iconKeyOverride;
        public string titleLocKey;
        public string descLocKey;

        public bool IsMechanical => isMechanicalCard || mechanicId != RunMechanicId.None;
    }
}
