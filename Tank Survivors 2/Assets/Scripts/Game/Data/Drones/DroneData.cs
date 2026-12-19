using UnityEngine;

namespace Game.Data
{
    /// <summary>
    /// Конфигурация боевого дрона-помощника.
    /// Уровни 1..5 усиливают эффект самого дрона; на 5-м уровне открывается уникальная способность танка,
    /// которая далее прокачивается по уровням mastery 1..5 за Осколки.
    /// </summary>
    [CreateAssetMenu(menuName = "TS2/Drones/Drone Data", fileName = "DroneData")]
    public sealed class DroneData : ScriptableObject
    {
        [Header("Identity & Unlock")]
        public string id;
        public DroneType droneType;
        public DroneUnlockType unlockType;
        public int unlockShardCost;

        [Header("Localization")]
        public LocalizedText displayName;
        public LocalizedText roleTitle;
        public LocalizedText description;
        public LocalizedText abilityName;
        public LocalizedText abilityDescription;

        [Header("Visuals & Resources")]
        public GameObject modelPrefab;
        public string portraitResourcePath;
        public string fullArtResourcePath;
        public Color accentColor = Color.white;

        [Header("Progression Caps")]
        public int maxLevel = 5;
        public int maxAbilityMasteryLevel = 5;

        [Header("Shard Costs")]
        [Tooltip("Стоимость прокачки уровней 2..5 (индекс 0 = 1->2, 1 = 2->3, 2 = 3->4, 3 = 4->5).")]
        public int[] levelUpgradeShardCosts = { 6, 12, 20, 30 };

        [Tooltip("Стоимость прокачки mastery способности танка 1..5 (индекс 0 = 0->1 ... 4 = 4->5).")]
        public int[] masteryUpgradeShardCosts = { 10, 18, 28, 40, 55 };

        [Header("Scaling Tables")]
        [Tooltip("Сила эффекта дрона по уровням 1..5 (индекс = level - 1).")]
        public float[] droneEffectPowerByLevel = { 1.0f, 1.35f, 1.75f, 2.25f, 3.0f };

        [Tooltip("Сила способности танка (открывается на 5-м уровне дрона) по уровням mastery 0..5.")]
        public float[] tankAbilityPowerByMastery = { 1.0f, 1.25f, 1.55f, 1.90f, 2.30f, 2.80f };

        [Header("Post-Battle Lines")]
        public LocalizedText[] victoryLines;
        public LocalizedText[] defeatLines;

        public int GetUpgradeCostForNextLevel(int currentLevel)
        {
            if (currentLevel < 1 || currentLevel >= maxLevel) return -1;
            int idx = currentLevel - 1;
            if (levelUpgradeShardCosts == null || idx < 0 || idx >= levelUpgradeShardCosts.Length) return -1;
            return Mathf.Max(0, levelUpgradeShardCosts[idx]);
        }

        public int GetMasteryUpgradeCostForNextLevel(int currentMasteryLevel)
        {
            if (currentMasteryLevel < 0 || currentMasteryLevel >= maxAbilityMasteryLevel) return -1;
            if (masteryUpgradeShardCosts == null || currentMasteryLevel >= masteryUpgradeShardCosts.Length) return -1;
            return Mathf.Max(0, masteryUpgradeShardCosts[currentMasteryLevel]);
        }

        public float GetDroneEffectPower(int level)
        {
            if (droneEffectPowerByLevel == null || droneEffectPowerByLevel.Length == 0) return 1f;
            int idx = Mathf.Clamp(level - 1, 0, droneEffectPowerByLevel.Length - 1);
            return droneEffectPowerByLevel[idx];
        }

        public float GetTankAbilityPower(int masteryLevel)
        {
            if (tankAbilityPowerByMastery == null || tankAbilityPowerByMastery.Length == 0) return 1f;
            int idx = Mathf.Clamp(masteryLevel, 0, tankAbilityPowerByMastery.Length - 1);
            return tankAbilityPowerByMastery[idx];
        }

        public string GetRandomVictoryLine()
        {
            if (victoryLines == null || victoryLines.Length == 0) return string.Empty;
            int idx = Random.Range(0, victoryLines.Length);
            return victoryLines[idx].Get();
        }

        public string GetRandomDefeatLine()
        {
            if (defeatLines == null || defeatLines.Length == 0) return string.Empty;
            int idx = Random.Range(0, defeatLines.Length);
            return defeatLines[idx].Get();
        }

        public string GetVictoryLine(int index)
        {
            if (victoryLines == null || victoryLines.Length == 0) return string.Empty;
            int idx = Mathf.Clamp(index, 0, victoryLines.Length - 1);
            return victoryLines[idx].Get();
        }

        public string GetDefeatLine(int index)
        {
            if (defeatLines == null || defeatLines.Length == 0) return string.Empty;
            int idx = Mathf.Clamp(index, 0, defeatLines.Length - 1);
            return defeatLines[idx].Get();
        }
    }
}
