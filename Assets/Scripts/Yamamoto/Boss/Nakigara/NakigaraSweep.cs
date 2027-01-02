using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 片腕薙ぎ払い。外側の斜め上から手を振り下ろし、シスターの足元を内側へ薙ぐ。普通のジャンプで避けられる。
    /// 第2形態からは、通り過ぎた場所で拳を握り、外側の斜め上へ裏拳を振り抜く。
    /// 裏拳はシスターがいた場所の頭より高い所を通るので、跳んで着地した人には当たらない。
    /// </summary>
    public sealed class NakigaraSweep : NakigaraAttack
    {
        private const NakigaraParts BothArms = NakigaraParts.LeftArm | NakigaraParts.RightArm;

        [Header("振り下ろし（予兆の始まりにシスターがいた足元から見た位置、ユニット）")]
        [SerializeField, Tooltip("振り始め。外側と上")] private Vector2 _start = new Vector2(3.4f, 4.2f);
        [SerializeField, Tooltip("外側のこの距離までに、足元の高さまで下りきる")] private float _lowFrom = 1.4f;
        [SerializeField, Tooltip("内側へ通り過ぎる距離")] private float _pass = 2.2f;
        [SerializeField, Min(0.1f), Tooltip("足元を薙ぐ判定の上端")] private float _lowTop = 1.1f;
        [SerializeField, Min(0.05f), Tooltip("手のひらの判定の半径")] private float _palmRadius = 0.45f;
        [SerializeField, Min(0.05f)] private float _downSeconds = 0.4f;
        [Header("裏拳")]
        [SerializeField, Range(1, 4), Tooltip("この形態から出す。4なら出さない")] private int _backForm = 2;
        [SerializeField, Tooltip("振り抜いた先。外側と上")] private Vector2 _end = new Vector2(4.2f, 3.6f);
        [SerializeField, Min(0.05f), Tooltip("拳の判定の半径")] private float _fistRadius = 0.5f;
        [SerializeField, Min(0.01f)] private float _backWarnSeconds = 0.45f;
        [SerializeField, Min(0.05f)] private float _backSeconds = 0.35f;
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("腕を振りかぶるとき")] private AudioGroup _raiseSe;
        [SerializeField, Tooltip("振り下ろし")] private AudioGroup _downSe;
        [SerializeField, Tooltip("拳を握るとき")] private AudioGroup _fistSe;
        [SerializeField, Tooltip("裏拳")] private AudioGroup _backSe;

        private readonly NakigaraPath _down = new NakigaraPath(), _back = new NakigaraPath();
        private NakigaraMark _mark;
        private NakigaraBlow _downBlow, _backBlow;
        private NakigaraParts _arm = NakigaraParts.RightArm;
        private float _rate;
        private bool _swings, _fist, _backStarted;
        private bool _pairs; // 頭の技に重ねているか。重ねている間は裏拳を出さない

        public override NakigaraParts Parts => _arm;
        protected override NakigaraParts SeenParts => _arm;
        private float Side => _arm == NakigaraParts.LeftArm ? -1f : 1f;

        private void Start() =>
            _mark = NakigaraMark.Create("薙ぎ払いの予告", GetComponent<NakigaraPose>().PaintMaterial, 2);

        public override bool IsUsable(NakigaraBrain boss) =>
            Weight > 0f && boss.Battle.Form >= FirstForm && boss.Working(BothArms) != NakigaraParts.None;

        // シスターが頭の右にいれば右腕、左にいれば左腕。その腕がなければ残った腕を使う。
        protected override void Prepare(NakigaraBrain boss, Vector2 head)
        {
            NakigaraParts natural = boss.Motion.ToLocal(head).x <= 0f ? NakigaraParts.RightArm : NakigaraParts.LeftArm;
            NakigaraParts working = boss.Working(BothArms);
            _arm = (working & natural) != 0 ? natural : working;
        }

        // 残った腕と反対側にシスターがいる場所からは、始めない。
        protected override bool IsClear(NakigaraBrain boss, Vector2 head) => boss.Motion.ToLocal(head).x * Side < 0.6f;

        public override bool UsesArms => true;
        protected override int StrongForm(NakigaraBrain boss) => boss.IsEasy ? 0 : _backForm;

        // 1回につき、使う腕の側の目を1回。
        public override void ListEyes(NakigaraBrain boss, List<NakigaraParts> order)
        {
            order.Add(_arm);
            if (!_pairs && StrongForm(boss) > 0 && boss.SkillForm >= StrongForm(boss)) order.Add(_arm);
        }

        public override void Aim(NakigaraBrain boss)
        {
            _pairs = false;
            Trace(boss);
            Raise(boss);
        }

        /// <summary>
        /// 頭の技に重ねて使う。手が通る道が全部、seconds 秒後まで画面に入っている腕を選ぶ。なければfalse。
        /// </summary>
        internal bool AimPair(NakigaraBrain boss, float seconds)
        {
            _pairs = true;
            NakigaraParts working = boss.Working(BothArms);
            NakigaraParts natural = boss.Motion.ToLocal(boss.Motion.Position).x <= 0f ? NakigaraParts.RightArm : NakigaraParts.LeftArm;
            foreach (var arm in new[] { natural, BothArms & ~natural })
            {
                if ((working & arm) == 0) continue;
                _arm = arm;
                Trace(boss);
                if (!IsPathVisible(boss, seconds)) continue;
                return true;
            }
            return false;
        }

        private bool IsPathVisible(NakigaraBrain boss, float seconds)
        {
            foreach (Vector2 point in _down.Points)
                if (!boss.StaysInView(point, seconds)) return false;
            return true;
        }

        /// <summary>重ねるときに、point にいると振り下ろしに当たるか。跳べば避けられるので、足元の道だけを調べる。</summary>
        internal bool Threatens(Vector2 point, float margin)
        {
            foreach (Vector2 near in _down.Points)
                if (Vector2.Distance(near, point) < _palmRadius + margin) return true;
            Vector2 low = _down.At(1f), start = _down.Points[_down.Points.Count - 2];
            return NakigaraAttack.DistanceTo(point, start, low) < _palmRadius + margin;
        }

        // 手が通る道を決める。
        private void Trace(NakigaraBrain boss)
        {
            _downBlow = new NakigaraBlow();
            _backBlow = new NakigaraBlow();
            _swings = _fist = _backStarted = false;
            _rate = 0f;

            // 跳んでいる最中に狙っても、軌道は下の床に合わせる。
            Vector2 up = boss.Motion.Up, outside = boss.Motion.Right * Side;
            float half = boss.SisterHalfHeight;
            float fall = boss.ClearLength(boss.Sister, -up, 0.05f, 5f);
            Vector2 feet = boss.Sister - up * (fall < 5f ? fall + 0.05f : half);

            float low = _lowTop - _palmRadius;
            _down.Clear();
            for (int i = 0; i <= 16; i++)
            {
                float turn = i / 16f * Mathf.PI * 0.5f;
                _down.Add(feet + outside * (_lowFrom + (_start.x - _lowFrom) * Mathf.Cos(turn)) +
                    up * (_start.y - (_start.y - low) * Mathf.Sin(turn)));
            }
            _down.Add(feet - outside * _pass + up * low);

            // 先に真上へ立ち上がり、それから外側へ抜ける。
            _back.Clear();
            for (int i = 0; i <= 20; i++)
            {
                float turn = i / 20f * Mathf.PI * 0.5f;
                _back.Add(feet + outside * (-_pass + (_end.x + _pass) * (1f - Mathf.Cos(turn))) +
                    up * (low + (_end.y - low) * Mathf.Sin(turn)));
            }
        }

        /// <summary>手を開いて振りかぶり始める。</summary>
        internal void Raise(NakigaraBrain boss)
        {
            boss.Pose.SetHand(_arm, NakigaraHand.Open);
            EnemyAudio.Play(_raiseSe);
        }

        private Vector2 Shoulder(NakigaraBrain boss) =>
            boss.Motion.Position + boss.Motion.FaceRight * (Side * 1.8f) + boss.Motion.FaceUp * 0.3f;

        public override void Warn(NakigaraBrain boss, float rate)
        {
            Vector2 raised = _down.At(0f) + boss.Motion.Up * (0.4f * Mathf.Sin(rate * Mathf.PI * 0.5f));
            boss.Motion.Reach(_arm, rate < 1f ? raised : _down.At(0f), Shoulder(boss), Mathf.Clamp01(rate * 2f));
            ShowMark(boss, _down, _palmRadius, Mathf.Lerp(0.5f, 1f, rate));
        }

        private void ShowMark(NakigaraBrain boss, NakigaraPath path, float radius, float strength)
        {
            _mark.Clear();
            _mark.Warning(path.Points, radius * 2f, boss.Zoom, strength);
            _mark.Apply();
        }

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            if (!_swings)
            {
                _swings = true;
                EnemyAudio.Play(_downSe);
            }
            if (elapsed < _downSeconds || !_fist && _rate < 1f)
            {
                Swing(boss, _down, elapsed / _downSeconds, _downBlow, _palmRadius);
                return false;
            }
            if (_pairs || boss.IsEasy || boss.SkillForm < _backForm && !_fist) return true;

            float time = elapsed - _downSeconds;
            if (!_fist) MakeFist(boss);
            if (time < _backWarnSeconds)
            {
                boss.Motion.Reach(_arm, _back.At(0f), Shoulder(boss));
                ShowMark(boss, _back, _fistRadius, Mathf.Lerp(0.6f, 1f, time / _backWarnSeconds));
                return false;
            }
            if (!_backStarted)
            {
                _backStarted = true;
                _rate = 0f;
                boss.Battle.SetWarning(false);
                EnemyAudio.Play(_backSe);
            }
            Swing(boss, _back, (time - _backWarnSeconds) / _backSeconds, _backBlow, _fistRadius);
            return _rate >= 1f;
        }

        private void MakeFist(NakigaraBrain boss)
        {
            _fist = true;
            Live = NakigaraParts.None;
            boss.Battle.SetWarning(true);
            boss.Pose.SetHand(_arm, NakigaraHand.Fist);
            EnemyAudio.Play(_fistSe);
        }

        // 前のフレームからの分を、曲線に沿って4つに分けて当てる。
        private void Swing(NakigaraBrain boss, NakigaraPath path, float rate, NakigaraBlow blow, float radius)
        {
            Live = _arm;
            float before = _rate;
            _rate = Mathf.Clamp01(rate);
            for (int i = 0; i < 4; i++)
            {
                Vector2 from = path.At(Mathf.Lerp(before, _rate, i / 4f));
                Vector2 to = path.At(Mathf.Lerp(before, _rate, (i + 1) / 4f));
                boss.Hit(blow, from, to, radius);
                boss.Miasma.Leave(blow, from, to, radius);
            }
            boss.Motion.Reach(_arm, path.At(_rate), Shoulder(boss));
            ShowMark(boss, path, radius, 0.6f);
        }

        // 使った腕の力が抜け、肩から垂れて揺れる。
        public override void Recover(NakigaraBrain boss, float rate)
        {
            if (boss.Working(_arm) == NakigaraParts.None) return;
            Vector2 last = _fist ? _back.At(_backStarted ? _rate : 0f) : _down.At(_rate);
            Vector2 shoulder = Shoulder(boss);
            float sway = Mathf.Sin(rate * Mathf.PI * 4f) * 0.6f * (1f - rate);
            Vector2 hang = shoulder - boss.Motion.Up * 3f + boss.Motion.Right * sway;
            boss.Pose.SetHand(_arm, NakigaraHand.Normal);
            boss.Motion.Reach(_arm, Vector2.Lerp(last, hang, Mathf.SmoothStep(0f, 1f, rate * 2.5f)), shoulder);
        }

        public override void Finish()
        {
            base.Finish();
            if (_mark != null) _mark.Hide();
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
