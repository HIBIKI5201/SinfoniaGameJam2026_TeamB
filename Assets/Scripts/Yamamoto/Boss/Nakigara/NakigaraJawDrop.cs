using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 顎落下。シスターの真上で浮き上がり、顎を閉じた頭ごと落ちる。着弾した場所から左右へ衝撃波が走る。
    /// 第3形態は、1秒後に残っている腕を同時に叩きつける（台パン）。やさしい難易度では台パンをしない。
    /// 刺さっているトゲを顎や拳で直接叩くと、叩いた側が傷つく。
    /// </summary>
    public sealed class NakigaraJawDrop : NakigaraAttack
    {
        private const NakigaraParts BothArms = NakigaraParts.LeftArm | NakigaraParts.RightArm;
        private const float FloorSearch = 8f; // シスターの足元の床を探す長さ

        [Header("顎（ユニット、秒）")]
        [SerializeField, Min(0f), Tooltip("予兆の間に浮き上がる高さ")] private float _rise = 1f;
        [SerializeField, Min(1f), Tooltip("落ちる速さ")] private float _speed = 22f;
        [SerializeField, Min(0.1f), Tooltip("直撃の判定の半径")] private float _radius = 0.8f;
        [SerializeField, Min(0f), Tooltip("顎先が床に刺さる深さ")] private float _sink = 0.35f;
        [Header("台パン")]
        [SerializeField, Range(1, 4), Tooltip("この形態から行う。4なら行わない")] private int _fistForm = 3;
        [SerializeField, Min(0.5f), Tooltip("顎の着弾から、先の拳の着弾までの秒数")] private float _fistSeconds = 0.8f;
        [SerializeField, Min(0f), Tooltip("先の拳から、後の拳の着弾までの秒数")] private float _secondDelay = 0.18f;
        [SerializeField, Min(0.5f), Tooltip("顎から左右に離れる距離")] private float _fistSide = 3f;
        [SerializeField, Min(0.5f), Tooltip("拳を振り上げる高さ。頭より高くする")] private float _fistHeight = 4.5f;
        [SerializeField, Tooltip("手を開いて広げる場所。拳の場所からさらに外側と、床からの高さ")] private Vector2 _openAt = new Vector2(1.6f, 2.3f);
        [SerializeField, Min(0.05f), Tooltip("振り下ろす秒数。だんだん速くなる")] private float _slamSeconds = 0.2f;
        [SerializeField, Min(0f), Tooltip("振り上げてから、振り下ろすまで止まる秒数")] private float _stopSeconds = 0.13f;
        [SerializeField, Min(0.1f), Tooltip("拳の判定の半径")] private float _fistRadius = 0.5f;
        [Header("着弾")]
        [SerializeField, Tooltip("画面の振動の大きさ（ユニット）と秒数")] private Vector2 _quake = new Vector2(0.16f, 0.22f);
        [SerializeField, Min(0), Tooltip("砂埃と石片の数")] private int _dust = 34;
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("浮き上がるとき")] private AudioGroup _riseSe;
        [SerializeField, Tooltip("落ち始め")] private AudioGroup _fallSe;
        [SerializeField, Tooltip("顎の着弾")] private AudioGroup _landSe;
        [SerializeField, Tooltip("拳を振り上げるとき")] private AudioGroup _raiseSe;
        [SerializeField, Tooltip("拳の着弾")] private AudioGroup _fistSe;

        private sealed class Fist
        {
            public NakigaraParts Arm;
            public BossPart Part;
            public Vector2 Floor, Up;     // 叩く点と、面から離れる向き。慟哭では、天井や壁のこともある
            public Vector2 Open, Palm;    // 手を開いて構える場所と、今の手のひら
            public float Height;          // 振り上げる高さ
            public bool FromHead;         // 頭の横の肩から腕を伸ばすか
            public bool Lands;            // 足場があるか
            public float LandTime;        // 顎の着弾から何秒後に叩くか
            public bool Opened, Landed;
            public NakigaraBlow Blow;
            public NakigaraWavePath[] Paths;
        }

        private readonly Fist[] _hands = { new Fist(), new Fist() };
        private readonly Vector2[] _line = new Vector2[2];
        private NakigaraMark _mark;
        private NakigaraBlow _blow;
        private NakigaraParts _fists;
        private Vector2 _up, _right, _floor, _from, _top, _bottom; // 床の着弾点と、頭の動く場所
        private NakigaraWavePath[] _paths;
        private float _landTime, _fistTime;
        private int _walls;
        private readonly NakigaraFistSpots _spots = new NakigaraFistSpots();
        private readonly List<Vector2> _running = new List<Vector2>();
        private bool _picksSpots; // 慟哭の台パン。頭が落ちてから、画面の中の床・天井・壁を選んで叩く
        private bool _falls, _landed;

        /// <summary>慟哭の台パンで、最後に調べた候補と選んだ場所。検証用。</summary>
        public NakigaraFistSpots Spots => _spots;

        public override NakigaraParts Parts => NakigaraParts.Head | _fists;
        protected override NakigaraParts SeenParts => NakigaraParts.Head;

        private void Start() =>
            _mark = NakigaraMark.Create("顎落下の予告", GetComponent<NakigaraPose>().PaintMaterial, 2);

        protected override int StrongForm(NakigaraBrain boss) => boss.IsEasy ? 0 : _fistForm;

        // 顎で両目。台パンがあれば、続けて叩く順に片目ずつ。
        public override void ListEyes(NakigaraBrain boss, List<NakigaraParts> order)
        {
            if (!_landed) order.Add(BothArms); // 慟哭の台パンは、頭の着弾の後に拳だけを知らせる
            foreach (var fist in _hands)
                if (fist.Lands) order.Add(fist.Arm);
        }

        protected override bool IsClear(NakigaraBrain boss, Vector2 head) => HasPath(boss, head);

        public override bool CanStartHere(NakigaraBrain boss)
        {
            _fists = boss.IsEasy || boss.Battle.Form < _fistForm ? NakigaraParts.None : boss.Working(BothArms);
            // 顔が傾いている間は、まっすぐ落ちられない。
            return Vector2.Dot(boss.Motion.FaceUp, boss.Motion.Up) > 0.995f && !boss.IsTurning &&
                base.CanStartHere(boss);
        }

        // シスターの足元の床まで、顎が石に当たらずに落ちられるか。
        private bool HasPath(NakigaraBrain boss, Vector2 head)
        {
            Vector2 up = boss.Motion.Up;
            if (!FindFloor(boss, boss.Sister, up, FloorSearch, out Vector2 floor)) return false;
            float height = Vector2.Dot(head - floor, up);
            Vector2 start = floor + up * height;
            return !boss.IsWall(start) && !boss.IsWall(start + up * _rise) &&
                boss.ClearLength(start, -up, _radius * 0.8f, 60f, true) >= height - _radius - 0.1f;
        }

        // 子供スケルトンの壁は床に数えない。顎は壁を壊しながら、下の石まで落ちる。
        internal static bool FindFloor(NakigaraBrain boss, Vector2 from, Vector2 up, float length, out Vector2 floor)
        {
            bool found = boss.FindWall(from, -up, length, out floor, out Vector2 normal, true);
            return found && Vector2.Dot(normal, up) > 0.9f;
        }

        public override void Aim(NakigaraBrain boss)
        {
            Vector2 up = boss.Motion.Up;
            if (!FindFloor(boss, boss.Sister, up, FloorSearch, out Vector2 floor)) floor = boss.Sister - up * boss.SisterHalfHeight;
            _picksSpots = false;
            Plan(boss, floor, boss.Motion.HoldPoint);
            SetFloorFists(boss);
            EnemyAudio.Play(_riseSe);
        }

        /// <summary>慟哭から使う。head から floor へ落ちる用意をする。続けて叩く場所は、落ちてから選ぶ。</summary>
        internal void AimAt(NakigaraBrain boss, Vector2 floor, Vector2 head)
        {
            _picksSpots = true;
            _fists = NakigaraParts.None;
            Plan(boss, floor, head);
        }

        /// <summary>慟哭から使う。頭は今の場所のまま、拳だけで叩く用意をする。叩ける場所がなければfalse。</summary>
        internal bool AimFists(NakigaraBrain boss)
        {
            _picksSpots = true;
            Plan(boss, boss.Motion.Position, boss.Motion.Position);
            _bottom = boss.Motion.Position;
            _landed = true;
            _landTime = 0f;
            return PickSpots(boss);
        }

        /// <summary>落ちる場所だけを先に見せる。頭はまだ動かさない。</summary>
        internal void MarkLanding(NakigaraBrain boss)
        {
            _mark.Clear();
            MarkColumn(boss, _floor, _up, boss.Pose.ClosedChinAt(_top), _radius, 0.45f);
            _mark.Apply();
        }

        /// <summary>戦いのやり直しのときに呼ぶ。慟哭の台パンで、直前に叩いた面を忘れる。</summary>
        internal void ForgetFaces() => _spots.Forget();

        // 頭が落ちる場所を決める。ここから後は、重力が変わっても動かさない。
        private void Plan(NakigaraBrain boss, Vector2 floor, Vector2 head)
        {
            _blow = new NakigaraBlow();
            _falls = _landed = false;
            _fistTime = 0f;
            _paths = null;
            _up = boss.Motion.Up;
            _right = boss.Motion.Right;
            _floor = floor;
            _from = head;
            _top = _floor + _up * (Vector2.Dot(_from - _floor, _up) + _rise);
            // 顎先が、床から少し沈んだ所で止まるときの頭の場所。
            _bottom = _floor - _up * _sink - (boss.Pose.ClosedChinAt(_from) - _from);
            // 先に叩く腕は毎回変わる。目の予告も同じ順番になる。
            bool leftFirst = Random.value < 0.5f;
            Clear(_hands[leftFirst ? 0 : 1], NakigaraParts.LeftArm, boss.Motion.LeftArm);
            Clear(_hands[leftFirst ? 1 : 0], NakigaraParts.RightArm, boss.Motion.RightArm);
        }

        private static void Clear(Fist fist, NakigaraParts arm, NakigaraArm body)
        {
            fist.Arm = arm;
            fist.Part = body.Part;
            fist.Blow = new NakigaraBlow();
            fist.Opened = fist.Landed = fist.Lands = false;
        }

        // 先の拳、後の拳の順に、叩く時刻を決める。
        private void SetTimes()
        {
            float time = _fistSeconds;
            foreach (var fist in _hands)
            {
                if (!fist.Lands) continue;
                fist.LandTime = time;
                time += _secondDelay;
            }
        }

        // 通常の台パン。顎の左右の床に足場があれば、残っている腕で叩く。
        private void SetFloorFists(NakigaraBrain boss)
        {
            foreach (var fist in _hands)
            {
                Vector2 above = _floor + _right * (SideOf(fist) * _fistSide) + _up * 1.5f;
                fist.Lands = (_fists & fist.Arm) != 0 && !boss.IsWall(above) && FindFloor(boss, above, _up, 3.6f, out fist.Floor);
                if (!fist.Lands) continue;
                fist.Up = _up;
                fist.Height = _fistHeight;
                fist.FromHead = true;
                fist.Open = fist.Floor + _right * (SideOf(fist) * _openAt.x) + _up * _openAt.y;
                fist.Paths = boss.Waves.FindPaths(fist.Floor, _up);
            }
            SetTimes();
        }

        // 慟哭の台パン。残っている腕の数だけ、画面の中の床・天井・壁から叩く場所を選ぶ。1つもなければfalse。
        private bool PickSpots(NakigaraBrain boss)
        {
            _fists = boss.Working(BothArms);
            FindRunning(boss);
            _spots.Pick(boss, _bottom, _fistSeconds + _secondDelay + 0.2f, _fistHeight, _fistRadius, _running);
            foreach (var fist in _hands)
            {
                NakigaraFistSpots.Spot spot = fist.Arm == NakigaraParts.LeftArm ? _spots.Left : _spots.Right;
                if (spot != null) SetFist(boss, fist, spot);
            }
            SetTimes();
            return _spots.Left != null || _spots.Right != null;
        }

        private void SetFist(NakigaraBrain boss, Fist fist, NakigaraFistSpots.Spot spot)
        {
            fist.Lands = true;
            fist.Floor = spot.Point;
            fist.Up = spot.Up;
            fist.Height = spot.Height;
            fist.Paths = spot.Paths;
            // 頭の近くの床なら、いつもの台パンと同じように頭の横から叩く。
            fist.FromHead = Vector2.Dot(spot.Up, _up) > 0.9f && Vector2.Distance(spot.Point, _bottom) < 5.5f;
            // 手は、頭から遠い側に開いて構える。石に入るなら、叩く所の正面にする。
            var right = new Vector2(spot.Up.y, -spot.Up.x);
            float side = Vector2.Dot(spot.Point - _bottom, right) >= 0f ? _openAt.x : -_openAt.x;
            Vector2 middle = spot.Point + spot.Up * Mathf.Min(_openAt.y, spot.Height);
            fist.Open = boss.IsWall(middle + right * side) ? middle : middle + right * side;
        }

        // 顎の着弾で走っている波が、最初の拳の着弾の後に通る所。逃げ道を調べるのに使う。
        private void FindRunning(NakigaraBrain boss)
        {
            _running.Clear();
            if (_paths == null) return;
            foreach (var path in _paths)
                for (float moved = _fistSeconds * boss.Waves.Speed; moved <= path.Length; moved += 0.4f) _running.Add(path.At(moved));
        }

        private static float SideOf(Fist fist) => fist.Arm == NakigaraParts.LeftArm ? -1f : 1f;

        // 直撃を薄い赤 → 直撃を明るい赤と、波の届く範囲を薄い赤。落ち始めに全部が明るい赤になる。
        public override void Warn(NakigaraBrain boss, float rate)
        {
            boss.Pose.Jaw = -1f;
            boss.Motion.Place(NakigaraParts.Head, Vector2.Lerp(_from, _top, Mathf.SmoothStep(0f, 1f, rate * 1.4f)));
            _mark.Clear();
            MarkColumn(boss, _floor, _up, boss.Pose.ClosedChinAt(_top), _radius, rate < 0.5f ? 0.45f : 1f);
            if (rate >= 0.5f)
            {
                if (_paths == null) FindJawPaths(boss);
                MarkWaves(boss, _paths, 0.45f);
            }
            _mark.Apply();
        }

        private void FindJawPaths(NakigaraBrain boss)
        {
            _paths = boss.Waves.FindPaths(_floor, _up);
            _walls = boss.Walls.All.Count;
        }

        private void MarkColumn(NakigaraBrain boss, Vector2 floor, Vector2 up, Vector2 top, float radius, float strength)
        {
            _line[0] = floor;
            _line[1] = floor + up * Mathf.Max(0.1f, Vector2.Dot(top - floor, up));
            _mark.Warning(_line, radius * 2f, boss.Zoom, strength);
        }

        // 波が通る道を、段差も含めてそのまま見せる。
        private void MarkWaves(NakigaraBrain boss, NakigaraWavePath[] paths, float strength)
        {
            foreach (var path in paths) path.Mark(_mark, _line, boss.Waves.Height, boss.Zoom, strength);
        }

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            if (!_landed)
            {
                if (!Fall(boss, elapsed)) return false;
                _landTime = elapsed;
                bool any = _picksSpots ? PickSpots(boss) : _hands[0].Lands || _hands[1].Lands;
                if (any && _picksSpots) boss.Cue.Flash(this, 0.5f);
                if (any) EnemyAudio.Play(_raiseSe);
                boss.Battle.SetWarning(any);
                return !any;
            }
            return StepFists(boss, elapsed - _landTime);
        }

        // 着弾したらtrue。
        private bool Fall(NakigaraBrain boss, float elapsed)
        {
            if (!_falls)
            {
                _falls = true;
                Live = NakigaraParts.Head;
                boss.Sound.PlayAttack(_fallSe);
            }
            Vector2 before = boss.Motion.Position;
            float height = Vector2.Distance(_top, _bottom);
            float moved = Mathf.Min(height, _speed * elapsed);
            Vector2 head = _top - _up * moved;
            boss.Motion.Place(NakigaraParts.Head, head);

            // 判定の丸の下端が、顎先より少し下に来るようにする。
            Vector2 offset = boss.Pose.ClosedChinAt(Vector2.zero) + _up * (_radius - 0.3f);
            boss.Hit(_blow, before + offset, head + offset, _radius);
            _mark.Clear();
            MarkColumn(boss, _floor, _up, boss.Pose.ClosedChinAt(head), _radius, 1f);
            if (_paths == null) FindJawPaths(boss);
            MarkWaves(boss, _paths, 1f);
            _mark.Apply();

            boss.Walls.Smash(before + offset, head + offset, _radius);
            boss.Spikes.Smash(boss.Battle.Body, before + offset, head + offset, _radius);
            // トゲの反撃で撃破されると、ここで技はもう終わっている。
            if (Live == NakigaraParts.None || moved < height) return false;

            _landed = true;
            Live = NakigaraParts.None; // 刺さった後の顎は無害
            // 落ちながら子供の壁を壊したときは、その先まで届く。
            if (_walls != boss.Walls.All.Count) FindJawPaths(boss);
            Land(boss, _floor, _up, _paths, _landSe);
            _mark.Hide();
            return true;
        }

        private void Land(NakigaraBrain boss, Vector2 floor, Vector2 up, NakigaraWavePath[] paths, AudioGroup se)
        {
            boss.Waves.Launch(paths);
            boss.Waves.Warp.AddPulse(floor + up * 0.6f, 2.2f, 0.32f, 1.2f);
            boss.Effects.Dust(floor, up, _dust);
            boss.Quake.Shake(_quake.x, _quake.y);
            EnemyAudio.Play(se);
        }

        // 顎の着弾から time 秒後。先の拳と後の拳を、それぞれの着弾時刻に合わせて動かす。
        private bool StepFists(NakigaraBrain boss, float time)
        {
            Tremble(boss, 0.4f);
            float before = _fistTime;
            _fistTime = time;
            bool done = true;
            Live = NakigaraParts.None;
            _mark.Clear();
            foreach (var fist in _hands)
            {
                if (!fist.Lands) continue;
                MoveFist(boss, fist);
                if (fist.Landed) continue;
                float start = fist.LandTime - _slamSeconds;
                bool strong = time >= start * 0.5f;
                MarkColumn(boss, fist.Floor, fist.Up, fist.Palm, _fistRadius, strong ? 1f : 0.45f);
                if (strong) MarkWaves(boss, fist.Paths, time >= start ? 1f : 0.45f);
                if (time < start)
                {
                    done = false;
                    continue;
                }
                boss.Battle.SetWarning(false);
                Live |= fist.Arm;
                Vector2 from = PalmAt(fist, Mathf.Max(before, start)), to = PalmAt(fist, Mathf.Min(time, fist.LandTime));
                boss.Hit(fist.Blow, from, to, _fistRadius);
                boss.Miasma.Leave(fist.Blow, from, to, _fistRadius);
                boss.Walls.Smash(from, to, _fistRadius);
                fist.Landed = time >= fist.LandTime;
                if (fist.Landed)
                {
                    Land(boss, fist.Floor, fist.Up, fist.Paths, _fistSe);
                    if (_picksSpots) _spots.Remember(fist.Arm, fist.Up);
                }
                else done = false;
                // この反撃で腕が壊れることも、撃破されて技が終わることもある。
                boss.Spikes.Smash(fist.Part, from, to, _fistRadius);
                if (boss.Battle.State != BossState.Fighting) return false;
            }
            _mark.Apply();
            return done;
        }

        // 手を開いて広げる → 握って頭より高く上げる → 止まる → 叩く → 少し沈んで跳ね返る。
        private void MoveFist(NakigaraBrain boss, Fist fist)
        {
            float open = OpenSeconds(fist);
            if (!fist.Opened)
            {
                fist.Opened = true;
                boss.Pose.SetHand(fist.Arm, NakigaraHand.Open);
            }
            if (_fistTime >= open) boss.Pose.SetHand(fist.Arm, NakigaraHand.Fist);
            fist.Palm = PalmAt(fist, _fistTime);
            boss.Motion.Reach(fist.Arm, fist.Palm, Shoulder(boss, fist), Mathf.Clamp01(_fistTime / (open * 0.8f)));
        }

        private float OpenSeconds(Fist fist) => (fist.LandTime - _slamSeconds - _stopSeconds) * 0.55f;

        private Vector2 PalmAt(Fist fist, float time)
        {
            Vector2 raised = fist.Floor + fist.Up * fist.Height, down = fist.Floor + fist.Up * _fistRadius;
            float open = OpenSeconds(fist), start = fist.LandTime - _slamSeconds;
            if (time <= open) return fist.Open;
            if (time <= start) return Vector2.Lerp(fist.Open, raised, Mathf.SmoothStep(0f, 1f, (time - open) / (start - _stopSeconds - open)));
            if (time <= fist.LandTime)
            {
                float rate = (time - start) / _slamSeconds;
                return Vector2.Lerp(raised, down, rate * rate);
            }
            // 沈んで（-）から跳ね返り（+）、面の上に落ち着く。
            float after = time - fist.LandTime;
            return down + fist.Up * (-0.2f * Mathf.Cos(after * 14f) * Mathf.Exp(-after * 6f));
        }

        // 天井・壁・遠い床を叩くときは、腕だけがその面の正面へ飛んでいき、面に向かってまっすぐ伸びる。
        private Vector2 Shoulder(NakigaraBrain boss, Fist fist) => fist.FromHead ?
            boss.Motion.Position + _right * (SideOf(fist) * 1.8f) + _up * 0.3f :
            fist.Floor + fist.Up * (fist.Height + NakigaraFistSpots.ShoulderBack);

        // 刺さった顎を抜こうと震える。
        private void Tremble(NakigaraBrain boss, float power)
        {
            float shake = Mathf.Sin(Time.time * 55f);
            boss.Motion.Place(NakigaraParts.Head, _bottom + _right * (shake * 0.06f * power));
            boss.Pose.Tilt = shake * 3f * power;
            boss.Pose.Jaw = -1f;
        }

        public override void Recover(NakigaraBrain boss, float rate)
        {
            // 力む、休む、をくり返し、最後に一番強く震える。
            Tremble(boss, Mathf.Abs(Mathf.Sin(rate * Mathf.PI * 3f)) * (0.6f + rate * 0.8f));
            _fistTime += boss.Delta;
            foreach (var fist in _hands)
            {
                if (!fist.Landed) continue;
                fist.Palm = PalmAt(fist, _fistTime);
                boss.Motion.Reach(fist.Arm, fist.Palm, Shoulder(boss, fist));
            }
        }

        public override void StopParts(NakigaraParts parts)
        {
            base.StopParts(parts);
            _fists &= ~parts;
            foreach (var fist in _hands)
                if ((fist.Arm & parts) != 0) fist.Lands = fist.Landed = false;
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
