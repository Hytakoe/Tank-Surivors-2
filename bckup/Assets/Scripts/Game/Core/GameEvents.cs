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
        private static int _nextBossId;
        public static int AllocateBossId() => System.Threading.Interlocked.Increment(ref _nextBossId);

        public int BossInstanceId;
        public bool IsActive;
        public bool IsFinalBoss;
        public bool IsEnraged;
        public string BossName;
        public float Hp;
        public float MaxHp;
        public float TimeRemaining;
        public float TimeLimit;
        public int AliveCores;
        public int PhaseIndex;
    }

    public struct ScrapChangedEvent
    {
        public long TotalScrap;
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

    public struct ToastEvent
    {
        public string Message;
        public Color AccentColor;
    }
}
