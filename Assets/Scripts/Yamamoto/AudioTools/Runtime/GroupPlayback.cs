using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Yamamoto.AudioTools.Editor")]
#endif

namespace Yamamoto.AudioTools
{
    /// <summary>
    ///     Sceneをまたぐ二つのBGM出力と、再生中だけ存在するSE出力を管理する。
    /// </summary>
    [AddComponentMenu("")]
    public sealed class GroupPlayback : MonoBehaviour
    {
        internal static GroupPlayback Current { get; private set; }

        /// <summary> 試聴画面に表示する現在の曲を取得する。 </summary>
        internal AudioClip CurrentClip => _music?.Clip;
        /// <summary> 切り替え中の元の曲を取得する。 </summary>
        internal AudioClip OutgoingClip => _outgoing?.Clip;
        /// <summary> 現在発音中のSE数を取得する。 </summary>
        internal int EffectCount => _effects.Count;
        /// <summary> クロスフェード中かどうかを取得する。 </summary>
        internal bool IsCrossfading => _outgoing != null && _transition == Transition.Cross;

        internal enum Transition { Immediate, Sequential, Cross }

        private readonly List<Voice> _effects = new List<Voice>();
        private readonly Dictionary<AudioGroup, int> _previousEffects = new Dictionary<AudioGroup, int>();
        private readonly Dictionary<AudioGroup, (double until, bool loop)> _nextEffectTime = new();
        // 記憶と一時倍率は再生サービスの寿命に限定し、登録AssetやMixerには保存しない。
        private readonly Dictionary<AudioGroup, (AudioClip clip, int sample)> _positions = new();
        private readonly Dictionary<string, (float bgm, float se)> _ducks = new();
        private Fade _bgmLevel = new Fade(1f);
        private Fade _seLevel = new Fade(1f);
        private AudioMixerGroup _bgmOutput;
        private AudioMixerGroup _seOutput;
        private Voice _music;
        private Voice _outgoing;
        private Transition _transition;
        private float _duration;
        private double _start;
        private float _outgoingWeight;
        private bool _repeat;
        private int _auditionIndex;
        private float _monitor = 1f;

#if UNITY_EDITOR
        private bool _outgoingRepeat;
        private bool _outgoingAudition;

        /// <summary> 同じ音源を使う別グループと現在の試験対象を区別する </summary>
        internal AudioGroup CurrentMusicGroup => _music?.Group;
#endif

        /// <summary>
        ///     明示的な再生・試聴要求を受けた時点で出力を用意する。
        /// </summary>
        internal static GroupPlayback GetOrCreate(AudioMixerGroup bgmOutput, AudioMixerGroup seOutput)
        {
            if (Current != null) return Current.MatchesOutputs(bgmOutput, seOutput) ? Current : null;
            GameObject root = new GameObject("AudioTools Playback");
            DontDestroyOnLoad(root);
            Current = root.AddComponent<GroupPlayback>();
            Current._bgmOutput = bgmOutput;
            Current._seOutput = seOutput;
            return Current;
        }

        /// <summary>
        ///     BGMとSEの両方が現在の再生経路と同じか確認する。
        /// </summary>
        internal bool MatchesOutputs(AudioMixerGroup bgmOutput, AudioMixerGroup seOutput) =>
            _bgmOutput == bgmOutput && _seOutput == seOutput;

        /// <summary> 順次フェードの開始待ちでは、まだ鳴っている旧曲を記憶する。 </summary>
        internal bool RememberMusic()
        {
            Voice voice = _music != null && _music.Started ? _music : _outgoing;
            if (voice == null || !voice.Group || !voice.Clip || !voice.Source.isPlaying) return false;
            _positions[voice.Group] = (voice.Clip, voice.Source.timeSamples);
            return true;
        }

        internal void ClearPosition(AudioGroup group) => _positions.Remove(group);
        internal void ClearPositions() => _positions.Clear();

        // 登録順が変わっても、同じクリップが残っていれば新しい位置のゲインを使う。
        private int SelectMusic(AudioGroup group, bool resume, out int startSample)
        {
            startSample = 0;
            if (resume && _positions.TryGetValue(group, out var position) && position.clip)
            {
                for (int i = 0; i < group.Count; i++)
                {
                    if (group.GetClip(i) != position.clip) continue;
                    startSample = Mathf.Clamp(position.sample, 0, Mathf.Max(0, position.clip.samples - 1));
                    return i;
                }
            }
            return group.SelectNext(-1);
        }

