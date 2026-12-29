using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練の入口。タイトルの「神からの試練」からは Open を呼ぶだけでよい。
    /// 初めてなら第1試練へ直接、2回目からは試練選択へ進む（分けるのは TrialSelect）。
    /// </summary>
    public static class TrialEntrance
    {
        public const string SelectScene = "YamamotoTrialSelect";
        public const string TitleScene = "TitleScene";

        /// <summary>
        /// 記録を残すか。入口から始めたときだけtrue。
        /// 1つの試練のSceneを直接再生した試遊では、記録を変えない。
        /// </summary>
        public static bool Recording { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => Recording = false;

        public static string StageScene(int stage) => "YamamotoTrialStage" + stage;

        public static void Open() => TrialSceneLoader.Load(SelectScene);

        public static void StartStage(int stage)
        {
            Recording = true;
            TrialSceneLoader.Load(StageScene(stage));
        }

        public static void ReturnToTitle() => TrialSceneLoader.Load(TitleScene);
    }
}
