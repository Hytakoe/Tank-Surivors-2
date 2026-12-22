using System;
using UnityEngine;

namespace Game.Data
{
    [Serializable]
    public struct WaveEnemyEntry
    {
        public EnemyArchetypeData enemy;
        [Min(0.1f)] public float weight;
    }

    [Serializable]
    public struct WavePhaseEntry
    {
        public string phaseName;
        [Min(0f)] public float startSeconds;
        [Min(0.1f)] public float spawnInterval;
        [Min(1)] public int spawnBatchCount;
        [Min(1)] public int maxConcurrentEnemies;
        [Min(0.1f)] public float hpMultiplier;
        [Min(0.1f)] public float damageMultiplier;
        [Min(0.1f)] public float speedMultiplier;
        public WaveEnemyEntry[] enemies;
    }

    [Serializable]
    public struct MiniBossSpawnTiming
    {
        [Min(0f)] public float triggerSeconds;
        public EnemyArchetypeData miniBossArchetype;
        [Min(0.1f)] public float hpMultiplier;
        [Min(0.1f)] public float damageMultiplier;
        [Min(0.1f)] public float speedMultiplier;
        public bool showToastWarning;
    }

    [CreateAssetMenu(menuName = "TS2/Levels/Level Wave Config", fileName = "LevelWaveConfig")]
    public sealed class LevelWaveConfig : ScriptableObject
    {
        [Header("Operation Timing")]
        [Tooltip("Длительность обычного уровня в секундах (например, 300-600с, по умолчанию 450с = 7.5 мин)")]
        [Min(60f)] public float operationDurationSeconds = 450f;
        [Min(0f)] public float enemyScalingPerMinute = 0.075f;
        [Min(30f)] public float endlessMiniBossIntervalSeconds = 180f;

        [Header("Boss & Mini-Boss Timings")]
        public MiniBossSpawnTiming[] miniBossTimings;
        [Tooltip("Если <= 0, финальный босс появляется ровно по истечении operationDurationSeconds")]
        public float finalBossSpawnSeconds = -1f;
        [Tooltip("Опциональное переопределение финального босса (если null, берётся из LevelConfigData)")]
        public BossEncounterData finalBoss;

        [Header("Wave Phases")]
        public WavePhaseEntry[] phases;

        [Header("Endless Mode Scaling & Boss Cycle")]
        [Tooltip("Линейный прирост HP врагов в минуту после последней фазы в бесконечном режиме (+0.11 = +11%/мин)")]
        [Min(0f)] public float endlessHpScalingPerMinute = 0.11f;
        [Tooltip("Линейный прирост урона врагов в минуту после последней фазы в бесконечном режиме (+0.14 = +14%/мин)")]
        [Min(0f)] public float endlessDamageScalingPerMinute = 0.14f;
        [Tooltip("Безопасный минимальный интервал спавна в бесконечном режиме (сек)")]
        [Min(0.15f)] public float endlessMinSpawnInterval = 0.45f;
        [Tooltip("Уменьшение интервала спавна за минуту после последней фазы (сек/мин)")]
        [Min(0f)] public float endlessSpawnIntervalDecayPerMinute = 0.025f;
        [Tooltip("Жёсткий WebGL-лимит активных врагов в бесконечном режиме")]
        [Min(1)] public int endlessMaxConcurrentEnemies = 45;
        [Tooltip("Интервал спавна циклических боссов в бесконечном режиме (сек)")]
        [Min(30f)] public float endlessBossIntervalSeconds = 180f;
        [Tooltip("Передышка спавна обычных волн после убийства циклического босса (сек)")]
        [Min(0f)] public float endlessBossBreatherSeconds = 18f;
        [Tooltip("Циклический список боссов для бесконечного режима")]
        public BossEncounterData[] endlessBossCycle;

        public float GetFinalBossTriggerSeconds()
        {
            return finalBossSpawnSeconds > 0f ? finalBossSpawnSeconds : operationDurationSeconds;
        }
    }
}
