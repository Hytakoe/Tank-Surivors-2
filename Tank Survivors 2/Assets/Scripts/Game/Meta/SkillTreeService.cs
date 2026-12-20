using System;
using System.Collections.Generic;
using Game.Core;
using Game.Data;
using Game.Platform;
using UnityEngine;
using YG;

namespace Game.Meta
{
    /// <summary>
    /// Статическая мета-информация об одном узле (архетипе детали) в Дереве технологий.
    /// </summary>
    public sealed class SkillTreeNodeInfo
    {
        public string ArchetypeId;
        public PartSlotType SlotType;
        public PartBranch Branch;
        public bool IsBaseBranch;
        /// <summary>Порядок внутри новой ветки (0 = первый узел, 1 = второй, 2 = третий; для базовых = -1).</summary>
        public int OrderInBranch;
        public string ParentArchetypeId;
        public int UnlockCostScrap;
        public TankPartData RepresentativePart;
        public MythicAbilityId MythicAbility;
        public readonly TankPartData[] VariantsByRarity = new TankPartData[6];
        public bool HasAllSixRarityAssets;

        public TankPartData GetExactVariant(Rarity rarity)
        {
            int idx = (int)rarity;
            if (idx < 0 || idx >= VariantsByRarity.Length) return null;
            return VariantsByRarity[idx];
        }

        public TankPartData GetVariantAtOrBelow(Rarity maxRarity)
        {
            int start = Mathf.Clamp((int)maxRarity, 0, VariantsByRarity.Length - 1);
            for (int r = start; r >= 0; r--)
            {
                if (VariantsByRarity[r] != null) return VariantsByRarity[r];
            }
            return null;
        }
    }

    /// <summary>
    /// Мета-сервис «Дерево навыков / Технологий»:
    /// - Группирует все детали из GameCatalogDatabase по 3 категориям и их PartBranch.
    /// - Базовые ветки (Tracked, StandardTurret, Kinetic) открыты по умолчанию на новых и старых сейвах.
    /// - Новые ветки открываются цепочкой (Узел 1 -> Узел 2 -> Узел 3) за Лом (Scrap).
    /// - Любой открытый узел поддерживает прокачку шанса высокой редкости (0..5) за Осколки (droneShards).
    /// - Zero-Allocation проверки и выборка пула в рантайме (кэшированные словари и списки).
    /// </summary>
    public sealed class SkillTreeService : IDisposable
    {
        public const int MaxRarityBoostLevel = 5;
        public const float RarityBoostPerLevel = 0.20f;

        /// <summary>Стоимость уровней 1..5 прокачки шанса редкости в Осколках.</summary>
        public static readonly int[] RarityBoostShardCosts = { 3, 5, 8, 12, 18 };

        /// <summary>Эталонные множители статов по редкостям (синхронизировано с каталогом).</summary>
        public static readonly float[] RarityStatScales = { 1.0f, 1.4f, 1.9f, 2.5f, 3.2f, 4.1f };

        private readonly struct BranchChainEntry
        {
            public readonly string ArchetypeId;
            public readonly string ParentArchetypeId;
            public readonly PartBranch Branch;
            public readonly int OrderInBranch;
            public readonly int UnlockCostScrap;

            public BranchChainEntry(
                string archetypeId,
                string parentArchetypeId,
                PartBranch branch,
                int orderInBranch,
                int unlockCostScrap)
            {
                ArchetypeId = archetypeId;
                ParentArchetypeId = parentArchetypeId;
                Branch = branch;
                OrderInBranch = orderInBranch;
                UnlockCostScrap = unlockCostScrap;
            }
        }

