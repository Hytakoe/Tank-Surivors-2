namespace Game.Core
{
    /// <summary>Глобальные состояния приложения и боевой сессии.</summary>
    public enum AppState
    {
        Boot,
        HangarHub,
        LoadingRun,
        IntroDialogue,
        Playing,
        LevelUpChoice,
        PartCompareChoice,
        BossIntroDialogue,
        Paused,
        ReviveOffer,
        BossOvertimeOffer,
        VictoryResult,
        DefeatResult
    }
}
