using System.Collections.Generic;
using UnityEngine;

namespace Game.Data
{
    /// <summary>Базовый ScriptableObject модульной детали танка.</summary>
    public abstract class TankPartData : ScriptableObject
    {
        [Header("Identity")]
        public string partId;
        public string archetypeId;
        public Rarity rarity;
        public PartBranch branch = PartBranch.Tracked;
        public LocalizedText title;
        public LocalizedText description;
        public Sprite icon;

        [Header("3D Visual")]
        public GameObject prefab3D;
        public Color accentTint = Color.white;

        [Header("Stats & Mythic")]
        public List<StatModifier> mods = new List<StatModifier>();
        public MythicAbilityId mythicAbility = MythicAbilityId.None;

        public abstract PartSlotType SlotType { get; }
    }
}