        // Цепочки разблокировки новых веток и прогрессивная экономика Лома
        // (сверена с MetaUpgradeData 40..1838, DailyRewards 150..500, Challenges 250..1000).
        private static readonly BranchChainEntry[] ChainConfig =
        {
            // Корпуса — Шагоходы (Walker)
            new BranchChainEntry("hull_walker_strider", "", PartBranch.Walker, 0, 350),
            new BranchChainEntry("hull_walker_arachnid", "hull_walker_strider", PartBranch.Walker, 1, 750),
            new BranchChainEntry("hull_walker_colossus", "hull_walker_arachnid", PartBranch.Walker, 2, 1400),

            // Корпуса — Ховеры (Hover)
            new BranchChainEntry("hull_hover_dart", "", PartBranch.Hover, 0, 350),
            new BranchChainEntry("hull_hover_manta", "hull_hover_dart", PartBranch.Hover, 1, 750),
            new BranchChainEntry("hull_hover_aegis", "hull_hover_manta", PartBranch.Hover, 2, 1400),

            // Башни — Тактические (TacticalTurret)
            new BranchChainEntry("turret_twinsync", "", PartBranch.TacticalTurret, 0, 300),
            new BranchChainEntry("turret_pulsecore", "turret_twinsync", PartBranch.TacticalTurret, 1, 650),
            new BranchChainEntry("turret_orbital", "turret_pulsecore", PartBranch.TacticalTurret, 2, 1250),

            // Оружие — Плазма (Plasma)
            new BranchChainEntry("barrel_plasma_pulse", "", PartBranch.Plasma, 0, 250),
            new BranchChainEntry("barrel_plasma_mortar", "barrel_plasma_pulse", PartBranch.Plasma, 1, 550),
            new BranchChainEntry("barrel_plasma_arc", "barrel_plasma_mortar", PartBranch.Plasma, 2, 1100),

            // Оружие — Ракеты (Rocket)
            new BranchChainEntry("barrel_rocket_swarm", "", PartBranch.Rocket, 0, 250),
            new BranchChainEntry("barrel_rocket_hunter", "barrel_rocket_swarm", PartBranch.Rocket, 1, 550),
            new BranchChainEntry("barrel_rocket_salvo", "barrel_rocket_hunter", PartBranch.Rocket, 2, 1100),

            // Оружие — Лазеры (Laser)
            new BranchChainEntry("barrel_laser_beam", "", PartBranch.Laser, 0, 250),
            new BranchChainEntry("barrel_laser_burst", "barrel_laser_beam", PartBranch.Laser, 1, 550),
            new BranchChainEntry("barrel_laser_prism", "barrel_laser_burst", PartBranch.Laser, 2, 1100)
        };

        private static readonly string[] RaritySuffixes =
        {
            "_Common", "_Uncommon", "_Rare", "_Epic", "_Legendary", "_Mythic"
        };

        private static readonly Dictionary<string, BranchChainEntry> ChainMap = BuildChainMap();

        private readonly GameCatalogDatabase _catalog;
        private readonly IPlatformService _platform;

