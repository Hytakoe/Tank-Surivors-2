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

        [Header("Rewards & Dialogues")]
        public int rewardScrap = 250;
        public DialogueSequenceData introDialogue;
        public DialogueSequenceData defeatDialogue;
    }
}
