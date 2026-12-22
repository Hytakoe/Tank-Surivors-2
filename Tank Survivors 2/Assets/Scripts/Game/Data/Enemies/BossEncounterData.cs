using System;
using UnityEngine;

namespace Game.Data
{
    public enum FinalBossTimeoutBehavior
    {
        Defeat = 0,
        DeadlyEnrage = 1
    }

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
        public float projectileSpeed = 15f;

        [Header("Phases & Weakpoints")]
        public int destructibleCoreCount = 3;
        public float coreHpFraction = 0.14f;
        public BossPhaseConfig[] phases;

        [Header("Timer & Anti-Kite Enrage")]
        [Tooltip("Таймер обратного отсчёта финального босса в секундах (по умолчанию 105с)")]
        [Min(1f)] public float encounterDurationSeconds = 105f;
        public FinalBossTimeoutBehavior timeoutBehavior = FinalBossTimeoutBehavior.Defeat;
        [Tooltip("Дистанция от босса, дальше которой начинается отсчёт уклонения игрока")]
        [Min(5f)] public float kiteDistanceThreshold = 18f;
        [Tooltip("Сколько секунд игрок может держаться далеко до включения ускорения")]
        [Min(0.5f)] public float kiteGraceSeconds = 5f;
        [Tooltip("Остаток времени таймера, при котором включается прогрессивное ускорение")]
        [Min(0f)] public float lowTimerEnrageThresholdSeconds = 20f;
        [Tooltip("Максимальный множитель скорости при прогрессивном ускорении")]
        [Min(1f)] public float maxEnrageSpeedMultiplier = 2.6f;
        [Tooltip("Скорость нарастания enrage в секунду (0..1)")]
        [Min(0.01f)] public float enrageRampRate = 0.2f;
        [Min(1f)] public float deadlyEnrageSpeedMultiplier = 3.2f;
        [Min(1f)] public float deadlyEnrageDamageMultiplier = 3.0f;

        [Header("Rewards & Dialogues")]
        public int rewardScrap = 250;
        public DialogueSequenceData introDialogue;
        public DialogueSequenceData defeatDialogue;
    }
}
