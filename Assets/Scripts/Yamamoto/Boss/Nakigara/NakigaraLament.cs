using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 慟哭。目を覆って震え、手を広げて絶叫しながら、両目から涙の弾を噴き上げる。形態が進むと必ず行う。
    /// 第2形態は涙だけ。第3形態は「涙 → 頭の叩きつけと台パン → 涙 → 台パン」を2回。
    /// 始めたときに両腕がなければ「涙 → 頭の叩きつけ」を2回。流れは始めに決め、途中で腕を失っても涙の数は変えない。
    /// 叩きつけは NakigaraJawDrop、涙の弾は NakigaraTears の処理を使う。
    /// </summary>
    [RequireComponent(typeof(NakigaraJawDrop), typeof(NakigaraTears))]
    public sealed class NakigaraLament : NakigaraAttack
    {
        private const NakigaraParts BothArms = NakigaraParts.LeftArm | NakigaraParts.RightArm;
        private const int TearsPerWave = 6; // 左右の目から3発ずつ
        private static readonly NakigaraParts[] Arms = { NakigaraParts.LeftArm, NakigaraParts.RightArm };

        private enum Act { Cry, Slam, Fists }
        private enum Step { Wait, Move, Warn, Strike }

        [Header("涙の数（1回に6発ずつ）")]
        [SerializeField, Min(6), Tooltip("第2形態")] private int _secondFormTears = 48;
        [SerializeField, Min(6), Tooltip("第3形態の、頭の叩きつけの前")] private int _firstTears = 24;
        [SerializeField, Min(6), Tooltip("第3形態の、2度目の台パンの前")] private int _againTears = 12;
        [SerializeField, Min(6), Tooltip("第3形態で、始めに両腕がないときの、叩きつけの前")] private int _noArmsTears = 48;
        [SerializeField, Min(1), Tooltip("第3形態で、流れをくり返す回数")] private int _sets = 2;
        [Header("噴き上げ（ユニット、秒）")]
        [SerializeField, Min(0.05f), Tooltip("次の6発までの秒数")] private float _interval = 0.65f;
        [SerializeField, Tooltip("上への速さの最小と最大")] private Vector2 _upSpeed = new Vector2(7.5f, 9.5f);
        [SerializeField, Tooltip("外側への速さ。片目の3発分")] private float[] _sideSpeeds = { 0f, 1.6f, 3.2f };
        [SerializeField, Min(0f), Tooltip("外側への速さのばらつき")] private float _sideRandom = 0.8f;
        [SerializeField, Min(0.1f), Tooltip("2回目からの、目を覆って震える秒数")] private float _coverSeconds = 0.8f;
        [SerializeField, Min(1), Tooltip("1回の絶叫で噴き上げる回数。絶叫のたびにトゲへヒビを入れる")] private int _wavesPerShout = 4;
        [Header("叩きつけ")]
        [SerializeField, Min(0.1f), Tooltip("落ちる場所の上へ移る秒数")] private float _moveSeconds = 0.55f;
        [SerializeField, Tooltip("落ち始める高さ。上から順に、頭が入る高さを使う")] private float[] _heights = { 4.5f, 3.6f, 2.8f };
        [Header("もう一度使えるまで（第3形態）")]
        [SerializeField, Tooltip("技が終わってからの秒数の最小と最大")] private Vector2 _wait = new Vector2(25f, 30f);
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("目を覆って嘆くとき")] private AudioGroup _crySe;
        [SerializeField, Tooltip("息を吸うとき")] private AudioGroup _breathSe;
        [SerializeField, Tooltip("絶叫")] private AudioGroup _roarSe;

        /// <summary>この技で、出し終えた涙の数と、出す予定の数。検証用。</summary>
        public int Fired { get; private set; }
        public int Planned { get; private set; }
        /// <summary>この技で、頭を叩きつけた回数、台パンに入った回数、床がなくて省いた回数。検証用。</summary>
        public int Slams { get; private set; }
        public int Pounds { get; private set; }
        public int Skipped { get; private set; }
        /// <summary>もう一度使えるまでの秒数。</summary>
        public float WaitLeft { get; private set; }
        /// <summary>最後に調べた、頭が落ちられる床。検証用。</summary>
        public IReadOnlyList<Vector2> Floors => _floors;

        private readonly List<(Act act, int tears)> _plan = new List<(Act, int)>();
        private readonly List<Vector2> _floors = new List<Vector2>();
        private readonly List<float> _floorHeights = new List<float>();
        private NakigaraBrain _boss;
        private NakigaraJawDrop _jaw;
        private NakigaraEyes _eyes;
        private int _now, _firedInAct;
        private float _time;             // 今の場面か段階に入ってからの秒数
        private Step _step;
        private Vector2 _moveFrom, _moveTo;
        private bool _running, _spread, _slammed, _breathed;

        public override NakigaraParts Parts => NakigaraParts.Head | BothArms;
        protected override NakigaraParts SeenParts => NakigaraParts.Head;
        protected override bool AllowsSide => true;
        public override bool KeepsGoing => true;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            _jaw = GetComponent<NakigaraJawDrop>();
            _eyes = GetComponent<NakigaraEyes>();
            GetComponent<BossBattle>().StateChanged += state =>
            {
                if (state != BossState.Waiting) return;
                WaitLeft = 0f;
                _jaw.ForgetFaces();
            };
        }

        private void Update() => WaitLeft = Mathf.Max(0f, WaitLeft - _boss.Delta);

        // 形態が進んだときは、これに関係なく NakigaraBrain が始める。腕技のすぐ後の追撃には使わない。
        public override bool IsUsable(NakigaraBrain boss) =>
            boss.Mode == NakigaraMode.Repeat ||
            boss.Battle.Form >= 3 && Weight > 0f && WaitLeft <= 0f && !boss.IsFollowing;

        public override void ListEyes(NakigaraBrain boss, List<NakigaraParts> order)
        {
            for (int i = 0; i < 3; i++) order.Add(BothArms);
        }

        // ---- 流れ ----

        public override void Aim(NakigaraBrain boss)
        {
            _plan.Clear();
            if (boss.SkillForm < 3) _plan.Add((Act.Cry, _secondFormTears));
            else
                for (int i = 0; i < _sets; i++)
                {
                    bool noArms = boss.ArmsLeft == 0;
                    _plan.Add((Act.Cry, noArms ? _noArmsTears : _firstTears));
                    _plan.Add((Act.Slam, 0));
                    if (noArms) continue;
                    _plan.Add((Act.Cry, _againTears));
                    _plan.Add((Act.Fists, 0));
                }
            Planned = 0;
            foreach (var scene in _plan) Planned += scene.tears;
            Fired = Slams = Pounds = Skipped = 0;
            _now = 0;
            _running = true;
            _slammed = false;
            Begin(boss);
            BeginCover(boss);
        }

        public override void Warn(NakigaraBrain boss, float rate)
        {
            Follow(boss);
            Cover(boss, rate * WarningSeconds, WarningSeconds);
        }

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            _time += boss.Delta;
            bool done = _plan[_now].act == Act.Cry ? StepCry(boss) : StepSlam(boss);
            // トゲの反撃で撃破されると、ここで技はもう終わっている。
            if (!_running || !done) return false;
            _now++;
            if (_now >= _plan.Count) return true;
            Begin(boss);
            if (_plan[_now].act == Act.Cry) BeginCover(boss);
            return false;
        }

        private void Begin(NakigaraBrain boss)
        {
            _time = 0f;
            _firedInAct = 0;
            _step = Step.Wait;
            _spread = false;
            // 落ちた場所に留まるのは、続けて台パンをするときだけ。
            if (_plan[_now].act == Act.Cry) _slammed &= _now + 1 < _plan.Count && _plan[_now + 1].act == Act.Fists;
            boss.Motion.HoldArms(BothArms);
        }

        // ---- 目を覆って震え、絶叫する ----

        private void BeginCover(NakigaraBrain boss)
        {
            _breathed = false;
            _eyes.Weeps = true;
            boss.Motion.FreeHead();
            boss.Pose.SetHand(BothArms, NakigaraHand.Normal);
            boss.Pose.CoverFace(true);
            boss.Sound.PlayAttack(_crySe);
            // 最初の点滅は、技の予兆として NakigaraBrain が光らせる。
            if (_now == 0) return;
            boss.Battle.SetWarning(true);
            boss.Cue.Flash(this, _coverSeconds);
        }

        // 漂わずに、ゆっくりシスターについていく。叩きつけた後は、落ちた場所の上に留まる。
        private void Follow(NakigaraBrain boss)
        {
            Vector2 point = boss.FollowPoint();
            if (_slammed) point = boss.ClampToView(_moveTo, NakigaraParts.Head, 0.5f);
            boss.Motion.GoTo(point);
        }

        private void Cover(NakigaraBrain boss, float time, float seconds)
        {
            float shake = Mathf.Sin(Time.time * 55f), rate = Mathf.Clamp01(time / 0.4f);
            foreach (var arm in Arms)
            {
                if (boss.Working(arm) == NakigaraParts.None) continue;
                Vector2 eye = _eyes.EyeCenter(arm == NakigaraParts.LeftArm);
                boss.Motion.Reach(arm, eye + boss.Motion.FaceRight * (shake * 0.05f), Shoulder(boss, arm), rate);
            }
            // 両腕がなければ、覆う代わりに俯く。
            boss.Pose.Drop = boss.ArmsLeft == 0 ? 0.5f * rate : 0.1f * rate;
            boss.Pose.Tilt = shake * 2.5f * rate + (boss.ArmsLeft == 0 ? 14f * rate : 0f);
            boss.Pose.Jaw = -0.5f * rate;
            if (_breathed || time < seconds - 0.4f) return;
            _breathed = true;
            boss.Sound.PlayAttack(_breathSe);
        }

        private bool StepCry(NakigaraBrain boss)
        {
            Follow(boss);
            float cover = _now == 0 ? 0f : _coverSeconds; // 最初は、技の予兆で覆い終わっている
            if (_time < cover)
            {
                Cover(boss, _time, cover);
                return false;
            }
            float time = _time - cover;
            if (!_spread)
            {
                _spread = true;
                boss.Battle.SetWarning(false);
                boss.Motion.HoldArms(BothArms);
                boss.Pose.SetHand(BothArms, NakigaraHand.Open);
                boss.Pose.CoverFace(false);
            }
            SpreadArms(boss, time);
            boss.Pose.Drop = 0f;
            boss.Pose.Jaw = 0.85f + 0.15f * Mathf.Sin(time * 40f);
            boss.Pose.Tilt = Mathf.Sin(time * 60f) * 2.5f;
            int waves = _plan[_now].tears / TearsPerWave;
            while (_firedInAct < waves && time >= _firedInAct * _interval)
            {
                if (_firedInAct % _wavesPerShout == 0) Shout(boss, Mathf.Min(_wavesPerShout, waves - _firedInAct));
                Spout(boss);
                _firedInAct++;
            }
            if (time < waves * _interval) return false;
            boss.Pose.Jaw = 0f;
            boss.Pose.Tilt = 0f;
            _eyes.Weeps = false;
            return true;
        }

        // 絶叫。通常視界のトゲにヒビを入れる。波紋は見た目だけで、当たらない。
        private void Shout(NakigaraBrain boss, int waves)
        {
            boss.Spikes.CrackInView();
            GetComponent<NakigaraShout>().Play(waves * _interval);
            boss.Sound.PlayAttack(_roarSe);
        }

        private void Spout(NakigaraBrain boss)
        {
            // 口元のゆがみをくり返す。見た目だけ。
            boss.Waves.Warp.AddPulse(boss.Pose.MouthAt(boss.Motion.Position), 3f, _interval * 0.8f, 1.5f);
            Vector2 up = -boss.Gravity, right = new Vector2(up.y, -up.x);
            for (int eye = 0; eye < 2; eye++)
            {
                Vector2 from = _eyes.EyeCenter(eye == 0);
                foreach (float speed in _sideSpeeds)
                {
                    float side = (speed + Random.Range(-_sideRandom, _sideRandom)) * (eye == 0 ? -1f : 1f);
                    boss.Tears.Launch(from, up * Random.Range(_upSpeed.x, _upSpeed.y) + right * side);
                    Fired++;
                }
            }
        }

        private void SpreadArms(NakigaraBrain boss, float time)
        {
            float shake = Mathf.Sin(Time.time * 50f) * 0.06f;
            Vector2 head = boss.Motion.Position, right = boss.Motion.FaceRight, up = boss.Motion.FaceUp;
            foreach (var arm in Arms)
                boss.Motion.Reach(boss.Working(arm), head + right * (SideOf(arm) * 4.6f) + up * (1.2f + shake),
                    Shoulder(boss, arm), Mathf.Clamp01(time / 0.25f));
        }

        private static float SideOf(NakigaraParts arm) => arm == NakigaraParts.LeftArm ? -1f : 1f;

        private static Vector2 Shoulder(NakigaraBrain boss, NakigaraParts arm) =>
            boss.Motion.Position + boss.Motion.FaceRight * (SideOf(arm) * 1.9f) + boss.Motion.FaceUp * 0.2f;

        // 腕を肩から垂らす。
        private static void HangArms(NakigaraBrain boss, float rate)
        {
            foreach (var arm in Arms)
            {
                Vector2 shoulder = Shoulder(boss, arm);
                boss.Motion.Reach(boss.Working(arm), shoulder - boss.Motion.Up * 3f, shoulder, rate);
            }
        }

        // ---- 叩きつけ ----

        private bool StepSlam(NakigaraBrain boss)
        {
            bool fistsOnly = _plan[_now].act == Act.Fists;
            switch (_step)
            {
                case Step.Wait:
                    if (fistsOnly && boss.ArmsLeft == 0) return true; // 途中で両腕を失った
                    Follow(boss);
                    HangArms(boss, Mathf.Clamp01(_time / 0.3f));
                    // 重力の回転が終わり、顔がまっすぐになってから、新しい重力で狙う。待つのは最長1秒。
                    bool ready = !boss.IsTurning && Vector2.Dot(boss.Motion.FaceUp, boss.Motion.Up) > 0.995f;
                    if (!ready && _time < 1f) return false;
                    if (!ready) boss.Motion.TurnHead(Mathf.Atan2(boss.Motion.Right.y, boss.Motion.Right.x) * Mathf.Rad2Deg);
                    if (fistsOnly ? !AimFists(boss) : !AimSlam(boss))
                    {
                        Skipped++;
                        return true; // 叩く所がなければ、省いて次へ進む
                    }
                    return false;

                case Step.Move:
                    float rate = Mathf.Clamp01(_time / _moveSeconds);
                    boss.Pose.Jaw = -rate;
                    boss.Motion.Place(NakigaraParts.Head, Vector2.Lerp(_moveFrom, _moveTo, Mathf.SmoothStep(0f, 1f, rate)));
                    HangArms(boss, 1f);
                    _jaw.MarkLanding(boss);
                    if (rate >= 1f) Change(Step.Warn);
                    return false;

                case Step.Warn:
                    HangArms(boss, 1f);
                    _jaw.Warn(boss, Mathf.Clamp01(_time / _jaw.WarningSeconds));
                    if (_time < _jaw.WarningSeconds) return false;
                    boss.Battle.SetWarning(false);
                    BeginStrike(boss);
                    return false;

                default:
                    bool done = _jaw.Strike(boss, _time);
                    if (!_running) return false;
                    Live = _jaw.Live;
                    if (!done) return false;
                    _jaw.Finish();
                    boss.Battle.SetWarning(false);
                    // 続けて台パンをするときは、落ちた場所の少し上へ浮く。
                    _slammed = !fistsOnly;
                    _moveTo = boss.Motion.Position + boss.Motion.Up * 1.6f;
                    return true;
            }
        }

        private void Change(Step step)
        {
            _step = step;
            _time = 0f;
        }

        private void BeginStrike(NakigaraBrain boss)
        {
            boss.Motion.HoldArms(BothArms);
            Change(Step.Strike);
        }

        // 画面の中の、頭が落ちられる床から1つ選ぶ。
        private bool AimSlam(NakigaraBrain boss)
        {
            FindFloors(boss);
            if (_floors.Count == 0) return false;
            int pick = Random.Range(0, _floors.Count);
            Slams++;
            boss.Motion.Hold(NakigaraParts.Head);
            _moveFrom = boss.Motion.Position;
            _moveTo = _floors[pick] + boss.Motion.Up * _floorHeights[pick];
            _jaw.AimAt(boss, _floors[pick], _moveTo);
            boss.Battle.SetWarning(true);
            boss.Cue.Flash(_jaw, _moveSeconds + _jaw.WarningSeconds);
            Change(Step.Move);
            return true;
        }

        // 頭は今の場所のまま、画面の中の床・天井・壁を拳で叩く。
        private bool AimFists(NakigaraBrain boss)
        {
            boss.Motion.Hold(NakigaraParts.Head);
            if (!_jaw.AimFists(boss))
            {
                boss.Motion.FreeHead();
                return false;
            }
            Pounds++;
            boss.Battle.SetWarning(true);
            boss.Cue.Flash(_jaw, 0.5f);
            BeginStrike(boss);
            return true;
        }

        // 今の重力で見た画面の中を、左から右へ、上から下へ調べて、頭が落ちられる床を全部集める。
        private void FindFloors(NakigaraBrain boss)
        {
            const float Across = 0.5f, Down = 0.25f;
            _floors.Clear();
            _floorHeights.Clear();
            Vector2 up = boss.Motion.Up, right = boss.Motion.Right;
            float seconds = _moveSeconds + _jaw.WarningSeconds + 0.3f; // 着弾まで画面に残る床だけにする
            float edge = boss.Motion.HalfSizeOf(NakigaraParts.Head).x, width = boss.View.Width * 0.5f - edge;
            for (float x = -width; x <= width; x += Across)
            {
                Vector2 top = boss.View.CenterPosition + right * x + up * (boss.View.Height * 0.5f);
                for (float moved = 0f; moved < boss.View.Height; moved += Down)
                {
                    Vector2 from = top - up * moved;
                    if (boss.IsWall(from)) continue;
                    if (!boss.FindWall(from, -up, boss.View.Height - moved, out Vector2 floor, out Vector2 normal, true)) break;
                    moved += Vector2.Distance(from, floor);
                    if (Vector2.Dot(normal, up) < 0.9f || !boss.StaysInView(floor + up * 0.1f, seconds)) continue;
                    if (!FindHeight(boss, floor, up, out float height)) continue;
                    _floors.Add(floor);
                    _floorHeights.Add(height);
                }
            }
        }

        private bool FindHeight(NakigaraBrain boss, Vector2 floor, Vector2 up, out float height)
        {
            foreach (float wanted in _heights)
            {
                height = wanted;
                Vector2 head = floor + up * wanted;
                if (!boss.IsInNormalView(head) || boss.IsWall(head)) continue;
                if (boss.ClearLength(head, -up, 0.6f, 60f, true) >= wanted - 0.8f) return true;
            }
            height = 0f;
            return false;
        }

        // ---- 終わり ----

        // 力尽きて頭を垂れる。画面から外れないように、灯の動きにだけ合わせる。
        public override void Recover(NakigaraBrain boss, float rate)
        {
            float down = Mathf.Clamp01(rate * 6f) * Mathf.Clamp01((1f - rate) * 8f);
            boss.Motion.GoTo(boss.ClampToView(boss.Motion.Position, NakigaraParts.Head, 0.5f));
            boss.Pose.SetHand(BothArms, NakigaraHand.Normal);
            boss.Pose.Drop = 0.6f * down;
            boss.Pose.Tilt = (12f + 2f * Mathf.Sin(rate * 20f)) * down;
            boss.Pose.Jaw = 0.35f * down;
            HangArms(boss, Mathf.Clamp01(rate * 6f));
        }

        public override void StopParts(NakigaraParts parts)
        {
            base.StopParts(parts);
            _jaw.StopParts(parts);
        }

        public override void Finish()
        {
            base.Finish();
            if (!_running) return;
            _running = false;
            _jaw.Finish();
            _eyes.Weeps = false;
            _boss.Pose.CoverFace(false);
            WaitLeft = RecoverySeconds + Random.Range(_wait.x, _wait.y); // 後の隙が終わってから数える
            _boss.Motion.HoldArms(BothArms);
            _boss.Motion.FreeHead();
        }
    }
}
