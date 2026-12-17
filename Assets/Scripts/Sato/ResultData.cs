using UnityEngine;

public static class ResultData
{
    public static bool IsClear;
    public static float RemainingTime;
    public static int RemainingLife;
    public static int ContractSuccessCount;
    public static int TotalScore;

    // Domain Reloadを無効にした連続Playと、シーン再読み込みの両方に対応する。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        IsClear = false;
        RemainingTime = 0f;
        RemainingLife = 0;
        ContractSuccessCount = 0;
        TotalScore = 0;
    }
}
