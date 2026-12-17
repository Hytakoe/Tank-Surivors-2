using UnityEngine;

namespace Game.Data
{
    public enum EnemyDeathStyle
    {
        SmallInstantBurst = 0,
        HeavyCrashAndExplode = 1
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

        [Header("Death Feedback")]
        public EnemyDeathStyle deathStyle = EnemyDeathStyle.SmallInstantBurst;

        [Header("Hover Motion")]
        public bool enableSwarmWeave;
        public float weaveAmplitude = 0.18f;
        public float weaveFrequency = 0.8f;

        [Header("Mini-Boss Timer & Enrage")]
        [Min(10f)] public float miniBossTimeLimitSeconds = 60f;
        [Min(5f)] public float miniBossChaseDistance = 15f;
        [Min(0.5f)] public float miniBossChaseDelaySeconds = 4f;
        [Min(1f)] public float miniBossMaxEnrageSpeedMult = 2.2f;
    }
}
