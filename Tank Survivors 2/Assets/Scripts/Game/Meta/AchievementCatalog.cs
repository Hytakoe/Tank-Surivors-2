using System;
using UnityEngine;

namespace Game.Meta
{
    public enum AchievementCategory
    {
        Cumulative = 0,
        Milestone = 1,
        Secret = 2
    }

    public enum AchievementMetricType
    {
        None = 0,
        EnemiesKilled = 1,
        BossesKilled = 2,
        DecorDestroyed = 3,
        ScrapCollected = 4,
        EndlessSeconds = 5,
        MissionVictories = 6,
        Mission1Completed = 7,
        AllStoryMissionsCompleted = 8,
        MythicPartFound = 9,
        FullMythicLoadout = 10,
        ChallengeOneCompleted = 11,
        ChallengeAllCompleted = 12,
        SkinsUnlockedCount = 13,
        DailyRewardsClaimed = 14,
        SecretCode = 15
    }

    public enum TitleAccentTier
    {
        Standard = 0,
        Rare = 1,
        Secret = 2,
        Master = 3
    }

    public readonly struct TitleDefinition
    {
        public readonly string Id;
        public readonly string NameKey;
        public readonly TitleAccentTier AccentTier;
        public readonly Color AccentColor;

        public TitleDefinition(string id, string nameKey, TitleAccentTier accentTier, Color accentColor)
        {
            Id = id;
            NameKey = nameKey;
            AccentTier = accentTier;
            AccentColor = accentColor;
        }
    }

    public readonly struct AchievementTierReward
    {
        public readonly int Target;
        public readonly int Scrap;
        public readonly int DroneShards;
        public readonly string TitleId;

        public AchievementTierReward(int target, int scrap, int droneShards, string titleId)
        {
            Target = target;
            Scrap = scrap;
            DroneShards = droneShards;
            TitleId = titleId;
        }
    }

    public readonly struct AchievementDefinition
    {
        public readonly string Id;
        public readonly AchievementCategory Category;
        public readonly AchievementMetricType MetricType;
        public readonly string TitleKey;
        public readonly string DescKey;
        public readonly string SecretCode;
        public readonly string SecretSkinId;
        public readonly AchievementTierReward[] Tiers;

        public int MaxTier => Tiers != null ? Tiers.Length : 0;
        public bool IsSecret => Category == AchievementCategory.Secret;

        public string FinalTitleId => (Tiers != null && Tiers.Length > 0) ? Tiers[Tiers.Length - 1].TitleId : string.Empty;

        public AchievementDefinition(
            string id,
            AchievementCategory category,
            AchievementMetricType metricType,
            string titleKey,
            string descKey,
            AchievementTierReward[] tiers,
            string secretCode = null,
            string secretSkinId = null)
        {
            Id = id;
            Category = category;
            MetricType = metricType;
            TitleKey = titleKey;
            DescKey = descKey;
            Tiers = tiers;
            SecretCode = secretCode;
            SecretSkinId = secretSkinId;
        }
    }

    /// <summary>
    /// Единый каталог из 14 основных достижений, 3 секретных достижений и 18 званий.
    /// </summary>
    public static class AchievementCatalog
    {
        // ID основных достижений (14)
        public const string IdKills = "ach_kills";
        public const string IdBosses = "ach_bosses";
        public const string IdDecor = "ach_decor";
        public const string IdScrap = "ach_scrap";
        public const string IdEndless = "ach_endless";
        public const string IdVictories = "ach_victories";
        public const string IdMission1 = "ach_mission1";
        public const string IdAllMissions = "ach_all_missions";
        public const string IdMythicOne = "ach_mythic_one";
        public const string IdMythicFull = "ach_mythic_full";
        public const string IdChallengeOne = "ach_challenge_one";
        public const string IdChallengeAll = "ach_challenge_all";
        public const string IdSkins3 = "ach_skins_3";
        public const string IdDaily7 = "ach_daily_7";

