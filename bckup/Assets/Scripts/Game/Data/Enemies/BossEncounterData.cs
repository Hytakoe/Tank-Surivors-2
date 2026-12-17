using System;
using UnityEngine;

namespace Game.Data
{
    [Serializable]
    public struct BossPhaseConfig
    {
        [Range(0f, 1f)] public float triggerHpFraction;
        public BossAttackPattern primaryPattern;
        public BossAttackPattern secondaryPattern;
        public float attackCooldown;
        public float speedMultiplier;
        public Color phaseAuraColor;
    }

    [CreateAssetMenu(menuName = "TS2/Enemies/Boss Encounter", fileName = "BossEncounter")]
    public sealed class BossEncounterData : ScriptableObject
    {
        public string bossId;
        public LocalizedText bossTitle;
        public LocalizedText bossSubtitle;
        public GameObject bossPrefab3D;
        public float scale = 1.65f;
        public float hoverMinY = 0.62f;
        public float hitRadius = 2.4f;

        [Header("Boss Stats")]
        public float maxHp = 4500f;
        public float moveSpeed = 1.7f;
        public float contactDamage = 35f;
        public float projectileDamage = 24f;
        public float projectileSpeed = 10f;

        [Header("Phases & Weakpoints")]
        public int destructibleCoreCount = 3;
        public float coreHpFraction = 0.14f;
        public BossPhaseConfig[] phases;

        [Header("Time Limit & Enrage")]
        [Tooltip("Жёсткий лимит времени на уничтожение финального босса (сек)")]
        [Min(15f)] public float timeLimitSeconds = 110f;
        [Tooltip("Если true — по истечении таймера включается смертельный Enrage вместо поражения; по умолчанию — поражение")]
        public bool lethalEnrageOnTimeout = false;
        [Tooltip("Дистанция до танка, дальше которой босс начинает ускоряться для погони")]
        [Min(5f)] public float chaseDistanceThreshold = 16f;
        [Tooltip("Задержка (сек) удержания дистанции до начала прогрессивного ускорения")]
        [Min(0.5f)] public float chaseDelaySeconds = 4f;
        [Tooltip("Максимальный множитель скорости при погоне / подходе таймера к концу")]
        [Min(1f)] public float maxEnrageSpeedMultiplier = 2.6f;

        [Header("Rewards & Dialogues")]
        public int rewardScrap = 250;
        public DialogueSequenceData introDialogue;
        public DialogueSequenceData defeatDialogue;
    }
}
