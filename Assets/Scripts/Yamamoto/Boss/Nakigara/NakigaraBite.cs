using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 噛みつき。顎を開いて少し引き、予兆の始まりにシスターがいた場所へまっすぐ突進する。
    /// 第2形態からは、顎を閉じて間合いを取り直し、狙い直してもう1回突進する。
    /// 当たるのは、開いた口から顎の先までだけ。
    /// </summary>
    public sealed class NakigaraBite : NakigaraAttack
    {
        private enum Step { Dash, Close, Again }

        [Header("突進（ユニット、毎秒）")]
        [SerializeField, Min(0f), Tooltip("予兆の間に引く距離")] private float _pullBack = 0.7f;
        [SerializeField, Min(0.1f)] private float _speed = 18f;
        [SerializeField, Min(0f), Tooltip("狙った場所を通り過ぎる距離")] private float _past = 1.5f;
        [SerializeField, Min(0.1f), Tooltip("口と顎先の判定の半径")] private float _radius = 0.5f;
        [Header("2撃目")]
        [SerializeField, Range(1, 4), Tooltip("この形態から2撃目を出す。4なら出さない")] private int _secondForm = 2;
        [SerializeField, Min(0.01f), Tooltip("顎を閉じて間合いを取り直す秒数")] private float _closeSeconds = 0.3f;
        [SerializeField, Min(0.01f), Tooltip("2回目の予兆の秒数")] private float _againSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("口がこれより近ければ離れる距離")] private float _keepDistance = 3.5f;
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("顎を開くとき。2撃目も鳴る")] private AudioGroup _openSe;
        [SerializeField, Tooltip("突進の始まり")] private AudioGroup _dashSe;
        [SerializeField, Tooltip("顎を閉じるとき")] private AudioGroup _closeSe;

        private NakigaraMark _mark;
        private NakigaraBlow _blow;
        private Step _step;
        private Vector2 _from, _direction, _bodyFrom, _bodyTo;
        private float _stepStart, _dashSeconds, _width;
        private bool _started, _second;

        private readonly Vector2[] _line = new Vector2[2];

        private void Start() =>
            _mark = NakigaraMark.Create("噛みつきの予告", GetComponent<NakigaraPose>().PaintMaterial, 2);

        protected override bool AllowsSide => true;
        public override bool AllowsPair => true;
        public override bool Threatens(Vector2 point, float margin) =>
            DistanceTo(point, _line[0], _line[1]) < _width * 0.5f + margin;
        protected override int StrongForm(NakigaraBrain boss) => boss.IsEasy ? 0 : _secondForm;

        public override void ListEyes(NakigaraBrain boss, List<NakigaraParts> order)
        {
            order.Add(NakigaraParts.BothArms);
            if (!boss.IsEasy && boss.SkillForm >= _secondForm) order.Add(NakigaraParts.BothArms);
        }

        public override void Aim(NakigaraBrain boss)
        {
            _started = _second = false;
            TakeAim(boss, boss.Motion.HoldPoint);
        }

        // 口と顎先のまん中が、今のシスターの場所を通るように決める。
        private void TakeAim(NakigaraBrain boss, Vector2 head)
        {
            Vector2 mouth = boss.Pose.MouthAt(head), chin = boss.Pose.ChinAt(head);
            Vector2 middle = (mouth + chin) * 0.5f, way = boss.Sister - middle;
            _direction = way.sqrMagnitude > 0.01f ? way.normalized : -boss.Motion.FaceUp;
            _from = head - _direction * _pullBack;
            float length = _pullBack + way.magnitude + _past;
            _dashSeconds = length / _speed;
            _blow = new NakigaraBlow();

            // 予告の帯は、判定が通る範囲と同じ太さと長さにする。
            Vector2 mouthToChin = chin - mouth, side = new Vector2(-_direction.y, _direction.x);
            Vector2 start = middle - _direction * _pullBack;
            float ahead = Mathf.Abs(Vector2.Dot(mouthToChin, _direction)) * 0.5f + _radius;
            _line[0] = start - _direction * ahead;
            _line[1] = start + _direction * (length + ahead);
            _width = Mathf.Abs(Vector2.Dot(mouthToChin, side)) + _radius * 2f;
            boss.Sound.PlayAttack(_openSe);
        }

        public override void Warn(NakigaraBrain boss, float rate)
        {
            boss.Pose.Jaw = 1f;
            Vector2 head = _from + _direction * _pullBack; // 引く前の場所
            boss.Motion.Place(NakigaraParts.Head, Vector2.Lerp(head, _from, Mathf.SmoothStep(0f, 1f, rate)));
            ShowMark(boss, Mathf.Lerp(0.5f, 1f, rate));
        }

        private void ShowMark(NakigaraBrain boss, float strength)
        {
            _mark.Clear();
            _mark.Warning(_line, _width, boss.Zoom, strength);
            _mark.Apply();
        }

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            if (!_started)
            {
                _started = true;
                Begin(Step.Dash, 0f, boss);
            }
            float time = elapsed - _stepStart;
            switch (_step)
            {
                case Step.Dash:
                    Dash(boss, time);
                    if (time < _dashSeconds) return false;
                    Live = NakigaraParts.None;
                    _mark.Hide();
                    boss.Pose.Jaw = -1f;
                    EnemyAudio.Play(_closeSe);
                    if (_second || boss.IsEasy || boss.SkillForm < _secondForm) return true;
                    Begin(Step.Close, elapsed, boss);
                    return false;

                case Step.Close:
                    float rate = Mathf.SmoothStep(0f, 1f, time / _closeSeconds);
                    boss.Motion.Place(NakigaraParts.Head, Vector2.Lerp(_bodyFrom, _bodyTo, rate));
                    if (time >= _closeSeconds) Begin(Step.Again, elapsed, boss);
                    return false;

                default:
                    Warn(boss, Mathf.Clamp01(time / _againSeconds));
                    if (time >= _againSeconds) Begin(Step.Dash, elapsed, boss);
                    return false;
            }
        }

        private void Begin(Step step, float now, NakigaraBrain boss)
        {
            _step = step;
            _stepStart = now;
            boss.Battle.SetWarning(step == Step.Again);
            _bodyFrom = boss.Motion.Position;
            if (step == Step.Dash)
            {
                Live = NakigaraParts.Head;
                EnemyAudio.Play(_dashSe);
            }
            else if (step == Step.Close) _bodyTo = BackAway(boss);
            else
            {
                _second = true;
                TakeAim(boss, boss.Motion.Position);
            }
        }

        // 口がシスターに近すぎるときだけ、上寄りの方向へ離れる。
        private Vector2 BackAway(NakigaraBrain boss)
        {
            Vector2 head = boss.Motion.Position;
            Vector2 middle = (boss.Pose.MouthAt(head) + boss.Pose.ChinAt(head)) * 0.5f;
            Vector2 away = middle - boss.Sister;
            if (away.magnitude >= _keepDistance) return head;
            float side = Vector2.Dot(away, boss.Motion.Right) >= 0f ? 1f : -1f;
            Vector2 wanted = (boss.Motion.Right * side + boss.Motion.Up).normalized * _keepDistance;
            return boss.ClampToView(head - middle + boss.Sister + wanted, NakigaraParts.Head, _againSeconds);
        }

        private void Dash(NakigaraBrain boss, float time)
        {
            Vector2 before = boss.Motion.Position;
            Vector2 head = _from + _direction * (_speed * Mathf.Min(time, _dashSeconds));
            boss.Motion.Place(NakigaraParts.Head, head);
            ShowMark(boss, 0.6f);
            if ((Live & NakigaraParts.Head) == 0) return;
            for (int i = 0; i <= 2; i++)
            {
                Vector2 point = Vector2.Lerp(boss.Pose.MouthAt(Vector2.zero), boss.Pose.ChinAt(Vector2.zero), i * 0.5f);
                boss.Hit(_blow, before + point, head + point, _radius);
                boss.Walls.Smash(before + point, head + point, _radius);
            }
        }

        // 顎を閉じたまま、頭が左右に揺れて収まる。
        public override void Recover(NakigaraBrain boss, float rate)
        {
            boss.Pose.Jaw = -1f;
            boss.Pose.Tilt = Mathf.Sin(rate * Mathf.PI * 6f) * 9f * (1f - rate);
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
