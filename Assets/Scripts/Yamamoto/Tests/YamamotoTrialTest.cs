using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Yamamoto.Player;
using Yamamoto.Trial;

namespace Yamamoto.Tests
{
    /// <summary>試練用基盤の試遊シーン専用。仮の地形でステージを切り替え、届いた通知を表示する。</summary>
    public sealed class YamamotoTrialTest : MonoBehaviour
    {
        [SerializeField] private TrialSession _session;
        [SerializeField] private TrialStage[] _stages;
        [SerializeField, Tooltip("ステージと同じ順番の仮地形")] private Transform[] _roots;

        private readonly List<string> _log = new List<string>();
        private TurnDangerView _view;
        private GUIStyle _style;
        private int _index = -1;

        public TrialSession Session => _session;

        private void Start()
        {
            foreach (var root in _roots) root.gameObject.SetActive(false);
            _session.Noticed += Write;
        }

        public void Open(int index)
        {
            var previous = _index;
            _index = index;
            _roots[index].gameObject.SetActive(true);
            _session.Begin(_stages[index], _roots[index]);
            if (previous >= 0 && previous != index) _roots[previous].gameObject.SetActive(false);
            if (_view == null) _view = _session.Danger.gameObject.AddComponent<TurnDangerView>();
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (_index < 0) Open(0);
            if (keys == null) return;
            for (int i = 0; i < _stages.Length; i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame) Open(i);
            if (keys.rKey.wasPressedThisFrame) _session.Restart();
            if (keys.tKey.wasPressedThisFrame) _session.SetTalking(!_session.Talking);
            if (keys.gKey.wasPressedThisFrame) _session.GiveLamp();
            if (keys.vKey.wasPressedThisFrame)
                _view.Style = _view.Style == TurnDangerView.Look.Marks ? TurnDangerView.Look.Edges : TurnDangerView.Look.Marks;
        }

        private void Write(TrialNotice notice)
        {
            _log.Add(notice.ToString());
            if (_log.Count > 9) _log.RemoveAt(0);
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Noticed -= Write;
        }

        private void OnGUI()
        {
            if (_session.Stage == null) return;
            _style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 12 };
            var contract = _session.Contract;
            string state = _session.Cleared ? "クリア（次は数字キー）" : _session.Talking ? "会話で停止中" : "進行中";
            GUI.Box(new Rect(8, 8, 330, 72),
                $"第{_session.Stage.number}試練　挑戦{_session.Attempt}　{state}\n" +
                "1〜8：ステージ　R：やり直し　T：会話の停止／再開\nG：カンテラを授かる　V：危険予告の見た目を切替\n" +
                $"ソウル {contract.Have}／{contract.Need}　契約 {contract.Remaining:F1}秒 {(contract.Counting ? "進行" : "停止")}", _style);
            GUI.Box(new Rect(8, 84, 230, 160), "届いた通知\n" + string.Join("\n", _log), _style);
        }
    }
}
