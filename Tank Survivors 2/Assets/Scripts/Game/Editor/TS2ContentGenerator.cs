using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Game.Data;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    public static class TS2ContentGenerator
    {
        private const string Part1DataRoot = @"H:\UnityProjects\My project\Assets\Resources\Data";
        private const string SoRoot = "Assets/ScriptableObjects";
        private const string CatalogPath = "Assets/Resources/Configs/GameCatalogDatabase.asset";

        [MenuItem("TS2/Generate & Migrate All Content")]
        public static string GenerateAll()
        {
            EnsureFolders();

            var db = CreateOrLoadAsset<GameCatalogDatabase>(CatalogPath);
            db.hulls.Clear();
            db.turrets.Clear();
            db.weapons.Clear();
            db.runUpgrades.Clear();
            db.metaUpgrades.Clear();
            db.enemies.Clear();
            db.biomes.Clear();
            db.levels.Clear();
            db.skins.Clear();
            db.shopProducts.Clear();
            db.characters.Clear();

            MigrateParts(db);
            MigrateUpgrades(db);
            MigrateEnemies(db);
            GenerateMetaUpgrades(db);
            GenerateSkinsAndShop(db);
            GenerateCharactersAndBiomesAndLevels(db);

            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return $"Generated TS2 Catalog: Hulls={db.hulls.Count}, Turrets={db.turrets.Count}, Weapons={db.weapons.Count}, " +
                   $"Upgrades={db.runUpgrades.Count}, Meta={db.metaUpgrades.Count}, Enemies={db.enemies.Count}, " +
                   $"Biomes={db.biomes.Count}, Levels={db.levels.Count}, Skins={db.skins.Count}, Shop={db.shopProducts.Count}";
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                "Assets/Resources",
                "Assets/Resources/Configs",
                SoRoot,
                $"{SoRoot}/Parts/Hulls",
                $"{SoRoot}/Parts/Turrets",
                $"{SoRoot}/Parts/Weapons",
                $"{SoRoot}/Upgrades",
                $"{SoRoot}/MetaUpgrades",
                $"{SoRoot}/Enemies",
                $"{SoRoot}/Bosses",
                $"{SoRoot}/Biomes",
                $"{SoRoot}/Levels",
                $"{SoRoot}/Skins",
                $"{SoRoot}/Shop",
                $"{SoRoot}/Dialogues"
            };

            foreach (string d in dirs)
            {
                string[] segs = d.Split('/');
                string cur = segs[0];
                for (int i = 1; i < segs.Length; i++)
                {
                    string next = cur + "/" + segs[i];
                    if (!AssetDatabase.IsValidFolder(next))
                        AssetDatabase.CreateFolder(cur, segs[i]);
                    cur = next;
                }
            }
        }

        private static void MigrateParts(GameCatalogDatabase db)
        {
            string dir = Path.Combine(Part1DataRoot, "Parts");
            if (!Directory.Exists(dir)) return;

            foreach (string file in Directory.GetFiles(dir, "*.asset"))
            {
                string text = File.ReadAllText(file, Encoding.UTF8);
                string fileName = Path.GetFileNameWithoutExtension(file);
                int partTypeInt = ParseInt(text, "partType", 0);
                int rarityInt = ParseInt(text, "rarity", 0);
                Rarity rarity = (Rarity)Mathf.Clamp(rarityInt, 0, 5);

                LocalizedText title = new LocalizedText(
                    ParseYamlString(text, "titleRu"),
                    ParseYamlString(text, "titleEn"),
                    ParseYamlString(text, "titleTr"));

                LocalizedText desc = new LocalizedText(
                    ParseYamlString(text, "descRu"),
                    ParseYamlString(text, "descEn"),
                    ParseYamlString(text, "descTr"));

                string iconName = ParseYamlString(text, "iconName");
                Color tint = ParseColor(text, "tint", Color.white);
                List<StatModifier> mods = ParseMods(text);
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/UI/Icons/{iconName}.png");

                string lower = fileName.ToLowerInvariant();
                if (partTypeInt == 0)
                {
                    var asset = CreateOrLoadAsset<TankHullData>($"{SoRoot}/Parts/Hulls/{fileName}.asset");
                    PopulateBasePart(asset, fileName, ExtractArch(lower, "hull_"), rarity, title, desc, icon, tint, mods);
                    asset.prefab3D = ResolveHullPrefab(lower);
                    asset.mythicAbility = rarity == Rarity.Mythic ? ResolveHullMythic(lower) : MythicAbilityId.None;
                    asset.baseMaxHp = lower.Contains("heavy") || lower.Contains("fortress") ? 140f : (lower.Contains("light") ? 90f : 110f);
                    asset.baseMoveSpeed = lower.Contains("light") || lower.Contains("scout") ? 6.4f : (lower.Contains("fortress") ? 4.6f : 5.4f);
                    asset.colliderHalfExtent = lower.Contains("heavy") || lower.Contains("fortress") ? 1.35f : 1.15f;
                    EditorUtility.SetDirty(asset);
                    db.hulls.Add(asset);

                    if (lower == "hull_standard_common") db.defaultHull = asset;
                }
                else if (partTypeInt == 1)
                {
                    var asset = CreateOrLoadAsset<TankTurretData>($"{SoRoot}/Parts/Turrets/{fileName}.asset");
                    PopulateBasePart(asset, fileName, ExtractArch(lower, "turret_"), rarity, title, desc, icon, tint, mods);
                    asset.prefab3D = ResolveTurretPrefab(lower);
                    asset.mythicAbility = rarity == Rarity.Mythic ? ResolveTurretMythic(lower) : MythicAbilityId.None;
                    asset.baseTurnSpeed = lower.Contains("fast") ? 380f : (lower.Contains("sniper") ? 190f : 250f);
                    EditorUtility.SetDirty(asset);
                    db.turrets.Add(asset);

                    if (lower == "turret_standard_common") db.defaultTurret = asset;
                }
                else
                {
                    var asset = CreateOrLoadAsset<TankWeaponData>($"{SoRoot}/Parts/Weapons/{fileName}.asset");
                    PopulateBasePart(asset, fileName, ExtractArch(lower, "barrel_"), rarity, title, desc, icon, tint, mods);
                    asset.prefab3D = ResolveWeaponPrefab(lower);
                    asset.mythicAbility = rarity == Rarity.Mythic ? ResolveWeaponMythic(lower) : MythicAbilityId.None;
                    ResolveWeaponConfig(lower, asset);
                    EditorUtility.SetDirty(asset);
                    db.weapons.Add(asset);

                    if (lower == "barrel_standard_common") db.defaultWeapon = asset;
                }
            }
        }

        private static void PopulateBasePart(TankPartData part, string id, string arch, Rarity rarity, LocalizedText title, LocalizedText desc, Sprite icon, Color tint, List<StatModifier> mods)
        {
            part.partId = id;
            part.archetypeId = arch;
            part.rarity = rarity;
            part.title = title;
            part.description = desc;
            part.icon = icon;
            part.accentTint = tint;
            part.mods = mods;
        }

        private static string ExtractArch(string lowerFileName, string prefix)
        {
            int idx = lowerFileName.LastIndexOf('_');
            return idx > 0 ? lowerFileName.Substring(0, idx) : prefix;
        }

        private static GameObject ResolveHullPrefab(string lower)
        {
            string name = "Hull_Standard";
            if (lower.Contains("light")) name = "Hull_Light";
            else if (lower.Contains("scout")) name = "Hull_Scout_H";
            else if (lower.Contains("heavy")) name = "Hull_Heavy";
            else if (lower.Contains("fortress")) name = "Hull_Fortress";
            return AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Tank/Hulls/{name}.prefab");
        }

        private static GameObject ResolveTurretPrefab(string lower)
        {
            string name = "Turret_Standard";
            if (lower.Contains("fast")) name = "Turret_Fast";
            else if (lower.Contains("storm")) name = "Turret_Storm";
            else if (lower.Contains("sniper")) name = "Turret_Sniper";
            else if (lower.Contains("command")) name = "Turret_Command";
            return AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Tank/Turrets/{name}.prefab");
        }

        private static GameObject ResolveWeaponPrefab(string lower)
        {
            string name = "Barrel_Standard";
            if (lower.Contains("_ap")) name = "Barrel_AP";
            else if (lower.Contains("cannon")) name = "Barrel_Cannon";
            else if (lower.Contains("duplex")) name = "Barrel_Duplex";
            else if (lower.Contains("_mg")) name = "Barrel_MG";
            else if (lower.Contains("rail")) name = "Barrel_Rail";
            else if (lower.Contains("shotgun")) name = "Barrel_Shotgun";
            return AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Tank/Weapons/{name}.prefab");
        }

        private static MythicAbilityId ResolveHullMythic(string lower)
        {
            if (lower.Contains("light")) return MythicAbilityId.HullLightMomentum;
            if (lower.Contains("scout")) return MythicAbilityId.HullScoutAuxTurret;
            if (lower.Contains("heavy")) return MythicAbilityId.HullHeavyMineDropper;
            if (lower.Contains("fortress")) return MythicAbilityId.HullFortressThorns;
            return MythicAbilityId.HullStandardOverload;
        }

        private static MythicAbilityId ResolveTurretMythic(string lower)
        {
            if (lower.Contains("fast")) return MythicAbilityId.TurretFastGyro;
            if (lower.Contains("sniper")) return MythicAbilityId.TurretSniperAlwaysCrit;
            if (lower.Contains("command")) return MythicAbilityId.TurretCommandXpBoost;
            if (lower.Contains("storm")) return MythicAbilityId.TurretStormRapid;
            return MythicAbilityId.TurretStandardBackfire;
        }

        private static MythicAbilityId ResolveWeaponMythic(string lower)
        {
            if (lower.Contains("_ap")) return MythicAbilityId.WeaponApHyperPierce;
            if (lower.Contains("cannon")) return MythicAbilityId.WeaponCannonOrbitalStrike;
            if (lower.Contains("duplex")) return MythicAbilityId.WeaponDuplexDoubleSalvo;
            if (lower.Contains("_mg")) return MythicAbilityId.WeaponMgOverdrive;
            if (lower.Contains("rail")) return MythicAbilityId.WeaponRailLaserBeam;
            if (lower.Contains("shotgun")) return MythicAbilityId.WeaponShotgunNova;
            return MythicAbilityId.WeaponStandardGiant;
        }

        private static void ResolveWeaponConfig(string lower, TankWeaponData w)
        {
            w.recoilDistance = 0.16f;
            w.spreadAngleDeg = 12f;
            w.activeCooldown = 10f;
            w.activeDuration = 10f;

            if (lower.Contains("duplex"))
            {
                w.fireMode = WeaponFireMode.AlternatingDuplex;
                w.recoilDistance = 0.14f;
            }
            else if (lower.Contains("_mg"))
            {
                w.fireMode = WeaponFireMode.RotaryGatling;
                w.recoilDistance = 0.06f;
                w.rotarySpinSpeed = 900f;
                w.activeCooldown = 15f;
            }
            else if (lower.Contains("shotgun"))
            {
                w.fireMode = WeaponFireMode.BuckshotSpread;
                w.spreadAngleDeg = 28f;
                w.recoilDistance = 0.22f;
                w.activeCooldown = 15f;
            }
            else if (lower.Contains("rail"))
            {
                w.fireMode = WeaponFireMode.HitscanRailBeam;
                w.recoilDistance = 0.24f;
            }
            else if (lower.Contains("cannon"))
            {
                w.fireMode = WeaponFireMode.SingleProjectile;
                w.recoilDistance = 0.28f;
                w.activeCooldown = 30f;
            }
            else
            {
                w.fireMode = WeaponFireMode.SingleProjectile;
            }
        }

        private static void MigrateUpgrades(GameCatalogDatabase db)
        {
            string dir = Path.Combine(Part1DataRoot, "Upgrades");
            if (!Directory.Exists(dir)) return;

            foreach (string file in Directory.GetFiles(dir, "*.asset"))
            {
                string text = File.ReadAllText(file, Encoding.UTF8);
                string fileName = Path.GetFileNameWithoutExtension(file);
                var asset = CreateOrLoadAsset<UpgradeCardData>($"{SoRoot}/Upgrades/{fileName}.asset");
                asset.upgradeId = ParseYamlString(text, "id");
                if (string.IsNullOrEmpty(asset.upgradeId)) asset.upgradeId = fileName;
                asset.rarity = (Rarity)Mathf.Clamp(ParseInt(text, "rarity", 0), 0, 5);
                asset.title = new LocalizedText(
                    ParseYamlString(text, "titleRu"),
                    ParseYamlString(text, "titleEn"),
                    ParseYamlString(text, "titleTr"));
                asset.description = new LocalizedText(
                    ParseYamlString(text, "descRu"),
                    ParseYamlString(text, "descEn"),
                    ParseYamlString(text, "descTr"));
                asset.maxStacks = Mathf.Max(1, ParseInt(text, "maxStacks", 5));
                asset.mods = ParseMods(text);
                EditorUtility.SetDirty(asset);
                db.runUpgrades.Add(asset);
            }
        }

        private static void MigrateEnemies(GameCatalogDatabase db)
        {
            string dir = Path.Combine(Part1DataRoot, "Enemies");
            if (!Directory.Exists(dir)) return;

            var kamikaze = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Enemy_Kamikaze.prefab");
            var skiff = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Enemy_HoverSkiff.prefab");
            var hoverTank = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Enemy_HoverTank.prefab");
            var dread = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Enemy_Dreadnought.prefab");

            foreach (string file in Directory.GetFiles(dir, "*.asset"))
            {
                string text = File.ReadAllText(file, Encoding.UTF8);
                string id = Path.GetFileNameWithoutExtension(file);
                string lower = id.ToLowerInvariant();

                var asset = CreateOrLoadAsset<EnemyArchetypeData>($"{SoRoot}/Enemies/{id}.asset");
                asset.enemyId = id;
                asset.displayName = new LocalizedText(
                    ParseYamlString(text, "displayNameRu"),
                    ParseYamlString(text, "displayNameEn"),
                    ParseYamlString(text, "displayNameTr"));

                asset.maxHp = ParseFloat(text, "maxHp", 20f);
                asset.moveSpeed = ParseFloat(text, "moveSpeed", 2f) * 1.725f;
                asset.contactDamage = ParseFloat(text, "contactDamage", 8f);
                asset.contactCooldown = ParseFloat(text, "contactCooldown", 0.6f);
                asset.xpReward = ParseFloat(text, "xpValue", 2f);
                asset.isRanged = ParseInt(text, "isRanged", 0) == 1;
                asset.attackRange = ParseFloat(text, "attackRange", 10f) * 1.35f;
                asset.preferredRange = ParseFloat(text, "preferredRange", 6.5f) * 1.35f;
                asset.shotInterval = ParseFloat(text, "shotInterval", 2.2f);
                asset.shotDamage = ParseFloat(text, "shotDamage", 10f);
                asset.shotSpeed = ParseFloat(text, "shotSpeed", 6f) * 1.35f;
                asset.partDropChance = ParseFloat(text, "partDropChance", 0.03f);
                asset.medkitDropChance = ParseFloat(text, "medkitDropChance", 0.02f);
                asset.startTimeSeconds = ParseFloat(text, "startTime", 0f);
                asset.spawnWeight = ParseFloat(text, "weight", 10f);
                asset.isMiniBoss = ParseInt(text, "isBoss", 0) == 1;

                if (asset.isMiniBoss)
                {
                    asset.prefab3D = dread;
                    asset.hoverMinY = 0.62f;
                    asset.scale = 1.35f;
                    asset.hitRadius = 2.0f;
                    asset.scrapDropChance = 1f;
                    asset.scrapAmount = 35;
                }
                else if (lower == "hound" || lower == "scout" || lower == "grunt")
                {
                    asset.prefab3D = kamikaze;
                    asset.hoverMinY = 0.46f;
                    asset.scale = lower == "hound" ? 0.92f : 1.0f;
                    asset.hitRadius = 0.85f;
                    asset.scrapDropChance = 0.12f;
                    asset.scrapAmount = 2;
                }
                else if (asset.isRanged || lower == "soldier" || lower == "gunner" || lower == "shooter")
                {
                    asset.prefab3D = skiff != null ? skiff : hoverTank;
                    asset.hoverMinY = 0.48f;
                    asset.scale = 1.05f;
                    asset.hitRadius = 1.05f;
                    asset.scrapDropChance = 0.18f;
                    asset.scrapAmount = 3;
                }
                else
                {
                    asset.prefab3D = hoverTank;
                    asset.hoverMinY = 0.51f;
                    asset.scale = lower == "titan" ? 1.3f : 1.05f;
                    asset.hitRadius = 1.25f;
                    asset.scrapDropChance = 0.25f;
                    asset.scrapAmount = 5;
                }

                EditorUtility.SetDirty(asset);
                db.enemies.Add(asset);
            }
        }

        private static void GenerateMetaUpgrades(GameCatalogDatabase db)
        {
            var specs = new (string id, LocalizedText t, LocalizedText d, StatModifier mod, int maxLvl, int cost, float growth)[]
            {
                ("meta_armor_hull", new LocalizedText("Усиленная броня", "Reinforced Chassis", "Güçlendirilmiş Gövde"),
                    new LocalizedText("+20 к базовой прочности за уровень", "+20 Base Max HP per level", "Seviye başına +20 Can"),
                    new StatModifier { type = StatType.MaxHp, value = 20f, isPercent = false }, 10, 40, 1.38f),
                ("meta_ordnance", new LocalizedText("Калибр орудий", "Ordnance Calibration", "Silah Kalibrasyonu"),
                    new LocalizedText("+8% к базовому урону за уровень", "+8% Base Damage per level", "Seviye başına +%8 Hasar"),
                    new StatModifier { type = StatType.Damage, value = 0.08f, isPercent = true }, 10, 50, 1.42f),
                ("meta_engine", new LocalizedText("Форсаж турбин", "Turbine Overdrive", "Türbin Güçlendirmesi"),
                    new LocalizedText("+5% к скорости движения за уровень", "+5% Move Speed per level", "Seviye başına +%5 Hız"),
                    new StatModifier { type = StatType.MoveSpeed, value = 0.05f, isPercent = true }, 8, 45, 1.4f),
                ("meta_autoloader", new LocalizedText("Автозаряжатель", "Autoloader Mechanism", "Otomatik Yükleyici"),
                    new LocalizedText("+6% к скорострельности за уровень", "+6% Fire Rate per level", "Seviye başına +%6 Atış Hızı"),
                    new StatModifier { type = StatType.FireRate, value = 0.06f, isPercent = true }, 8, 55, 1.45f),
                ("meta_magnet", new LocalizedText("Магнитный захват", "Tractor Beam Field", "Çekim Alanı"),
                    new LocalizedText("+0.8м к радиусу сбора за уровень", "+0.8m Pickup Radius per level", "Seviye başına +0.8m Çekim"),
                    new StatModifier { type = StatType.MagnetRadius, value = 0.8f, isPercent = false }, 8, 35, 1.35f),
                ("meta_nanorepair", new LocalizedText("Нано-ремонт", "Nano Repair Drones", "Nano Tamir"),
                    new LocalizedText("+0.6 HP/сек регенерации за уровень", "+0.6 HP/s Regen per level", "Seviye başına +0.6 Yenilenme"),
                    new StatModifier { type = StatType.Regen, value = 0.6f, isPercent = false }, 8, 60, 1.42f),
                ("meta_xp_core", new LocalizedText("Анализатор боя", "Tactical XP Core", "Taktik XP Çekirdeği"),
                    new LocalizedText("+10% к получаемому опыту за уровень", "+10% XP Gain per level", "Seviye başına +%10 XP"),
                    new StatModifier { type = StatType.XpGain, value = 0.10f, isPercent = true }, 8, 50, 1.4f),
                ("meta_scrap_scanner", new LocalizedText("Трофейный сканер", "Salvage Scanner", "Hurda Tarayıcı"),
                    new LocalizedText("+12% к добыче техно-лома за уровень", "+12% Tech Scrap Gain per level", "Seviye başına +%12 Hurda"),
                    new StatModifier { type = StatType.ScrapGain, value = 0.12f, isPercent = true }, 10, 65, 1.45f)
            };

            foreach (var s in specs)
            {
                var asset = CreateOrLoadAsset<MetaUpgradeData>($"{SoRoot}/MetaUpgrades/{s.id}.asset");
                asset.upgradeId = s.id;
                asset.title = s.t;
                asset.description = s.d;
                asset.perLevelBonus = s.mod;
                asset.maxLevel = s.maxLvl;
                asset.baseScrapCost = s.cost;
                asset.costGrowthFactor = s.growth;
                EditorUtility.SetDirty(asset);
                db.metaUpgrades.Add(asset);
            }
        }

        private static void GenerateSkinsAndShop(GameCatalogDatabase db)
        {
            var skinDefault = CreateSkin("skin_default",
                new LocalizedText("Стандарт «Авангард»", "Vanguard Standard", "Öncü Standart"),
                new LocalizedText("Штатная боевая окраска корпуса обороны.", "Standard defense corps armor coating.", "Standart savunma zırhı."),
                SkinUnlockType.DefaultFree, 0, "", Color.white, new Color(0.25f, 0.85f, 1f));

            var skinDesert = CreateSkin("skin_cobalt",
                new LocalizedText("Кобальтовый Шторм", "Cobalt Storm", "Kobalt Fırtına"),
                new LocalizedText("Тактическое сине-графитовое покрытие для зачистки пустошей.", "Tactical cobalt-graphite hull finish.", "Taktik kobalt kaplama."),
                SkinUnlockType.ScrapCurrency, 350, "", new Color(0.62f, 0.78f, 1.0f), new Color(0.15f, 0.75f, 1f));

            var skinCrimson = CreateSkin("skin_crimson",
                new LocalizedText("Багровый Игнис", "Crimson Ignis", "Kızıl Ateş"),
                new LocalizedText("Усиленная термостойкая броня штурмовых отрядов.", "Thermal-shielded assault division coating.", "Saldırı birimi zırhı."),
                SkinUnlockType.ScrapCurrency, 700, "", new Color(1.0f, 0.56f, 0.48f), new Color(1.0f, 0.35f, 0.18f));

            var skinGold = CreateSkin("skin_centurion",
                new LocalizedText("Золотой Центурион", "Golden Centurion", "Altın Centurion"),
                new LocalizedText("Элитный золотой сплав командования с повышенным блеском.", "Elite commander gold-plated alloy finish.", "Elit altın kaplama."),
                SkinUnlockType.YandexIAP, 0, "skin_centurion", new Color(1.0f, 0.86f, 0.45f), new Color(1.0f, 0.8f, 0.2f));

            db.skins.Add(skinDefault);
            db.skins.Add(skinDesert);
            db.skins.Add(skinCrimson);
            db.skins.Add(skinGold);

            db.shopProducts.Add(CreateProduct("scrap_pack_small", ShopProductCategory.ScrapPack,
                new LocalizedText("Малый контейнер лома", "Small Scrap Crate", "Küçük Hurda Sandığı"),
                new LocalizedText("+350 техно-лома для прокачки Ангара", "+350 Tech Scrap for Hangar upgrades", "Atölye için +350 Tekno Hurda"),
                350, null, false, false, true, "29"));

            db.shopProducts.Add(CreateProduct("scrap_pack_medium", ShopProductCategory.ScrapPack,
                new LocalizedText("Груз техно-лома", "Medium Scrap Supply", "Orta Hurda Paketi"),
                new LocalizedText("+1 000 техно-лома для прокачки Ангара", "+1,000 Tech Scrap for Hangar upgrades", "Atölye için +1.000 Tekno Hurda"),
                1000, null, false, false, true, "69"));

            db.shopProducts.Add(CreateProduct("scrap_pack_large", ShopProductCategory.ScrapPack,
                new LocalizedText("Конвой снабжения", "Heavy Scrap Convoy", "Büyük Hurda Konvoyu"),
                new LocalizedText("+3 000 техно-лома (выгода +50%)", "+3,000 Tech Scrap (+50% value)", "+3.000 Tekno Hurda"),
                3000, null, false, false, true, "149"));

            db.shopProducts.Add(CreateProduct("skin_centurion", ShopProductCategory.SkinUnlock,
                skinGold.title, skinGold.description,
                0, skinGold, false, false, false, "39"));

            db.shopProducts.Add(CreateProduct("booster_double_scrap", ShopProductCategory.PermanentBooster,
                new LocalizedText("Удвоитель трофеев x2", "Permanent x2 Scrap Booster", "Kalıcı x2 Hurda Artırıcı"),
                new LocalizedText("Навсегда удваивает весь добываемый техно-лом во всех режимах.", "Permanently doubles all Tech Scrap earned in all modes.", "Tüm modlarda kazanılan hurdayı kalıcı olarak ikiye katlar."),
                0, null, true, false, false, "179"));

            db.shopProducts.Add(CreateProduct("bundle_commander", ShopProductCategory.StarterBundle,
                new LocalizedText("Набор Командира", "Commander Starter Bundle", "Komutan Başlangıç Paketi"),
                new LocalizedText("Скин «Золотой Центурион» + 1 200 Лома + старт с Эпическим модулем!", "Golden Centurion Skin + 1,200 Scrap + Epic Starter Blueprint!", "Altın Kaplama + 1.200 Hurda + Epik Başlangıç!"),
                1200, skinGold, false, true, false, "249"));
        }

        private static TankSkinData CreateSkin(string id, LocalizedText title, LocalizedText desc, SkinUnlockType unlock, int cost, string yandexId, Color tint, Color accent)
        {
            var s = CreateOrLoadAsset<TankSkinData>($"{SoRoot}/Skins/{id}.asset");
            s.skinId = id;
            s.title = title;
            s.description = desc;
            s.unlockType = unlock;
            s.scrapCost = cost;
            s.yandexProductId = yandexId;
            s.primaryArmorTint = tint;
            s.secondaryAccentColor = accent;
            EditorUtility.SetDirty(s);
            return s;
        }

        private static ShopProductData CreateProduct(string id, ShopProductCategory cat, LocalizedText title, LocalizedText desc, int scrap, TankSkinData skin, bool dblScrap, bool epicStart, bool consumable, string mockPrice)
        {
            var p = CreateOrLoadAsset<ShopProductData>($"{SoRoot}/Shop/{id}.asset");
            p.yandexPurchaseId = id;
            p.category = cat;
            p.fallbackTitle = title;
            p.fallbackDescription = desc;
            p.grantScrapAmount = scrap;
            p.unlockSkin = skin;
            p.grantDoubleScrapMultiplier = dblScrap;
            p.startRunWithEpicBlueprint = epicStart;
            p.isConsumable = consumable;
            p.editorMockPrice = mockPrice;
            EditorUtility.SetDirty(p);
            return p;
        }

        private static void GenerateCharactersAndBiomesAndLevels(GameCatalogDatabase db)
        {
            var cmdOrlov = CreateCharacter("char_commander",
                new LocalizedText("Командир Соколов", "Commander Falcon", "Komutan Şahin"),
                new LocalizedText("Штаб обороны", "Defense Command", "Savunma Komutanlığı"),
                new Color(0.18f, 0.85f, 1f), 1.0f);

            var aiValkyrie = CreateCharacter("char_valkyrie",
                new LocalizedText("ИИ «Валькирия»", "AI Valkyrie", "YZ Valkyrie"),
                new LocalizedText("Бортовой тактик", "Tactical Core", "Taktik Çekirdek"),
                new Color(0.32f, 0.95f, 0.55f), 1.22f);

            var engGromov = CreateCharacter("char_engineer",
                new LocalizedText("Инженер Кай", "Chief Engineer Kai", "Baş Mühendis Kai"),
                new LocalizedText("Ангар снабжения", "Hangar Workshop", "Atölye Şefi"),
                new Color(1f, 0.72f, 0.22f), 0.92f);

            var hiveSignal = CreateCharacter("char_hive",
                new LocalizedText("Сигнал Улья", "Hive Resonance", "Kovan Sinyali"),
                new LocalizedText("Неизвестный передатчик", "Alien Frequency", "Uzaylı Frekansı"),
                new Color(1f, 0.25f, 0.35f), 0.75f);

            db.characters.AddRange(new[] { cmdOrlov, aiValkyrie, engGromov, hiveSignal });

            db.firstHangarDialogue = CreateDialogue("diag_hangar_welcome", false,
                (engGromov, new LocalizedText(
                    "Добро пожаловать на базу, командир! Модульный танк нового поколения готов к высадке.",
                    "Welcome to base, Commander! Your modular 3D tank is prepped for deployment.",
                    "Üsse hoş geldiniz Komutan! Modüler 3D tankınız göreve hazır.")),
                (aiValkyrie, new LocalizedText(
                    "В каждом секторе нас ждут волны ксено-глайдеров и Финальный Босс на отметке 20:00. Усиливайте танк в Мастерской!",
                    "Each sector holds 20 minutes of escalating alien swarms and a Sector Boss. Upgrade permanently in the Workshop!",
                    "Her sektörde 20 dakikalık uzaylı dalgaları ve bir Sektör Boss'u var. Atölyede kalıcı güçlendirmeler açın!")));

            var biomeDefs = new (string id, LocalizedText name, string folder, string tile, string[] obs, string[] exp, string[] dec, Color fog, Color light, float hpScale)[]
            {
                ("Industrial_Outpost", new LocalizedText("Промышленный аванпост", "Industrial Outpost", "Endüstriyel Karakol"),
                    "Industrial_Outpost", "Tile_Concrete_10x10",
                    new[] { "Obstacle_ShippingContainer", "Obstacle_TankTrap" }, new[] { "Obstacle_FuelTank" },
                    new[] { "Decor_AmmoCrates", "Decor_WreckedBarricade" }, new Color(0.14f, 0.16f, 0.19f), new Color(1f, 0.96f, 0.88f), 1.0f),

                ("Crimson_Wasteland", new LocalizedText("Багровые пустоши", "Crimson Wasteland", "Kızıl Çorak Topraklar"),
                    "Crimson_Wasteland", "Tile_RedRock_10x10",
                    new[] { "Obstacle_RedRockSpire", "Obstacle_AlienCrystalCluster", "Obstacle_DropPodWreck" }, new string[0],
                    new[] { "Decor_SmallStones", "Decor_AlienBeacon" }, new Color(0.20f, 0.11f, 0.10f), new Color(1f, 0.88f, 0.78f), 1.35f),

                ("Arctic_Base", new LocalizedText("Арктическая база", "Arctic Research Base", "Arktik Üssü"),
                    "Arctic_Base", "Tile_SnowIce_10x10",
                    new[] { "Obstacle_IcebergBlock", "Obstacle_PolarDome", "Obstacle_RadarTower" }, new string[0],
                    new[] { "Decor_SignalMarkers", "Decor_FrozenBarrels" }, new Color(0.16f, 0.22f, 0.28f), new Color(0.90f, 0.95f, 1f), 1.75f),

                ("Alien_HiveCore", new LocalizedText("Ядро инопланетного улья", "Alien Hive Core", "Uzaylı Kovan Çekirdeği"),
                    "Alien_HiveCore", "Tile_HexFloor_10x10",
                    new[] { "Obstacle_AlienObelisk", "Obstacle_ShieldGenerator" }, new string[0],
                    new[] { "Decor_PowerCables", "Decor_EnergyNode" }, new Color(0.08f, 0.11f, 0.16f), new Color(0.75f, 0.90f, 1f), 2.25f),

                ("Toxic_Swamp", new LocalizedText("Токсичные болота", "Toxic Swamp", "Zehirli Bataklık"),
                    "Toxic_Swamp", "Tile_SwampMud_10x10",
                    new[] { "Obstacle_RustyPipes", "Obstacle_AlienCocoon" }, new[] { "Decor_ToxicBarrels" },
                    new[] { "Decor_AlienSpores" }, new Color(0.11f, 0.16f, 0.10f), new Color(0.88f, 0.98f, 0.75f), 2.85f)
            };

            var bossTitles = new (LocalizedText t, LocalizedText sub, BossAttackPattern p1, BossAttackPattern p2)[]
            {
                (new LocalizedText("Осадный Дредноут «Авангард»", "Vanguard Siege Dreadnought", "Öncü Kuşatma Dretnotu"),
                 new LocalizedText("Тяжелая платформа прорыва", "Heavy Siege Platform", "Ağır Kuşatma Platformu"),
                 BossAttackPattern.PlasmaVolleyFan, BossAttackPattern.TelegraphedBarrage),

                (new LocalizedText("Кристаллический Разрушитель", "Crystal Devastator", "Kristal Yıkıcı"),
                 new LocalizedText("Резонансный дредноут каньона", "Canyon Resonance Dreadnought", "Kanyon Rezonans Dretnotu"),
                 BossAttackPattern.RotatingBeamSweep, BossAttackPattern.PlasmaVolleyFan),

                (new LocalizedText("Крио-Колосс «Зеро»", "Cryo Colossus Zero", "Kriyo Dev Sıfır"),
                 new LocalizedText("Полярный командный флагман", "Polar Command Flagship", "Kutup Komuta Gemisi"),
                 BossAttackPattern.FrostPulseRing, BossAttackPattern.TelegraphedBarrage),

                (new LocalizedText("Архонт Ядра Улья", "Hive Core Archon", "Kovan Çekirdeği Arkonu"),
                 new LocalizedText("Щитовой носитель роя", "Shielded Swarm Carrier", "Kalkanlı Sürü Taşıyıcısı"),
                 BossAttackPattern.SwarmMinionCall, BossAttackPattern.RotatingBeamSweep),

                (new LocalizedText("Био-Титан Чумы", "Plague Bio-Titan", "Veba Biyo-Titanı"),
                 new LocalizedText("Верховный владыка ксеносов", "Apex Xeno Sovereign", "Yüce Uzaylı Hükümdarı"),
                 BossAttackPattern.TelegraphedBarrage, BossAttackPattern.SwarmMinionCall)
            };

            GameObject dreadPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Enemy_Dreadnought.prefab");
            EnemyArchetypeData miniBoss = db.enemies.Find(e => e != null && e.isMiniBoss);

            for (int i = 0; i < biomeDefs.Length; i++)
            {
                var bSpec = biomeDefs[i];
                var biome = CreateOrLoadAsset<BiomeVisualConfigData>($"{SoRoot}/Biomes/{bSpec.id}.asset");
                biome.biomeId = bSpec.id;
                biome.biomeName = bSpec.name;
                biome.floorTilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Environment/{bSpec.folder}/{bSpec.tile}.prefab");
                biome.obstaclePrefabs = LoadEnvArray(bSpec.folder, bSpec.obs);
                biome.explosiveObstaclePrefabs = LoadEnvArray(bSpec.folder, bSpec.exp);
                biome.decorPrefabs = LoadEnvArray(bSpec.folder, bSpec.dec);
                biome.fogColor = bSpec.fog;
                biome.directionalLightColor = bSpec.light;
                EditorUtility.SetDirty(biome);
                db.biomes.Add(biome);

                var bTitle = bossTitles[i];
                var boss = CreateOrLoadAsset<BossEncounterData>($"{SoRoot}/Bosses/Boss_{bSpec.id}.asset");
                boss.bossId = "boss_" + bSpec.id.ToLowerInvariant();
                boss.bossTitle = bTitle.t;
                boss.bossSubtitle = bTitle.sub;
                boss.bossPrefab3D = dreadPrefab;
                boss.scale = 1.65f + i * 0.12f;
                boss.hoverMinY = 0.62f;
                boss.hitRadius = 2.5f;
                boss.maxHp = 5500f * bSpec.hpScale;
                boss.moveSpeed = 1.75f + i * 0.12f;
                boss.contactDamage = 32f * bSpec.hpScale;
                boss.projectileDamage = 20f * bSpec.hpScale;
                boss.projectileSpeed = 10.5f;
                boss.destructibleCoreCount = 3;
                boss.coreHpFraction = 0.14f;
                boss.rewardScrap = 250 + i * 120;
                boss.phases = new[]
                {
                    new BossPhaseConfig
                    {
                        triggerHpFraction = 1f,
                        primaryPattern = bTitle.p1,
                        secondaryPattern = BossAttackPattern.PlasmaVolleyFan,
                        attackCooldown = 3.4f,
                        speedMultiplier = 1f,
                        phaseAuraColor = new Color(1f, 0.55f, 0.15f)
                    },
                    new BossPhaseConfig
                    {
                        triggerHpFraction = 0.65f,
                        primaryPattern = bTitle.p2,
                        secondaryPattern = bTitle.p1,
                        attackCooldown = 2.6f,
                        speedMultiplier = 1.25f,
                        phaseAuraColor = new Color(1f, 0.25f, 0.2f)
                    },
                    new BossPhaseConfig
                    {
                        triggerHpFraction = 0.30f,
                        primaryPattern = bTitle.p2,
                        secondaryPattern = BossAttackPattern.SwarmMinionCall,
                        attackCooldown = 2.0f,
                        speedMultiplier = 1.45f,
                        phaseAuraColor = new Color(1f, 0.1f, 0.45f)
                    }
                };
                boss.introDialogue = CreateDialogue($"diag_boss_{i + 1}_intro", true,
                    (hiveSignal, new LocalizedText(
                        $"<<ОБНАРУЖЕН КРУПНЫЙ ОБЪЕКТ: {bTitle.t.ru}. ПРОТОКОЛ УНИЧТОЖЕНИЯ АКТИВИРОВАН.>>",
                        $"<<MASSIVE SIGNATURE: {bTitle.t.en}. EXTERMINATION PROTOCOL ENGAGED.>>",
                        $"<<BÜYÜK HEDEF TESPİT EDİLDİ: {bTitle.t.tr}. İMHA PROTOKOLÜ AKTİF.>>")),
                    (aiValkyrie, new LocalizedText(
                        "Уничтожайте светящиеся энергоядра по краям корпуса босса - это нанесет критический урон и ослабит его щиты!",
                        "Target the glowing Energy Cores on its hull sides for massive critical damage and shield disruption!",
                        "Gövdedeki parlayan Enerji Çekirdeklerini yok edin - kritik hasar verir ve kalkanı kırar!")));

                boss.defeatDialogue = CreateDialogue($"diag_boss_{i + 1}_victory", true,
                    (cmdOrlov, new LocalizedText(
                        "Отличная работа, командир! Сектор зачищен, контейнеры техно-лома доставлены в Ангар.",
                        "Outstanding work, Commander! Sector secured, Tech Scrap containers delivered to the Hangar.",
                        "Harika iş Komutan! Sektör temizlendi, Tekno Hurda Hangara teslim edildi.")));

                EditorUtility.SetDirty(boss);

                var lvl = CreateOrLoadAsset<LevelConfigData>($"{SoRoot}/Levels/Level_{i + 1}_{bSpec.id}.asset");
                lvl.levelId = $"level_{i + 1}_{bSpec.id.ToLowerInvariant()}";
                lvl.levelIndex = i;
                lvl.levelTitle = new LocalizedText(
                    $"Операция {i + 1}: {bSpec.name.ru}",
                    $"Operation {i + 1}: {bSpec.name.en}",
                    $"Operasyon {i + 1}: {bSpec.name.tr}");
                lvl.briefingText = new LocalizedText(
                    $"Выдержите 7.5-минутный натиск волн и уничтожьте босса: {bTitle.t.ru}.",
                    $"Survive 7.5 minutes of escalating waves and defeat {bTitle.t.en}.",
                    $"7.5 dakikalık dalgalara direnin ve {bTitle.t.tr} düşmanını yok edin.");
                lvl.biome = biome;
                lvl.operationDurationSeconds = 450f; // 7.5 минут
                lvl.firstMiniBossSeconds = 150f;      // 2:30
                lvl.secondMiniBossSeconds = 300f;     // 5:00
                lvl.enemyScalingPerMinute = 0.14f + i * 0.025f;
                lvl.completionScrapReward = 300 + i * 150;
                lvl.miniBossArchetype = miniBoss;
                lvl.finalBoss = boss;
                lvl.introDialogue = CreateDialogue($"diag_level_{i + 1}_intro", true,
                    (cmdOrlov, new LocalizedText(
                        $"Высадка в сектор «{bSpec.name.ru}» завершена. Босс выйдет на орбиту через 07:30 - соберите лучшие модули!",
                        $"Drop into «{bSpec.name.en}» complete. Final Boss arrives at 07:30 - gather modular upgrades!",
                        $"«{bSpec.name.tr}» sektörüne iniş tamamlandı. Son Boss 07:30da gelecek - modülleri topla!")));
                lvl.victoryDialogue = boss.defeatDialogue;
                lvl.waves = BuildWavesForLevel(db.enemies, bSpec.hpScale);

                EditorUtility.SetDirty(lvl);
                db.levels.Add(lvl);
            }
        }

        private static WaveScheduleEntry[] BuildWavesForLevel(List<EnemyArchetypeData> enemies, float hpScale)
        {
            var regular = enemies.FindAll(e => e != null && !e.isMiniBoss);
            if (regular.Count == 0) return Array.Empty<WaveScheduleEntry>();
            regular.Sort((a, b) => a.startTimeSeconds.CompareTo(b.startTimeSeconds));

            return new[]
            {
                new WaveScheduleEntry
                {
                    startSeconds = 0f,
                    spawnInterval = 1.4f,
                    maxConcurrent = 22,
                    enemyHpMultiplier = 1.0f * hpScale,
                    enemyDamageMultiplier = 1.0f * hpScale,
                    allowedEnemies = regular.ToArray()
                },
                new WaveScheduleEntry
                {
                    startSeconds = 240f, // 4:00
                    spawnInterval = 1.05f,
                    maxConcurrent = 38,
                    enemyHpMultiplier = 1.6f * hpScale,
                    enemyDamageMultiplier = 1.25f * hpScale,
                    allowedEnemies = regular.ToArray()
                },
                new WaveScheduleEntry
                {
                    startSeconds = 540f, // 9:00
                    spawnInterval = 0.80f,
                    maxConcurrent = 60,
                    enemyHpMultiplier = 2.6f * hpScale,
                    enemyDamageMultiplier = 1.55f * hpScale,
                    allowedEnemies = regular.ToArray()
                },
                new WaveScheduleEntry
                {
                    startSeconds = 900f, // 15:00 финальный натиск
                    spawnInterval = 0.55f,
                    maxConcurrent = 90,
                    enemyHpMultiplier = 4.0f * hpScale,
                    enemyDamageMultiplier = 1.9f * hpScale,
                    allowedEnemies = regular.ToArray()
                }
            };
        }

        private static GameObject[] LoadEnvArray(string folder, string[] names)
        {
            if (names == null || names.Length == 0) return Array.Empty<GameObject>();
            var list = new List<GameObject>(names.Length);
            foreach (string n in names)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Environment/{folder}/{n}.prefab");
                if (go != null) list.Add(go);
            }
            return list.ToArray();
        }

        private static CharacterProfileData CreateCharacter(string id, LocalizedText name, LocalizedText role, Color color, float pitch)
        {
            var c = CreateOrLoadAsset<CharacterProfileData>($"{SoRoot}/Dialogues/{id}.asset");
            c.characterId = id;
            c.speakerName = name;
            c.speakerRole = role;
            c.frameAccentColor = color;
            c.voicePitch = pitch;
            EditorUtility.SetDirty(c);
            return c;
        }

        private static DialogueSequenceData CreateDialogue(string id, bool pauseGameplay, params (CharacterProfileData speaker, LocalizedText text)[] items)
        {
            var d = CreateOrLoadAsset<DialogueSequenceData>($"{SoRoot}/Dialogues/{id}.asset");
            d.sequenceId = id;
            d.pauseGameplayDuringDialogue = pauseGameplay;
            d.lines = new DialogueLineData[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                d.lines[i] = new DialogueLineData
                {
                    speaker = items[i].speaker,
                    text = items[i].text
                };
            }
            EditorUtility.SetDirty(d);
            return d;
        }

        private static T CreateOrLoadAsset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        // ==================== Парсер Unity YAML из 1-й части ====================

        private static int ParseInt(string text, string key, int def)
        {
            Match m = Regex.Match(text, $@"(?m)^\s*{Regex.Escape(key)}:\s*(-?\d+)\s*$");
            if (m.Success && int.TryParse(m.Groups[1].Value, out int v)) return v;
            return def;
        }

        private static float ParseFloat(string text, string key, float def)
        {
            Match m = Regex.Match(text, $@"(?m)^\s*{Regex.Escape(key)}:\s*(-?[\d\.eE\+\-]+)\s*$");
            if (m.Success && float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return v;
            return def;
        }

        private static Color ParseColor(string text, string key, Color def)
        {
            Match m = Regex.Match(text, $@"(?m)^\s*{Regex.Escape(key)}:\s*\{{r:\s*([\d\.]+),\s*g:\s*([\d\.]+),\s*b:\s*([\d\.]+),\s*a:\s*([\d\.]+)\}}");
            if (!m.Success) return def;
            float r = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            float g = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            float b = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            float a = float.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
            return new Color(r, g, b, a);
        }

        private static string ParseYamlString(string text, string key)
        {
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            string prefix = "  " + key + ":";
            for (int i = 0; i < lines.Length; i++)
            {
                if (!lines[i].StartsWith(prefix, StringComparison.Ordinal)) continue;
                string raw = lines[i].Substring(prefix.Length).Trim();
                int j = i + 1;
                while (j < lines.Length && lines[j].StartsWith("    ", StringComparison.Ordinal) && !lines[j].TrimStart().StartsWith("- ", StringComparison.Ordinal))
                {
                    if (lines[j].Trim().Length == 0) raw += "\n";
                    else raw += " " + lines[j].Trim();
                    j++;
                }
                return UnescapeYamlString(raw);
            }
            return string.Empty;
        }

        private static string UnescapeYamlString(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
            {
                s = s.Substring(1, s.Length - 2);
                s = s.Replace("\\n", "\n").Replace("\\\"", "\"");
                s = Regex.Replace(s, @"\\u([0-9a-fA-F]{4})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
                s = Regex.Replace(s, @"\\x([0-9a-fA-F]{2})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
            }
            else if (s.Length >= 2 && s[0] == '\'' && s[s.Length - 1] == '\'')
            {
                s = s.Substring(1, s.Length - 2).Replace("''", "'");
            }
            return SanitizeForUiFonts(s);
        }

        public static string SanitizeForUiFonts(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            string s = input
                .Replace("\u2605", string.Empty) // ★
                .Replace("\u2713", string.Empty) // ✓
                .Replace("\u2699", string.Empty) // ⚙
                .Replace("\u25B2", string.Empty) // ▲
                .Replace("\u25BC", string.Empty) // ▼
                .Replace("\u2192", "->")         // →
                .Replace("\u00D7", "x")          // ×
                .Replace("\u2014", "-")          // —
                .Replace("\u2013", "-")          // –
                .Replace("\u00B7", "/")          // ·
                .Replace("'", string.Empty)
                .Replace("\"", string.Empty)
                .Replace("<color=red>", "<color=#C82436>");

            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsSurrogate(c)) continue; // удаляем любые эмодзи суррогатные пары
                if (c >= '\u2100' && c <= '\u2BFF') continue; // удаляем любые dingbats / символы-стрелки / звезды
                if (c >= '\uFE00' && c <= '\uFE0F') continue;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        private static List<StatModifier> ParseMods(string text)
        {
            var list = new List<StatModifier>();
            int idx = text.IndexOf("  mods:", StringComparison.Ordinal);
            if (idx < 0) return list;

            string sub = text.Substring(idx);
            MatchCollection matches = Regex.Matches(sub, @"-\s*type:\s*(\d+)\s+value:\s*(-?[\d\.eE\+\-]+)\s+isPercent:\s*(\d+)");
            foreach (Match m in matches)
            {
                int typeIdx = int.Parse(m.Groups[1].Value);
                float val = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                bool pct = int.Parse(m.Groups[3].Value) == 1;
                if (Enum.IsDefined(typeof(StatType), typeIdx))
                {
                    list.Add(new StatModifier { type = (StatType)typeIdx, value = val, isPercent = pct });
                }
            }
            return list;
        }
    }
}
