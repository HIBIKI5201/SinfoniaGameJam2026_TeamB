using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yamamoto.AudioTools;

namespace Yamamoto.Dialogue
{
    /// <summary>会話の終わり方。Cancelledでは、会話の後の処理（授与など）をしてはいけない。</summary>
    public enum DialogueEnd { Finished, Skipped, Cancelled }

    /// <summary>
    /// 台本を順番に再生する。文字の一括表示、次の台詞、全体スキップを分けて扱う。
    /// 時間の停止、ズーム、課題の進行は、再生を頼んだ側が行う。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DialoguePlayer : MonoBehaviour
    {
        [SerializeField] private DialogueBubble _bubble;
        [SerializeField] private Button _skipButton;
        [SerializeField, Tooltip("ポーズなど、押しても台詞を送らないボタン")] private Button[] _otherButtons = new Button[0];
        [SerializeField, Tooltip("空なら文字送りの音を鳴らさない")] private GroupAudioPlayer _audio;

        /// <summary>台詞が変わったとき。</summary>
        public event Action<DialogueLine> LineStarted;
        /// <summary>台詞の全文が出たとき。</summary>
        public event Action<DialogueLine> LineCompleted;

        public bool IsPlaying => _script != null;
        /// <summary>入力で送る会話を再生中か。</summary>
        public bool IsManual => IsPlaying && !_script.automatic;
        public DialogueLine Current => IsPlaying ? _script.lines[_index] : null;
        public bool IsCompleted => _completed;

        /// <summary>ポーズ画面を開いている間はtrue。表示を隠し、入力も時間も止める。</summary>
        public bool Paused
        {
            get => _paused;
            set
            {
                if (_paused == value) return;
                _paused = value;
                _openedFrame = Time.frameCount;
                Refresh();
            }
        }

        private DialogueScript _script;
        private Action<DialogueEnd> _ended;
        private Predicate<string> _condition;
        private readonly Dictionary<string, bool> _answers = new Dictionary<string, bool>();
        private int _index, _openedFrame, _shown, _count;
        private float _wait, _hold;
        private bool _paused, _started, _completed;

        private void Awake()
        {
            _skipButton.onClick.AddListener(Skip);
            Refresh();
        }

        /// <summary>再生を始める。短い発話の途中なら打ち切る。会話の途中なら何もせずfalseを返す。</summary>
        /// <param name="ended">終わったときに1回だけ呼ぶ。</param>
        /// <param name="condition">条件つきの台詞を出すかどうか。省略すると条件つきの台詞は出ない。
        /// 同じ条件は1回の再生で1度だけ聞く。同じ条件の台詞は、必ず全部出るか全部出ないかになる。</param>
        public bool Play(DialogueScript script, Action<DialogueEnd> ended = null, Predicate<string> condition = null)
        {
            if (script == null || IsManual) return false;
            Cancel();
            _script = script;
            _ended = ended;
            _condition = condition;
            _answers.Clear();
            _index = -1;
            _openedFrame = Time.frameCount;
            Next();
            return true;
        }

        /// <summary>入力で送る会話の残りを全部飛ばす。</summary>
        public void Skip()
        {
            if (IsManual && !_paused) End(DialogueEnd.Skipped);
        }

        /// <summary>やり直しや退出で打ち切る。</summary>
        public void Cancel()
        {
            if (IsPlaying) End(DialogueEnd.Cancelled);
        }

        private void Update()
        {
            if (!IsPlaying || _paused) return;
            // 会話中はゲームの時間が止まっているので、実際の時間で進める。
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            if (IsManual && Time.frameCount != _openedFrame)
            {
                if (DialogueInput.SkipPressed())
                {
                    Skip();
                    return;
                }
                if (DialogueInput.AdvancePressed(_skipButton, _otherButtons))
                {
                    if (_completed) Next();
                    else CompleteLine();
                    return;
                }
            }

            if (_completed)
            {
                if (!_script.automatic) return;
                _hold -= dt;
                if (_hold <= 0f) Next();
                return;
            }

            _wait -= dt;
            while (_wait <= 0f && !_completed) ShowNextCharacter();
        }

        // 条件に合わない台詞と空の台詞を飛ばして、次へ進む。
        private void Next()
        {
            do _index++;
            while (_index < _script.lines.Length && !CanShow(_script.lines[_index]));
            if (_index >= _script.lines.Length)
            {
                End(DialogueEnd.Finished);
                return;
            }
            _started = _completed = false;
            _shown = 0;
            _wait = Current.delay;
            Refresh();
        }

        private bool CanShow(DialogueLine line) =>
            line.speaker != null && !string.IsNullOrEmpty(line.text) &&
            (string.IsNullOrEmpty(line.condition) || Answer(line.condition));

        private bool Answer(string condition)
        {
            if (!_answers.TryGetValue(condition, out bool answer))
                _answers[condition] = answer = _condition != null && _condition(condition);
            return answer;
        }

        private void StartLine()
        {
            _started = true;
            _count = _bubble.Open(Current);
            Refresh();
            LineStarted?.Invoke(Current);
        }

        private void ShowNextCharacter()
        {
            if (!_started)
            {
                StartLine();
                // 通知を受けた側が打ち切ったら、ここで終わる。
                if (!IsPlaying) _completed = true;
                return;
            }
            if (_shown >= _count)
            {
                CompleteLine();
                return;
            }
            var speaker = Current.speaker;
            char letter = _bubble.Show(++_shown);
            _wait += 1f / Mathf.Max(1f, speaker.charactersPerSecond * Current.speed) + PauseAfter(letter);
            if (_audio != null && speaker.voice != null && (_shown - 1) % speaker.voiceEvery == 0 && !IsSilent(letter))
                _audio.PlaySe(speaker.voice);
            if (_shown >= _count) CompleteLine();
        }

        private void CompleteLine()
        {
            // 間の途中で押されたときも、台詞を飛ばさずに全文を出す。
            if (!_started) StartLine();
            if (!IsPlaying) return;
            _shown = _count;
            _bubble.Show(_count);
            _completed = true;
            _wait = 0f;
            _hold = _script.holdSeconds;
            Refresh();
            LineCompleted?.Invoke(Current);
        }

        private void End(DialogueEnd reason)
        {
            var ended = _ended;
            _script = null;
            _ended = null;
            _condition = null;
            _started = _completed = false;
            Refresh();
            ended?.Invoke(reason);
        }

        private void Refresh()
        {
            if (_bubble == null || _skipButton == null) return; // Sceneを閉じる途中
            _bubble.SetVisible(IsPlaying && _started && !_paused, IsManual && _completed);
            _skipButton.gameObject.SetActive(IsManual && !_paused);
        }

        private float PauseAfter(char letter)
        {
            if (letter == '、') return _script.commaPause;
            return "。…？！".IndexOf(letter) >= 0 ? _script.stopPause : 0f;
        }

        private static bool IsSilent(char letter) => char.IsWhiteSpace(letter) || "、。…？！（）".IndexOf(letter) >= 0;

        private void OnDisable() => Cancel();
    }
}
