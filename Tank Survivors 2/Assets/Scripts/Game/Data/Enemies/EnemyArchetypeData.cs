using UnityEngine;

namespace Game.Data
{
    public enum EnemyDeathStyle
    {
        SmallInstantBurst = 0,
        HeavyCrashAndExplode = 1
    }

    public enum MiniBossTimeoutBehavior
    {
        DespawnWithoutReward = 0,
        Enrage = 1
    }

    [CreateAssetMenu(menuName = "TS2/Enemies/Enemy Archetype", fileName = "EnemyArchetype")]
    public sealed class EnemyArchetypeData : ScriptableObject
    {
        public string enemyId;
        public LocalizedText displayName;
        public GameObject prefab3D;
        public float scale = 1f;
        public float hoverMinY = 0.48f;
        public float hitRadius = 0.9f;

        [Header("Combat Stats")]
        public float maxHp = 20f;
        public float moveSpeed = 2.2f;
        public float contactDamage = 8f;
        public float contactCooldown = 0.6f;

        [Header("Ranged")]
        public bool isRanged;
        public float attackRange = 10f;
        public float preferredRange = 7f;
        public float shotInterval = 2.2f;
        public float shotDamage = 10f;
        public float shotSpeed = 8f;

        [Header("Spawning & Drops")]
        public float startTimeSeconds = 0f;
        public float spawnWeight = 10f;
        public float xpReward = 2f;
        public float partDropChance = 0.03f;
        public float medkitDropChance = 0.02f;
        public float scrapDropChance = 0.15f;
        public int scrapAmount = 2;
        public bool isMiniBoss;

        [Header("Mini-Boss Timer & Timeout")]
        [Tooltip("Длительность боя с мини-боссом в секундах (по умолчанию 60с)")]
        [Min(1f)] public float miniBossDurationSeconds = 60f;
        public MiniBossTimeoutBehavior miniBossTimeoutBehavior = MiniBossTimeoutBehavior.DespawnWithoutReward;
        [Min(1f)] public float miniBossEnrageSpeedMultiplier = 1.6f;
        [Min(1f)] public float miniBossEnrageDamageMultiplier = 1.5f;

        [Header("Death Feedback")]
        public EnemyDeathStyle deathStyle = EnemyDeathStyle.SmallInstantBurst;

        [Header("Hover Motion")]
        public bool enableSwarmWeave;
        public float weaveAmplitude = 0.18f;
        public float weaveFrequency = 0.8f;
    }
}
