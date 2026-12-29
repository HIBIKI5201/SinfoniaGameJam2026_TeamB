namespace Yamamoto.Trial
{
    /// <summary>
    /// 各試練の進行役（TrialStageOne など）に付ける印。
    /// 保存する側（TrialRecorder）は、これを通して小言の既読だけを受け渡しする。
    /// </summary>
    public interface ITrialScolding
    {
        /// <summary>初回失敗の小言を既に聞いたか。開始前に保存値が入る。やり直しても残す。</summary>
        bool ScoldingHeard { get; set; }
    }
}