        // ID секретных достижений (3)
        public const string IdSecretRuslan = "ach_secret_ruslan";
        public const string IdSecretArchitect = "ach_secret_architect";
        public const string IdSecretVictoria = "ach_secret_victoria";

        // Коды и skinId секретных скинов
        public const string CodeRuslan = "RuslanMartin";
        public const string CodeArchitect = "Barsik666666";
        public const string CodeVictoria = "Victoria";

        public const string SkinRuslan = "Skin_3D_RuslanMartin";
        public const string SkinArchitect = "Skin_3D_Architect";
        public const string SkinVictoria = "Skin_3D_Victoria";

        // ID всех 20 званий (18 достижений + 2 Пропуска Командира)
        public const string TitleSteelReaper = "title_steel_reaper";
        public const string TitleTitanSlayer = "title_titan_slayer";
        public const string TitleWrecker = "title_wrecker";
        public const string TitleTycoon = "title_tycoon";
        public const string TitleUndying = "title_undying";
        public const string TitleVeteran = "title_veteran";
        public const string TitleRecruit = "title_recruit";
        public const string TitleConqueror = "title_conqueror";
        public const string TitleMythicAce = "title_mythic_ace";
        public const string TitleAbsolute = "title_absolute";
        public const string TitleChallenger = "title_challenger";
        public const string TitleUnbreakable = "title_unbreakable";
        public const string TitleCollector = "title_collector";
        public const string TitleGuardsman = "title_guardsman";
        public const string TitleArenaLegend = "title_arena_legend";
        public const string TitleMidnightRider = "title_midnight_rider";
        public const string TitleArchitect = "title_architect";
        public const string TitleVictoria = "title_victoria";
        public const string TitleVanguardCommander = "title_vanguard_commander";
        public const string TitleGrandCommander = "title_grand_commander";

        public const int MainAchievementCount = 14;
        public const int StoryMissionTargetCount = 5;
        public const int SpecialChallengeTargetCount = 5;
        public const int SkinsUnlockTargetCount = 3;
        public const int DailyClaimsTargetCount = 7;

        public static readonly Color StandardColor = new Color(0.75f, 0.84f, 0.94f, 1f);
        public static readonly Color RareColor = new Color(0.22f, 0.78f, 1.00f, 1f);
        public static readonly Color MasterGoldColor = new Color(0.99f, 0.76f, 0.16f, 1f);
        public static readonly Color SecretRuslanColor = new Color(0.76f, 0.52f, 1.00f, 1f);
        public static readonly Color SecretArchitectColor = new Color(0.38f, 0.92f, 1.00f, 1f);
        public static readonly Color SecretVictoriaColor = new Color(0.96f, 0.45f, 0.72f, 1f);

        private static readonly TitleDefinition[] Titles =
        {
            new TitleDefinition(TitleArenaLegend, "title_arena_legend", TitleAccentTier.Master, MasterGoldColor),
            new TitleDefinition(TitleSteelReaper, "title_steel_reaper", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleTitanSlayer, "title_titan_slayer", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleWrecker, "title_wrecker", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleTycoon, "title_tycoon", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleUndying, "title_undying", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleVeteran, "title_veteran", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleRecruit, "title_recruit", TitleAccentTier.Standard, StandardColor),
            new TitleDefinition(TitleConqueror, "title_conqueror", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleMythicAce, "title_mythic_ace", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleAbsolute, "title_absolute", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleChallenger, "title_challenger", TitleAccentTier.Standard, StandardColor),
            new TitleDefinition(TitleUnbreakable, "title_unbreakable", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleCollector, "title_collector", TitleAccentTier.Standard, StandardColor),
            new TitleDefinition(TitleGuardsman, "title_guardsman", TitleAccentTier.Rare, RareColor),
            new TitleDefinition(TitleMidnightRider, "title_midnight_rider", TitleAccentTier.Secret, SecretRuslanColor),
            new TitleDefinition(TitleArchitect, "title_architect", TitleAccentTier.Secret, SecretArchitectColor),
            new TitleDefinition(TitleVictoria, "title_victoria", TitleAccentTier.Secret, SecretVictoriaColor),
            new TitleDefinition(TitleVanguardCommander, "title_vanguard_commander", TitleAccentTier.Rare, new Color(0.24f, 0.92f, 0.86f, 1f)),
            new TitleDefinition(TitleGrandCommander, "title_grand_commander", TitleAccentTier.Master, MasterGoldColor)
        };

