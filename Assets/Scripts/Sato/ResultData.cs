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
    }
}
