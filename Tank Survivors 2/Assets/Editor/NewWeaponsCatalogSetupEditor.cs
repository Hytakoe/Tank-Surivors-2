#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Data;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Настраивает импорт 9 новых FBX орудий из Assets/Models/Tank/Weapons/ и 3 FBX ракет из Assets/Models/VFX/,
    /// проставляет ветку PartBranch.Kinetic всем 7 старым стволам, создаёт префабы с Mat_MasterPalette,
    /// генерирует 9x6 = 54 TankWeaponData по всем редкостям (RU/EN/TR локализация, баланс, мифики)
    /// и регистрирует их в GameCatalogDatabase.
    /// </summary>
    public static class NewWeaponsCatalogSetupEditor
    {
        private const string ModelsFolder = "Assets/Models/Tank/Weapons";
        private const string VfxModelsFolder = "Assets/Models/VFX";
        private const string PrefabsFolder = "Assets/Prefabs/Tank/Weapons";
        private const string RocketPrefabsFolder = "Assets/Prefabs/Combat";
        private const string AssetsFolder = "Assets/ScriptableObjects/Parts/Weapons";
        private const string CatalogPath = "Assets/Resources/Configs/GameCatalogDatabase.asset";
        private const string MasterPalettePath = "Assets/Materials/Mat_MasterPalette.mat";

        private static readonly Rarity[] AllRarities =
        {
            Rarity.Common, Rarity.Uncommon, Rarity.Rare, Rarity.Epic, Rarity.Legendary, Rarity.Mythic
        };
        private static readonly float[] RarityScale = { 1.0f, 1.38f, 1.85f, 2.42f, 3.10f, 3.95f };

        private sealed class WeaponSpec
        {
            public string FbxName;
            public string ArchetypeId;
            public PartBranch Branch;
            public WeaponFireMode Mode;
            public WeaponFireArchetype Archetype;
            public MythicAbilityId MythicId;
            public string RocketFbxName;
            public bool AllowSkinOverlays = true;
            public float OverlayScale = 1.0f;
            public Vector3 ModelLocalOffset;
            public float Recoil = 0.14f;
            public Color Tint;
            public string FallbackIconAsset;
            public LocalizedText Title;
            public LocalizedText Mech;
            public LocalizedText Mythic;
            public float DmgBase;
            public float RateMod;
            public float CritBase;
            public float CritDmgBase;
            public float BlastBase;
            public float BlastStep = 0.08f;
            public int ProjBonus;
        }

        [MenuItem("Tools/TS2/Setup New Weapons Catalog")]
        public static void SetupNewWeaponsCatalog()
        {
            EnsureFolder(PrefabsFolder);
            EnsureFolder(RocketPrefabsFolder);
            EnsureFolder(AssetsFolder);

            Material masterPalette = AssetDatabase.LoadAssetAtPath<Material>(MasterPalettePath);
            GameCatalogDatabase catalog = AssetDatabase.LoadAssetAtPath<GameCatalogDatabase>(CatalogPath);
            if (masterPalette == null || catalog == null)
            {
                Debug.LogError("[SetupNewWeaponsCatalog] Missing Mat_MasterPalette or GameCatalogDatabase.");
                return;
            }
            if (catalog.weapons == null) catalog.weapons = new List<TankWeaponData>();

            WeaponSpec[] specs = BuildSpecs();
            var newArchetypes = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < specs.Length; i++) newArchetypes.Add(specs[i].ArchetypeId);

            // 1. Все 7 старых стволов -> PartBranch.Kinetic
            int oldUpdated = 0;
            for (int i = 0; i < catalog.weapons.Count; i++)
            {
                TankWeaponData w = catalog.weapons[i];
                if (w == null || newArchetypes.Contains(w.archetypeId)) continue;
                bool changed = false;
                if (w.branch != PartBranch.Kinetic) { w.branch = PartBranch.Kinetic; changed = true; }
                if (w.fireArchetype != WeaponFireArchetype.Kinetic) { w.fireArchetype = WeaponFireArchetype.Kinetic; changed = true; }
                if (changed) { EditorUtility.SetDirty(w); oldUpdated++; }
            }

            // 2. Префабы ракет из Assets/Models/VFX/
            var rocketPrefabs = new Dictionary<string, GameObject>(System.StringComparer.OrdinalIgnoreCase);
            string[] rocketNames = { "Projectile_Rocket_Swarm", "Projectile_Rocket_Hunter", "Projectile_Rocket_Salvo" };
            for (int i = 0; i < rocketNames.Length; i++)
            {
                string fbxPath = $"{VfxModelsFolder}/{rocketNames[i]}.fbx";
                GameObject fbx = ConfigureFbxAndLoad(fbxPath, masterPalette);
                if (fbx != null)
                {
                    rocketPrefabs[rocketNames[i]] = CreateOrUpdateRocketPrefab(rocketNames[i], fbx, masterPalette);
                }
                else Debug.LogWarning($"[SetupNewWeaponsCatalog] Rocket FBX not found: {fbxPath}");
            }

            // 3. 9 орудий x 6 редкостей = 54 ассета
            int count = 0;
            for (int i = 0; i < specs.Length; i++)
            {
                WeaponSpec s = specs[i];
                string fbxPath = $"{ModelsFolder}/{s.FbxName}.fbx";
                GameObject fbx = ConfigureFbxAndLoad(fbxPath, masterPalette);
                if (fbx == null)
                {
                    Debug.LogError($"[SetupNewWeaponsCatalog] Weapon FBX missing: {fbxPath}");
                    continue;
                }

                GameObject prefab = CreateOrUpdateWeaponPrefab(s, fbx, masterPalette);
                GameObject projOverride = (!string.IsNullOrEmpty(s.RocketFbxName) && rocketPrefabs.TryGetValue(s.RocketFbxName, out GameObject rp)) ? rp : null;

                for (int r = 0; r < AllRarities.Length; r++)
                {
                    TankWeaponData asset = CreateOrUpdateWeaponAsset(s, AllRarities[r], r, prefab, projOverride);
                    if (asset != null)
                    {
                        UpsertCatalogWeapon(catalog.weapons, asset);
                        count++;
                    }
                }
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SetupNewWeaponsCatalog] Configured {count}/54 weapon assets (updated {oldUpdated} existing Kinetic weapons) in {CatalogPath}.");
        }

        private static WeaponSpec[] BuildSpecs()
        {
            return new[]
            {
                // --- PLASMA ---
                new WeaponSpec {
                    FbxName = "Barrel_Plasma_Pulse", ArchetypeId = "barrel_plasma_pulse", Branch = PartBranch.Plasma,
                    Mode = WeaponFireMode.AlternatingDuplex, Archetype = WeaponFireArchetype.PlasmaPulse,
                    MythicId = MythicAbilityId.WeaponPlasmaPulseOverload, Recoil = 0.09f, OverlayScale = 0.92f,
                    Tint = new Color(0.75f, 0.96f, 1f, 1f), FallbackIconAsset = "Barrel_duplex_Common.asset",
                    DmgBase = 0.38f, RateMod = 0.85f, CritBase = 0.06f,
                    Title = new LocalizedText("Импульсный бластер", "Pulse Blaster", "Darbe Blasterı"),
                    Mech = new LocalizedText("Скоростные циан-сгустки из двух стволов", "Rapid twin cyan plasma bolts", "Çift namlulu hızlı camgöbeği plazma"),
                    Mythic = new LocalizedText("МИФ: Перегрузка — каждый 5-й выстрел: большой шар AoE", "MYTH: Overload — every 5th shot fires an unstable AoE sphere", "MİT: Aşırı Yük — her 5. atış alan etkili plazma küresi")
                },
                new WeaponSpec {
                    FbxName = "Barrel_Plasma_Mortar", ArchetypeId = "barrel_plasma_mortar", Branch = PartBranch.Plasma,
                    Mode = WeaponFireMode.SingleProjectile, Archetype = WeaponFireArchetype.PlasmaMortar,
                    MythicId = MythicAbilityId.WeaponPlasmaMortarMoltenZone, Recoil = 0.24f, AllowSkinOverlays = false,
                    Tint = new Color(0.82f, 1f, 0.72f, 1f), FallbackIconAsset = "Barrel_cannon_Common.asset",
                    DmgBase = 0.62f, RateMod = -0.35f, BlastBase = 0.50f, BlastStep = 0.08f / 1.3f,
                    Title = new LocalizedText("Плазма-мортира", "Plasma Mortar", "Plazma Havanı"),
                    Mech = new LocalizedText("Крупный медленный лайм-шар с большим взрывом", "Slow lime plasma orb with wide blast", "Geniş patlamalı ağır yeşil plazma küresi"),
                    Mythic = new LocalizedText("МИФ: Расплавленная зона — лужа 3с с DoT каждые 0,4с", "MYTH: Molten Zone — 3s plasma puddle, DoT every 0.4s", "MİT: Eriyik Alan — 3sn gölet, 0.4sn'de bir DoT")
                },
                new WeaponSpec {
                    FbxName = "Barrel_Plasma_Arc", ArchetypeId = "barrel_plasma_arc", Branch = PartBranch.Plasma,
                    Mode = WeaponFireMode.SingleProjectile, Archetype = WeaponFireArchetype.PlasmaArc,
                    MythicId = MythicAbilityId.WeaponPlasmaArcArmorBreak, Recoil = 0.16f, AllowSkinOverlays = false,
                    Tint = new Color(0.82f, 0.90f, 1f, 1f), FallbackIconAsset = "Barrel_shotgun_Common.asset",
                    DmgBase = 0.30f, RateMod = -0.10f, BlastBase = 0.25f,
                    Title = new LocalizedText("Волновой излучатель", "Arc Emitter", "Ark Yayıcı"),
                    Mech = new LocalizedText("Широкая пробивающая дуга плазмы", "Wide piercing horizontal plasma wave", "Delip geçen geniş yatay plazma dalgası"),
                    Mythic = new LocalizedText("МИФ: Пробой брони — +25% входящего урона на 3с", "MYTH: Armor Break — +25% incoming damage for 3s", "MİT: Zırh Kırma — 3sn +%25 alınan hasar")
                },
                // --- ROCKET ---
                new WeaponSpec {
                    FbxName = "Barrel_Rocket_Swarm", ArchetypeId = "barrel_rocket_swarm", Branch = PartBranch.Rocket,
                    Mode = WeaponFireMode.SingleProjectile, Archetype = WeaponFireArchetype.RocketSwarm,
                    MythicId = MythicAbilityId.WeaponRocketSwarmCascade, RocketFbxName = "Projectile_Rocket_Swarm",
                    Recoil = 0.12f, AllowSkinOverlays = false, ModelLocalOffset = new Vector3(0f, 0f, -0.25f), Tint = new Color(1f, 0.88f, 0.70f, 1f),
                    FallbackIconAsset = "Barrel_mg_Common.asset", DmgBase = 0.08f, RateMod = -0.18f, ProjBonus = 2, BlastBase = 0.20f,
                    Title = new LocalizedText("Кассетный рой", "Swarm Pod", "Sürü Podu"),
                    Mech = new LocalizedText("Залп из 3–4 самонаводящихся микроракет", "Volley of 3–4 homing micro-rockets", "3–4 güdümlü mikro roket salvosu"),
                    Mythic = new LocalizedText("МИФ: Рой — 2 мини-ракеты при убийстве (глубина 1)", "MYTH: Swarm — 2 mini-rockets on kill (depth 1)", "MİT: Sürü — ölümde 2 mini roket (derinlik 1)")
                },
                new WeaponSpec {
                    FbxName = "Barrel_Rocket_Hunter", ArchetypeId = "barrel_rocket_hunter", Branch = PartBranch.Rocket,
                    Mode = WeaponFireMode.SingleProjectile, Archetype = WeaponFireArchetype.RocketHunter,
                    MythicId = MythicAbilityId.WeaponRocketHunterCluster, RocketFbxName = "Projectile_Rocket_Hunter",
                    Recoil = 0.26f, AllowSkinOverlays = false, Tint = new Color(1f, 0.78f, 0.68f, 1f),
                    FallbackIconAsset = "Barrel_cannon_Common.asset", DmgBase = 0.58f, RateMod = -0.32f, BlastBase = 0.45f,
                    Title = new LocalizedText("Охотник", "Hunter Launcher", "Avcı Fırlatıcı"),
                    Mech = new LocalizedText("Тяжёлая ракета: приоритет Босс / макс. HP", "Heavy homing rocket: Boss / max HP priority", "Ağır güdümlü roket: Boss / yüksek HP önceliği"),
                    Mythic = new LocalizedText("МИФ: Кластерная боеголовка — 3 заряда через 0,25с", "MYTH: Cluster Warhead — 3 bomblets after 0.25s", "MİT: Parçalı Başlık — 0.25sn sonra 3 mini bomba")
                },
                new WeaponSpec {
                    FbxName = "Barrel_Rocket_Salvo", ArchetypeId = "barrel_rocket_salvo", Branch = PartBranch.Rocket,
                    Mode = WeaponFireMode.BuckshotSpread, Archetype = WeaponFireArchetype.RocketSalvo,
                    MythicId = MythicAbilityId.WeaponRocketSalvoScorchedEarth, RocketFbxName = "Projectile_Rocket_Salvo",
                    Recoil = 0.20f, AllowSkinOverlays = false, Tint = new Color(1f, 0.82f, 0.62f, 1f),
                    FallbackIconAsset = "Barrel_shotgun_Common.asset", DmgBase = 0.16f, RateMod = -0.22f, ProjBonus = 3, BlastBase = 0.35f,
                    Title = new LocalizedText("Реактивный залп", "Salvo Barrage", "Salvo Yaylımı"),
                    Mech = new LocalizedText("Веер из 4 неуправляемых скоростных ракет с отталкиванием", "4 unguided rockets with strong knockback", "Güçlü itmeli 4 güdümsüz roket yaylımı"),
                    Mythic = new LocalizedText("МИФ: Выжженная земля — шире радиус + статус Burn 3с", "MYTH: Scorched Earth — wider blast + Burn 3s", "MİT: Yanmış Toprak — geniş patlama + 3sn Yanma")
                },
                // --- LASER ---
                new WeaponSpec {
                    FbxName = "Barrel_Laser_Beam", ArchetypeId = "barrel_laser_beam", Branch = PartBranch.Laser,
                    Mode = WeaponFireMode.HitscanRailBeam, Archetype = WeaponFireArchetype.LaserBeam,
                    MythicId = MythicAbilityId.WeaponLaserBeamMeltThrough, Recoil = 0.04f, OverlayScale = 0.90f,
                    Tint = new Color(1f, 0.78f, 0.70f, 1f), FallbackIconAsset = "Barrel_rail_Common.asset",
                    DmgBase = 0.60f, RateMod = 0.0f, CritBase = 0.10f, CritDmgBase = 0.35f,
                    Title = new LocalizedText("Термический луч", "Thermal Beam", "Termal Işın"),
                    Mech = new LocalizedText("Непрерывный луч с разогревом 1,0x->2,2x за 3с", "Continuous beam heating 1.0x->2.2x over 3s", "3sn'de 1.0x->2.2x ısınan sürekli ışın"),
                    Mythic = new LocalizedText("МИФ: Прожиг — на макс. разогреве пробивает насквозь", "MYTH: Melt-Through — pierces full range at max heat", "MİT: Delip Geçme — tam ısıda tüm hattı deler")
                },
                new WeaponSpec {
                    FbxName = "Barrel_Laser_Burst", ArchetypeId = "barrel_laser_burst", Branch = PartBranch.Laser,
                    Mode = WeaponFireMode.HitscanRailBeam, Archetype = WeaponFireArchetype.LaserBurst,
                    MythicId = MythicAbilityId.WeaponLaserBurstMirrorRicochet, Recoil = 0.07f, OverlayScale = 0.95f,
                    Tint = new Color(1f, 0.74f, 0.96f, 1f), FallbackIconAsset = "Barrel_rail_Common.asset",
                    DmgBase = 0.35f, RateMod = -0.10f, CritBase = 0.22f, CritDmgBase = 0.50f,
                    Title = new LocalizedText("Импульсный лазер", "Burst Laser", "Seri Lazer"),
                    Mech = new LocalizedText("Мгновенная очередь из 3 маджента-импульсов (высокий крит)", "Instant 3-pulse magenta burst (high crit)", "Yüksek kritikli anlık 3'lü mor lazer"),
                    Mythic = new LocalizedText("МИФ: Зеркальный рикошет — крит бьёт 1–2 соседних врагов", "MYTH: Mirror Ricochet — crits bounce to 1–2 foes", "MİT: Ayna Sekmesi — kritik 1–2 düşmana seker")
                },
                new WeaponSpec {
                    FbxName = "Barrel_Laser_Prism", ArchetypeId = "barrel_laser_prism", Branch = PartBranch.Laser,
                    Mode = WeaponFireMode.HitscanRailBeam, Archetype = WeaponFireArchetype.LaserPrism,
                    MythicId = MythicAbilityId.WeaponLaserPrismPhotonFlash, Recoil = 0.05f, AllowSkinOverlays = false,
                    Tint = new Color(0.82f, 0.98f, 1f, 1f), FallbackIconAsset = "Barrel_rail_Common.asset",
                    DmgBase = 0.55f, RateMod = 0.0f, CritBase = 0.14f, CritDmgBase = 0.40f,
                    Title = new LocalizedText("Призматическая пушка", "Prism Cannon", "Prizma Topu"),
                    Mech = new LocalizedText("Циан-луч, расщепляющийся на 2 вторичных луча", "Cyan beam splitting into 2 secondary beams", "2 ikincil ışına bölünen camgöbeği ışın"),
                    Mythic = new LocalizedText("МИФ: Фотонная вспышка — смерть врага взрывает AoE", "MYTH: Photon Flash — kills trigger AoE light flash", "MİT: Foton Parlaması — ölümde alan patlaması")
                }
            };
        }

        private static GameObject ConfigureFbxAndLoad(string fbxPath, Material masterPalette)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return null;

            bool dirty = false;
            if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription) { importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; dirty = true; }
            if (importer.bakeAxisConversion) { importer.bakeAxisConversion = false; dirty = true; }
            if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
            if (importer.importCameras) { importer.importCameras = false; dirty = true; }
            if (importer.importLights) { importer.importLights = false; dirty = true; }
            if (importer.addCollider) { importer.addCollider = false; dirty = true; }

            var matId = new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_MasterPalette");
            var remaps = importer.GetExternalObjectMap();
            if (!remaps.TryGetValue(matId, out Object mapped) || mapped != masterPalette)
            {
                importer.AddRemap(matId, masterPalette);
                dirty = true;
            }
            if (dirty) importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        }

        private static GameObject CreateOrUpdateRocketPrefab(string name, GameObject fbx, Material mat)
        {
            string path = $"{RocketPrefabsFolder}/{name}.prefab";
            var root = new GameObject(name);
            var model = PrefabUtility.InstantiatePrefab(fbx, root.transform) as GameObject;
            if (model != null)
            {
                model.name = fbx.name;
                model.transform.localPosition = fbx.transform.localPosition;
                model.transform.localRotation = fbx.transform.localRotation;
                model.transform.localScale = fbx.transform.localScale;
                Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++) if (rends[i] != null) rends[i].sharedMaterial = mat;
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject CreateOrUpdateWeaponPrefab(WeaponSpec spec, GameObject fbx, Material mat)
        {
            string path = $"{PrefabsFolder}/{spec.FbxName}.prefab";
            var root = new GameObject(spec.FbxName);
            var model = PrefabUtility.InstantiatePrefab(fbx, root.transform) as GameObject;
            if (model != null)
            {
                model.name = fbx.name;
                model.transform.localPosition = fbx.transform.localPosition + spec.ModelLocalOffset;
                model.transform.localRotation = fbx.transform.localRotation;
                model.transform.localScale = fbx.transform.localScale;
                Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++) if (rends[i] != null) rends[i].sharedMaterial = mat;

                Transform fp = FindChildRecursive(model.transform, "FirePoint");
                Transform fpL = FindChildRecursive(model.transform, "FirePoint_L");
                Transform fpR = FindChildRecursive(model.transform, "FirePoint_R");
                if (fp == null)
                {
                    Vector3 fallback = fpL != null && fpR != null
                        ? (root.transform.InverseTransformPoint(fpL.position) + root.transform.InverseTransformPoint(fpR.position)) * 0.5f
                        : new Vector3(0f, 0.08f, 1.35f);
                    var goFp = new GameObject("FirePoint");
                    goFp.transform.SetParent(root.transform, false);
                    goFp.transform.SetLocalPositionAndRotation(fallback, Quaternion.identity);
                }
            }
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static TankWeaponData CreateOrUpdateWeaponAsset(WeaponSpec s, Rarity rarity, int rIdx, GameObject prefab, GameObject projOverride)
        {
            string partId = $"{s.FbxName}_{rarity}";
            string path = $"{AssetsFolder}/{partId}.asset";
            TankWeaponData data = AssetDatabase.LoadAssetAtPath<TankWeaponData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<TankWeaponData>();
                AssetDatabase.CreateAsset(data, path);
            }

            float scale = RarityScale[rIdx];
            data.partId = partId;
            data.archetypeId = s.ArchetypeId;
            data.rarity = rarity;
            data.branch = s.Branch;
            data.fireMode = s.Mode;
            data.fireArchetype = s.Archetype;
            data.prefab3D = prefab;
            data.projectilePrefabOverride = projOverride;
            data.allowBarrelSkin3DOverlays = s.AllowSkinOverlays;
            data.barrelSkinOverlayScale = s.OverlayScale;
            data.recoilDistance = s.Recoil;
            data.accentTint = s.Tint;
            data.mythicAbility = rarity == Rarity.Mythic ? s.MythicId : MythicAbilityId.None;
            data.title = s.Title;

            if (data.mods == null) data.mods = new List<StatModifier>();
            data.mods.Clear();

            float dmgPct = Mathf.Round(s.DmgBase * 100f * scale) / 100f;
            data.mods.Add(new StatModifier { type = StatType.Damage, value = dmgPct, isPercent = true });
            if (Mathf.Abs(s.RateMod) > 0.001f) data.mods.Add(new StatModifier { type = StatType.FireRate, value = s.RateMod, isPercent = true });
            if (s.CritBase > 0f) data.mods.Add(new StatModifier { type = StatType.CritChance, value = Mathf.Round((s.CritBase + rIdx * 0.02f) * 100f) / 100f, isPercent = false });
            if (s.CritDmgBase > 0f) data.mods.Add(new StatModifier { type = StatType.CritDamage, value = Mathf.Round((s.CritDmgBase + rIdx * 0.08f) * 100f) / 100f, isPercent = false });
            if (s.BlastBase > 0f) data.mods.Add(new StatModifier { type = StatType.BlastRadius, value = Mathf.Round((s.BlastBase + rIdx * s.BlastStep) * 100f) / 100f, isPercent = false });
            if (s.ProjBonus > 0) data.mods.Add(new StatModifier { type = StatType.Projectiles, value = s.ProjBonus + (rIdx >= 3 ? 1 : 0), isPercent = false });

            string ru = $"+{Mathf.RoundToInt(dmgPct * 100f)}% урон\n{s.Mech.ru}";
            string en = $"+{Mathf.RoundToInt(dmgPct * 100f)}% Damage\n{s.Mech.en}";
            string tr = $"+{Mathf.RoundToInt(dmgPct * 100f)}% Hasar\n{s.Mech.tr}";
            if (rarity == Rarity.Mythic)
            {
                ru += $"\n<color=#C82436>{s.Mythic.ru}</color>";
                en += $"\n<color=#C82436>{s.Mythic.en}</color>";
                tr += $"\n<color=#C82436>{s.Mythic.tr}</color>";
            }
            data.description = new LocalizedText(ru, en, tr);

            if (data.icon == null && !string.IsNullOrEmpty(s.FallbackIconAsset))
            {
                TankWeaponData refW = AssetDatabase.LoadAssetAtPath<TankWeaponData>($"{AssetsFolder}/{s.FallbackIconAsset}");
                if (refW != null) data.icon = refW.icon;
            }

            EditorUtility.SetDirty(data);
            return data;
        }

        private static void UpsertCatalogWeapon(List<TankWeaponData> list, TankWeaponData item)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].partId, item.partId, System.StringComparison.OrdinalIgnoreCase))
                {
                    list[i] = item;
                    return;
                }
            }
            list.Add(item);
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == targetName) return c;
                Transform nested = FindChildRecursive(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
#endif
