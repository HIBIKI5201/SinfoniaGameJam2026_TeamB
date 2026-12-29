using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yamamoto.Dialogue;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 大事な決まりを1枚で見せる確認画面。通常のキーかクリックで閉じる。
    /// 操作を止めるのは呼び出した側が行う。
    /// </summary>
    public sealed class TrialNoteCard : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _text;
        [SerializeField, Tooltip("「キーかクリックで次へ」の文字")] private GameObject _footer;
        [SerializeField] private TrialPauseMenu _menu;
        [SerializeField, Tooltip("押しても閉じないボタン（スキップ）")] private Button _skipButton;
        [SerializeField, Tooltip("押しても閉じないボタン（左上の2つ）")] private Button[] _otherButtons;
        [SerializeField, Min(0f), Tooltip("連打で読む前に閉じないよう、入力を受け付けない時間（秒）")] private float _guardSeconds = 0.5f;

        private bool _open;

        private void Awake() => Close();

        /// <summary>出して、閉じられるまで待つ。</summary>
        public IEnumerator Show(string text)
        {
            _text.text = text;
            _open = true;
            _footer.SetActive(false);
            yield return new WaitForSeconds(_guardSeconds);
            _footer.SetActive(true);
            // ポーズを閉じた入力で一緒に閉じないよう、1フレーム前も開いていなかったことを確かめる。
            bool wasPaused = false;
            while (true)
            {
                yield return null;
                if (!wasPaused && !_menu.IsOpen && DialogueInput.AdvancePressed(_skipButton, _otherButtons)) break;
                wasPaused = _menu.IsOpen;
            }
            Close();
        }

        /// <summary>やり直しとスキップで呼ぶ。</summary>
        public void Close()
        {
            _open = false;
            _panel.SetActive(false);
        }

        private void LateUpdate()
        {
            // ポーズ画面の間だけ隠す。
            bool visible = _open && !_menu.IsOpen;
            if (_panel.activeSelf != visible) _panel.SetActive(visible);
        }
    }
}
