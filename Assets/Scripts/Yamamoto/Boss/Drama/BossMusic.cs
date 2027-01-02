using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Boss
{
    /// <summary>
    /// ボス戦の曲。戦っている間、今の形態に合う曲を1つだけ繰り返し流す。
    /// どの音源を流すかと音量は、形態ごとの AudioGroup で決める。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossMusic : MonoBehaviour
    {
        [SerializeField, Tooltip("形態ごとの曲。上から第1、第2、第3")] private AudioGroup[] _forms;
        [SerializeField, Min(0f), Tooltip("形態が変わったとき、前の曲と重ねながら入れ替える秒数")] private float _crossfade = 1f;

        private BossBattle _battle;
        private GroupAudioPlayer _audio;
        private int _form; // 今流している曲の形態。0なら流していない

        internal void Bind(BossBattle battle, GroupAudioPlayer audio)
        {
            Unbind();
            _battle = battle;
            _audio = audio;
            _battle.StateChanged += OnStateChanged;
        }

        /// <summary>今の形態の曲を頭から流す。それまでの曲は止まる。もう流しているときは何もしない。</summary>
        internal void Play(float fadeSeconds)
        {
            if (_form == 0) Change(fadeSeconds, false);
        }

        /// <summary>ボスの曲を流していれば、すぐに止める。</summary>
        internal void Stop()
        {
            if (_form == 0) return;
            _form = 0;
            if (_audio != null) _audio.StopBgm();
        }

        // 登場の演出がないときも、戦いの始まりで必ず流れるように、ボスの状態を見る。
        private void OnStateChanged(BossState state)
        {
            if (state == BossState.Fighting) Play(0f);
            else if (state == BossState.Stopped) _form = 0; // 撤退。曲は BossDrama が小さくしてから止める
            else if (state == BossState.Waiting) Stop();
            // 撃破のときは、今の曲を頭出しせずに祈りまで流し続ける。暗転に合わせて BossDrama が止める。
        }

        // 1発で2段階進んだときに途中の曲を挟まないよう、通知ではなく結果の形態を見る。
        private void Update()
        {
            if (_form == 0 || _battle.State != BossState.Fighting || _battle.Form == _form) return;
            Change(_crossfade, true);
        }

        private void Change(float seconds, bool overlap)
        {
            if (_audio == null || _forms.Length == 0) return;
            _form = _battle.Form;
            AudioGroup group = _forms[Mathf.Clamp(_form, 1, _forms.Length) - 1];
            bool started = overlap ? _audio.CrossfadeBgm(group, seconds) : _audio.FadeSwitchBgm(group, seconds);
            if (!started) _audio.StopBgm(); // 音源が空でも、前の曲を残さない
        }

        private void Unbind()
        {
            if (_battle != null) _battle.StateChanged -= OnStateChanged;
        }

        private void OnDestroy() => Unbind();
    }
}
