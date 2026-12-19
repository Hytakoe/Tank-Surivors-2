using System;
using System.Collections.Generic;
using Game.Data;
using Game.Enemies.Bosses;
using UnityEngine;

namespace Game.Dialogue
{
    /// <summary>
    /// Лёгкий кэширующий загрузчик портретов из Assets/Resources/Portraits/{key}.
    /// Гарантирует отсутствие повторных вызовов Resources.Load и безопасный фоллбэк без ошибок.
    /// </summary>
    public static class DialoguePortraitProvider
    {
        public const string ResourcesFolderPrefix = "Portraits/";

        // Персонажи (4)
        public const string CommanderNeutral = "Portrait_Commander_Neutral";
        public const string CommanderAlert = "Portrait_Commander_Alert";
        public const string EngineerNeutral = "Portrait_Engineer_Neutral";
        public const string EngineerHappy = "Portrait_Engineer_Happy";

        // Финальные боссы (5)
        public const string BossSkyCarrier = "Portrait_Boss_SkyCarrier";
        public const string BossObeliskRavager = "Portrait_Boss_ObeliskRavager";
        public const string BossPolarLeviathan = "Portrait_Boss_PolarLeviathan";
        public const string BossSwarmMother = "Portrait_Boss_SwarmMother";
        public const string BossArchitectCore = "Portrait_Boss_ArchitectCore";

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(16, StringComparer.Ordinal);