        private static readonly AchievementDefinition[] Achievements =
        {
            // 6 накопительных (I/II = Лом, III = Осколки + Звание)
            new AchievementDefinition(
                IdKills, AchievementCategory.Cumulative, AchievementMetricType.EnemiesKilled,
                "ach_kills_title", "ach_kills_desc",
                new[]
                {
                    new AchievementTierReward(250, 150, 0, null),
                    new AchievementTierReward(1500, 400, 0, null),
                    new AchievementTierReward(7500, 0, 25, TitleSteelReaper)
                }),

            new AchievementDefinition(
                IdBosses, AchievementCategory.Cumulative, AchievementMetricType.BossesKilled,
                "ach_bosses_title", "ach_bosses_desc",
                new[]
                {
                    new AchievementTierReward(3, 200, 0, null),
                    new AchievementTierReward(15, 500, 0, null),
                    new AchievementTierReward(50, 0, 30, TitleTitanSlayer)
                }),

            new AchievementDefinition(
                IdDecor, AchievementCategory.Cumulative, AchievementMetricType.DecorDestroyed,
                "ach_decor_title", "ach_decor_desc",
                new[]
                {
                    new AchievementTierReward(50, 120, 0, null),
                    new AchievementTierReward(300, 300, 0, null),
                    new AchievementTierReward(1200, 0, 20, TitleWrecker)
                }),

            new AchievementDefinition(
                IdScrap, AchievementCategory.Cumulative, AchievementMetricType.ScrapCollected,
                "ach_scrap_title", "ach_scrap_desc",
                new[]
                {
                    new AchievementTierReward(2500, 200, 0, null),
                    new AchievementTierReward(15000, 600, 0, null),
                    new AchievementTierReward(75000, 0, 30, TitleTycoon)
                }),

            new AchievementDefinition(
                IdEndless, AchievementCategory.Cumulative, AchievementMetricType.EndlessSeconds,
                "ach_endless_title", "ach_endless_desc",
                new[]
                {
                    new AchievementTierReward(180, 200, 0, null),
                    new AchievementTierReward(480, 450, 0, null),
                    new AchievementTierReward(900, 0, 35, TitleUndying)
                }),

            new AchievementDefinition(
                IdVictories, AchievementCategory.Cumulative, AchievementMetricType.MissionVictories,
                "ach_victories_title", "ach_victories_desc",
                new[]
                {
                    new AchievementTierReward(3, 250, 0, null),
                    new AchievementTierReward(12, 600, 0, null),
                    new AchievementTierReward(30, 0, 35, TitleVeteran)
                }),

            // 8 разовых вех
            new AchievementDefinition(
                IdMission1, AchievementCategory.Milestone, AchievementMetricType.Mission1Completed,
                "ach_mission1_title", "ach_mission1_desc",
                new[] { new AchievementTierReward(1, 200, 0, TitleRecruit) }),

            new AchievementDefinition(
                IdAllMissions, AchievementCategory.Milestone, AchievementMetricType.AllStoryMissionsCompleted,
                "ach_all_missions_title", "ach_all_missions_desc",
                new[] { new AchievementTierReward(StoryMissionTargetCount, 0, 50, TitleConqueror) }),

            new AchievementDefinition(
                IdMythicOne, AchievementCategory.Milestone, AchievementMetricType.MythicPartFound,
                "ach_mythic_one_title", "ach_mythic_one_desc",
                new[] { new AchievementTierReward(1, 0, 20, TitleMythicAce) }),

            new AchievementDefinition(
                IdMythicFull, AchievementCategory.Milestone, AchievementMetricType.FullMythicLoadout,
                "ach_mythic_full_title", "ach_mythic_full_desc",
                new[] { new AchievementTierReward(1, 0, 60, TitleAbsolute) }),

            new AchievementDefinition(
                IdChallengeOne, AchievementCategory.Milestone, AchievementMetricType.ChallengeOneCompleted,
                "ach_challenge_one_title", "ach_challenge_one_desc",
                new[] { new AchievementTierReward(1, 250, 15, TitleChallenger) }),

            new AchievementDefinition(
                IdChallengeAll, AchievementCategory.Milestone, AchievementMetricType.ChallengeAllCompleted,
                "ach_challenge_all_title", "ach_challenge_all_desc",
                new[] { new AchievementTierReward(SpecialChallengeTargetCount, 0, 50, TitleUnbreakable) }),

            new AchievementDefinition(
                IdSkins3, AchievementCategory.Milestone, AchievementMetricType.SkinsUnlockedCount,
                "ach_skins_3_title", "ach_skins_3_desc",
                new[] { new AchievementTierReward(SkinsUnlockTargetCount, 350, 0, TitleCollector) }),

            new AchievementDefinition(
                IdDaily7, AchievementCategory.Milestone, AchievementMetricType.DailyRewardsClaimed,
                "ach_daily_7_title", "ach_daily_7_desc",
                new[] { new AchievementTierReward(DailyClaimsTargetCount, 0, 30, TitleGuardsman) }),

            // 3 секретных достижения (скрыты до разблокировки, не входят в %)
            new AchievementDefinition(
                IdSecretRuslan, AchievementCategory.Secret, AchievementMetricType.SecretCode,
                "ach_secret_ruslan_title", "ach_secret_ruslan_desc",
                new[] { new AchievementTierReward(1, 0, 25, TitleMidnightRider) },
                CodeRuslan, SkinRuslan),

            new AchievementDefinition(
                IdSecretArchitect, AchievementCategory.Secret, AchievementMetricType.SecretCode,
                "ach_secret_architect_title", "ach_secret_architect_desc",
                new[] { new AchievementTierReward(1, 0, 25, TitleArchitect) },
                CodeArchitect, SkinArchitect),

            new AchievementDefinition(
                IdSecretVictoria, AchievementCategory.Secret, AchievementMetricType.SecretCode,
                "ach_secret_victoria_title", "ach_secret_victoria_desc",
                new[] { new AchievementTierReward(1, 0, 25, TitleVictoria) },
                CodeVictoria, SkinVictoria)
        };