        /// <summary>
        ///     次の候補を検証し、現在のフェードを引き継いで切り替える。
        /// </summary>
        internal bool ChangeMusic(AudioGroup group, bool repeat, float duration, Transition transition,
            int index, bool resume = false)
        {
            if (!resume && _music != null && (_music.Source.isPlaying || !_music.Started || AudioListener.pause) &&
                _music.Group == group && (index < 0 || _music.Clip == group.GetClip(index)))
            {
                _repeat = repeat;
                _auditionIndex = index;
                ConfigureLoop();
                return true;
            }

            int startSample = 0;
            int selected = index >= 0 ? index : SelectMusic(group, resume, out startSample);
            if (selected < 0 || group.GetClip(selected) == null || !float.IsFinite(duration)) return false;
            if (_music != null && _music.Started && (_outgoing == null || _music.Weight >= _outgoing.Weight))
            {
                Release(_outgoing);
                _outgoing = _music;
#if UNITY_EDITOR
                // 試聴中に切替先がなくなったとき、元の曲の継続条件を復元する
                _outgoingRepeat = _repeat;
                _outgoingAudition = _auditionIndex >= 0;
#endif
            }
            else
            {
                Release(_music);
            }

            _music = CreateVoice(group, selected);
            _music.StartSample = startSample;
            _repeat = repeat;
            _auditionIndex = index;
            _transition = transition;
            _duration = Mathf.Max(0f, duration);
            _start = AudioSettings.dspTime;
            _outgoingWeight = _outgoing?.Weight ?? 0f;
            if (_outgoing == null || transition == Transition.Immediate || _duration <= 0f)
            {
                Release(_outgoing);
                _outgoing = null;
                bool fadeIn = resume && transition != Transition.Immediate && _duration > 0f;
                StartMusic(fadeIn ? 0f : 1f);
            }
            else if (transition == Transition.Cross)
            {
                StartMusic(0f);
            }

            return true;
        }

        /// <summary>
        ///     SEの受付条件を先に判定し、拒否した要求で選曲順を進めない。
        /// </summary>
        internal bool PlayEffect(AudioGroup group, int index, bool loop = false, float fadeIn = 0f,
            float pitch = 1f)
        {
            if (loop)
            {
                Voice current = FindLoop(group);
                if (current != null)
                {
                    // 毎フレームの要求では再選曲も再始動もしない。停止途中なら今の倍率から戻す。
                    if (current.LoopLevel.Target == 0f)
                    {
                        current.LoopLevel.Begin(1f, fadeIn);
                        SetWeight(current, current.LoopLevel.Value);
                    }
                    return true;
                }
            }

            CollectEffects();
            double now = AudioSettings.dspTime;
            // 停止したループの再開だけは待たせない。単発を含む要求間では最短間隔を守る。
            if (_nextEffectTime.TryGetValue(group, out var next) && now < next.until &&
                !(loop && next.loop)) return false;
            int playing = 0;
            foreach (Voice voice in _effects)
            {
                if (voice.Group == group) playing++;
            }

            if (playing >= group.VoiceLimit) return false;
            int previous = _previousEffects.TryGetValue(group, out int last) ? last : -1;
            int selected = index >= 0 ? index : group.SelectNext(previous);
            if (selected < 0 || group.GetClip(selected) == null) return false;
            Voice effect = CreateVoice(group, selected);
            effect.IsLoop = loop;
            effect.Source.loop = loop;
            effect.Source.pitch = pitch; // 再生口は1回ごとに作るので、次の音には残らない
            if (loop) effect.LoopLevel.Begin(1f, fadeIn);
            SetWeight(effect, loop ? effect.LoopLevel.Value : 1f);
            effect.Source.Play();
            _effects.Add(effect);
            if (index < 0) _previousEffects[group] = selected;
            _nextEffectTime[group] = (now + group.MinInterval, loop);
            return true;
        }

        private Voice FindLoop(AudioGroup group)
        {
            foreach (Voice voice in _effects)
            {
                if (voice.IsLoop && voice.Group == group) return voice;
            }
            return null;
        }

        internal bool HasLoop(AudioGroup group) => FindLoop(group) != null;

        /// <summary> ループだけを停止する。繰り返し停止を要求してもフェード終了を先延ばしにしない。 </summary>
        internal void StopLoops(AudioGroup group, float seconds)
        {
            if (!float.IsFinite(seconds)) return;
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                Voice voice = _effects[i];
                if (!voice.IsLoop || (group != null && voice.Group != group)) continue;
                if (seconds <= 0f || voice.Weight <= 0f)
                {
                    Release(voice);
                    _effects.RemoveAt(i);
                }
                else if (voice.LoopLevel.Target != 0f)
                {
                    voice.LoopLevel.Begin(0f, seconds);
                }
            }
        }

