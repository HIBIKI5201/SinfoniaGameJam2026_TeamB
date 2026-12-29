using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Yamamoto.Dialogue;

namespace Yamamoto.Tests
{
    /// <summary>会話だけの試遊シーン専用。試練を通さずに台本を再生して、見た目と送りを確かめる。</summary>
    public sealed class YamamotoDialogueTest : MonoBehaviour
    {
        [SerializeField] private DialoguePlayer _player;
        [SerializeField, Tooltip("F1から順に再生する台本")] private DialogueScript[] _scripts;
        [SerializeField, Tooltip("上下左右に動かして、画面端での吹き出しを確かめる")] private Transform _sister;
        [SerializeField] private TMP_Text _status;

        private bool _conditions = true;
        private string _last = "まだ再生していません";

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            for (int i = 0; i < _scripts.Length; i++)
                if (keys[Key.F1 + i].wasPressedThisFrame) Play(_scripts[i]);
            if (keys.f6Key.wasPressedThisFrame) _conditions = !_conditions;
            if (keys.f7Key.wasPressedThisFrame) _player.Cancel();
            if (keys.escapeKey.wasPressedThisFrame) _player.Paused = !_player.Paused;
            float move = (keys.rightArrowKey.isPressed ? 1f : 0f) - (keys.leftArrowKey.isPressed ? 1f : 0f);
            float rise = (keys.upArrowKey.isPressed ? 1f : 0f) - (keys.downArrowKey.isPressed ? 1f : 0f);
            _sister.position += new Vector3(move, rise) * (4f * Time.unscaledDeltaTime);
            _status.text = "F1〜F" + _scripts.Length + "：台本を再生　F6：条件つきの台詞 " + (_conditions ? "出す" : "出さない") +
                "　F7：打ち切り　Esc：ポーズ　矢印：シスターを動かす（会話中は送りにもなる）\n" +
                "クリック・Space・Enterなど：文字の一括表示／次の台詞　Tab・スキップボタン：会話全体を飛ばす\n" +
                "状態：" + (_player.Paused ? "ポーズ中" : _player.IsPlaying ? "再生中" : "停止中") + "　前回の終わり方：" + _last;
        }

        private void Play(DialogueScript script) =>
            _player.Play(script, end => _last = end.ToString(), condition => _conditions);
    }
}