        public static int AchievementCount => Achievements.Length;
        public static int TitleCount => Titles.Length;

        public static ref readonly AchievementDefinition GetAchievementByIndex(int index) => ref Achievements[index];
        public static ref readonly TitleDefinition GetTitleByIndex(int index) => ref Titles[index];

        public static int FindAchievementIndex(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId)) return -1;
            for (int i = 0; i < Achievements.Length; i++)
            {
                if (string.Equals(Achievements[i].Id, achievementId, StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }

        public static bool TryGetAchievement(string achievementId, out AchievementDefinition definition)
        {
            int idx = FindAchievementIndex(achievementId);
            if (idx >= 0)
            {
                definition = Achievements[idx];
                return true;
            }
            definition = default;
            return false;
        }

        public static bool TryGetTitle(string titleId, out TitleDefinition definition)
        {
            if (!string.IsNullOrEmpty(titleId))
            {
                for (int i = 0; i < Titles.Length; i++)
                {
                    if (string.Equals(Titles[i].Id, titleId, StringComparison.Ordinal))
                    {
                        definition = Titles[i];
                        return true;
                    }
                }
            }
            definition = default;
            return false;
        }

        public static Color GetTitleAccentColor(string titleId)
        {
            return TryGetTitle(titleId, out TitleDefinition def) ? def.AccentColor : StandardColor;
        }

        public static string GetTierRomanNumeral(int tierOneBased)
        {
            return tierOneBased switch
            {
                1 => "I",
                2 => "II",
                3 => "III",
                _ => string.Empty
            };
        }
    }
}
