using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "TS2/Upgrades/Hangar Meta Upgrade", fileName = "MetaUpgrade")]
    public sealed class MetaUpgradeData : ScriptableObject
    {
        public string upgradeId;
        public LocalizedText title;
        public LocalizedText description;
        public Sprite icon;
        public StatModifier perLevelBonus;
        public int maxLevel = 10;
        public int baseScrapCost = 50;
        public float costGrowthFactor = 1.45f;

        public int GetCostForLevel(int currentLevel)
        {
            if (currentLevel >= maxLevel) return 0;
            return Mathf.RoundToInt(baseScrapCost * Mathf.Pow(costGrowthFactor, currentLevel));
        }
    }
}
