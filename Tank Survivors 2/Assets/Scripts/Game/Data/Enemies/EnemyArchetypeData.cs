using UnityEngine;

namespace Game.Data
{
    public enum EnemyDeathStyle
    {
        SmallInstantBurst = 0,
        HeavyCrashAndExplode = 1
    }

    public enum EnemySpecialBehavior
    {
        None = 0,
        Bombardier = 1,
        CrystalSniper = 2,
        CryoInterceptor = 3,
        AcidSprayer = 4,
        PrismGuard = 5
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
        public float shotSpeed = 15f;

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

        [Header("Biome Special Behavior")]
        public EnemySpecialBehavior specialBehavior = EnemySpecialBehavior.None;
        public float specialCooldown = 3.2f;
        public float specialDuration = 1.2f;
        public float specialRadius = 2.4f;
        public float dashSpeedMultiplier = 2.3f;
        public float slowMultiplier = 0.7f;
        public float slowDuration = 2.0f;
        public float hazardDuration = 3.5f;
        public float hazardTickInterval = 0.5f;
        public float hazardTickDamage = 6f;
        public float shieldDamageMultiplier = 0.5f;
        public float shieldRechargeDuration = 2.5f;
        public float fanSpreadAngleDeg = 16f;
        public int specialMinCount = 1;
        public int specialMaxCount = 2;
    }
}
