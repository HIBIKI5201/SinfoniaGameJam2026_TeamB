using System;
using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸の音のうち、途中で止めることがある音を鳴らす。すぐ終わる短い音は EnemyAudio.Play をそのまま使う。
    /// 長い音源は、一覧で決めた秒数だけ鳴らす。元の音源は変えない。
    /// 音量、同時に鳴る数、最短間隔は AudioGroup で決める。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossBattle))]
    public sealed class NakigaraSound : MonoBehaviour
    {
        [Serializable]
        private struct Cut
        {
            public AudioGroup group;
            [Min(0.05f), Tooltip("頭から鳴らす秒数")] public float seconds;
            [Min(0f), Tooltip("その後、小さくして消すまでの秒数")] public float fade;
        }

        [SerializeField, Tooltip("途中で切る音。ここにない音は最後まで鳴る")] private Cut[] _cuts = Array.Empty<Cut>();

        private readonly HashSet<AudioGroup> _attackSounds = new HashSet<AudioGroup>(); // 技をやめたら止める
        private readonly HashSet<AudioGroup> _sounds = new HashSet<AudioGroup>();       // 戦いが終わったら止める
        // 切る音と、小さくし始める時刻。音はゲームの時間が止まっても進むので、実時間で数える。
        private readonly Dictionary<AudioGroup, float> _endTimes = new Dictionary<AudioGroup, float>();

        private void Awake() => GetComponent<BossBattle>().StateChanged += OnStateChanged;

        private void OnStateChanged(BossState state)
        {
            if (state != BossState.Fighting) StopAll();
        }

        private void OnDisable() => StopAll();

        /// <summary>技の音。腕の破壊などで技を途中でやめると、音も止まる。</summary>
        public void PlayAttack(AudioGroup group)
        {
            if (group == null) return;
            _attackSounds.Add(group);
            Play(group);
        }

        /// <summary>技と関係のない音。戦いが終わると止まる。</summary>
        public void Play(AudioGroup group)
        {
            if (group == null) return;
            _sounds.Add(group);
            foreach (var cut in _cuts)
            {
                if (cut.group != group) continue;
                if (EnemyAudio.StartLoop(group)) _endTimes[group] = Time.unscaledTime + cut.seconds;
                return;
            }
            EnemyAudio.Play(group);
        }

        /// <summary>技を途中でやめたとき、その技の音を止める。</summary>
        public void StopAttack()
        {
            foreach (var group in _attackSounds) Stop(group);
            _attackSounds.Clear();
        }

        private void StopAll()
        {
            foreach (var group in _sounds) Stop(group);
            _sounds.Clear();
            _attackSounds.Clear();
        }

        private void Stop(AudioGroup group)
        {
            _endTimes.Remove(group);
            EnemyAudio.Stop(group);
        }

        private void Update()
        {
            foreach (var cut in _cuts)
            {
                if (cut.group == null || !_endTimes.TryGetValue(cut.group, out float end) || Time.unscaledTime < end) continue;
                _endTimes.Remove(cut.group);
                EnemyAudio.EndLoop(cut.group, cut.fade);
            }
        }
    }
}