        private readonly Dictionary<string, SkillTreeNodeInfo> _nodesByArchetype =
            new Dictionary<string, SkillTreeNodeInfo>(40, StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, string> _partIdToArchetype =
            new Dictionary<string, string>(220, StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, SkillTreeNodeProgress> _progressByArchetype =
            new Dictionary<string, SkillTreeNodeProgress>(40, StringComparer.OrdinalIgnoreCase);

        private readonly List<SkillTreeNodeInfo> _allNodes = new List<SkillTreeNodeInfo>(40);
        private readonly List<SkillTreeNodeInfo> _hullNodes = new List<SkillTreeNodeInfo>(16);
        private readonly List<SkillTreeNodeInfo> _turretNodes = new List<SkillTreeNodeInfo>(12);
        private readonly List<SkillTreeNodeInfo> _weaponNodes = new List<SkillTreeNodeInfo>(20);

        private bool _disposed;

        public GameCatalogDatabase Catalog => _catalog;
        public IReadOnlyList<SkillTreeNodeInfo> AllNodes => _allNodes;

        public SkillTreeService(GameCatalogDatabase catalog, IPlatformService platform)
        {
            _catalog = catalog;
            _platform = platform;
            BuildCatalogIndex();
            SyncFromSaves(saveIfChanged: false);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
        }

        private static Dictionary<string, BranchChainEntry> BuildChainMap()
        {
            var map = new Dictionary<string, BranchChainEntry>(ChainConfig.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < ChainConfig.Length; i++)
            {
                map[ChainConfig[i].ArchetypeId] = ChainConfig[i];
            }
            return map;
        }

        public static bool IsBaseBranch(PartBranch branch)
        {
            return branch == PartBranch.Tracked
                || branch == PartBranch.StandardTurret
                || branch == PartBranch.Kinetic;
        }

        public static Color GetBranchColor(PartBranch branch)
        {
            return branch switch
            {
                PartBranch.Tracked => new Color(0.42f, 0.62f, 0.84f, 1f),
                PartBranch.Walker => new Color(0.16f, 0.78f, 0.52f, 1f),
                PartBranch.Hover => new Color(0.10f, 0.74f, 0.96f, 1f),
                PartBranch.StandardTurret => new Color(0.46f, 0.64f, 0.86f, 1f),
                PartBranch.TacticalTurret => new Color(0.62f, 0.44f, 1.00f, 1f),
                PartBranch.Kinetic => new Color(0.64f, 0.72f, 0.82f, 1f),
                PartBranch.Plasma => new Color(0.14f, 0.88f, 0.76f, 1f),
                PartBranch.Rocket => new Color(0.98f, 0.58f, 0.14f, 1f),
                PartBranch.Laser => new Color(0.96f, 0.34f, 0.66f, 1f),
                _ => new Color(0.55f, 0.66f, 0.78f, 1f)
            };
        }

        public static string GetBranchLocalizationKey(PartBranch branch) => "branch_" + branch;

        public IReadOnlyList<SkillTreeNodeInfo> GetNodesForSlot(PartSlotType slot)
        {
            return slot switch
            {
                PartSlotType.Hull => _hullNodes,
                PartSlotType.Turret => _turretNodes,
                _ => _weaponNodes
            };
        }

        public SkillTreeNodeInfo GetNodeInfo(string partIdOrArchetypeId)
        {
            string key = ResolveArchetypeId(partIdOrArchetypeId);
            if (string.IsNullOrEmpty(key)) return null;
            _nodesByArchetype.TryGetValue(key, out SkillTreeNodeInfo info);
            return info;
        }

        /// <summary>
        /// Синхронизирует кэш прогресса с YG2.saves (безопасно для старых и новых сейвов).
        /// </summary>
        public void SyncFromSaves(bool saveIfChanged = false)
        {
            _progressByArchetype.Clear();
            SavesYG saves = YG2.saves;
            if (saves == null) return;

            if (saves.skillTreeNodes == null)
            {
                saves.skillTreeNodes = new List<SkillTreeNodeProgress>(16);
            }

            bool changed = false;
            for (int i = 0; i < saves.skillTreeNodes.Count; i++)
            {
                SkillTreeNodeProgress entry = saves.skillTreeNodes[i];
                if (entry == null || string.IsNullOrEmpty(entry.partId)) continue;

                string canonical = ResolveArchetypeId(entry.partId);
                if (string.IsNullOrEmpty(canonical)) continue;

                int clampedBoost = Mathf.Clamp(entry.rarityBoostLevel, 0, MaxRarityBoostLevel);
                if (clampedBoost != entry.rarityBoostLevel)
                {
                    entry.rarityBoostLevel = clampedBoost;
                    changed = true;
                }

                if (_nodesByArchetype.TryGetValue(canonical, out SkillTreeNodeInfo info) && info.IsBaseBranch && !entry.unlocked)
                {
                    entry.unlocked = true;
                    changed = true;
                }

                if (_progressByArchetype.TryGetValue(canonical, out SkillTreeNodeProgress existing))
                {
                    if (entry.unlocked && !existing.unlocked)
                    {
                        existing.unlocked = true;
                        changed = true;
                    }
                    if (entry.rarityBoostLevel > existing.rarityBoostLevel)
                    {
                        existing.rarityBoostLevel = entry.rarityBoostLevel;
                        changed = true;
                    }
                }
                else
                {
                    if (!string.Equals(entry.partId, canonical, StringComparison.Ordinal))
                    {
                        entry.partId = canonical;
                        changed = true;
                    }
                    _progressByArchetype[canonical] = entry;
                }
            }

            if (changed && saveIfChanged)
            {
                _platform?.SaveProgress(true);
            }
        }

        // ------------------------------------------------------------------
        // Основное публичное API (Zero-Allocation в рантайме)
        // ------------------------------------------------------------------

        public bool IsPartUnlocked(string partId)
        {
            string key = ResolveArchetypeId(partId);
            if (string.IsNullOrEmpty(key)) return false;

            if (!_nodesByArchetype.TryGetValue(key, out SkillTreeNodeInfo info))
            {
                return false;
            }

            if (info.IsBaseBranch) return true;

            if (_progressByArchetype.TryGetValue(key, out SkillTreeNodeProgress prog))
            {
                return prog.unlocked;
            }
            return false;
        }

        public string GetParentPartId(string partId)
        {
            string key = ResolveArchetypeId(partId);
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (_nodesByArchetype.TryGetValue(key, out SkillTreeNodeInfo info))
            {
                return info.ParentArchetypeId ?? string.Empty;
            }
            return string.Empty;
        }

        public int GetUnlockCostScrap(string partId)
        {
            string key = ResolveArchetypeId(partId);
            if (string.IsNullOrEmpty(key)) return 0;
            if (_nodesByArchetype.TryGetValue(key, out SkillTreeNodeInfo info))
            {
                return info.IsBaseBranch ? 0 : Mathf.Max(0, info.UnlockCostScrap);
            }
            return 0;
        }

        public bool CanUnlockPart(string partId)
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return false;

            string key = ResolveArchetypeId(partId);
            if (string.IsNullOrEmpty(key)) return false;
            if (!_nodesByArchetype.TryGetValue(key, out SkillTreeNodeInfo info)) return false;
            if (info.IsBaseBranch) return false;
            if (IsPartUnlocked(key)) return false;

            if (!string.IsNullOrEmpty(info.ParentArchetypeId) && !IsPartUnlocked(info.ParentArchetypeId))
            {
                return false;
            }

            return saves.scrapBalance >= Mathf.Max(0, info.UnlockCostScrap);
        }

        public bool UnlockPart(string partId)
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return false;

            string key = ResolveArchetypeId(partId);
            if (string.IsNullOrEmpty(key)) return false;
            if (!_nodesByArchetype.TryGetValue(key, out SkillTreeNodeInfo info)) return false;
            if (info.IsBaseBranch || IsPartUnlocked(key)) return false;

            if (!string.IsNullOrEmpty(info.ParentArchetypeId) && !IsPartUnlocked(info.ParentArchetypeId))
            {
                return false;
            }

            int cost = Mathf.Max(0, info.UnlockCostScrap);
            if (saves.scrapBalance < cost) return false;

            saves.scrapBalance -= cost;
            SkillTreeNodeProgress entry = GetOrCreateProgressEntry(key);
            entry.unlocked = true;

            _platform?.SaveProgress(true);
            EventBus.Publish(new ScrapChangedEvent { TotalScrap = saves.scrapBalance });
            EventBus.Publish(new SkillTreeNodeUnlockedEvent { PartId = key });
            EventBus.Publish(new SkillTreeStateChangedEvent());
            return true;
        }