        /// <summary>
        ///     フェード待機中の音源も含めて停止する。
        /// </summary>
        internal void StopMusic()
        {
            Release(_music);
            Release(_outgoing);
            _music = null;
            _outgoing = null;
        }

        /// <summary>
        ///     対象グループの発音を終了する。
        /// </summary>
        internal void StopEffects(AudioGroup group)
        {
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                if (group != null && _effects[i].Group != group) continue;
                Release(_effects[i]);
                _effects.RemoveAt(i);
            }
        }

        /// <summary>
        ///     音源と用途が両方一致するボイスにだけ変更を適用する。
        /// </summary>
        internal void SetGain(AudioGroup group, AudioClip clip, float gain)
        {
            ApplyGain(_music, group, clip, gain);
            ApplyGain(_outgoing, group, clip, gain);
            foreach (Voice voice in _effects)
            {
                ApplyGain(voice, group, clip, gain);
            }
        }

        /// <summary>
        ///     基準音量に影響しない全体試聴倍率を適用する。
        /// </summary>
        internal void SetMonitor(float level)
        {
            _monitor = Mathf.Clamp01(level);
            RefreshLevels();
        }

        internal bool SetDuck(string id, float bgm, float se, float seconds)
        {
            var levels = (Mathf.Clamp01(bgm), Mathf.Clamp01(se));
            if (_ducks.TryGetValue(id, out var previous) && previous == levels) return true;
            _ducks[id] = levels;
            UpdateTargets(seconds);
            return true;
        }

        internal bool RemoveDuck(string id, float seconds)
        {
            if (!_ducks.Remove(id)) return false;
            UpdateTargets(seconds);
            return true;
        }

        internal void ClearDucks(float seconds)
        {
            if (!float.IsFinite(seconds)) return;
            _ducks.Clear();
            if (seconds <= 0f || _bgmLevel.Target != 1f) _bgmLevel.Begin(1f, seconds);
            if (seconds <= 0f || _seLevel.Target != 1f) _seLevel.Begin(1f, seconds);
            RefreshLevels();
        }

        // チャンネルごとに最小値を選び、目標が変わった側だけ補間を開始する。
        private void UpdateTargets(float seconds)
        {
            float bgm = 1f;
            float se = 1f;
            foreach (var request in _ducks.Values)
            {
                bgm = Mathf.Min(bgm, request.bgm);
                se = Mathf.Min(se, request.se);
            }

            if (bgm != _bgmLevel.Target) _bgmLevel.Begin(bgm, seconds);
            if (se != _seLevel.Target) _seLevel.Begin(se, seconds);
            RefreshLevels();
        }

        private void RefreshLevels()
        {
            if (_music != null) SetWeight(_music, _music.Weight);
            if (_outgoing != null) SetWeight(_outgoing, _outgoing.Weight);
            foreach (Voice voice in _effects)
            {
                SetWeight(voice, voice.Weight);
            }
        }

#if UNITY_EDITOR
        /// <summary>
        ///     試聴コピーを書き換える前に、残る音源の登録順を追従し、無効になる発音だけを解放する
        /// </summary>
        /// <param name="clips"> 新しい登録順の候補。下書きの破棄時はnull </param>
        internal void SyncPreview(AudioGroup group, AudioGroup.Kind kind, AudioClip[] clips)
        {
            if (_previousEffects.TryGetValue(group, out int previous))
            {
                int next = previous < group.Count ? FindPreviewIndex(clips, group.GetClip(previous)) : -1;
                if (next < 0) _previousEffects.Remove(group);
                else _previousEffects[group] = next;
            }

            if (clips == null || kind != AudioGroup.Kind.Se) _nextEffectTime.Remove(group);
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                Voice effect = _effects[i];
                if (effect.Group != group) continue;
                if (kind == AudioGroup.Kind.Se && FindPreviewIndex(clips, effect.Clip) >= 0) continue;
                Release(effect);
                _effects.RemoveAt(i);
            }

            if (_positions.TryGetValue(group, out var saved) &&
                (kind != AudioGroup.Kind.Bgm || FindPreviewIndex(clips, saved.clip) < 0))
                _positions.Remove(group);

            AudioClip[] music = kind == AudioGroup.Kind.Bgm ? clips : null;
            if (_outgoing?.Group == group)
            {
                _outgoing.Index = FindPreviewIndex(music, _outgoing.Clip);
                if (_outgoing.Index < 0)
                {
                    Release(_outgoing);
                    _outgoing = null;
                    if (_music.Started) SetWeight(_music, 1f);
                    else StartMusic(1f);
                }
            }

            if (_music?.Group != group) return;
            _music.Index = FindPreviewIndex(music, _music.Clip);
            if (_music.Index >= 0)
            {
                if (_auditionIndex >= 0) _auditionIndex = _music.Index;
                return;
            }

            // 順次フェード後半で既に停止した元の曲は再始動しない
            Release(_music);
            _music = _outgoing;
            _outgoing = null;
            if (_music == null) return;
            if (!_music.Source.isPlaying && !AudioListener.pause)
            {
                StopMusic();
                return;
            }

            _repeat = _outgoingRepeat;
            _auditionIndex = _outgoingAudition ? _music.Index : -1;
            SetWeight(_music, 1f);
        }

        /// <summary>
        ///     破棄した下書きと参照切れの音源は再生対象から外す
        /// </summary>
        private static int FindPreviewIndex(AudioClip[] clips, AudioClip clip) =>
            clips == null || clip == null ? -1 : System.Array.IndexOf(clips, clip);
