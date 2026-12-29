using UnityEngine;
using UnityEngine.Audio;

namespace Yamamoto.AudioTools
{
    /// <summary>
    ///     Inspectorで割り当てた専用Mixerへグループ再生を要求する。
    ///     Scene上の参照口が交代しても、演奏中の出力は一つだけ維持する。
    /// </summary>
    public sealed class GroupAudioPlayer : MonoBehaviour
    {
        /// <summary> 再生中またはフェードイン待ちの曲を取得する。 </summary>
        public AudioClip CurrentMusic => GroupPlayback.Current?.CurrentClip;
        /// <summary> フェードアウト中の曲を取得する。 </summary>
        public AudioClip OutgoingMusic => GroupPlayback.Current?.OutgoingClip;
        /// <summary> 現在再生中のSE数を取得する。 </summary>
        public int PlayingEffects => GroupPlayback.Current?.EffectCount ?? 0;
        /// <summary> 二曲を重ねる切り替え中かどうかを取得する。 </summary>
        public bool IsCrossfading => GroupPlayback.Current?.IsCrossfading == true;

        [SerializeField, Tooltip("分離先が両方とも空欄の場合に使う共通出力。")] private AudioMixerGroup _output;
        [SerializeField, Tooltip("BGMの出力先。+20 dBの補正経路を通るMixerGroupを指定する。")] private AudioMixerGroup _bgmOutput;
        [SerializeField, Tooltip("SEの出力先。BGMとは別の、+20 dBの補正経路を通るMixerGroupを指定する。")] private AudioMixerGroup _seOutput;

        private string _lastOutputWarning;

        /// <summary>
        ///     同じグループの演奏を維持し、他のグループは即時に切り替える。
        /// </summary>
        public bool PlayBgm(AudioGroup group, bool loop = true) =>
            Change(group, loop, 0f, GroupPlayback.Transition.Immediate);

        /// <summary>
        ///     指定グループへ即時に切り替える。
        /// </summary>
        public bool SwitchBgm(AudioGroup group, bool loop = true) => PlayBgm(group, loop);

        /// <summary>
        ///     指定秒数の前半で旧曲を消し、後半で新曲を立ち上げる。
        /// </summary>
        public bool FadeSwitchBgm(AudioGroup group, float duration, bool loop = true) =>
            Change(group, loop, duration, GroupPlayback.Transition.Sequential);

        /// <summary>
        ///     指定秒数で二つの曲を重ねながら切り替える。
        /// </summary>
        public bool CrossfadeBgm(AudioGroup group, float duration, bool loop = true) =>
            Change(group, loop, duration, GroupPlayback.Transition.Cross);

        /// <summary> 現在の曲とサンプル位置をグループごとに記憶する。再生中の曲がなければfalse。 </summary>
        public bool RememberBgmPosition() => GetPlayback(false)?.RememberMusic() == true;

        /// <summary> 記憶した曲と位置から再生する。記憶がなければ通常の選曲で先頭から開始する。 </summary>
        public bool ResumeBgm(AudioGroup group, bool loop = true) =>
            Change(group, loop, 0f, GroupPlayback.Transition.Immediate, resume: true);

        /// <summary> 旧曲を消してから記憶位置で再開する。旧曲がないときは指定秒数でフェードインする。 </summary>
        public bool FadeResumeBgm(AudioGroup group, float duration, bool loop = true) =>
            Change(group, loop, duration, GroupPlayback.Transition.Sequential, resume: true);

        /// <summary> 旧曲を流しながら記憶位置で再開する。 </summary>
        public bool CrossfadeResumeBgm(AudioGroup group, float duration, bool loop = true) =>
            Change(group, loop, duration, GroupPlayback.Transition.Cross, resume: true);

        /// <summary> 指定グループの記憶だけを消す。現在の演奏には影響しない。 </summary>
        public void ClearBgmPosition(AudioGroup group)
        {
            if (group != null) GetPlayback(false)?.ClearPosition(group);
        }

        /// <summary> すべての曲の記憶を消す。 </summary>
        public void ClearAllBgmPositions() => GetPlayback(false)?.ClearPositions();

        /// <summary>
        ///     出力設定にかかわらず、進行中の切り替えを含むすべてのBGMを停止する。
        /// </summary>
        public void StopBgm()
        {
            if (!Application.isPlaying) return;
            GroupPlayback.Current?.StopMusic();
        }

        /// <summary>
        ///     同時数と間隔の制限を満たす場合だけSEを一回再生する。
        /// </summary>
        public bool PlaySe(AudioGroup group) => PlaySe(group, -1);

        /// <summary>
        ///     この一回だけ音程を変えてSEを再生する。倍率は1で元の高さ、2で1オクターブ上。
        ///     高くするほど短くなる。同じグループの他の再生や、他のSEの音程は変わらない。
        /// </summary>
        public bool PlaySeWithPitch(AudioGroup group, float pitch) =>
            float.IsFinite(pitch) && pitch > 0f && PlaySe(group, -1, pitch);

        /// <summary>
        ///     出力設定にかかわらず指定グループのSEを停止する。省略時はすべてのSEを停止する。
        /// </summary>
        public void StopSe(AudioGroup group = null)
        {
            if (!Application.isPlaying) return;
            GroupPlayback.Current?.StopEffects(group);
        }

        /// <summary> 選んだSEを単曲ループする。同じグループの再要求では再生位置を維持する。 </summary>
        public bool PlayLoopSe(AudioGroup group, float fadeInSeconds = 0f) =>
            group != null && group.Category == AudioGroup.Kind.Se && float.IsFinite(fadeInSeconds) &&
            GetPlayback(true)?.PlayEffect(group, -1, true, fadeInSeconds) == true;