        public int GetRarityBoostLevel(string partId)
        {
            string key = ResolveArchetypeId(partId);
            if (string.IsNullOrEmpty(key)) return 0;
            if (_progressByArchetype.TryGetValue(key, out SkillTreeNodeProgress entry))
            {
                return Mathf.Clamp(entry.rarityBoostLevel, 0, MaxRarityBoostLevel);
            }
            return 0;
        }

        public int GetRarityUpgradeCostShards(string partId)
        {
            int currentLvl = GetRarityBoostLevel(partId);
            if (currentLvl >= MaxRarityBoostLevel) return 0;
            if (currentLvl < 0) currentLvl = 0;
            return RarityBoostShardCosts[currentLvl];
        }

        public bool CanUpgradeRarityBoost(string partId)
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return false;

            string key = ResolveArchetypeId(partId);
            if (string.IsNullOrEmpty(key)) return false;
            if (!IsPartUnlocked(key)) return false;

            int currentLvl = GetRarityBoostLevel(key);
            if (currentLvl >= MaxRarityBoostLevel) return false;

            int cost = RarityBoostShardCosts[currentLvl];
            return saves.droneShards >= cost;
        }

        public bool UpgradeRarityBoost(string partId)
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return false;

            string key = ResolveArchetypeId(partId);
            if (string.IsNullOrEmpty(key)) return false;
            if (!IsPartUnlocked(key)) return false;

