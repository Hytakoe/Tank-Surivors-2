using Game.Meta;
using UnityEngine;

namespace Game.Core
{
    public struct AppStateChangedEvent
    {
        public AppState Previous;
        public AppState Current;
    }

    public struct PlayerHpChangedEvent
    {
        public float Hp;
        public float MaxHp;
        public float Shield;
    }

    public struct XpChangedEvent
    {
        public float CurrentXp;
        public float RequiredXp;
        public int Level;
    }

    public struct RunTimerSecondEvent
    {
        public int Minutes;
        public int Seconds;
        public float TotalSeconds;
        public float OperationDuration;
    }

    public struct KillsScoreChangedEvent
    {
        public int Kills;
        public int Score;
        public int RunScrap;
    }

    public struct BossStateEvent
    {
        public bool IsActive;
        public string BossName;
        public float Hp;
        public float MaxHp;
        public int AliveCores;
        public int PhaseIndex;
        public float RemainingTime;
        public float TotalTime;
        public bool IsEnraged;
    }

    public struct BossInfo
    {
        public int BossId;
        public float Hp;
        public float MaxHp;
        public float RemainingTime;
        public float TotalTime;
        public string BossName;
        public string LocalizationKey;
        public bool IsFinalBoss;
        public bool IsEnraged;
    }

    public struct BossSpawnedEvent
    {
        public BossInfo Boss;
    }

    public struct BossUpdatedEvent
    {
        public BossInfo Boss;
    }

    public struct BossDespawnedEvent
    {
        public BossInfo Boss;
        public bool WasDefeated;
    }

    public struct ScrapChangedEvent
    {
        public long TotalScrap;
    }

    public struct DroneShardsChangedEvent
    {
        public int TotalShards;
    }

    public struct DailyRewardStateChangedEvent
    {
    }

    public struct DailyRewardClaimedEvent
    {
        public int TotalClaims;
        public int WeekNumber;
        public int DayNumber;
    }

    public struct SkinChangedEvent
    {
        public string SkinId;
    }

    public struct LanguageChangedEvent
    {
        public string LanguageCode;
    }

    public struct PartsUpdatedEvent
    {
    }

    public struct SynergiesChangedEvent
    {
        public int ActiveCount;
    }

    public struct SynergyTierUpEvent
    {
        public int SynergyId;
        public int Tier;
        public int MatchCount;
    }

    public struct ToastEvent
    {
        public string Message;
        public Color AccentColor;
    }

    public struct FeatureUnlockedEvent
    {
        public GameFeatureId Feature;
    }

    public struct ChallengeStateChangedEvent
    {
    }

    public struct ChallengeProgressChangedEvent
    {
        public int Progress;
        public int Target;
    }

    public struct SecretCodeRedeemedEvent
    {
        public string Code;
        public string SkinId;
    }

    public struct AchievementUnlockedEvent
    {
        public string AchievementId;
        public int Tier;
        public int MaxTier;
        public bool IsSecret;
        public string TitleId;
    }

    public struct MasterTitleUnlockedEvent
    {
        public string TitleId;
    }

    public struct AchievementStateChangedEvent
    {
    }

    public struct EquippedTitleChangedEvent
    {
        public string TitleId;
    }

    public struct LeaderboardFrameChangedEvent
    {
        public string FrameId;
    }

    public struct DroneStateChangedEvent
    {
        public string DroneId;
    }

    public struct DroneEquippedChangedEvent
    {
        public string DroneId;
    }

    public struct DroneUnlockedEvent
    {
        public string DroneId;
    }

    public struct DroneUpgradedEvent
    {
        public string DroneId;
        public int Level;
        public int MasteryLevel;
    }

    public struct SkillTreeNodeUnlockedEvent
    {
        public string PartId;
    }

    public struct SkillTreeRarityBoostChangedEvent
    {
        public string PartId;
        public int Level;
    }

    public struct SkillTreeStateChangedEvent
    {
    }

    public struct IntroDialogueCompletedEvent
    {
    }

    public struct TestDriveStateChangedEvent
    {
    }

    public struct DailyContractStateChangedEvent
    {
    }

    public struct CommanderPassStateChangedEvent
    {
    }

    public struct ThreatLevelChangedEvent
    {
        public int LevelIndex;
        public int ThreatLevel;
    }
}
