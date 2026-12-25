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
    /// привязывает материал Mat_MasterPalette, создаёт/обновляет префабы и 6x6 = 36 TankHullData-ассетов
    /// по всем редкостям Common..Mythic (RU/EN/TR локализация, ветка, тип шасси, статы, мифик только на Mythic)
    /// и регистрирует их в GameCatalogDatabase.
    /// Сохраняет существующие Mythic-ассеты и их GUID. Заодно гарантирует Tracked-дефолты у гусеничных корпусов.
    /// </summary>
    public static class NewHullsCatalogSetupEditor
    {
        private const string ModelsFolder = "Assets/Models/Tank/Hulls";
        private const string PrefabsFolder = "Assets/Prefabs/Tank/Hulls";
        private const string AssetsFolder = "Assets/ScriptableObjects/Parts/Hulls";
        private const string CatalogPath = "Assets/Resources/Configs/GameCatalogDatabase.asset";
        private const string MasterPalettePath = "Assets/Materials/Mat_MasterPalette.mat";

        private static readonly Rarity[] AllRarities =
        {
            Rarity.Common,
            Rarity.Uncommon,
            Rarity.Rare,
            Rarity.Epic,
            Rarity.Legendary,
            Rarity.Mythic
        };

        // Эталонная шкала редкостей (синхронизирована с NewTurretsCatalogSetupEditor и SkillTreeService).
        private static readonly float[] RarityScale = { 1.0f, 1.4f, 1.9f, 2.5f, 3.2f, 4.1f };

        private sealed class HullSpec
        {
            public string FbxName;
            public string PartIdPrefix;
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
            public LocalizedText MythicLine;
            public StatModifier[] MythicMods;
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
            var newArchetypes = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < specs.Length; i++)
            {
                newArchetypes.Add(specs[i].ArchetypeId);
            }

            // 1. Гарантируем branch = Tracked и locomotionType = Tracked для существующих гусеничных корпусов
            int trackedUpdated = 0;
            if (catalog.hulls != null)
            {
                for (int i = 0; i < catalog.hulls.Count; i++)
                {
                    TankHullData existing = catalog.hulls[i];
                    if (existing == null || newArchetypes.Contains(existing.archetypeId)) continue;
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

            // 2. Импорт FBX, префабы и создание/обновление 6x6 = 36 TankHullData (Common..Mythic)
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
                for (int r = 0; r < AllRarities.Length; r++)
                {
                    TankHullData hullAsset = CreateOrUpdateHullData(spec, AllRarities[r], r, prefabAsset);
                    if (hullAsset != null)
                    {
                        UpsertCatalogHull(catalog.hulls, hullAsset);
                        createdOrUpdated++;
                    }
                }
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SetupNewHullsCatalog] Configured {createdOrUpdated}/36 new hull assets (updated {trackedUpdated} existing tracked hulls) in {CatalogPath}.");
        }

        private static HullSpec[] BuildSpecs()
        {
            return new[]
            {
                new HullSpec
                {
                    FbxName = "Hull_Walker_Strider",
                    PartIdPrefix = "Hull_Walker_Strider",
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
                    MythicLine = new LocalizedText(
                        "МИФ: Кинетический шаг — в движении скорострельность плавно растёт до +20%",
                        "MYTH: Kinetic Stride — moving ramps weapon fire rate up to +20%",
                        "MİT: Kinetik Adım — hareket halinde atış hızı kademeli olarak +20% artar"),
                    MythicMods = new[]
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
                    PartIdPrefix = "Hull_Walker_Arachnid",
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
                    MythicLine = new LocalizedText(
                        "МИФ: Сейсмоудар — каждые 4,5с удар по земле вокруг танка (урон и отталкивание)",
                        "MYTH: Seismic Slam — every 4.5s slams nearby enemies (AoE damage and knockback)",
                        "MİT: Sismik Darbe — 4.5sn'de bir yakındaki düşmanlara alan hasarı ve itme"),
                    MythicMods = new[]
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
                    PartIdPrefix = "Hull_Walker_Colossus",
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
                    MythicLine = new LocalizedText(
                        "МИФ: Осадная опора — стоя >0,8с: -25% входящего урона и +25% урона оружия",
                        "MYTH: Siege Anchor — standing still >0.8s: -25% damage taken and +25% weapon damage",
                        "MİT: Kuşatma Çapası — 0.8sn sabit durunca: -25% alınan hasar ve +25% silah hasarı"),
                    MythicMods = new[]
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
                    PartIdPrefix = "Hull_Hover_Dart",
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
                    MythicLine = new LocalizedText(
                        "МИФ: Ионный след — на высокой скорости оставляет энергозоны с периодическим уроном",
                        "MYTH: Ion Trail — at high speed leaves energy zones that damage pursuers over time",
                        "MİT: İyon İzi — yüksek hızda takip edenlere süreli hasar veren enerji alanları bırakır"),
                    MythicMods = new[]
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
                    PartIdPrefix = "Hull_Hover_Manta",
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
                    MythicLine = new LocalizedText(
                        "МИФ: Репульсорный рывок — резкий разворот выпускает ударную волну (КД 4с)",
                        "MYTH: Repulsor Dash — sharp turn emits a knockback shockwave (4s CD)",
                        "MİT: İtici Atılım — keskin dönüşte itici şok dalgası yayar (4sn BS)"),
                    MythicMods = new[]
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
                    PartIdPrefix = "Hull_Hover_Aegis",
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
                    MythicLine = new LocalizedText(
                        "МИФ: Кинетический контур — в движении копит энергощит до 25% макс. HP",
                        "MYTH: Kinetic Circuit — moving charges an absorbing shield up to 25% Max HP",
                        "MİT: Kinetik Devre — hareket halinde maks. HP'nin %25'ine kadar kalkan şarj eder"),
                    MythicMods = new[]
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

        private static TankHullData CreateOrUpdateHullData(HullSpec spec, Rarity rarity, int rarityIndex, GameObject prefabAsset)
        {
            string partId = $"{spec.PartIdPrefix}_{rarity}";
            string assetPath = $"{AssetsFolder}/{partId}.asset";
            TankHullData data = AssetDatabase.LoadAssetAtPath<TankHullData>(assetPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<TankHullData>();
                AssetDatabase.CreateAsset(data, assetPath);
            }

            float ratio = RarityScale[rarityIndex] / RarityScale[RarityScale.Length - 1];

            data.partId = partId;
            data.archetypeId = spec.ArchetypeId;
            data.rarity = rarity;
            data.branch = spec.Branch;
            data.locomotionType = spec.Locomotion;
            data.title = spec.Title;
            data.prefab3D = prefabAsset;
            data.accentTint = spec.AccentTint;
            data.mythicAbility = rarity == Rarity.Mythic ? spec.Mythic : MythicAbilityId.None;
            data.colliderHalfExtent = spec.ColliderHalfExtent;
            data.turnSpeedDegPerSec = spec.TurnSpeedDegPerSec;
            data.baseMoveSpeed = spec.BaseMoveSpeed;
            data.baseMaxHp = spec.BaseMaxHp;

            if (data.mods == null) data.mods = new List<StatModifier>();
            data.mods.Clear();

            var sbRu = new System.Text.StringBuilder(128);
            var sbEn = new System.Text.StringBuilder(128);
            var sbTr = new System.Text.StringBuilder(128);

            if (spec.MythicMods != null)
            {
                for (int i = 0; i < spec.MythicMods.Length; i++)
                {
                    StatModifier src = spec.MythicMods[i];
                    float scaledVal = ScaleHullStatValue(src, ratio, rarity == Rarity.Mythic);
                    var mod = new StatModifier
                    {
                        type = src.type,
                        value = scaledVal,
                        isPercent = src.isPercent
                    };
                    data.mods.Add(mod);
                    AppendHullModSummary(sbRu, sbEn, sbTr, mod);
                }
            }

            if (rarity == Rarity.Mythic)
            {
                data.description = new LocalizedText(
                    $"{sbRu}\n<color=#C82436>{spec.MythicLine.ru}</color>",
                    $"{sbEn}\n<color=#C82436>{spec.MythicLine.en}</color>",
                    $"{sbTr}\n<color=#C82436>{spec.MythicLine.tr}</color>");
            }
            else
            {
                data.description = new LocalizedText(sbRu.ToString(), sbEn.ToString(), sbTr.ToString());
            }

            if (data.icon == null)
            {
                // Сохраняем единую иконку с существующим Mythic-ассетом этого же корпуса.
                TankHullData mythicSelf = AssetDatabase.LoadAssetAtPath<TankHullData>($"{AssetsFolder}/{spec.PartIdPrefix}_Mythic.asset");
                if (mythicSelf != null && mythicSelf.icon != null)
                {
                    data.icon = mythicSelf.icon;
                }
                else if (!string.IsNullOrEmpty(spec.FallbackIconAsset))
                {
                    TankHullData refHull = AssetDatabase.LoadAssetAtPath<TankHullData>($"{AssetsFolder}/{spec.FallbackIconAsset}");
                    if (refHull != null) data.icon = refHull.icon;
                }
            }

            EditorUtility.SetDirty(data);
            return data;
        }

        private static float ScaleHullStatValue(StatModifier src, float ratio, bool isMythic)
        {
            if (isMythic) return src.value;
            if (src.value < 0f) return src.value; // Отрицательные штрафы (напр. скорость Колосса) остаются константными.

            switch (src.type)
            {
                case StatType.MaxHp:
                    return Mathf.Max(5f, Mathf.Round(src.value * ratio));
                case StatType.MoveSpeed:
                case StatType.Armor:
                case StatType.FireRate:
                    return Mathf.Max(0.01f, Mathf.Round(src.value * ratio * 100f) / 100f);
                case StatType.Regen:
                case StatType.MagnetRadius:
                    return Mathf.Max(0.2f, Mathf.Round(src.value * ratio * 10f) / 10f);
                default:
                    return Mathf.Round(src.value * ratio * 100f) / 100f;
            }
        }

        private static void AppendHullModSummary(
            System.Text.StringBuilder sbRu,
            System.Text.StringBuilder sbEn,
            System.Text.StringBuilder sbTr,
            StatModifier mod)
        {
            if (sbRu.Length > 0)
            {
                sbRu.Append(", ");
                sbEn.Append(", ");
                sbTr.Append(", ");
            }

            string sign = mod.value >= 0f ? "+" : string.Empty;
            switch (mod.type)
            {
                case StatType.MaxHp:
                    int hp = Mathf.RoundToInt(mod.value);
                    sbRu.Append(sign).Append(hp).Append(" прочность");
                    sbEn.Append(sign).Append(hp).Append(" HP");
                    sbTr.Append(sign).Append(hp).Append(" Can");
                    break;
                case StatType.MoveSpeed:
                    int spdPct = Mathf.RoundToInt(mod.value * 100f);
                    sbRu.Append(sign).Append(spdPct).Append("% скорость");
                    sbEn.Append(sign).Append(spdPct).Append("% Speed");
                    sbTr.Append(sign).Append(spdPct).Append("% Hız");
                    break;
                case StatType.Armor:
                    int armPct = Mathf.RoundToInt(mod.value * 100f);
                    sbRu.Append(sign).Append(armPct).Append("% броня");
                    sbEn.Append(sign).Append(armPct).Append("% Armor");
                    sbTr.Append(sign).Append(armPct).Append("% Zırh");
                    break;
                case StatType.Regen:
                    string regenRu = mod.value.ToString("0.#").Replace('.', ',');
                    string regenEn = mod.value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                    sbRu.Append(sign).Append(regenRu).Append(" регенерация");
                    sbEn.Append(sign).Append(regenEn).Append(" Regen");
                    sbTr.Append(sign).Append(regenEn).Append(" Yenilenme");
                    break;
                case StatType.FireRate:
                    int frPct = Mathf.RoundToInt(mod.value * 100f);
                    sbRu.Append(sign).Append(frPct).Append("% скорострельность");
                    sbEn.Append(sign).Append(frPct).Append("% Fire Rate");
                    sbTr.Append(sign).Append(frPct).Append("% Atış Hızı");
                    break;
                case StatType.MagnetRadius:
                    string magRu = mod.value.ToString("0.#").Replace('.', ',');
                    string magEn = mod.value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                    sbRu.Append(sign).Append(magRu).Append(" магнит");
                    sbEn.Append(sign).Append(magEn).Append(" Magnet");
                    sbTr.Append(sign).Append(magEn).Append(" Mıknatıs");
                    break;
            }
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
