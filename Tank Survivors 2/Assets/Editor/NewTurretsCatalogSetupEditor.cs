#if UNITY_EDITOR
using System.Collections.Generic;
using Game.Data;
using Game.Tank;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Настраивает импорт 3 новых тактических FBX башен из Assets/Models/Tank/Turrets/:
    /// - Turret_TwinSync.fbx (Эхо-синхронизатор)
    /// - Turret_PulseCore.fbx (Реактивный контур)
    /// - Turret_Orbital.fbx (Орбитальный маяк с Orbital_Dish)
    /// Привязывает материал Mat_MasterPalette, создаёт/обновляет префабы с чистым Socket_Weapon,
    /// генерирует 3x6 = 18 TankTurretData-ассетов по всем редкостям (RU/EN/TR локализация, баланс, мифики),
    /// помечает 5 старых башен веткой StandardTurret (tacticalBehavior = None, allowTurretSkin3DOverlays = true),
    /// и регистрирует все новые ассеты в GameCatalogDatabase.
    /// </summary>
    public static class NewTurretsCatalogSetupEditor
    {
        private const string ModelsFolder = "Assets/Models/Tank/Turrets";
        private const string PrefabsFolder = "Assets/Prefabs/Tank/Turrets";
        private const string AssetsFolder = "Assets/ScriptableObjects/Parts/Turrets";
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

        private static readonly float[] RarityScale = { 1.0f, 1.4f, 1.9f, 2.5f, 3.2f, 4.1f };

        private sealed class TurretSpec
        {
            public string FbxName;
            public string PartIdPrefix;
            public string ArchetypeId;
            public TacticalTurretBehavior Behavior;
            public MythicAbilityId MythicId;
            public float BaseTurnSpeed;
            public Color AccentTint;
            public string FallbackIconAsset;
            public bool ExpectOrbitalDish;
            public LocalizedText Title;
            public LocalizedText MechanicsLine;
            public LocalizedText MythicLine;
        }

        [MenuItem("Tools/TS2/Setup New Turrets Catalog")]
        public static void SetupNewTurretsCatalog()
        {
            EnsureFolder(PrefabsFolder);
            EnsureFolder(AssetsFolder);

            Material masterPalette = AssetDatabase.LoadAssetAtPath<Material>(MasterPalettePath);
            if (masterPalette == null)
            {
                Debug.LogError($"[SetupNewTurretsCatalog] Material not found at {MasterPalettePath}");
                return;
            }

            GameCatalogDatabase catalog = AssetDatabase.LoadAssetAtPath<GameCatalogDatabase>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[SetupNewTurretsCatalog] Catalog not found at {CatalogPath}");
                return;
            }

            if (catalog.turrets == null)
            {
                catalog.turrets = new List<TankTurretData>();
            }

            TurretSpec[] specs = BuildSpecs();
            var newArchetypes = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < specs.Length; i++)
            {
                newArchetypes.Add(specs[i].ArchetypeId);
            }

            // 1. Гарантируем StandardTurret, TacticalTurretBehavior.None и allowTurretSkin3DOverlays = true у всех 5 старых башен
            int oldUpdated = 0;
            for (int i = 0; i < catalog.turrets.Count; i++)
            {
                TankTurretData existing = catalog.turrets[i];
                if (existing == null || newArchetypes.Contains(existing.archetypeId)) continue;

                bool changed = false;
                if (existing.branch != PartBranch.StandardTurret)
                {
                    existing.branch = PartBranch.StandardTurret;
                    changed = true;
                }
                if (existing.tacticalBehavior != TacticalTurretBehavior.None)
                {
                    existing.tacticalBehavior = TacticalTurretBehavior.None;
                    changed = true;
                }
                if (!existing.allowTurretSkin3DOverlays)
                {
                    existing.allowTurretSkin3DOverlays = true;
                    changed = true;
                }
                if (changed)
                {
                    EditorUtility.SetDirty(existing);
                    oldUpdated++;
                }
            }

            // 2. Импорт FBX, создание префабов и генерация 3x6 = 18 TankTurretData
            int createdOrUpdated = 0;
            for (int i = 0; i < specs.Length; i++)
            {
                TurretSpec spec = specs[i];
                string fbxPath = $"{ModelsFolder}/{spec.FbxName}.fbx";
                GameObject fbxAsset = ConfigureFbxAndLoad(fbxPath, masterPalette);
                if (fbxAsset == null)
                {
                    Debug.LogError($"[SetupNewTurretsCatalog] FBX not found or failed to import: {fbxPath}");
                    continue;
                }

                GameObject prefabAsset = CreateOrUpdateTurretPrefab(spec, fbxAsset, masterPalette);
                for (int r = 0; r < AllRarities.Length; r++)
                {
                    TankTurretData turretAsset = CreateOrUpdateTurretData(spec, AllRarities[r], r, prefabAsset);
                    if (turretAsset != null)
                    {
                        UpsertCatalogTurret(catalog.turrets, turretAsset);
                        createdOrUpdated++;
                    }
                }
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SetupNewTurretsCatalog] Configured {createdOrUpdated}/18 tactical turret assets (updated {oldUpdated} existing standard turret assets) in {CatalogPath}.");
        }

        private static TurretSpec[] BuildSpecs()
        {
            return new[]
            {
                new TurretSpec
                {
                    FbxName = "Turret_TwinSync",
                    PartIdPrefix = "Turret_TwinSync",
                    ArchetypeId = "turret_twinsync",
                    Behavior = TacticalTurretBehavior.TwinSync,
                    MythicId = MythicAbilityId.TurretTwinSyncOverload,
                    BaseTurnSpeed = 240f,
                    AccentTint = new Color(0.76f, 0.92f, 1.00f, 1f),
                    FallbackIconAsset = "Turret_storm_Common.asset",
                    ExpectOrbitalDish = false,
                    Title = new LocalizedText("Эхо-синхронизатор", "Echo Synchronizer", "Yankı Senkronizatörü"),
                    MechanicsLine = new LocalizedText(
                        "Эхо-выстрел (50% урона) через 0,12с после каждого выстрела",
                        "Echo shot (50% damage) 0.12s after every primary shot",
                        "Her ana atıştan 0.12sn sonra yankı atışı (%50 hasar)"),
                    MythicLine = new LocalizedText(
                        "МИФ: Перегрузка эха — каждый 3-й эхо-выстрел: 100% урона и крит",
                        "MYTH: Echo Overload — every 3rd echo shot: 100% damage and guaranteed crit",
                        "MİT: Yankı Aşırı Yükü — her 3. yankı atışı: %100 hasar ve kesin kritik")
                },
                new TurretSpec
                {
                    FbxName = "Turret_PulseCore",
                    PartIdPrefix = "Turret_PulseCore",
                    ArchetypeId = "turret_pulsecore",
                    Behavior = TacticalTurretBehavior.PulseCore,
                    MythicId = MythicAbilityId.TurretPulseCoreDefuse,
                    BaseTurnSpeed = 250f,
                    AccentTint = new Color(0.74f, 0.95f, 0.90f, 1f),
                    FallbackIconAsset = "Turret_standard_Common.asset",
                    ExpectOrbitalDish = false,
                    Title = new LocalizedText("Реактивный контур", "Reactive Circuit", "Reaktif Devre"),
                    MechanicsLine = new LocalizedText(
                        "Заряд от выстрелов и урона -> на 100% круговая волна с отталкиванием",
                        "Charges from shots and hits -> at 100% emits a knockback shockwave",
                        "Atış ve hasardan şarj -> %100'de itici şok dalgası"),
                    MythicLine = new LocalizedText(
                        "МИФ: Защитный сброс — сжигает снаряды врагов и +30% скорострельности на 2с",
                        "MYTH: Defensive Discharge — clears enemy projectiles and +30% Fire Rate for 2s",
                        "MİT: Savunma Boşaltımı — düşman mermilerini siler ve 2sn +%30 Atış Hızı")
                },
                new TurretSpec
                {
                    FbxName = "Turret_Orbital",
                    PartIdPrefix = "Turret_Orbital",
                    ArchetypeId = "turret_orbital",
                    Behavior = TacticalTurretBehavior.Orbital,
                    MythicId = MythicAbilityId.TurretOrbitalDoubleStrike,
                    BaseTurnSpeed = 225f,
                    AccentTint = new Color(0.84f, 0.90f, 1.00f, 1f),
                    FallbackIconAsset = "Turret_command_Common.asset",
                    ExpectOrbitalDish = true,
                    Title = new LocalizedText("Орбитальный маяк", "Orbital Beacon", "Yörünge İşareti"),
                    MechanicsLine = new LocalizedText(
                        "Автоматический орбитальный луч по плотной группе врагов или боссу",
                        "Periodic orbital beam strikes the densest enemy cluster or boss",
                        "En yoğun düşman grubuna veya bossa periyodik yörünge ışını"),
                    MythicLine = new LocalizedText(
                        "МИФ: Двойная калибровка — 2-й удар через 0,55с + выжженная зона (3,5с)",
                        "MYTH: Double Calibration — 2nd strike after 0.55s + scorched DoT zone (3.5s)",
                        "MİT: Çift Kalibrasyon — 0.55sn sonra 2. ışın + yakıcı alan (3.5sn)")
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
            if (importer.importCameras)
            {
                importer.importCameras = false;
                dirty = true;
            }
            if (importer.importLights)
            {
                importer.importLights = false;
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

        private static GameObject CreateOrUpdateTurretPrefab(TurretSpec spec, GameObject fbxAsset, Material masterPalette)
        {
            string prefabPath = $"{PrefabsFolder}/{spec.FbxName}.prefab";

            // Оборачиваем FBX в чистый корень с Quaternion.identity,
            // чтобы сохранить исходный localRotation импорта FBX (например, -90° по X)
            // и гарантировать вертикальный Socket_Weapon для любых стволов.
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

            if (root.GetComponent<TacticalTurretAnimator3D>() == null)
            {
                root.AddComponent<TacticalTurretAnimator3D>();
            }

            Transform fbxSocketWeapon = FindChildByNameOrPrefix(model.transform, "Socket_Weapon");
            Vector3 socketLocalPos;
            if (fbxSocketWeapon != null)
            {
                socketLocalPos = root.transform.InverseTransformPoint(fbxSocketWeapon.position);
                // Подтягиваем орудие вглубь ниши башни, чтобы казённик не выпирал и не висел в воздухе
                socketLocalPos.z = Mathf.Min(socketLocalPos.z, 0.22f);
                Debug.Log($"[SetupNewTurretsCatalog] {spec.FbxName}: Found '{fbxSocketWeapon.name}' -> upright Socket_Weapon localPos = {socketLocalPos} (fbxRot={fbxAsset.transform.localEulerAngles})");
            }
            else
            {
                socketLocalPos = new Vector3(0f, 0.25f, 0.22f);
                Debug.LogWarning($"[SetupNewTurretsCatalog] {spec.FbxName}: Socket_Weapon NOT found in FBX -> created fallback Socket_Weapon at {socketLocalPos}. Verify visually in prefab!");
            }

            GameObject uprightSocket = new GameObject("Socket_Weapon");
            uprightSocket.transform.SetParent(root.transform, false);
            uprightSocket.transform.SetLocalPositionAndRotation(socketLocalPos, Quaternion.identity);
            uprightSocket.transform.SetAsFirstSibling();

            if (spec.ExpectOrbitalDish)
            {
                Transform dish = FindChildByNameOrPrefix(model.transform, "Orbital_Dish");
                if (dish != null)
                {
                    Debug.Log($"[SetupNewTurretsCatalog] {spec.FbxName}: Found '{dish.name}' for procedural Y-axis scan animation.");
                }
                else
                {
                    Debug.LogWarning($"[SetupNewTurretsCatalog] {spec.FbxName}: Orbital_Dish NOT found in FBX!");
                }
            }

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static TankTurretData CreateOrUpdateTurretData(TurretSpec spec, Rarity rarity, int rarityIndex, GameObject prefabAsset)
        {
            string partId = $"{spec.PartIdPrefix}_{rarity}";
            string assetPath = $"{AssetsFolder}/{partId}.asset";
            TankTurretData data = AssetDatabase.LoadAssetAtPath<TankTurretData>(assetPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<TankTurretData>();
                AssetDatabase.CreateAsset(data, assetPath);
            }

            float scale = RarityScale[rarityIndex];
            data.partId = partId;
            data.archetypeId = spec.ArchetypeId;
            data.rarity = rarity;
            data.branch = PartBranch.TacticalTurret;
            data.tacticalBehavior = spec.Behavior;
            data.allowTurretSkin3DOverlays = true;
            data.baseTurnSpeed = spec.BaseTurnSpeed;
            data.prefab3D = prefabAsset;
            data.accentTint = spec.AccentTint;
            data.mythicAbility = rarity == Rarity.Mythic ? spec.MythicId : MythicAbilityId.None;
            data.title = spec.Title;

            if (data.mods == null) data.mods = new List<StatModifier>();
            data.mods.Clear();

            string statsRu;
            string statsEn;
            string statsTr;

            switch (spec.Behavior)
            {
                case TacticalTurretBehavior.TwinSync:
                {
                    data.echoDelaySeconds = 0.12f;
                    data.echoDamageMultiplier = 0.50f;
                    data.mythicOverloadEveryNthEcho = 3;

                    float turnPct = Mathf.Round(8f * scale) / 100f;
                    data.mods.Add(new StatModifier { type = StatType.FireRate, value = -0.12f, isPercent = true });
                    data.mods.Add(new StatModifier { type = StatType.TurnSpeed, value = turnPct, isPercent = true });
                    if (rarityIndex >= 2)
                    {
                        float critAdd = (rarityIndex - 1) * 0.02f;
                        data.mods.Add(new StatModifier { type = StatType.CritChance, value = critAdd, isPercent = false });
                        statsRu = $"-12% скорострельность, +{Mathf.RoundToInt(turnPct * 100f)}% поворот, +{Mathf.RoundToInt(critAdd * 100f)}% крит";
                        statsEn = $"-12% Fire Rate, +{Mathf.RoundToInt(turnPct * 100f)}% Turn Speed, +{Mathf.RoundToInt(critAdd * 100f)}% Crit";
                        statsTr = $"-12% Atış Hızı, +{Mathf.RoundToInt(turnPct * 100f)}% Kule Hızı, +{Mathf.RoundToInt(critAdd * 100f)}% Kritik";
                    }
                    else
                    {
                        statsRu = $"-12% скорострельность, +{Mathf.RoundToInt(turnPct * 100f)}% поворот";
                        statsEn = $"-12% Fire Rate, +{Mathf.RoundToInt(turnPct * 100f)}% Turn Speed";
                        statsTr = $"-12% Atış Hızı, +{Mathf.RoundToInt(turnPct * 100f)}% Kule Hızı";
                    }
                    break;
                }
                case TacticalTurretBehavior.PulseCore:
                {
                    data.pulseChargePerShot = Mathf.Lerp(4.0f, 6.0f, rarityIndex / 5f);
                    data.pulseChargePerHit = Mathf.Lerp(18.0f, 25.0f, rarityIndex / 5f);
                    data.pulseRadius = Mathf.Lerp(5.2f, 6.4f, rarityIndex / 5f);
                    data.pulseDamageMultiplier = Mathf.Lerp(2.2f, 3.6f, rarityIndex / 5f);
                    data.pulseKnockbackDistance = Mathf.Lerp(4.0f, 5.2f, rarityIndex / 5f);
                    data.mythicDefuseFireRateBonus = 0.30f;
                    data.mythicDefuseBuffDuration = 2.0f;

                    float hpBonus = Mathf.Round(20f * scale);
                    float armorBonus = Mathf.Round(3f * scale) / 100f;
                    float turnPct = Mathf.Round(10f * scale) / 100f;
                    data.mods.Add(new StatModifier { type = StatType.MaxHp, value = hpBonus, isPercent = false });
                    data.mods.Add(new StatModifier { type = StatType.Armor, value = armorBonus, isPercent = false });
                    data.mods.Add(new StatModifier { type = StatType.TurnSpeed, value = turnPct, isPercent = true });

                    statsRu = $"+{hpBonus:0} HP, +{Mathf.RoundToInt(armorBonus * 100f)}% броня, +{Mathf.RoundToInt(turnPct * 100f)}% поворот";
                    statsEn = $"+{hpBonus:0} HP, +{Mathf.RoundToInt(armorBonus * 100f)}% Armor, +{Mathf.RoundToInt(turnPct * 100f)}% Turn Speed";
                    statsTr = $"+{hpBonus:0} HP, +{Mathf.RoundToInt(armorBonus * 100f)}% Zırh, +{Mathf.RoundToInt(turnPct * 100f)}% Kule Hızı";
                    break;
                }
                case TacticalTurretBehavior.Orbital:
                {
                    data.orbitalIntervalSeconds = Mathf.Lerp(7.2f, 5.8f, rarityIndex / 5f);
                    data.orbitalTelegraphDuration = 0.80f;
                    data.orbitalRadius = Mathf.Lerp(3.5f, 4.4f, rarityIndex / 5f);
                    data.orbitalDamageMultiplier = Mathf.Lerp(4.0f, 6.5f, rarityIndex / 5f);
                    data.mythicSecondStrikeDelay = 0.55f;
                    data.mythicScorchDuration = 3.5f;
                    data.mythicScorchTickInterval = 0.45f;
                    data.mythicScorchDamageMultiplier = 0.65f;

                    float dmgPct = Mathf.Round(5f * scale) / 100f;
                    float turnPct = Mathf.Round(6f * scale) / 100f;
                    data.mods.Add(new StatModifier { type = StatType.Damage, value = dmgPct, isPercent = true });
                    data.mods.Add(new StatModifier { type = StatType.TurnSpeed, value = turnPct, isPercent = true });
                    if (rarityIndex >= 2)
                    {
                        float blastAdd = Mathf.Round((rarityIndex - 1) * 4f) / 100f;
                        data.mods.Add(new StatModifier { type = StatType.BlastRadius, value = blastAdd, isPercent = false });
                        statsRu = $"+{Mathf.RoundToInt(dmgPct * 100f)}% урон, +{Mathf.RoundToInt(turnPct * 100f)}% поворот, +{blastAdd:0.00}м взрыв";
                        statsEn = $"+{Mathf.RoundToInt(dmgPct * 100f)}% Damage, +{Mathf.RoundToInt(turnPct * 100f)}% Turn Speed, +{blastAdd:0.00}m Blast";
                        statsTr = $"+{Mathf.RoundToInt(dmgPct * 100f)}% Hasar, +{Mathf.RoundToInt(turnPct * 100f)}% Kule Hızı, +{blastAdd:0.00}m Alan";
                    }
                    else
                    {
                        statsRu = $"+{Mathf.RoundToInt(dmgPct * 100f)}% урон, +{Mathf.RoundToInt(turnPct * 100f)}% поворот";
                        statsEn = $"+{Mathf.RoundToInt(dmgPct * 100f)}% Damage, +{Mathf.RoundToInt(turnPct * 100f)}% Turn Speed";
                        statsTr = $"+{Mathf.RoundToInt(dmgPct * 100f)}% Hasar, +{Mathf.RoundToInt(turnPct * 100f)}% Kule Hızı";
                    }
                    break;
                }
                default:
                    statsRu = statsEn = statsTr = string.Empty;
                    break;
            }

            if (rarity == Rarity.Mythic)
            {
                data.description = new LocalizedText(
                    $"{statsRu}\n{spec.MechanicsLine.ru}\n<color=#C82436>{spec.MythicLine.ru}</color>",
                    $"{statsEn}\n{spec.MechanicsLine.en}\n<color=#C82436>{spec.MythicLine.en}</color>",
                    $"{statsTr}\n{spec.MechanicsLine.tr}\n<color=#C82436>{spec.MythicLine.tr}</color>");
            }
            else
            {
                data.description = new LocalizedText(
                    $"{statsRu}\n{spec.MechanicsLine.ru}",
                    $"{statsEn}\n{spec.MechanicsLine.en}",
                    $"{statsTr}\n{spec.MechanicsLine.tr}");
            }

            if (data.icon == null && !string.IsNullOrEmpty(spec.FallbackIconAsset))
            {
                TankTurretData refTurret = AssetDatabase.LoadAssetAtPath<TankTurretData>($"{AssetsFolder}/{spec.FallbackIconAsset}");
                if (refTurret != null) data.icon = refTurret.icon;
            }

            EditorUtility.SetDirty(data);
            return data;
        }

        private static void UpsertCatalogTurret(List<TankTurretData> turrets, TankTurretData target)
        {
            for (int i = 0; i < turrets.Count; i++)
            {
                if (turrets[i] != null && string.Equals(turrets[i].partId, target.partId, System.StringComparison.OrdinalIgnoreCase))
                {
                    turrets[i] = target;
                    return;
                }
            }
            turrets.Add(target);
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