            int currentLvl = GetRarityBoostLevel(key);
            if (currentLvl >= MaxRarityBoostLevel) return false;

            int cost = RarityBoostShardCosts[currentLvl];
            if (saves.droneShards < cost) return false;

            saves.droneShards -= cost;
            SkillTreeNodeProgress entry = GetOrCreateProgressEntry(key);
            if (_nodesByArchetype.TryGetValue(key, out SkillTreeNodeInfo info) && info.IsBaseBranch)
            {
                entry.unlocked = true;
            }
            entry.rarityBoostLevel = Mathf.Clamp(currentLvl + 1, 0, MaxRarityBoostLevel);

            _platform?.SaveProgress(true);
            EventBus.Publish(new DroneShardsChangedEvent { TotalShards = saves.droneShards });
            EventBus.Publish(new SkillTreeRarityBoostChangedEvent { PartId = key, Level = entry.rarityBoostLevel });
            EventBus.Publish(new SkillTreeStateChangedEvent());
            return true;
        }

        /// <summary>
        /// Мультипликатор весов высоких редкостей (Rare, Epic, Legendary, Mythic) для конкретной детали:
        /// 1.0 (ур. 0) -> 1.2 (ур. 1) -> 1.4 (ур. 2) -> 1.6 (ур. 3) -> 1.8 (ур. 4) -> 2.0 (ур. 5).
        /// </summary>
        public float GetHighRarityWeightMultiplier(string partId)
        {
            int lvl = GetRarityBoostLevel(partId);
            return 1f + lvl * RarityBoostPerLevel;
        }

        public bool HasAnyUnlockableNode()
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return false;

            long scrap = saves.scrapBalance;
            for (int i = 0; i < _allNodes.Count; i++)
            {
                SkillTreeNodeInfo node = _allNodes[i];
                if (node == null || node.IsBaseBranch) continue;
                if (IsPartUnlocked(node.ArchetypeId)) continue;
                if (!string.IsNullOrEmpty(node.ParentArchetypeId) && !IsPartUnlocked(node.ParentArchetypeId)) continue;
                if (scrap >= node.UnlockCostScrap) return true;
            }
            return false;
        }

        /// <summary>
        /// Заполняет переданный список открытыми архетипами указанного слота без аллокаций.
        /// Если список вдруг оказался пуст — безопасный fallback на базовую ветку этого слота.
        /// </summary>
        public void FillUnlockedArchetypesNonAlloc(PartSlotType slot, List<string> target)
        {
            if (target == null) return;
            target.Clear();

            List<SkillTreeNodeInfo> source = slot switch
            {
                PartSlotType.Hull => _hullNodes,
                PartSlotType.Turret => _turretNodes,
                _ => _weaponNodes
            };

            for (int i = 0; i < source.Count; i++)
            {
                SkillTreeNodeInfo node = source[i];
                if (node != null && IsPartUnlocked(node.ArchetypeId))
                {
                    target.Add(node.ArchetypeId);
                }
            }

            if (target.Count == 0)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    SkillTreeNodeInfo node = source[i];
                    if (node != null && node.IsBaseBranch)
                    {
                        target.Add(node.ArchetypeId);
                    }
                }
            }
        }

        public TankPartData GetExactPartForRarity(string partIdOrArchetypeId, Rarity rarity)
        {
            SkillTreeNodeInfo info = GetNodeInfo(partIdOrArchetypeId);
            return info != null ? info.GetExactVariant(rarity) : null;
        }

        public TankPartData GetBestAvailablePartAtOrBelow(string partIdOrArchetypeId, Rarity maxAllowedRarity)
        {
            SkillTreeNodeInfo info = GetNodeInfo(partIdOrArchetypeId);
            return info != null ? info.GetVariantAtOrBelow(maxAllowedRarity) : null;
        }

        /// <summary>
        /// Возвращает ассет для отображения статов выбранной редкости в инспекторе:
        /// если ассет этой редкости существует — используется он напрямую (scaleRatio = 1);
        /// иначе берётся эталонный ассет узла и коэффициент пересчёта по RarityStatScales.
        /// </summary>
        public TankPartData GetPreviewPartAndScale(string partIdOrArchetypeId, Rarity rarity, out float scaleRatio, out bool isExactAsset)
        {
            scaleRatio = 1f;
            isExactAsset = false;
            SkillTreeNodeInfo info = GetNodeInfo(partIdOrArchetypeId);
            if (info == null) return null;

            TankPartData exact = info.GetExactVariant(rarity);
            if (exact != null)
            {
                isExactAsset = true;
                return exact;
            }

            TankPartData rep = info.RepresentativePart;
            if (rep == null) return null;

            int srcIdx = Mathf.Clamp((int)rep.rarity, 0, RarityStatScales.Length - 1);
            int dstIdx = Mathf.Clamp((int)rarity, 0, RarityStatScales.Length - 1);
            float srcScale = RarityStatScales[srcIdx];
            float dstScale = RarityStatScales[dstIdx];
            scaleRatio = srcScale > 0.001f ? (dstScale / srcScale) : 1f;
            return rep;
        }

        public string ResolveArchetypeId(string partIdOrArchetypeId)
        {
            if (string.IsNullOrEmpty(partIdOrArchetypeId)) return string.Empty;

            if (_nodesByArchetype.ContainsKey(partIdOrArchetypeId))
            {
                return _nodesByArchetype[partIdOrArchetypeId].ArchetypeId;
            }

            if (_partIdToArchetype.TryGetValue(partIdOrArchetypeId, out string mapped))
            {
                return mapped;
            }

            string normalized = StripRaritySuffix(partIdOrArchetypeId);
            if (_nodesByArchetype.TryGetValue(normalized, out SkillTreeNodeInfo info))
            {
                return info.ArchetypeId;
            }

            return normalized.ToLowerInvariant();
        }

        // ------------------------------------------------------------------
        // Индексация GameCatalogDatabase
        // ------------------------------------------------------------------

        private void BuildCatalogIndex()
        {
            _nodesByArchetype.Clear();
            _partIdToArchetype.Clear();
            _allNodes.Clear();
            _hullNodes.Clear();
            _turretNodes.Clear();
            _weaponNodes.Clear();

            if (_catalog == null) return;

            RegisterPartsList(_catalog.hulls, PartSlotType.Hull, _hullNodes);
            RegisterPartsList(_catalog.turrets, PartSlotType.Turret, _turretNodes);
            RegisterPartsList(_catalog.weapons, PartSlotType.Weapon, _weaponNodes);

            FinalizeNodes(_hullNodes);
            FinalizeNodes(_turretNodes);
            FinalizeNodes(_weaponNodes);

            SortSlotNodes(_hullNodes);
            SortSlotNodes(_turretNodes);
            SortSlotNodes(_weaponNodes);
        }

        private void RegisterPartsList<T>(List<T> parts, PartSlotType slot, List<SkillTreeNodeInfo> slotNodes) where T : TankPartData
        {
            if (parts == null) return;
            for (int i = 0; i < parts.Count; i++)
            {
                TankPartData part = parts[i];
                if (part == null) continue;

                string archetype = !string.IsNullOrEmpty(part.archetypeId)
                    ? part.archetypeId.Trim().ToLowerInvariant()
                    : StripRaritySuffix(part.partId).ToLowerInvariant();

                if (string.IsNullOrEmpty(archetype)) continue;

                if (!_nodesByArchetype.TryGetValue(archetype, out SkillTreeNodeInfo node))
                {
                    bool hasChain = ChainMap.TryGetValue(archetype, out BranchChainEntry chain);
                    PartBranch branch = hasChain ? chain.Branch : part.branch;
                    bool isBase = IsBaseBranch(branch);

                    node = new SkillTreeNodeInfo
                    {
                        ArchetypeId = archetype,
                        SlotType = slot,
                        Branch = branch,
                        IsBaseBranch = isBase,
                        OrderInBranch = hasChain ? chain.OrderInBranch : -1,
                        ParentArchetypeId = hasChain ? chain.ParentArchetypeId : string.Empty,
                        UnlockCostScrap = hasChain ? chain.UnlockCostScrap : 0,
                        RepresentativePart = part,
                        MythicAbility = part.mythicAbility
                    };

                    _nodesByArchetype[archetype] = node;
                    _allNodes.Add(node);
                    slotNodes.Add(node);
                }

                int rIdx = (int)part.rarity;
                if (rIdx >= 0 && rIdx < node.VariantsByRarity.Length)
                {
                    node.VariantsByRarity[rIdx] = part;
                }

                if (part.mythicAbility != MythicAbilityId.None)
                {
                    node.MythicAbility = part.mythicAbility;
                    node.RepresentativePart = part;
                }
                else if (node.RepresentativePart == null)
                {
                    node.RepresentativePart = part;
                }

                if (!string.IsNullOrEmpty(part.partId))
                {
                    _partIdToArchetype[part.partId] = archetype;
                }
            }
        }

        private static void FinalizeNodes(List<SkillTreeNodeInfo> nodes)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                SkillTreeNodeInfo node = nodes[i];
                bool allSix = true;
                for (int r = 0; r < node.VariantsByRarity.Length; r++)
                {
                    if (node.VariantsByRarity[r] == null)
                    {
                        allSix = false;
                        break;
                    }
                }
                node.HasAllSixRarityAssets = allSix;

                if (node.RepresentativePart == null)
                {
                    for (int r = node.VariantsByRarity.Length - 1; r >= 0; r--)
                    {
                        if (node.VariantsByRarity[r] != null)
                        {
                            node.RepresentativePart = node.VariantsByRarity[r];
                            break;
                        }
                    }
                }
            }
        }

        private static void SortSlotNodes(List<SkillTreeNodeInfo> nodes)
        {
            nodes.Sort((a, b) =>
            {
                int cmp = ((int)a.Branch).CompareTo((int)b.Branch);
                if (cmp != 0) return cmp;
                cmp = a.OrderInBranch.CompareTo(b.OrderInBranch);
                if (cmp != 0) return cmp;
                return string.Compare(a.ArchetypeId, b.ArchetypeId, StringComparison.OrdinalIgnoreCase);
            });
        }

        private static string StripRaritySuffix(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            for (int i = 0; i < RaritySuffixes.Length; i++)
            {
                if (raw.EndsWith(RaritySuffixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return raw.Substring(0, raw.Length - RaritySuffixes[i].Length);
                }
            }
            return raw;
        }

        private SkillTreeNodeProgress GetOrCreateProgressEntry(string canonicalArchetypeId)
        {
            SavesYG saves = YG2.saves;
            if (saves.skillTreeNodes == null)
            {
                saves.skillTreeNodes = new List<SkillTreeNodeProgress>(16);
            }

            if (_progressByArchetype.TryGetValue(canonicalArchetypeId, out SkillTreeNodeProgress cached))
            {
                return cached;
            }

            for (int i = 0; i < saves.skillTreeNodes.Count; i++)
            {
                SkillTreeNodeProgress e = saves.skillTreeNodes[i];
                if (e != null && string.Equals(e.partId, canonicalArchetypeId, StringComparison.OrdinalIgnoreCase))
                {
                    e.partId = canonicalArchetypeId;
                    _progressByArchetype[canonicalArchetypeId] = e;
                    return e;
                }
            }

            var created = new SkillTreeNodeProgress
            {
                partId = canonicalArchetypeId,
                unlocked = false,
                rarityBoostLevel = 0
            };
            saves.skillTreeNodes.Add(created);
            _progressByArchetype[canonicalArchetypeId] = created;
            return created;
        }

#if UNITY_EDITOR
        public void DebugUnlockAllNodes()
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return;
            for (int i = 0; i < _allNodes.Count; i++)
            {
                SkillTreeNodeInfo node = _allNodes[i];
                if (node == null || node.IsBaseBranch) continue;
                SkillTreeNodeProgress entry = GetOrCreateProgressEntry(node.ArchetypeId);
                entry.unlocked = true;
            }
            _platform?.SaveProgress(true);
            EventBus.Publish(new SkillTreeStateChangedEvent());
        }

        public void DebugResetAllNodes()
        {
            SavesYG saves = YG2.saves;
            if (saves == null) return;
            saves.skillTreeNodes?.Clear();
            saves.hasSeenSkillTreeTutorial = false;
            _progressByArchetype.Clear();
            _platform?.SaveProgress(true);
            EventBus.Publish(new SkillTreeStateChangedEvent());
        }
#endif
    }
}
