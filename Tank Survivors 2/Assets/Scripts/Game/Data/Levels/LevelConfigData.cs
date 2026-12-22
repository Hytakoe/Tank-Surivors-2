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
        public bool isEndlessMode;

        [Header("Wave & Boss Config")]
        public LevelWaveConfig waveConfig;

        [Header("Legacy / Fallback Operation Structure")]
        public float operationDurationSeconds = 450f; // 7.5 минут до Финального Босса
        public float firstMiniBossSeconds = 150f;      // 2:30
        public float secondMiniBossSeconds = 300f;     // 5:00
        public float enemyScalingPerMinute = 0.075f;
        public int completionScrapReward = 300;

        [Header("Waves & Boss")]
        public WaveScheduleEntry[] waves;
        public EnemyArchetypeData miniBossArchetype;
        public BossEncounterData finalBoss;

        [Header("Narrative Dialogues")]
        public DialogueSequenceData introDialogue;
        public DialogueSequenceData midRunDialogue;
        public DialogueSequenceData victoryDialogue;

        public float GetOperationDurationSeconds()
        {
            return waveConfig != null ? waveConfig.operationDurationSeconds : operationDurationSeconds;
        }
    }
}
