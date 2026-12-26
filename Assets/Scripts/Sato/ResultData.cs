using UnityEngine;

public enum DefeatReason { None, Life, Contract, Miasma }

public static class ResultData
{
    public static DefeatReason Reason;
    public static int Shortage;
    public static bool IsClear;
    public static float RemainingTime;
    public static int RemainingLife;
    public static int ContractSuccessCount;
    public static int TotalScore;
    public static Yamamoto.Integration.Difficulty Difficulty;
    public static float ElapsedTime;
    public static int RequiredContracts;
    public static int Rank { get; private set; }
    public static bool IsNewRecord { get; private set; }
    private static bool registered;

    // 本編の終了通知で確定する。リザルトからは表示だけを行う。
    public static void RegisterScore()
    {
        if (registered || (!IsClear && Reason == DefeatReason.None)) return;
        registered = true;
        Rank = Yamamoto.Integration.LocalRanking.Register(TotalScore, Difficulty, IsClear, out bool best);
        IsNewRecord = best;
    }

    // Domain Reloadを無効にした連続Playと、シーン再読み込みの両方に対応する。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        Reason = DefeatReason.None;
        Shortage = 0;
        IsClear = false;
        RemainingTime = 0f;
        RemainingLife = 0;
        ContractSuccessCount = 0;
        TotalScore = 0;
        Difficulty = Yamamoto.Integration.Difficulty.Normal;
        ElapsedTime = 0;
        RequiredContracts = 0;
        Rank = 0;
        IsNewRecord = false;
        registered = false;
    }
}
