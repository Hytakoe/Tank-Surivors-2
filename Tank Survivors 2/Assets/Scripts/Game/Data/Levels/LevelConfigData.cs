using System;
using UnityEngine;

namespace Game.Data
{
    [Serializable]
    public struct WaveScheduleEntry
    {
        public float startSeconds;
        public float spawnInterval;
        public int maxConcurrent;
        public float enemyHpMultiplier;
        public float enemyDamageMultiplier;
        public EnemyArchetypeData[] allowedEnemies;
    }

    [CreateAssetMenu(menuName = "TS2/Levels/Level Config", fileName = "LevelConfig")]
    public sealed class LevelConfigData : ScriptableObject
    {
        public string levelId;
        public int levelIndex;
        public LocalizedText levelTitle;
        public LocalizedText briefingText;
        public BiomeVisualConfigData biome;

        [Header("20-Minute Operation Structure")]
        public float operationDurationSeconds = 1200f; // 20 минут до Финального Босса
        public float firstMiniBossSeconds = 390f;      // 6:30
        public float secondMiniBossSeconds = 780f;     // 13:00
        public float enemyScalingPerMinute = 0.16f;
        public int completionScrapReward = 300;

        [Header("Waves & Boss")]
        public WaveScheduleEntry[] waves;
        public EnemyArchetypeData miniBossArchetype;
        public BossEncounterData finalBoss;

        [Header("Narrative Dialogues")]
        public DialogueSequenceData introDialogue;
        public DialogueSequenceData midRunDialogue;
        public DialogueSequenceData victoryDialogue;
    }
}
