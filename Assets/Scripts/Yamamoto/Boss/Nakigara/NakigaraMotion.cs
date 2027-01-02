using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸の動き。頭はシスターの上空を左右に大きく漂い、両腕が少し遅れて続く。地形は無視する。
    /// 「上」は今の重力の反対。重力が変わっても位置と勢いは残し、曲線を描いて新しい上へ回り込む。
    /// 技の順番は NakigaraBrain が決め、ここは言われたとおりに動くだけ。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossBattle))]
    public sealed class NakigaraMotion : MonoBehaviour
    {
        private const float CircleStart = 80f; // 真上からこの角度より外れたら、シスターの周りを回って戻る
        private const float CircleEnd = 55f;
        private const float CircleStep = 45f;  // 回るときに、どのくらい先の角度を目指すか

        [Header("漂う範囲（シスターから見た位置、ユニット）")]
        [SerializeField, Tooltip("上の距離の最小と最大")] private Vector2 _heightRange = new Vector2(4f, 5f);
        [SerializeField, Tooltip("左右それぞれで折り返す距離の最小と最大")] private Vector2 _sideRange = new Vector2(3f, 4f);
        [SerializeField, Min(0f), Tooltip("上下の揺れの幅（片側）")] private float _bobHeight = 0.5f;
        [SerializeField, Min(0.1f), Tooltip("上下に1往復する秒数")] private float _bobSeconds = 2.3f;

        [Header("速さ（ユニット毎秒）")]
        [SerializeField, Tooltip("第1・第2・第3形態の通常の速さ")] private float[] _speeds = { 3f, 3.5f, 4f };
        [SerializeField, Tooltip("目標までこの距離以内なら通常の速さ")] private float _nearDistance = 4f;
        [SerializeField, Tooltip("目標までこの距離以上なら最大の速さ")] private float _farDistance = 10f;
        [SerializeField] private float _maxSpeed = 9f;
        [SerializeField, Tooltip("左右の切り返しにかける秒数の最小と最大")] private Vector2 _turnSeconds = new Vector2(0.4f, 0.6f);
        [SerializeField, Tooltip("技の後に戻る速さ。通常の何倍か")] private float _returnRate = 2f;
        [SerializeField, Tooltip("腕の速さ。頭の何倍か")] private float _armRate = 1.2f;
        [SerializeField, Min(0.01f), Tooltip("顔が新しい重力に合わせて起き上がる遅れ")] private float _faceSeconds = 0.22f;

        [Header("腕")]
        [SerializeField] private NakigaraArm _leftArm;
        [SerializeField] private NakigaraArm _rightArm;
        [SerializeField, Tooltip("頭の絵の、縦横の長さの半分")] private Vector2 _headHalfSize = new Vector2(1.45f, 1.9f);

        /// <summary>頭の中心。</summary>
        public Vector2 Position { get; private set; }
        public Vector2 Velocity => _velocity;
        public float Angle { get; private set; }
        public Vector2 Up { get; private set; } = Vector2.up;
        public Vector2 Right => new Vector2(Up.y, -Up.x);
        /// <summary>今の上限の速さ。</summary>
        public float SpeedLimit { get; private set; }
        public bool IsHeld { get; private set; }
        public bool IsReturning { get; private set; }
        public NakigaraArm LeftArm => _leftArm;
        public NakigaraArm RightArm => _rightArm;
        /// <summary>falseの間は、今の場所の上空で漂うだけでシスターを追わない。検証用。</summary>
        public bool FollowsSister { get; set; } = true;

        private float NormalSpeed => _speeds[Mathf.Clamp(_battle.Form, 1, _speeds.Length) - 1];

        private struct Past
        {
            public float Time;
            public Vector2 Position;
            public float Angle;
        }

        private BossBattle _battle;
        private GravityController _sister;
        private readonly List<Past> _pasts = new List<Past>(); // 腕が遅れて追うための、頭の記録
        private Vector2 _start, _velocity, _anchor, _holdPoint;
        private Vector2? _point;
        private float _clock, _height, _heightGoal, _side, _sideGoal, _turn, _angleSpeed;
        private float _circleSide;
        private bool _circles, _placed;
        private BossPart _shaken;
        private float _shakeLeft;

        private void Awake()
        {
            _battle = GetComponent<BossBattle>();
            _start = transform.position;
            _leftArm.Prepare(transform);
            _rightArm.Prepare(transform);
        }

        /// <summary>追いかける相手を決める。</summary>
        public void Bind(GravityController sister) => _sister = sister;

        /// <summary>登場位置へ戻し、勢いも腕の記録も消す。</summary>
        public void Restart()
        {
            Position = _start;
            Angle = _angleSpeed = _clock = 0f;
            Up = Vector2.up;
            _velocity = Vector2.zero;
            _point = null;
            _circles = _placed = IsHeld = IsReturning = false;
            _shakeLeft = 0f;
            SpeedLimit = NormalSpeed;
            _anchor = _sister != null ? (Vector2)_sister.transform.position : _start;
            _height = _heightGoal = Random.Range(_heightRange.x, _heightRange.y);
            // 最初はシスターの上を横切る向きへ動き出す。
            ChooseSide(ToLocal(Position).x > 0f ? -1f : 1f);
            _pasts.Clear();
            Remember();
            _leftArm.Restart(Position, Angle);
            _rightArm.Restart(Position, Angle);
            Show();
        }

        /// <summary>シスターを原点に、x＝画面の右、y＝重力の反対で表した位置。</summary>
        public Vector2 ToLocal(Vector2 world) =>
            new Vector2(Vector2.Dot(world - _anchor, Right), Vector2.Dot(world - _anchor, Up));

        public Vector2 ToWorld(Vector2 local) => _anchor + Right * local.x + Up * local.y;

        /// <summary>1フレーム分動かす。NakigaraBrain が技の処理の後に呼ぶ。</summary>
        public void Step(float dt)
        {
            ReadGravity();
            if (FollowsSister) _anchor = _sister.transform.position;
            _clock += dt;
            _shakeLeft = Mathf.Max(0f, _shakeLeft - dt);
            if (IsHeld) StepHeld(dt);
            else StepFree(dt);
            Remember();
            StepArm(_leftArm, dt);
            StepArm(_rightArm, dt);
            Show();
        }

        private void ReadGravity()
        {
            // 回転の途中の角度ではなく行き先を見て、回り始めたときから新しい上へ向かう。
            Vector2 up = _sister.IsRotating
                ? (Vector2)(Quaternion.Euler(0f, 0f, _sister.TargetAngle) * Vector3.up)
                : _sister.UpDirection;
            if (Vector2.Dot(up, Up) > 0.99f) return;
            Up = up.normalized;
            _circles = false; // 回る向きを、新しい重力で決め直す
        }

        private void StepFree(float dt)
        {
            Vector2 center = _anchor + Up * _height;
            Vector2 goal = _point ?? center;
            float distance = Vector2.Distance(Position, goal);
            if (IsReturning && distance < 1f) IsReturning = false;
            SpeedLimit = Mathf.Lerp(NormalSpeed, _maxSpeed, Mathf.InverseLerp(_nearDistance, _farDistance, distance));
            if (IsReturning) SpeedLimit = Mathf.Max(SpeedLimit, NormalSpeed * _returnRate);

            Vector2 wanted;
            if (MustCircle(goal, out Vector2 around)) wanted = (around - Position).normalized * SpeedLimit;
            else if (IsReturning) wanted = (goal - Position).normalized * SpeedLimit;
            else if (_point.HasValue) wanted = Vector2.ClampMagnitude((goal - Position) * 4f, SpeedLimit);
            else wanted = Drift(dt);

            // 逆向きの同じ速さになるまでが、ちょうど _turn 秒になる加速度。
            float acceleration = 2f * Mathf.Max(SpeedLimit, _velocity.magnitude) / _turn;
            _velocity = Vector2.MoveTowards(_velocity, wanted, acceleration * dt);
            Position += _velocity * dt;
            Angle = Mathf.SmoothDampAngle(Angle, Mathf.Atan2(Right.y, Right.x) * Mathf.Rad2Deg,
                ref _angleSpeed, _faceSeconds, Mathf.Infinity, dt);
        }

        // 左右へ往復する。目標の点ではなく、体が実際に端へ着いてから折り返す。
        private Vector2 Drift(float dt)
        {
            Vector2 local = ToLocal(Position);
            float brake = Mathf.Abs(Vector2.Dot(_velocity, Right)) * _turn * 0.25f; // 止まるまでに進む距離
            if (local.x * _side >= _sideGoal - brake) ChooseSide(-_side);

            _height = Mathf.MoveTowards(_height, _heightGoal, 0.6f * dt);
            float phase = _clock / _bobSeconds * Mathf.PI * 2f;
            float height = _height + _bobHeight * Mathf.Sin(phase);
            float rise = _bobHeight * Mathf.Cos(phase) * Mathf.PI * 2f / _bobSeconds;
            float up = Mathf.Clamp(rise + (height - local.y) * 3f, -SpeedLimit * 0.8f, SpeedLimit * 0.8f);
            float side = _side * Mathf.Sqrt(SpeedLimit * SpeedLimit - up * up);
            return Right * side + Up * up;
        }

        private void ChooseSide(float side)
        {
            _side = side;
            _sideGoal = Random.Range(_sideRange.x, _sideRange.y);
            _heightGoal = Random.Range(_heightRange.x, _heightRange.y);
            _turn = Random.Range(_turnSeconds.x, _turnSeconds.y);
        }

        // シスターの横や下にいるときは、突き抜けずに周りを回って上へ戻る。
        private bool MustCircle(Vector2 goal, out Vector2 around)
        {
            Vector2 local = ToLocal(Position), wanted = ToLocal(goal);
            float angle = Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg; // 真上が0、右が正
            float circle = Mathf.Clamp(local.magnitude, _heightRange.x + 0.5f, _heightRange.y + 1f);
            float goalAngle = Mathf.Atan2(wanted.x, wanted.y) * Mathf.Rad2Deg;
            if (_point.HasValue && Mathf.Abs(goalAngle) > CircleEnd)
            {
                // 斜め横を目指すときは、近いほうから回り込む。
                _circles = false;
                float way = Mathf.DeltaAngle(angle, goalAngle), next = (angle + Mathf.Sign(way) * CircleStep) * Mathf.Deg2Rad;
                around = ToWorld(new Vector2(Mathf.Sin(next), Mathf.Cos(next)) * circle);
                return Mathf.Abs(way) > CircleStep;
            }
            if (!_circles && Mathf.Abs(angle) > CircleStart)
            {
                _circles = true;
                _circleSide = Mathf.Sign(local.x);
                // 真下の近くではどちらからも戻れるので、今動いている側を選ぶ。
                float moving = Vector2.Dot(_velocity, Right);
                if (Mathf.Abs(angle) > 135f && Mathf.Abs(moving) > 0.3f) _circleSide = Mathf.Sign(moving);
            }
            else if (_circles && Mathf.Abs(angle) < CircleEnd)
            {
                _circles = false;
                ChooseSide(-_circleSide); // 勢いのまま、真上を越えて反対側まで進む
            }

            float left = angle * _circleSide; // 選んだ側を通って真上へ戻るまでの、残りの角度
            if (left < 0f) left += 360f;
            float ahead = Mathf.Max(0f, left - CircleStep) * _circleSide * Mathf.Deg2Rad;
            around = ToWorld(new Vector2(Mathf.Sin(ahead), Mathf.Cos(ahead)) * circle);
            return _circles;
        }

        private void StepHeld(float dt)
        {
            SpeedLimit = NormalSpeed;
            if (!_placed) Position = Vector2.SmoothDamp(Position, _holdPoint, ref _velocity, 0.1f, Mathf.Infinity, dt);
            _placed = false;
        }

        private void StepArm(NakigaraArm arm, float dt)
        {
            Past past = PastBefore(arm.Delay);
            arm.Step(dt, past.Position, past.Angle, SpeedLimit * _armRate, NormalSpeed * _returnRate * _armRate);
        }

        /// <summary>技の位置へ向かう。シスターが動けば毎フレーム呼び直す。</summary>
        public void GoTo(Vector2 point) => _point = point;

        /// <summary>目指す場所をなくし、上空を漂う動きに戻す。</summary>
        public void StopGoing() => _point = null;

        /// <summary>技が、止めている頭の角度を決める。回転薙ぎ払いで使う。</summary>
        public void TurnHead(float angle)
        {
            Angle = angle;
            _angleSpeed = 0f;
        }

        /// <summary>頭と、指定した腕をその場に止める。止まる場所は地形に対して固定で、重力が変わっても動かない。</summary>
        public void Hold(NakigaraParts parts)
        {
            _point = null;
            IsHeld = true;
            IsReturning = false;
            _holdPoint = StopPoint;
            foreach (var arm in ArmsIn(parts)) arm.Hold();
        }

        /// <summary>今 Hold すると、頭が止まる場所。</summary>
        public Vector2 StopPoint => Position + _velocity * 0.1f;

        /// <summary>頭だけを放し、GoTo で動かせるようにする。技に使っている腕は止めたまま。</summary>
        public void FreeHead()
        {
            IsHeld = _circles = false;
            IsReturning = false;
            _velocity = Vector2.ClampMagnitude(_velocity, _maxSpeed);
        }

        /// <summary>腕だけを今の形で止め直す。次の Reach は、この形から動き始める。</summary>
        public void HoldArms(NakigaraParts parts)
        {
            foreach (var arm in ArmsIn(parts)) arm.Hold();
        }

        /// <summary>技が、止めている場所の位置を直接決める。</summary>
        public void Place(NakigaraParts part, Vector2 point)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (part == NakigaraParts.Head)
            {
                _velocity = (point - Position) / dt;
                Position = _holdPoint = point;
                _placed = true;
            }
            foreach (var arm in ArmsIn(part)) arm.Place(point, dt);
        }

        /// <summary>止めた頭が落ち着く場所。技はここを発射口の基準にする。</summary>
        public Vector2 HoldPoint => _holdPoint;
        /// <summary>顔から見た右と上。重力を変えた直後は、画面の向きと少しずれる。</summary>
        public Vector2 FaceRight => Quaternion.Euler(0f, 0f, Angle) * Vector3.right;
        public Vector2 FaceUp => Quaternion.Euler(0f, 0f, Angle) * Vector3.up;

        /// <summary>技が、止めている腕の手のひらの場所を決める。肩は anchor に置く。rateは最初の姿勢からの変わり具合。</summary>
        public void Reach(NakigaraParts parts, Vector2 palm, Vector2 anchor, float rate = 1f)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            foreach (var arm in ArmsIn(parts)) arm.ReachTo(palm, anchor, Mathf.SmoothStep(0f, 1f, rate), dt);
        }

        /// <summary>当たった部位の絵を、少しの間だけ揺らす。動きの計算には影響しない。</summary>
        public void Shake(BossPart part, float seconds)
        {
            _shaken = part;
            _shakeLeft = seconds;
        }

        public bool IsShaking => _shakeLeft > 0f;

        // 揺れでずれる分。だんだん小さくなる。
        private Vector2 ShakeOf(BossPart part) =>
            part == _shaken && _shakeLeft > 0f ? Random.insideUnitCircle * Mathf.Min(0.18f, _shakeLeft * 0.9f) : Vector2.zero;

        /// <summary>止めていた場所を放し、漂う動きに戻す。</summary>
        /// <param name="fast">技の後の、勢いのある復帰ならtrue。</param>
        public void Release(bool fast)
        {
            _point = null;
            IsHeld = _circles = false;
            IsReturning = fast;
            _velocity = Vector2.ClampMagnitude(_velocity, _maxSpeed);
            _leftArm.Release();
            _rightArm.Release();
        }

        public Vector2 PositionOf(NakigaraParts part) =>
            part == NakigaraParts.LeftArm ? _leftArm.Position :
            part == NakigaraParts.RightArm ? _rightArm.Position : Position;

        public Vector2 HalfSizeOf(NakigaraParts part) =>
            part == NakigaraParts.LeftArm ? _leftArm.HalfSize :
            part == NakigaraParts.RightArm ? _rightArm.HalfSize : _headHalfSize;

        /// <summary>頭の中心から見た、指定した場所の絵が届く範囲。</summary>
        public Rect ReachOf(NakigaraParts parts)
        {
            var reach = new Rect(-_headHalfSize, _headHalfSize * 2f);
            foreach (var arm in ArmsIn(parts))
            {
                reach.min = Vector2.Min(reach.min, arm.Reach.min);
                reach.max = Vector2.Max(reach.max, arm.Reach.max);
            }
            return reach;
        }

        private IEnumerable<NakigaraArm> ArmsIn(NakigaraParts parts)
        {
            if ((parts & NakigaraParts.LeftArm) != 0) yield return _leftArm;
            if ((parts & NakigaraParts.RightArm) != 0) yield return _rightArm;
        }

        private void Remember()
        {
            _pasts.Add(new Past { Time = _clock, Position = Position, Angle = Angle });
            // 一番長い遅れより古い記録は使わない。
            while (_pasts.Count > 2 && _pasts[1].Time < _clock - 0.5f) _pasts.RemoveAt(0);
        }

        private Past PastBefore(float seconds)
        {
            float time = _clock - seconds;
            for (int i = _pasts.Count - 1; i > 0; i--)
            {
                Past older = _pasts[i - 1], newer = _pasts[i];
                if (older.Time > time) continue;
                float rate = Mathf.InverseLerp(older.Time, newer.Time, time);
                return new Past
                {
                    Time = time,
                    Position = Vector2.Lerp(older.Position, newer.Position, rate),
                    Angle = Mathf.LerpAngle(older.Angle, newer.Angle, rate)
                };
            }
            return _pasts[0];
        }

        private void Show()
        {
            Vector2 head = Position + ShakeOf(_battle.Body);
            transform.SetPositionAndRotation(new Vector3(head.x, head.y, transform.position.z),
                Quaternion.Euler(0f, 0f, Angle));
            _leftArm.Show(ShakeOf(_leftArm.Part));
            _rightArm.Show(ShakeOf(_rightArm.Part));
        }
    }
}
