using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Boss;

namespace Yamamoto.Tests
{
    /// <summary>
    /// 検証用。泣骸が攻撃していない時間と、位置取りに失敗した理由を記録する。
    /// 腕が壊れて苦しむ時間と、形態が進んだときの咆哮は「意図した停止」として分ける。
    /// </summary>
    public sealed class NakigaraAttackLog : MonoBehaviour
    {
        private const int Lines = 60;

        /// <summary>今、攻撃していない秒数。後隙の終わりから次の予兆まで。</summary>
        public float Idle { get; private set; }
        public float LongestIdle { get; private set; }
        public int Attacks { get; private set; }
        public int Misfires { get; private set; }
        public int Fails { get; private set; }
        /// <summary>新しいものほど後ろ。</summary>
        public IReadOnlyList<string> All => _lines;

        private readonly List<string> _lines = new List<string>();
        private NakigaraBrain _brain;
        private NakigaraPhase _phase;
        private float _clock;

        public void Watch(NakigaraBrain brain)
        {
            _brain = brain;
            brain.PhaseChanged += OnPhase;
            brain.ApproachFailed += attack =>
            {
                Fails++;
                Note($"{attack.Label} 位置取り失敗：{brain.FailReason}");
            };
            brain.Battle.StateChanged += _ => Clear();
        }

        private void Clear()
        {
            Idle = LongestIdle = _clock = 0f;
            Attacks = Misfires = Fails = 0;
            _lines.Clear();
        }

        private void OnPhase(NakigaraPhase phase)
        {
            if (phase == NakigaraPhase.Warning)
            {
                Attacks++;
                Note($"{_brain.Current.Label}　空き{Idle:0.0}秒{(_brain.IsFollowing ? "　連携" : "")}");
                Idle = 0f;
            }
            else if (phase == NakigaraPhase.Recovery && _brain.Misfired)
            {
                Misfires++;
                Note($"{_brain.Current.Label} 不発");
            }
            else if (phase == NakigaraPhase.Pain) Note($"苦しむ {_brain.PainSeconds:0.0}秒");
            _phase = phase;
        }

        private void Update()
        {
            if (_brain == null || _brain.Battle.State != BossState.Fighting) return;
            _clock += _brain.Delta;
            if (_phase != NakigaraPhase.Rest && _phase != NakigaraPhase.Approach) return;
            Idle += _brain.Delta;
            LongestIdle = Mathf.Max(LongestIdle, Idle);
        }

        private void Note(string text)
        {
            _lines.Add($"{_clock:0.0} 第{_brain.Battle.Form}形態 腕{_brain.ArmsLeft} {text}");
            if (_lines.Count > Lines) _lines.RemoveAt(0);
        }
    }
}
