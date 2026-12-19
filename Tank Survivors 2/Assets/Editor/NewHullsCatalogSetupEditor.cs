#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Data;
using Game.Tank;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Настраивает импорт 6 новых FBX корпусов (3 Шагохода + 3 Ховера) из Assets/Models/Tank/Hulls/,
    /// привязывает материал Mat_MasterPalette, создаёт/обновляет префабы и 6 TankHullData-ассетов
    /// (RU/EN/TR локализация, ветка, тип шасси, статы, мифик) и регистрирует их в GameCatalogDatabase.
    /// Заодно гарантирует Tracked-дефолты у всех существующих гусеничных корпусов.
    /// </summary>
    public static class NewHullsCatalogSetupEditor
    {
        private const string ModelsFolder = "Assets/Models/Tank/Hulls";
        private const string PrefabsFolder = "Assets/Prefabs/Tank/Hulls";
        private const string AssetsFolder = "Assets/ScriptableObjects/Parts/Hulls";
        private const string CatalogPath = "Assets/Resources/Configs/GameCatalogDatabase.asset";
        private const string MasterPalettePath = "Assets/Materials/Mat_MasterPalette.mat";

        private sealed class HullSpec
        {
            public string FbxName;
            public string PartId;
            public string ArchetypeId;
            public PartBranch Branch;
            public HullLocomotionType Locomotion;
            public MythicAbilityId Mythic;
            public float ColliderHalfExtent;
            public float TurnSpeedDegPerSec;
            public float BaseMoveSpeed;
            public float BaseMaxHp;
            public Color AccentTint;
            public string FallbackIconAsset;
            public LocalizedText Title;
            public LocalizedText StatsSummary;
            public LocalizedText MythicLine;
            public StatModifier[] Mods;
        }

        [MenuItem("Tools/TS2/Setup New Hulls Catalog")]
        public static void SetupNewHullsCatalog()
        {
            EnsureFolder(PrefabsFolder);
            EnsureFolder(AssetsFolder);

            Material masterPalette = AssetDatabase.LoadAssetAtPath<Material>(MasterPalettePath);
            if (masterPalette == null)
            {
                Debug.LogError($"[SetupNewHullsCatalog] Material not found at {MasterPalettePath}");
                return;
            }

            GameCatalogDatabase catalog = AssetDatabase.LoadAssetAtPath<GameCatalogDatabase>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[SetupNewHullsCatalog] Catalog not found at {CatalogPath}");
                return;
            }

            HullSpec[] specs = BuildSpecs();
            var newHullIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < specs.Length; i++)
            {
                newHullIds.Add(specs[i].PartId);
            }

            // 1. Гарантируем branch = Tracked и locomotionType = Tracked для существующих гусеничных корпусов
            int trackedUpdated = 0;
            if (catalog.hulls != null)
            {
                for (int i = 0; i < catalog.hulls.Count; i++)
                {
                    TankHullData existing = catalog.hulls[i];
                    if (existing == null || newHullIds.Contains(existing.partId)) continue;
                    if (existing.branch != PartBranch.Tracked || existing.locomotionType != HullLocomotionType.Tracked)
                    {
                        existing.branch = PartBranch.Tracked;
                        existing.locomotionType = HullLocomotionType.Tracked;
                        EditorUtility.SetDirty(existing);
                        trackedUpdated++;
                    }
                }
            }
            else
            {
                catalog.hulls = new List<TankHullData>();
            }

            // 2. Импорт FBX, префабы и создание/обновление 6 TankHullData
            int createdOrUpdated = 0;
            for (int i = 0; i < specs.Length; i++)
            {
                HullSpec spec = specs[i];
                string fbxPath = $"{ModelsFolder}/{spec.FbxName}.fbx";
                GameObject fbxAsset = ConfigureFbxAndLoad(fbxPath, masterPalette);
                if (fbxAsset == null)
                {
                    Debug.LogError($"[SetupNewHullsCatalog] FBX not found or failed to import: {fbxPath}");
                    continue;
                }

                GameObject prefabAsset = CreateOrUpdateHullPrefab(spec, fbxAsset, masterPalette);
                TankHullData hullAsset = CreateOrUpdateHullData(spec, prefabAsset);

                if (hullAsset != null)
                {
                    UpsertCatalogHull(catalog.hulls, hullAsset);
                    createdOrUpdated++;
                }
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SetupNewHullsCatalog] Configured {createdOrUpdated}/6 new hulls (updated {trackedUpdated} existing tracked hulls) in {CatalogPath}.");
        }

        private static HullSpec[] BuildSpecs()
        {
            return new[]
            {
                new HullSpec
                {
                    FbxName = "Hull_Walker_Strider",
                    PartId = "Hull_Walker_Strider_Mythic",
                    ArchetypeId = "hull_walker_strider",
                    Branch = PartBranch.Walker,
                    Locomotion = HullLocomotionType.Walker,
                    Mythic = MythicAbilityId.HullWalkerStriderStride,
                    ColliderHalfExtent = 1.15f,
                    TurnSpeedDegPerSec = 640f,
                    BaseMoveSpeed = 6.2f,
                    BaseMaxHp = 100f,
                    AccentTint = new Color(0.75f, 0.92f, 0.85f, 1f),
                    FallbackIconAsset = "Hull_light_Mythic.asset",
                    Title = new LocalizedText("Страйдер", "Strider", "Strider"),
                    StatsSummary = new LocalizedText(
                        "+65 прочность, +28% скорость, +8% броня, +2,5 регенерация, +8% скорострельность",
                        "+65 HP, +28% Speed, +8% Armor, +2.5 Regen, +8% Fire Rate",
                        "+65 Can, +28% Hız, +8% Zırh, +2.5 Yenilenme, +8% Atış Hızı"),
                    MythicLine = new LocalizedText(
                        "МИФ: Кинетический шаг — в движении скорострельность плавно растёт до +20%",
                        "MYTH: Kinetic Stride — moving ramps weapon fire rate up to +20%",
                        "MİT: Kinetik Adım — hareket halinde atış hızı kademeli olarak +20% artar"),
                    Mods = new[]
                    {
                        new StatModifier { type = StatType.MaxHp, value = 65f, isPercent = false },
                        new StatModifier { type = StatType.MoveSpeed, value = 0.28f, isPercent = true },
                        new StatModifier { type = StatType.Armor, value = 0.08f, isPercent = false },
                        new StatModifier { type = StatType.Regen, value = 2.5f, isPercent = false },
                        new StatModifier { type = StatType.FireRate, value = 0.08f, isPercent = true }
                    }
                },
                new HullSpec
                {
                    FbxName = "Hull_Walker_Arachnid",
                    PartId = "Hull_Walker_Arachnid_Mythic",
                    ArchetypeId = "hull_walker_arachnid",
                    Branch = PartBranch.Walker,
                    Locomotion = HullLocomotionType.Walker,
                    Mythic = MythicAbilityId.HullWalkerArachnidSeismic,
                    ColliderHalfExtent = 1.25f,
                    TurnSpeedDegPerSec = 580f,
                    BaseMoveSpeed = 5.6f,
                    BaseMaxHp = 125f,
                    AccentTint = new Color(0.82f, 0.88f, 0.72f, 1f),
                    FallbackIconAsset = "Hull_standard_Mythic.asset",
                    Title = new LocalizedText("Арахнид", "Arachnid", "Arachnid"),
                    StatsSummary = new LocalizedText(
                        "+150 прочность, +18% броня, +14% скорость, +4,5 регенерация, +1 магнит",
                        "+150 HP, +18% Armor, +14% Speed, +4.5 Regen, +1 Magnet",
                        "+150 Can, +18% Zırh, +14% Hız, +4.5 Yenilenme, +1 Mıknatıs"),
                    MythicLine = new LocalizedText(
                        "МИФ: Сейсмоудар — каждые 4,5с удар по земле вокруг танка (урон и отталкивание)",
                        "MYTH: Seismic Slam — every 4.5s slams nearby enemies (AoE damage and knockback)",
                        "MİT: Sismik Darbe — 4.5sn'de bir yakındaki düşmanlara alan hasarı ve itme"),
                    Mods = new[]
                    {
                        new StatModifier { type = StatType.MaxHp, value = 150f, isPercent = false },
                        new StatModifier { type = StatType.Armor, value = 0.18f, isPercent = false },
                        new StatModifier { type = StatType.MoveSpeed, value = 0.14f, isPercent = true },
                        new StatModifier { type = StatType.Regen, value = 4.5f, isPercent = false },
                        new StatModifier { type = StatType.MagnetRadius, value = 1.0f, isPercent = false }
                    }
                },
                new HullSpec
                {
                    FbxName = "Hull_Walker_Colossus",
                    PartId = "Hull_Walker_Colossus_Mythic",
                    ArchetypeId = "hull_walker_colossus",
                    Branch = PartBranch.Walker,
                    Locomotion = HullLocomotionType.Walker,
                    Mythic = MythicAbilityId.HullWalkerColossusSiege,
                    ColliderHalfExtent = 1.45f,
                    TurnSpeedDegPerSec = 500f,
                    BaseMoveSpeed = 4.5f,
                    BaseMaxHp = 160f,
                    AccentTint = new Color(0.92f, 0.76f, 0.58f, 1f),
                    FallbackIconAsset = "Hull_fortress_Mythic.asset",
                    Title = new LocalizedText("Колосс", "Colossus", "Colossus"),
                    StatsSummary = new LocalizedText(
                        "+460 прочность, +38% броня, -8% скорость, +9 регенерация",
                        "+460 HP, +38% Armor, -8% Speed, +9 Regen",
                        "+460 Can, +38% Zırh, -8% Hız, +9 Yenilenme"),
                    MythicLine = new LocalizedText(
                        "МИФ: Осадная опора — стоя >0,8с: -25% входящего урона и +25% урона оружия",
                        "MYTH: Siege Anchor — standing still >0.8s: -25% damage taken and +25% weapon damage",
                        "MİT: Kuşatma Çapası — 0.8sn sabit durunca: -25% alınan hasar ve +25% silah hasarı"),
                    Mods = new[]
                    {
                        new StatModifier { type = StatType.MaxHp, value = 460f, isPercent = false },
                        new StatModifier { type = StatType.Armor, value = 0.38f, isPercent = false },
                        new StatModifier { type = StatType.MoveSpeed, value = -0.08f, isPercent = true },
                        new StatModifier { type = StatType.Regen, value = 9.0f, isPercent = false }
                    }
                },
                new HullSpec
                {
                    FbxName = "Hull_Hover_Dart",
                    PartId = "Hull_Hover_Dart_Mythic",
                    ArchetypeId = "hull_hover_dart",
                    Branch = PartBranch.Hover,
                    Locomotion = HullLocomotionType.Hover,
                    Mythic = MythicAbilityId.HullHoverDartIonTrail,
                    ColliderHalfExtent = 1.05f,
                    TurnSpeedDegPerSec = 560f,
                    BaseMoveSpeed = 6.9f,
                    BaseMaxHp = 85f,
                    AccentTint = new Color(0.68f, 0.90f, 1.00f, 1f),
                    FallbackIconAsset = "Hull_scout_h_Mythic.asset",
                    Title = new LocalizedText("Дарт", "Dart", "Dart"),
                    StatsSummary = new LocalizedText(
                        "+35 прочность, +48% скорость, +2 регенерация, +1,5 магнит",
                        "+35 HP, +48% Speed, +2 Regen, +1.5 Magnet",
                        "+35 Can, +48% Hız, +2 Yenilenme, +1.5 Mıknatıs"),
                    MythicLine = new LocalizedText(
                        "МИФ: Ионный след — на высокой скорости оставляет энергозоны с периодическим уроном",
                        "MYTH: Ion Trail — at high speed leaves energy zones that damage pursuers over time",
                        "MİT: İyon İzi — yüksek hızda takip edenlere süreli hasar veren enerji alanları bırakır"),
                    Mods = new[]
                    {
                        new StatModifier { type = StatType.MaxHp, value = 35f, isPercent = false },
                        new StatModifier { type = StatType.MoveSpeed, value = 0.48f, isPercent = true },
                        new StatModifier { type = StatType.Regen, value = 2.0f, isPercent = false },
                        new StatModifier { type = StatType.MagnetRadius, value = 1.5f, isPercent = false }
                    }
                },
                new HullSpec
                {
                    FbxName = "Hull_Hover_Manta",
                    PartId = "Hull_Hover_Manta_Mythic",
                    ArchetypeId = "hull_hover_manta",
                    Branch = PartBranch.Hover,
                    Locomotion = HullLocomotionType.Hover,
                    Mythic = MythicAbilityId.HullHoverMantaRepulsor,
                    ColliderHalfExtent = 1.25f,
                    TurnSpeedDegPerSec = 500f,
                    BaseMoveSpeed = 6.0f,
                    BaseMaxHp = 115f,
                    AccentTint = new Color(0.72f, 0.86f, 1.00f, 1f),
                    FallbackIconAsset = "Hull_scout_h_Mythic.asset",
                    Title = new LocalizedText("Манта", "Manta", "Manta"),
                    StatsSummary = new LocalizedText(
                        "+120 прочность, +22% скорость, +12% броня, +4 регенерация, +4 магнит",
                        "+120 HP, +22% Speed, +12% Armor, +4 Regen, +4 Magnet",
                        "+120 Can, +22% Hız, +12% Zırh, +4 Yenilenme, +4 Mıknatıs"),
                    MythicLine = new LocalizedText(
                        "МИФ: Репульсорный рывок — резкий разворот выпускает ударную волну (КД 4с)",
                        "MYTH: Repulsor Dash — sharp turn emits a knockback shockwave (4s CD)",
                        "MİT: İtici Atılım — keskin dönüşte itici şok dalgası yayar (4sn BS)"),
                    Mods = new[]
                    {
                        new StatModifier { type = StatType.MaxHp, value = 120f, isPercent = false },
                        new StatModifier { type = StatType.MoveSpeed, value = 0.22f, isPercent = true },
                        new StatModifier { type = StatType.Armor, value = 0.12f, isPercent = false },
                        new StatModifier { type = StatType.Regen, value = 4.0f, isPercent = false },
                        new StatModifier { type = StatType.MagnetRadius, value = 4.0f, isPercent = false }
                    }
                },
                new HullSpec
                {
                    FbxName = "Hull_Hover_Aegis",
                    PartId = "Hull_Hover_Aegis_Mythic",
                    ArchetypeId = "hull_hover_aegis",
                    Branch = PartBranch.Hover,
                    Locomotion = HullLocomotionType.Hover,
                    Mythic = MythicAbilityId.HullHoverAegisKineticShield,
                    ColliderHalfExtent = 1.40f,
                    TurnSpeedDegPerSec = 440f,
                    BaseMoveSpeed = 5.1f,
                    BaseMaxHp = 145f,
                    AccentTint = new Color(0.78f, 0.85f, 0.98f, 1f),
                    FallbackIconAsset = "Hull_heavy_Mythic.asset",
                    Title = new LocalizedText("Эгида", "Aegis", "Aegis"),
                    StatsSummary = new LocalizedText(
                        "+340 прочность, +32% броня, +6% скорость, +7 регенерация",
                        "+340 HP, +32% Armor, +6% Speed, +7 Regen",
                        "+340 Can, +32% Zırh, +6% Hız, +7 Yenilenme"),
                    MythicLine = new LocalizedText(
                        "МИФ: Кинетический контур — в движении копит энергощит до 25% макс. HP",
                        "MYTH: Kinetic Circuit — moving charges an absorbing shield up to 25% Max HP",
                        "MİT: Kinetik Devre — hareket halinde maks. HP'nin %25'ine kadar kalkan şarj eder"),
                    Mods = new[]
                    {
                        new StatModifier { type = StatType.MaxHp, value = 340f, isPercent = false },
                        new StatModifier { type = StatType.Armor, value = 0.32f, isPercent = false },
                        new StatModifier { type = StatType.MoveSpeed, value = 0.06f, isPercent = true },
                        new StatModifier { type = StatType.Regen, value = 7.0f, isPercent = false }
                    }
                }
            };
        }

        private static GameObject ConfigureFbxAndLoad(string fbxPath, Material masterPalette)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return null;

            bool dirty = false;
            if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                dirty = true;
            }
            if (importer.bakeAxisConversion)
            {
                importer.bakeAxisConversion = false;
                dirty = true;
            }
            if (importer.importAnimation)
            {
                importer.importAnimation = false;
                dirty = true;
            }
            if (importer.addCollider)
            {
                importer.addCollider = false;
                dirty = true;
            }

            var matId = new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_MasterPalette");
            var remaps = importer.GetExternalObjectMap();
            if (!remaps.TryGetValue(matId, out Object mapped) || mapped != masterPalette)
            {
                importer.AddRemap(matId, masterPalette);
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        }

        private static GameObject CreateOrUpdateHullPrefab(HullSpec spec, GameObject fbxAsset, Material masterPalette)
        {
            string prefabPath = $"{PrefabsFolder}/{spec.FbxName}.prefab";

            // Оборачиваем FBX в чистый корневой объект с identity-поворотом,
            // чтобы сохранить исходный localRotation импорта FBX (например, -90° по X),
            // т.к. ModularTankAssembler сбрасывает поворот корня префаба в Quaternion.identity.
            GameObject root = new GameObject(spec.FbxName);
            root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

            GameObject model = PrefabUtility.InstantiatePrefab(fbxAsset, root.transform) as GameObject;
            if (model == null)
            {
                Object.DestroyImmediate(root);
                return fbxAsset;
            }
            model.name = fbxAsset.name;
            model.transform.localPosition = fbxAsset.transform.localPosition;
            model.transform.localRotation = fbxAsset.transform.localRotation;
            model.transform.localScale = fbxAsset.transform.localScale;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].sharedMaterial != masterPalette)
                {
                    renderers[i].sharedMaterial = masterPalette;
                }
            }

            if (spec.Locomotion == HullLocomotionType.Walker && root.GetComponent<WalkerLegAnimator3D>() == null)
            {
                root.AddComponent<WalkerLegAnimator3D>();
            }

            Transform fbxSocketTurret = FindChildByNameOrPrefix(model.transform, "Socket_Turret");
            if (fbxSocketTurret != null)
            {
                Vector3 localInHull = root.transform.InverseTransformPoint(fbxSocketTurret.position);

                // Создаём чистый вертикальный Socket_Turret прямо на корне префаба (индекс 0),
                // чтобы башня и пушка не наследовали -90° поворот импортированного FBX
                // и не терялись из-за Blender-суффиксов (.005..010).
                GameObject uprightSocket = new GameObject("Socket_Turret");
                uprightSocket.transform.SetParent(root.transform, false);
                uprightSocket.transform.SetLocalPositionAndRotation(localInHull, Quaternion.identity);
                uprightSocket.transform.SetAsFirstSibling();

                Debug.Log($"[SetupNewHullsCatalog] {spec.FbxName}: Found '{fbxSocketTurret.name}' -> upright Socket_Turret localPos = {localInHull} (fbxRot={fbxAsset.transform.localEulerAngles})");
            }
            else
            {
                Debug.LogWarning($"[SetupNewHullsCatalog] {spec.FbxName}: Socket_Turret NOT found!");
            }

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static TankHullData CreateOrUpdateHullData(HullSpec spec, GameObject prefabAsset)
        {
            string assetPath = $"{AssetsFolder}/{spec.PartId}.asset";
            TankHullData data = AssetDatabase.LoadAssetAtPath<TankHullData>(assetPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<TankHullData>();
                AssetDatabase.CreateAsset(data, assetPath);
            }

            data.partId = spec.PartId;
            data.archetypeId = spec.ArchetypeId;
            data.rarity = Rarity.Mythic;
            data.branch = spec.Branch;
            data.locomotionType = spec.Locomotion;
            data.title = spec.Title;
            data.description = new LocalizedText(
                $"{spec.StatsSummary.ru}\n<color=#C82436>{spec.MythicLine.ru}</color>",
                $"{spec.StatsSummary.en}\n<color=#C82436>{spec.MythicLine.en}</color>",
                $"{spec.StatsSummary.tr}\n<color=#C82436>{spec.MythicLine.tr}</color>");
            data.prefab3D = prefabAsset;
            data.accentTint = spec.AccentTint;
            data.mythicAbility = spec.Mythic;
            data.colliderHalfExtent = spec.ColliderHalfExtent;
            data.turnSpeedDegPerSec = spec.TurnSpeedDegPerSec;
            data.baseMoveSpeed = spec.BaseMoveSpeed;
            data.baseMaxHp = spec.BaseMaxHp;

            if (data.mods == null) data.mods = new List<StatModifier>();
            data.mods.Clear();
            if (spec.Mods != null) data.mods.AddRange(spec.Mods);

            if (data.icon == null && !string.IsNullOrEmpty(spec.FallbackIconAsset))
            {
                TankHullData refHull = AssetDatabase.LoadAssetAtPath<TankHullData>($"{AssetsFolder}/{spec.FallbackIconAsset}");
                if (refHull != null) data.icon = refHull.icon;
            }

            EditorUtility.SetDirty(data);
            return data;
        }

        private static void UpsertCatalogHull(List<TankHullData> hulls, TankHullData target)
        {
            for (int i = 0; i < hulls.Count; i++)
            {
                if (hulls[i] != null && string.Equals(hulls[i].partId, target.partId, System.StringComparison.OrdinalIgnoreCase))
                {
                    hulls[i] = target;
                    return;
                }
            }
            hulls.Add(target);
        }

        private static Transform FindChildByNameOrPrefix(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                string n = c.name;
                if (n == targetName || (n.StartsWith(targetName, System.StringComparison.Ordinal) && n.Length > targetName.Length && n[targetName.Length] == '.'))
                    return c;
                Transform nested = FindChildByNameOrPrefix(c, targetName);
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
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
#endif
