#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Game.Data;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Идемпотентная Editor-утилита создания и регистрации 12 новых карточек левел-апа:
    /// - 2 карты критического урона (critdmg_r, critdmg_l)
    /// - 10 механических карточек-модификаторов (mech_*)
    /// Не трогает 35 существующих карт, не создаёт дублей при повторном запуске.
    /// </summary>
    public static class MechanicalUpgradesSetupEditor
    {
        private const string UpgradesFolder = "Assets/ScriptableObjects/Upgrades";
        private const string IconsFolder = "Assets/Resources/Icons/Upgrades";
        private const string CatalogPath = "Assets/Resources/Configs/GameCatalogDatabase.asset";

        private sealed class CardSpec
        {
            public string UpgradeId;
            public Rarity Rarity;
            public int MaxStacks;
            public bool IsMechanical;
            public RunMechanicId MechanicId;
            public string IconKey;
            public string TitleLocKey;
            public string DescLocKey;
            public LocalizedText Title;
            public LocalizedText Description;
            public StatModifier[] Mods;
        }

        [MenuItem("Tools/TS2/Setup Mechanical & CritDamage Upgrades")]
        public static void SetupMechanicalAndCritDamageUpgrades()
        {
            EnsureFolder(UpgradesFolder);

            GameCatalogDatabase catalog = AssetDatabase.LoadAssetAtPath<GameCatalogDatabase>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[MechanicalUpgradesSetup] GameCatalogDatabase not found at '{CatalogPath}'.");
                return;
            }
            if (catalog.runUpgrades == null)
            {
                catalog.runUpgrades = new List<UpgradeCardData>();
            }

            CardSpec[] specs = BuildSpecs();
            int createdCount = 0;
            int updatedCount = 0;
            int missingIcons = 0;

            for (int i = 0; i < specs.Length; i++)
            {
                CardSpec spec = specs[i];
                string assetPath = $"{UpgradesFolder}/{spec.UpgradeId}.asset";
                UpgradeCardData asset = AssetDatabase.LoadAssetAtPath<UpgradeCardData>(assetPath);
                bool isNew = asset == null;
                if (isNew)
                {
                    asset = ScriptableObject.CreateInstance<UpgradeCardData>();
                    AssetDatabase.CreateAsset(asset, assetPath);
                    createdCount++;
                }
                else
                {
                    updatedCount++;
                }

                Sprite iconSprite = LoadUpgradeSprite(spec.IconKey);
                if (iconSprite == null)
                {
                    missingIcons++;
                    Debug.LogWarning($"[MechanicalUpgradesSetup] Icon '{spec.IconKey}' not found in '{IconsFolder}'. Runtime UpgradeIconProvider fallback will be used.");
                }

                asset.upgradeId = spec.UpgradeId;
                asset.rarity = spec.Rarity;
                asset.maxStacks = spec.MaxStacks;
                asset.isMechanicalCard = spec.IsMechanical;
                asset.mechanicId = spec.MechanicId;
                asset.iconKeyOverride = spec.IconKey;
                asset.titleLocKey = spec.TitleLocKey;
                asset.descLocKey = spec.DescLocKey;
                asset.title = spec.Title;
                asset.description = spec.Description;
                asset.icon = iconSprite;

                if (asset.mods == null) asset.mods = new List<StatModifier>();
                asset.mods.Clear();
                if (spec.Mods != null)
                {
                    for (int m = 0; m < spec.Mods.Length; m++)
                    {
                        asset.mods.Add(spec.Mods[m]);
                    }
                }

                EditorUtility.SetDirty(asset);
                UpsertCatalogUpgrade(catalog.runUpgrades, asset);
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[MechanicalUpgradesSetup] Done! Created={createdCount}, Updated={updatedCount}, MissingIcons={missingIcons}, Total runUpgrades in catalog={catalog.runUpgrades.Count}.");
        }

        private static void UpsertCatalogUpgrade(List<UpgradeCardData> list, UpgradeCardData asset)
        {
            int firstMatch = -1;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                UpgradeCardData cur = list[i];
                if (cur == null) continue;
                bool same = ReferenceEquals(cur, asset)
                            || string.Equals(cur.upgradeId, asset.upgradeId, StringComparison.OrdinalIgnoreCase);
                if (!same) continue;

                if (firstMatch < 0)
                {
                    firstMatch = i;
                    list[i] = asset;
                }
                else
                {
                    list.RemoveAt(i);
                }
            }

            if (firstMatch < 0)
            {
                list.Add(asset);
            }
        }

        private static Sprite LoadUpgradeSprite(string iconKey)
        {
            if (string.IsNullOrEmpty(iconKey)) return null;
            string pngPath = $"{IconsFolder}/{iconKey}.png";
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
            if (sp != null) return sp;

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(pngPath);
            if (subAssets != null)
            {
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is Sprite subSprite) return subSprite;
                }
            }

            return Resources.Load<Sprite>($"Icons/Upgrades/{iconKey}");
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

        private static CardSpec[] BuildSpecs()
        {
            return new[]
            {
                // 2 карты CritDamage
                new CardSpec
                {
                    UpgradeId = "critdmg_r",
                    Rarity = Rarity.Rare,
                    MaxStacks = 4,
                    IsMechanical = false,
                    MechanicId = RunMechanicId.None,
                    IconKey = "upgrade_crit_dmg",
                    TitleLocKey = "card_critdmg_r_title",
                    DescLocKey = "card_critdmg_r_desc",
                    Title = new LocalizedText("Бронебойный крит", "Armor-Piercing Crit", "Zırh Delen Kritik"),
                    Description = new LocalizedText("+25% к критическому урону", "+25% Critical Damage", "+%25 Kritik Hasar"),
                    Mods = new[] { new StatModifier { type = StatType.CritDamage, value = 0.25f, isPercent = false } }
                },
                new CardSpec
                {
                    UpgradeId = "critdmg_l",
                    Rarity = Rarity.Legendary,
                    MaxStacks = 2,
                    IsMechanical = false,
                    MechanicId = RunMechanicId.None,
                    IconKey = "upgrade_crit_dmg",
                    TitleLocKey = "card_critdmg_l_title",
                    DescLocKey = "card_critdmg_l_desc",
                    Title = new LocalizedText("Фатальный резонанс", "Fatal Resonance", "Ölümcül Rezonans"),
                    Description = new LocalizedText("+55% к критическому урону", "+55% Critical Damage", "+%55 Kritik Hasar"),
                    Mods = new[] { new StatModifier { type = StatType.CritDamage, value = 0.55f, isPercent = false } }
                },

                // 10 механических карточек
                new CardSpec
                {
                    UpgradeId = "mech_corpse_blast",
                    Rarity = Rarity.Epic,
                    MaxStacks = 2,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.CorpseBlast,
                    IconKey = "upgrade_blast",
                    TitleLocKey = "card_mech_corpse_blast_title",
                    DescLocKey = "card_mech_corpse_blast_desc",
                    Title = new LocalizedText("Детонация обломков", "Debris Detonation", "Enkaz Patlaması"),
                    Description = new LocalizedText(
                        "Смерть врага: взрыв 2.8м на 35% урона орудия",
                        "Enemy death triggers a 2.8m blast for 35% weapon damage",
                        "Ölen düşman 2.8m alanda %35 silah hasarıyla patlar")
                },
                new CardSpec
                {
                    UpgradeId = "mech_ricochet",
                    Rarity = Rarity.Rare,
                    MaxStacks = 2,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.Ricochet,
                    IconKey = "upgrade_pierce",
                    TitleLocKey = "card_mech_ricochet_title",
                    DescLocKey = "card_mech_ricochet_desc",
                    Title = new LocalizedText("Рикошет", "Ricochet", "Sekme"),
                    Description = new LocalizedText(
                        "Снаряд после пробития отскакивает в врага в 8м (65% урона, +1 отскок)",
                        "After pierce ends, shot bounces to a foe within 8m (65% dmg, +1 bounce)",
                        "Delme bitince mermi 8m içindeki düşmana seker (%65 hasar, +1 sekme)")
                },
                new CardSpec
                {
                    UpgradeId = "mech_emp_nova",
                    Rarity = Rarity.Epic,
                    MaxStacks = 2,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.EmpNova,
                    IconKey = "upgrade_armor",
                    TitleLocKey = "card_mech_emp_nova_title",
                    DescLocKey = "card_mech_emp_nova_desc",
                    Title = new LocalizedText("ЭМИ-реактивная броня", "EMP Reactive Armor", "EMP Reaktif Zırh"),
                    Description = new LocalizedText(
                        "При уроне по HP (КД 5с): волна 7м (120% урона, -40% скорости) и снос пуль в 4.5м",
                        "On HP damage (5s CD): 7m EMP wave (120% dmg, 40% slow) clearing bullets in 4.5m",
                        "HP hasarında (5sn BS): 7m EMP dalgası (%120 hasar, %40 yavaşlatma) ve 4.5m mermi silme")
                },
                new CardSpec
                {
                    UpgradeId = "mech_orbital_blades",
                    Rarity = Rarity.Legendary,
                    MaxStacks = 3,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.OrbitalBlades,
                    IconKey = "upgrade_turn",
                    TitleLocKey = "card_mech_orbital_blades_title",
                    DescLocKey = "card_mech_orbital_blades_desc",
                    Title = new LocalizedText("Орбитальные клинки", "Orbital Blades", "Yörünge Bıçakları"),
                    Description = new LocalizedText(
                        "1 энерголезвие вращается на орбите 3.4м и бьёт врагов на 75% урона",
                        "1 energy blade orbits at 3.4m, slashing foes for 75% weapon damage",
                        "1 enerji bıçağı 3.4m yörüngede dönüp düşmanlara %75 hasar verir")
                },
                new CardSpec
                {
                    UpgradeId = "mech_crit_spark",
                    Rarity = Rarity.Epic,
                    MaxStacks = 2,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.CritSpark,
                    IconKey = "upgrade_crit",
                    TitleLocKey = "card_mech_crit_spark_title",
                    DescLocKey = "card_mech_crit_spark_desc",
                    Title = new LocalizedText("Грозовая дуга", "Storm Arc", "Fırtına Arkı"),
                    Description = new LocalizedText(
                        "Крит выпускает цепную искру в 2 врагов в 6.5м на 45% урона (КД 0.2с)",
                        "Crits unleash a chain spark to 2 foes within 6.5m for 45% dmg (0.2s CD)",
                        "Kritik vuruş 6.5m içindeki 2 düşmana %45 hasarlı zincir kıvılcım atar (0.2sn BS)")
                },
                new CardSpec
                {
                    UpgradeId = "mech_execute",
                    Rarity = Rarity.Rare,
                    MaxStacks = 2,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.Execute,
                    IconKey = "upgrade_dmg",
                    TitleLocKey = "card_mech_execute_title",
                    DescLocKey = "card_mech_execute_desc",
                    Title = new LocalizedText("Казнь", "Execution", "İnfaz"),
                    Description = new LocalizedText(
                        "Добивает обычных врагов ниже 15% HP; по боссам +20% урона ниже 30% HP",
                        "Instantly finishes normal foes below 15% HP; +20% dmg to bosses below 30% HP",
                        "%15 HP altındaki normal düşmanları anında yok eder; %30 HP altı bosslara +%20 hasar")
                },
                new CardSpec
                {
                    UpgradeId = "mech_cryo_wake",
                    Rarity = Rarity.Rare,
                    MaxStacks = 2,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.CryoWake,
                    IconKey = "upgrade_speed",
                    TitleLocKey = "card_mech_cryo_wake_title",
                    DescLocKey = "card_mech_cryo_wake_desc",
                    Title = new LocalizedText("Крио-шлейф", "Cryo Wake", "Kriyo İzi"),
                    Description = new LocalizedText(
                        "В движении оставляет крио-зоны 2.2м на 2.5с: -30% скорости и 20% урона/с",
                        "Moving leaves 2.2m cryo zones for 2.5s: 30% slow and 20% weapon DPS",
                        "Hareket ederken 2.5sn süren 2.2m kriyo alanları bırakır: %30 yavaşlatma ve %20 DPS")
                },
                new CardSpec
                {
                    UpgradeId = "mech_kill_adrenaline",
                    Rarity = Rarity.Rare,
                    MaxStacks = 2,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.KillAdrenaline,
                    IconKey = "upgrade_rate",
                    TitleLocKey = "card_mech_kill_adrenaline_title",
                    DescLocKey = "card_mech_kill_adrenaline_desc",
                    Title = new LocalizedText("Боевой разгон", "Combat Overdrive", "Savaş İvmesi"),
                    Description = new LocalizedText(
                        "Убийство даёт +4% скорострельности на 3.5с (до 10 стаков, до +40%)",
                        "Each kill grants +4% Fire Rate for 3.5s (up to 10 stacks, max +40%)",
                        "Her imha 3.5sn boyunca +%4 Atış Hızı verir (en fazla 10 kat, +%40)")
                },
                new CardSpec
                {
                    UpgradeId = "mech_crit_heal",
                    Rarity = Rarity.Epic,
                    MaxStacks = 2,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.CritHeal,
                    IconKey = "upgrade_regen",
                    TitleLocKey = "card_mech_crit_heal_title",
                    DescLocKey = "card_mech_crit_heal_desc",
                    Title = new LocalizedText("Крит-наниты", "Crit Nanites", "Kritik Nanitler"),
                    Description = new LocalizedText(
                        "Критическое попадание восстанавливает 1.5 HP танку (КД 0.6с)",
                        "Critical hits repair 1.5 HP to your tank (0.6s CD)",
                        "Kritik vuruşlar tanka 1.5 HP onarım sağlar (0.6sn BS)")
                },
                new CardSpec
                {
                    UpgradeId = "mech_xp_surge",
                    Rarity = Rarity.Epic,
                    MaxStacks = 2,
                    IsMechanical = true,
                    MechanicId = RunMechanicId.XpSurge,
                    IconKey = "upgrade_magnet",
                    TitleLocKey = "card_mech_xp_surge_title",
                    DescLocKey = "card_mech_xp_surge_desc",
                    Title = new LocalizedText("Магнитный разряд", "Magnetic Surge", "Manyetik Boşalım"),
                    Description = new LocalizedText(
                        "Каждый 12-й кристалл опыта бьёт импульсом 6м вокруг танка на 110% урона",
                        "Every 12th XP crystal picked up triggers a 6m pulse for 110% weapon damage",
                        "Her 12. XP kristali tank çevresinde 6m alana %110 silah hasarı vurur")
                }
            };
        }
    }
}
#endif