        /// <summary> 一回再生のSEを残し、指定グループのループだけを止める。 </summary>
        public void StopLoopSe(AudioGroup group, float fadeOutSeconds = 0f)
        {
            if (group != null) GetPlayback(false)?.StopLoops(group, fadeOutSeconds);
        }

        /// <summary> フェードアウト中を含め、ループが存在するか調べる。 </summary>
        public bool IsLoopSePlaying(AudioGroup group) =>
            group != null && GetPlayback(false)?.HasLoop(group) == true;

        /// <summary> 全グループのループだけを止める。 </summary>
        public void StopAllLoopSe(float fadeOutSeconds = 0f) =>
            GetPlayback(false)?.StopLoops(null, fadeOutSeconds);

        /// <summary>
        ///     同じIDの一時減衰を更新する。倍率は0～1で、BGMとSEごとに全IDの最小値を使う。
        ///     シーン変更時には解除する。ユーザーのMixer音量は書き換えない。
        /// </summary>
        public bool SetDuck(string id, float bgm, float se, float fadeSeconds = 0f) =>
            !string.IsNullOrWhiteSpace(id) && float.IsFinite(bgm) && float.IsFinite(se) &&
            float.IsFinite(fadeSeconds) && GetPlayback(true)?.SetDuck(id, bgm, se, fadeSeconds) == true;

        /// <summary> 指定したIDだけを解除する。登録がなければfalse。 </summary>
        public bool RemoveDuck(string id, float fadeSeconds = 0f) =>
            !string.IsNullOrWhiteSpace(id) && float.IsFinite(fadeSeconds) &&
            GetPlayback(false)?.RemoveDuck(id, fadeSeconds) == true;

        /// <summary> 一時減衰をすべて解除し、最新のユーザー音量に戻す。 </summary>
        public void ClearAllDucks(float fadeSeconds = 0f) => GetPlayback(false)?.ClearDucks(fadeSeconds);

        /// <summary>
        ///     試聴する候補を指定して、採用設定を変更せずに再生する。
        /// </summary>
        public bool Audition(AudioGroup group, int index, bool loop)
        {
            if (group == null || index < 0 || index >= group.Count || group.GetClip(index) == null) return false;
            if (group.Category == AudioGroup.Kind.Se) return PlaySe(group, index);
            return Change(group, loop, 0f, GroupPlayback.Transition.Immediate, index);
        }

        /// <summary>
        ///     再生位置を維持して、指定された試聴音の基準ゲインを更新する。
        /// </summary>
        public void SetAuditionGain(AudioGroup group, AudioClip clip, float gain) =>
            GetPlayback(false)?.SetGain(group, clip, gain);

        /// <summary>
        ///     全試聴音に掛けるモニター倍率を設定する。
        /// </summary>
        public void SetMonitorLevel(float level) => GetPlayback(true)?.SetMonitor(level);

        /// <summary>
        ///     指定候補またはグループの規則で効果音を要求する。
        /// </summary>
        private bool PlaySe(AudioGroup group, int index, float pitch = 1f)
        {
            return group != null && group.Category == AudioGroup.Kind.Se &&
                GetPlayback(true)?.PlayEffect(group, index, pitch: pitch) == true;
        }

        /// <summary>
        ///     用途と参照を検査してからBGMの切替を委譲する。
        /// </summary>
        private bool Change(AudioGroup group, bool loop, float duration, GroupPlayback.Transition transition,
            int index = -1, bool resume = false)
        {
            return group != null && group.Category == AudioGroup.Kind.Bgm &&
                GetPlayback(true)?.ChangeMusic(group, loop, duration, transition, index, resume) == true;
        }

        /// <summary>
        ///     出力先を検証し、設定の違う参照口から稼働中の再生経路を操作させない。
        /// </summary>
        private GroupPlayback GetPlayback(bool create)
        {
            if (!Application.isPlaying) return null;

            GroupPlayback playback = GroupPlayback.Current;
            if (!create && playback == null) return null;

            // 分離出力を標準とする。片方だけの指定は共通出力で補わない。
            bool useSharedOutput = _bgmOutput == null && _seOutput == null;
            AudioMixerGroup bgmOutput = useSharedOutput ? _output : _bgmOutput;
            AudioMixerGroup seOutput = useSharedOutput ? _output : _seOutput;
            if (bgmOutput == null || seOutput == null || (!useSharedOutput && bgmOutput == seOutput))
            {
                WarnOutput("Bgm OutputとSe Outputに別々のMixerGroupを指定してください。共通出力を使う場合は両方を空欄にしてOutputを指定してください。");
                return null;
            }

            if (playback != null && !playback.MatchesOutputs(bgmOutput, seOutput))
            {
                WarnOutput("稼働中の再生サービスと出力設定が一致しないため、要求を拒否しました。各SceneのGroupAudioPlayerに同じ出力を設定してください。");
                return null;
            }

            _lastOutputWarning = null;
            return playback != null ? playback : GroupPlayback.GetOrCreate(bgmOutput, seOutput);
        }

        /// <summary>
        ///     同じ設定ミスから警告が繰り返し出ることを防ぐ。
        /// </summary>
        private void WarnOutput(string message)
        {
            if (_lastOutputWarning == message) return;
            _lastOutputWarning = message;
            Debug.LogWarning($"[GroupAudioPlayer] {message}", this);
        }
    }
}
