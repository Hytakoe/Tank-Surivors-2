using System.Collections.Generic;
using UnityEngine;

namespace Game.Data
{
    /// <summary>
    /// Главная база конфигураций игры (Assets/Resources/Configs/GameCatalogDatabase.asset).
    /// Обеспечивает быстрый безмусорный доступ ко всем частям, карточкам, уровням, скинам и товарам.
    /// </summary>
    [CreateAssetMenu(menuName = "TS2/Game Catalog Database", fileName = "GameCatalogDatabase")]
    public sealed class GameCatalogDatabase : ScriptableObject
    {
        [Header("Player Starter Parts")]
        public TankHullData defaultHull;
        public TankTurretData defaultTurret;
        public TankWeaponData defaultWeapon;

        [Header("All Modular Parts")]
        public List<TankHullData> hulls = new List<TankHullData>();
        public List<TankTurretData> turrets = new List<TankTurretData>();
        public List<TankWeaponData> weapons = new List<TankWeaponData>();

        [Header("Run & Hangar Upgrades")]
        public List<UpgradeCardData> runUpgrades = new List<UpgradeCardData>();
        public List<MetaUpgradeData> metaUpgrades = new List<MetaUpgradeData>();

        [Header("Enemies, Biomes & Levels")]
        public List<EnemyArchetypeData> enemies = new List<EnemyArchetypeData>();
        public List<BiomeVisualConfigData> biomes = new List<BiomeVisualConfigData>();
        public List<LevelConfigData> levels = new List<LevelConfigData>();

        [Header("Skins, Yandex IAP Shop & Narrative")]
        public List<TankSkinData> skins = new List<TankSkinData>();
        public List<ShopProductData> shopProducts = new List<ShopProductData>();
        public List<CharacterProfileData> characters = new List<CharacterProfileData>();
        public DialogueSequenceData firstHangarDialogue;

        [Header("Combat Drones")]
        public List<DroneData> drones = new List<DroneData>();

        public TankPartData FindPartById(string partId)
        {
            for (int i = 0; i < hulls.Count; i++) if (hulls[i] != null && hulls[i].partId == partId) return hulls[i];
            for (int i = 0; i < turrets.Count; i++) if (turrets[i] != null && turrets[i].partId == partId) return turrets[i];
            for (int i = 0; i < weapons.Count; i++) if (weapons[i] != null && weapons[i].partId == partId) return weapons[i];
            return null;
        }

        public TankHullData FindHullByIdOrArchetype(string idOrArchetype)
        {
            if (string.IsNullOrEmpty(idOrArchetype) || hulls == null) return null;

            for (int i = 0; i < hulls.Count; i++)
            {
                TankHullData h = hulls[i];
                if (h == null) continue;
                if (string.Equals(h.partId, idOrArchetype, System.StringComparison.OrdinalIgnoreCase))
                    return h;
            }

            for (int i = 0; i < hulls.Count; i++)
            {
                TankHullData h = hulls[i];
                if (h == null) continue;
                if (string.Equals(h.archetypeId, idOrArchetype, System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(h.name, idOrArchetype, System.StringComparison.OrdinalIgnoreCase) ||
                    (h.prefab3D != null && string.Equals(h.prefab3D.name, idOrArchetype, System.StringComparison.OrdinalIgnoreCase)))
                {
                    return h;
                }
            }

            return null;
        }

        public TankTurretData FindTurretByIdOrArchetype(string idOrArchetype)
        {
            if (string.IsNullOrEmpty(idOrArchetype) || turrets == null) return null;

            for (int i = 0; i < turrets.Count; i++)
            {
                TankTurretData t = turrets[i];
                if (t == null) continue;
                if (string.Equals(t.partId, idOrArchetype, System.StringComparison.OrdinalIgnoreCase))
                    return t;
            }

            for (int i = 0; i < turrets.Count; i++)
            {
                TankTurretData t = turrets[i];
                if (t == null) continue;
                if (string.Equals(t.archetypeId, idOrArchetype, System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t.name, idOrArchetype, System.StringComparison.OrdinalIgnoreCase) ||
                    (t.prefab3D != null && string.Equals(t.prefab3D.name, idOrArchetype, System.StringComparison.OrdinalIgnoreCase)))
                {
                    return t;
                }
            }

            return null;
        }

        public TankWeaponData FindWeaponByIdOrArchetype(string idOrArchetype)
        {
            if (string.IsNullOrEmpty(idOrArchetype) || weapons == null) return null;

            for (int i = 0; i < weapons.Count; i++)
            {
                TankWeaponData w = weapons[i];
                if (w == null) continue;
                if (string.Equals(w.partId, idOrArchetype, System.StringComparison.OrdinalIgnoreCase))
                    return w;
            }

            for (int i = 0; i < weapons.Count; i++)
            {
                TankWeaponData w = weapons[i];
                if (w == null) continue;
                if (string.Equals(w.archetypeId, idOrArchetype, System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(w.name, idOrArchetype, System.StringComparison.OrdinalIgnoreCase) ||
                    (w.prefab3D != null && string.Equals(w.prefab3D.name, idOrArchetype, System.StringComparison.OrdinalIgnoreCase)))
                {
                    return w;
                }
            }

            return null;
        }

        public DroneData FindDroneById(string droneId)
        {
            if (string.IsNullOrEmpty(droneId) || drones == null) return null;
            for (int i = 0; i < drones.Count; i++)
            {
                if (drones[i] != null && drones[i].id == droneId) return drones[i];
            }
            return null;
        }

        public TankSkinData FindSkin(string skinId)
        {
            TankSkinData exact = FindSkinExact(skinId);
            if (exact != null) return exact;
            return skins.Count > 0 ? skins[0] : null;
        }

        public TankSkinData FindSkinExact(string skinId)
        {
            if (string.IsNullOrEmpty(skinId)) return null;
            for (int i = 0; i < skins.Count; i++)
            {
                if (skins[i] != null && skins[i].skinId == skinId) return skins[i];
            }
            return null;
        }
    }
}
