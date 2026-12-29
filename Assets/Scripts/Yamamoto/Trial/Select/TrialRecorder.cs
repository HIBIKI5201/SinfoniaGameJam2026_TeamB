using UnityEngine;
using UnityEngine.SceneManagement;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練のSceneが開いたら自動で作られ、開始・クリア・小言を記録する。
    /// 試練のSceneには何も置かなくてよい。次の試練への移動は各試練が行うので、NextStageRequested は使わない。
    /// </summary>
    public sealed class TrialRecorder : MonoBehaviour
    {
        private TrialSession _session;
        private ITrialScolding _flow;
        private int _stage; // 始まるまでは0

        // Domain Reload 無効の連続再生でも一度だけ登録する。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // 各部品のStartより前に呼ばれるので、小言の既読は試練が始まる前に入る。
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!TrialEntrance.Recording) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                var flow = root.GetComponentInChildren<ITrialScolding>(true);
                if (flow == null) continue;
                var session = FindFirstObjectByType<TrialSession>();
                if (session == null) return;
                new GameObject(nameof(TrialRecorder)).AddComponent<TrialRecorder>().Bind(session, flow, scene.name);
                return;
            }
        }

        private void Bind(TrialSession session, ITrialScolding flow, string scene)
        {
            _session = session;
            _flow = flow;
            _session.Noticed += OnNotice;
            for (int i = 1; i <= TrialProgress.StageCount; i++)
                if (scene == TrialEntrance.StageScene(i)) _flow.ScoldingHeard = TrialProgress.IsScolded(i);
        }

        private void OnNotice(TrialNotice notice)
        {
            if (notice.Kind == TrialNoticeKind.StageStarted)
            {
                _stage = notice.Stage;
                TrialProgress.MarkStarted(_stage);
            }
            else if (notice.Kind == TrialNoticeKind.StageCleared) TrialProgress.MarkCleared(notice.Stage);
        }

        private void Update()
        {
            // 途中で退出しても二度言われないよう、聞いた時点で残す。
            if (_stage > 0 && _flow.ScoldingHeard) TrialProgress.MarkScolded(_stage);
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Noticed -= OnNotice;
        }
    }
}