        public static Sprite GetPortrait(string portraitKey)
        {
            if (string.IsNullOrEmpty(portraitKey)) return null;

            if (Cache.TryGetValue(portraitKey, out Sprite cached))
            {
                return cached;
            }

            Sprite loaded = Resources.Load<Sprite>(ResourcesFolderPrefix + portraitKey);
            if (loaded == null)
            {
                Sprite[] subSprites = Resources.LoadAll<Sprite>(ResourcesFolderPrefix + portraitKey);
                if (subSprites != null && subSprites.Length > 0)
                {
                    loaded = subSprites[0];
                }
            }
            if (loaded == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(ResourcesFolderPrefix + portraitKey);
                if (tex != null)
                {
                    loaded = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
            }
            Cache[portraitKey] = loaded;

#if UNITY_EDITOR
            if (loaded == null)
            {
                Debug.LogWarning($"[DialoguePortraitProvider] Portrait sprite not found at Resources/{ResourcesFolderPrefix}{portraitKey}");
            }
#endif
            return loaded;
        }

        public static void ClearCache()
        {
            Cache.Clear();
        }

        public static string ResolveBossPortraitKey(BossEncounterData bossData)
        {
            if (bossData == null) return CommanderAlert;

            string id = bossData.bossId;
            if (!string.IsNullOrEmpty(id))
            {
                if (string.Equals(id, "boss_industrial_outpost", StringComparison.OrdinalIgnoreCase)) return BossSkyCarrier;
                if (string.Equals(id, "boss_crimson_wasteland", StringComparison.OrdinalIgnoreCase)) return BossObeliskRavager;
                if (string.Equals(id, "boss_arctic_base", StringComparison.OrdinalIgnoreCase)) return BossPolarLeviathan;
                if (string.Equals(id, "boss_toxic_swamp", StringComparison.OrdinalIgnoreCase)) return BossSwarmMother;
                if (string.Equals(id, "boss_alien_hivecore", StringComparison.OrdinalIgnoreCase)) return BossArchitectCore;
            }

            if (bossData.bossPrefab3D != null)
            {
                var ctrl = bossData.bossPrefab3D.GetComponent<BossController3D>();
                if (ctrl != null)
                {
                    switch (ctrl.Variant)
                    {
                        case BossVariant.SkyCarrier: return BossSkyCarrier;
                        case BossVariant.ObeliskRavager: return BossObeliskRavager;
                        case BossVariant.PolarLeviathan: return BossPolarLeviathan;
                        case BossVariant.SwarmMother: return BossSwarmMother;
                        case BossVariant.ArchitectCore: return BossArchitectCore;
                    }
                }

                string prefabName = bossData.bossPrefab3D.name;
                if (prefabName.IndexOf("SkyCarrier", StringComparison.OrdinalIgnoreCase) >= 0) return BossSkyCarrier;
                if (prefabName.IndexOf("ObeliskRavager", StringComparison.OrdinalIgnoreCase) >= 0) return BossObeliskRavager;
                if (prefabName.IndexOf("PolarLeviathan", StringComparison.OrdinalIgnoreCase) >= 0) return BossPolarLeviathan;
                if (prefabName.IndexOf("SwarmMother", StringComparison.OrdinalIgnoreCase) >= 0) return BossSwarmMother;
                if (prefabName.IndexOf("ArchitectCore", StringComparison.OrdinalIgnoreCase) >= 0) return BossArchitectCore;
            }

            return CommanderAlert;
        }

        public static string ResolveBossTauntLocKey(BossEncounterData bossData)
        {
            string key = ResolveBossPortraitKey(bossData);
            switch (key)
            {
                case BossSkyCarrier: return "boss_taunt_sky_carrier";
                case BossObeliskRavager: return "boss_taunt_obelisk_ravager";
                case BossPolarLeviathan: return "boss_taunt_polar_leviathan";
                case BossSwarmMother: return "boss_taunt_swarm_mother";
                case BossArchitectCore: return "boss_taunt_architect_core";
                default: return "boss_taunt_default";
            }
        }

        public static string ResolveBossTacticalLocKey(BossEncounterData bossData)
        {
            string key = ResolveBossPortraitKey(bossData);
            switch (key)
            {
                case BossSkyCarrier: return "boss_dossier_sky_carrier";
                case BossObeliskRavager: return "boss_dossier_obelisk_ravager";
                case BossPolarLeviathan: return "boss_dossier_polar_leviathan";
                case BossSwarmMother: return "boss_dossier_swarm_mother";
                case BossArchitectCore: return "boss_dossier_architect_core";
                default: return "boss_dossier_default";
            }
        }

        public static string ResolveForAssetLine(string sequenceId, string characterId, string explicitPortraitKey = null)
        {
            if (!string.IsNullOrEmpty(explicitPortraitKey)) return explicitPortraitKey;

            bool isBossIntro = !string.IsNullOrEmpty(sequenceId) &&
                               sequenceId.IndexOf("boss_", StringComparison.OrdinalIgnoreCase) >= 0 &&
                               sequenceId.IndexOf("intro", StringComparison.OrdinalIgnoreCase) >= 0;

            bool isVictory = !string.IsNullOrEmpty(sequenceId) &&
                             sequenceId.IndexOf("victory", StringComparison.OrdinalIgnoreCase) >= 0;

            if (string.Equals(characterId, "char_engineer", StringComparison.OrdinalIgnoreCase))
            {
                return isVictory ? EngineerHappy : EngineerNeutral;
            }

            if (string.Equals(characterId, "char_hive", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrEmpty(sequenceId))
                {
                    if (sequenceId.IndexOf("boss_1", StringComparison.OrdinalIgnoreCase) >= 0) return BossSkyCarrier;
                    if (sequenceId.IndexOf("boss_2", StringComparison.OrdinalIgnoreCase) >= 0) return BossObeliskRavager;
                    if (sequenceId.IndexOf("boss_3", StringComparison.OrdinalIgnoreCase) >= 0) return BossPolarLeviathan;
                    if (sequenceId.IndexOf("boss_4", StringComparison.OrdinalIgnoreCase) >= 0) return BossSwarmMother;
                    if (sequenceId.IndexOf("boss_5", StringComparison.OrdinalIgnoreCase) >= 0) return BossArchitectCore;
                }
                return CommanderAlert;
            }

            if (string.Equals(characterId, "char_valkyrie", StringComparison.OrdinalIgnoreCase))
            {
                return isBossIntro ? CommanderAlert : CommanderNeutral;
            }

            if (string.Equals(characterId, "char_commander", StringComparison.OrdinalIgnoreCase))
            {
                return isBossIntro ? CommanderAlert : CommanderNeutral;
            }

            return null;
        }
    }
}