#endif

        private void OnEnable() => SceneManager.activeSceneChanged += HandleSceneChanged;

        private void Update()
        {
            if (AudioListener.pause) return;
            double now = AudioSettings.dspTime;
            bool bgmChanged = _bgmLevel.Step(now);
            bool seChanged = _seLevel.Step(now);
            if (bgmChanged || seChanged) RefreshLevels();
            CollectEffects();
            if (_music == null) return;
            if (_outgoing != null) AdvanceTransition();
            else if (_music.Weight < 1f && _duration > 0f)
                SetWeight(_music, Mathf.Clamp01((float)((AudioSettings.dspTime - _start) / _duration)));
            if (!_music.Started || _music.Source.isPlaying) return;
            if (!_repeat || _music.Group == null)
            {
                StopMusic();
                return;
            }

            int next = _auditionIndex >= 0 ? _auditionIndex : _music.Group.SelectNext(_music.Index);
            if (next < 0 || next >= _music.Group.Count || _music.Group.GetClip(next) == null)
            {
                StopMusic();
                return;
            }

            _music.Assign(_music.Group, next);
            StartMusic(_music.Weight);
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= HandleSceneChanged;
            StopMusic();
            StopEffects(null);
            _positions.Clear();
            _ducks.Clear();
            if (Current == this) Current = null;
        }

        /// <summary>
        ///     Scene境界でSEと選曲履歴を片付け、BGMの再生位置を保つ。
        /// </summary>
        private void HandleSceneChanged(Scene before, Scene after)
        {
            StopEffects(null);
            _previousEffects.Clear();
            _nextEffectTime.Clear();
            ClearDucks(0f);
        }

        /// <summary>
        ///     DSP時刻から二つの出力に別々のフェード倍率を適用する。
        /// </summary>
        private void AdvanceTransition()
        {
            float t = Mathf.Clamp01((float)((AudioSettings.dspTime - _start) / _duration));
            bool sequential = _transition == Transition.Sequential;
            float oldWeight = sequential ? Mathf.Clamp01(1f - 2f * t) : 1f - t;
            SetWeight(_outgoing, _outgoingWeight * oldWeight);
            if (!sequential || t >= 0.5f)
            {
                if (sequential && _outgoing.Source.isPlaying) _outgoing.Source.Stop();
                float weight = sequential ? 2f * t - 1f : t;
                if (!_music.Started) StartMusic(weight);
                else SetWeight(_music, weight);
            }

            if (t < 1f) return;
            Release(_outgoing);
            _outgoing = null;
        }

        /// <summary>
        ///     固定または候補指定の継続再生にはAudioSourceの単曲ループを使う。
        /// </summary>
        private void ConfigureLoop() =>
            _music.Source.loop = _repeat && (_auditionIndex >= 0 || _music.Group.Mode == AudioGroup.Order.Fixed);

        /// <summary>
        ///     新しい曲を現在の調整倍率から開始する。
        /// </summary>
        private void StartMusic(float weight)
        {
            ConfigureLoop();
            SetWeight(_music, weight);
            // 初回だけシークする。次曲や2周目以降は通常の選曲・ループに戻す。
            if (_music.StartSample > 0)
            {
                _music.Source.timeSamples = _music.StartSample;
                _music.StartSample = 0;
            }
            _music.Source.Play();
            _music.Started = true;
        }

        /// <summary>
        ///     自動再生しない2D音源を専用の増幅経路に接続する。
        /// </summary>
        // Masterの補正、音源ごとの倍率、試聴モニターは変えず、バスの最終段だけを変更する。
        public static void SetVolumes(AudioMixer mixer, int music, int effects)
        {
            mixer.SetFloat("BgmVolume", Decibels(music));
            mixer.SetFloat("SeVolume", Decibels(effects));
            if (Current == null) return;
            Current.SyncMute(Current._music, true);
            Current.SyncMute(Current._outgoing, true);
            foreach (Voice voice in Current._effects) Current.SyncMute(voice, false);
        }

        private static float Decibels(int percent) =>
            percent <= 0 ? -80f : 20f * Mathf.Log10(Mathf.Min(percent, 100) * 0.01f);

        // -80dBの微小な残音も0%では止める。再生位置は保持する。
        private void SyncMute(Voice voice, bool music)
        {
            if (voice == null || !voice.Source) return;
            var output = music ? _bgmOutput : _seOutput;
            if (output && output.audioMixer.GetFloat(music ? "BgmVolume" : "SeVolume", out float db))
                voice.Source.mute = db <= -80f;
        }

        private Voice CreateVoice(AudioGroup group, int index)
        {
            GameObject child = new GameObject(group.name);
            child.transform.SetParent(transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.outputAudioMixerGroup = group.Category == AudioGroup.Kind.Bgm ? _bgmOutput : _seOutput;
            Voice voice = new Voice { Source = source };
            voice.Assign(group, index);
            SyncMute(voice, group.Category == AudioGroup.Kind.Bgm);
            return voice;
        }

        /// <summary>
        ///     +20 dBの専用経路に対して10分の1の入力を渡し、個別倍率を復元する。
        /// </summary>
        private void SetWeight(Voice voice, float weight)
        {
            voice.Weight = weight;
            float level = voice.Group.Category == AudioGroup.Kind.Bgm ? _bgmLevel.Value : _seLevel.Value;
            voice.Source.volume = Mathf.Clamp(voice.Gain, 0f, 10f) * 0.1f * weight * _monitor * level;
        }

        /// <summary>
        ///     比較対象の音だけを現在の再生位置で更新する。
        /// </summary>
        private void ApplyGain(Voice voice, AudioGroup group, AudioClip clip, float gain)
        {
            if (voice == null || voice.Group != group || voice.Clip != clip) return;
            voice.Gain = gain;
            SetWeight(voice, voice.Weight);
        }

        /// <summary>
        ///     再生を終えたSEを発音数から外し、Sourceを解放する。
        /// </summary>
        private void CollectEffects()
        {
            if (AudioListener.pause) return;
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                Voice voice = _effects[i];
                if (voice.IsLoop && voice.LoopLevel.Step(AudioSettings.dspTime))
                    SetWeight(voice, voice.LoopLevel.Value);

                bool fadedOut = voice.IsLoop && voice.LoopLevel.Target == 0f && voice.Weight <= 0f;
                if (!fadedOut && voice.Source.isPlaying) continue;
                Release(voice);
                _effects.RemoveAt(i);
            }
        }

        /// <summary>
        ///     発音を即時停止し、所有する子オブジェクトだけを破棄する。
        /// </summary>
        private static void Release(Voice voice)
        {
            if (voice == null || voice.Source == null) return;
            voice.Source.Stop();
            Destroy(voice.Source.gameObject);
        }

        /// <summary> ゲームの時間倍率に依存せず、現在の倍率から目標まで線形補間する。 </summary>
        private struct Fade
        {
            public float Value { get; private set; }
            public float Target { get; private set; }
            private float _from;
            private float _seconds;
            private double _start;

            public Fade(float initial) : this()
            {
                Value = Target = initial;
            }

            public void Begin(float target, float seconds)
            {
                _from = Value;
                Target = target;
                _start = AudioSettings.dspTime;
                _seconds = seconds;
                if (seconds <= 0f) Value = target;
            }

            public bool Step(double now)
            {
                if (Value == Target) return false;
                float t = (float)((now - _start) / _seconds);
                Value = t >= 1f ? Target : Mathf.Lerp(_from, Target, t);
                return true;
            }
        }

        /// <summary>
        ///     再生位置に関係するSourceと、個別ゲイン・フェード倍率を保持する。
        /// </summary>
        private sealed class Voice
        {
            public AudioSource Source;
            public AudioGroup Group;
            public AudioClip Clip;
            public float Gain;
            public float Weight;
            public bool Started;
            public int StartSample;
            public bool IsLoop;
            public Fade LoopLevel;
            public int Index;

            /// <summary>
            ///     設定から今回の音源と基準値を取得する。
            /// </summary>
            public void Assign(AudioGroup group, int index)
            {
                Group = group;
                Index = index;
                Clip = group.GetClip(index);
                Gain = group.GetGain(index);
                Source.clip = Clip;
            }
        }
    }
}
