namespace Yamamoto.Trial
{
    /// <summary>試練の表示のうち、まとめて出したり隠したりするもの。ここの1行を変えるだけで切り替わる。</summary>
    public static class TrialDisplay
    {
        /// <summary>
        /// 第5〜8の危険予告（赤い矢印と✕）と、それを説明する案内と心の声を出すか。
        /// falseでも、危険の判定、金色の進路の矢印、画面の外周の警告は今までどおり動く。
        /// </summary>
        public static readonly bool TurnDanger = false;
    }
}
