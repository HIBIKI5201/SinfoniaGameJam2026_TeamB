using UnityEngine;

public enum DefeatReason { None, Life, Contract, Miasma }

/// <summary>ボス戦の結果。ボスと戦わなかったときは作らない。</summary>
public sealed class BossRecord
{
    public string Name;
    public bool IsSlain;
    public float Seconds;
    public int BrokenParts, PartCount;
    public float TimeRate;
    // 難易度の倍率を掛けた後の得点
    public int RoadScore, PartScore, KillScore;
}

public static class ResultData
{
    public static BossRecord Boss;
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
        Rank = Yamamoto.Integration.LocalRanking.Register(TotalScore, Difficulty, IsClear,
            Boss != null && Boss.IsSlain, out bool best);
        IsNewRecord = best;
    }

    // Domain Reloadを無効にした連続Playと、シーン再読み込みの両方に対応する。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        Boss = null;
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
