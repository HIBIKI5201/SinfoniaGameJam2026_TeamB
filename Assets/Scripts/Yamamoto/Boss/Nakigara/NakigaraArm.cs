using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸の腕1本の動き。少し前の頭の位置を追いながら、左右別の周期で漂う。
    /// NakigaraMotion が毎フレーム動かす。技に使われている間だけ、その場に止まって技の指示を待つ。
    /// </summary>
    [Serializable]
    public sealed class NakigaraArm
    {
        private const float FollowPower = 4f; // 目標とのずれを詰める強さ（1秒あたり）

        [SerializeField] private BossPart _part;
        [SerializeField, Tooltip("上腕の絵。前腕と手は子に入っている")] private Transform _view;
        [SerializeField, Tooltip("画面の左なら-1、右なら1")] private float _side = -1f;

        [Header("頭の中心から見た位置（ユニット）")]
        [SerializeField, Tooltip("横の最小と最大")] private Vector2 _sideRange = new Vector2(3.5f, 4.5f);
        [SerializeField, Tooltip("下の最小と最大")] private Vector2 _downRange = new Vector2(1.5f, 2.5f);

        [Header("漂い方（左右で違う値にする）")]
        [SerializeField, Range(0.2f, 0.4f), Tooltip("頭から遅れる秒数")] private float _delay = 0.25f;
        [SerializeField, Min(0.1f), Tooltip("横に1往復する秒数")] private float _sideSeconds = 3.7f;
        [SerializeField, Min(0.1f), Tooltip("上下に1往復する秒数")] private float _downSeconds = 2.9f;
        [SerializeField, Min(0.1f), Tooltip("加速の強さ。上限の速さの何倍を1秒で変えられるか")] private float _acceleration = 5f;
        [SerializeField, Min(0f), Tooltip("傾きの揺れ（度）")] private float _sway = 4f;

        [Header("ときどきシスターへ寄る")]
        [SerializeField, Tooltip("次に寄るまでの秒数の最小と最大")] private Vector2 _nearWait = new Vector2(5f, 9f);
        [SerializeField, Min(0.1f), Tooltip("寄って戻るまでの秒数")] private float _nearSeconds = 2.6f;
        [SerializeField, Min(0f), Tooltip("内側へ寄る距離")] private float _nearDistance = 1.2f;

        public BossPart Part => _part;
        /// <summary>腕全体の絵の中心。</summary>
        public Vector2 Position { get; private set; }
        public Vector2 Velocity => _velocity;
        public float Angle { get; private set; }
        /// <summary>腕全体の絵の、縦横の長さの半分。</summary>
        public Vector2 HalfSize { get; private set; }
        /// <summary>技に使われている間はtrue。</summary>
        public bool IsHeld { get; private set; }

        private Vector2 _velocity, _lastGoal, _holdPoint;
        private Vector2 _viewOffset;
        private float _sideClock, _downClock, _nearClock, _angleSpeed;
        private bool _placed, _returning;

        // 骨の長さと向き。最初の絵から測り、腕を伸ばすときの計算に使う。
        private Transform _fore;
        private Transform[] _hands;
        private Vector2 _elbow, _wrist, _palm;
        private float _foreAngle, _handAngle;             // 最初の絵から曲げた角度
        private Vector2 _fromShoulder;
        private float _fromAngle, _fromFore, _fromHand;   // 技が始まったときの姿勢

        /// <summary>手のひらの中心。</summary>
        public Vector2 Palm => Shoulder + Turn(_elbow + Turn(_wrist + Turn(_palm, _handAngle), _foreAngle), Angle);
        internal float Side => _side;
        private Vector2 Shoulder => Position + Turn(_viewOffset, Angle);

        private static Vector2 Turn(Vector2 point, float angle) => Quaternion.Euler(0f, 0f, angle) * point;
        private static float AngleOf(Vector2 way) => Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;

        /// <summary>頭の中心から見た、腕の絵が届く範囲。画面に収まるかどうかに使う。</summary>
        internal Rect Reach
        {
            get
            {
                float inner = _sideRange.x - HalfSize.x, outer = _sideRange.y + HalfSize.x;
                float left = _side < 0f ? -outer : inner;
                return new Rect(left, -_downRange.y - HalfSize.y, outer - inner,
                    _downRange.y - _downRange.x + HalfSize.y * 2f);
            }
        }

        /// <summary>最初に1回、絵の中心と大きさを測る。</summary>
        internal void Prepare(Transform root)
        {
            var pictures = _view.GetComponentsInChildren<SpriteRenderer>();
            Bounds bounds = pictures[0].bounds;
            foreach (var picture in pictures) bounds.Encapsulate(picture.bounds);
            HalfSize = bounds.extents;
            _viewOffset = root.InverseTransformPoint(_view.position) - root.InverseTransformPoint(bounds.center);

            _fore = _view.GetChild(0);
            _hands = new Transform[_fore.childCount];
            for (int i = 0; i < _hands.Length; i++) _hands[i] = _fore.GetChild(i);
            _elbow = _fore.localPosition;
            _wrist = _hands[0].localPosition;
            foreach (var hand in _hands)
                if (hand.gameObject.activeSelf) _palm = hand.GetComponent<SpriteRenderer>().sprite.bounds.center;
        }

        /// <summary>頭に合わせた基準の位置へ、すぐに置く。</summary>
        internal void Restart(Vector2 head, float angle)
        {
            IsHeld = _returning = _placed = false;
            _sideClock = Random.value * _sideSeconds;
            _downClock = Random.value * _downSeconds;
            _nearClock = -Random.Range(_nearWait.x, _nearWait.y);
            _velocity = Vector2.zero;
            _angleSpeed = _foreAngle = _handAngle = 0f;
            Angle = angle;
            Position = _lastGoal = Goal(head, angle);
        }

        /// <summary>1フレーム分動かす。</summary>
        /// <param name="head">少し前の頭の中心。</param>
        /// <param name="headAngle">少し前の頭の角度。</param>
        /// <param name="speed">今の上限の速さ。</param>
        /// <param name="returnSpeed">技の後に戻るときの速さ。</param>
        internal void Step(float dt, Vector2 head, float headAngle, float speed, float returnSpeed)
        {
            _sideClock += dt;
            _downClock += dt;
            _nearClock += dt;
            if (_nearClock >= _nearSeconds) _nearClock = -Random.Range(_nearWait.x, _nearWait.y);

            Vector2 goal = Goal(head, headAngle);
            Vector2 goalVelocity = (goal - _lastGoal) / dt;
            _lastGoal = goal;

            if (IsHeld)
            {
                if (!_placed) Position = Vector2.SmoothDamp(Position, _holdPoint, ref _velocity, 0.1f, Mathf.Infinity, dt);
                _placed = false;
                return;
            }

            // 技で伸ばした腕を、最初の形へ曲げ直す。
            float relax = 1f - Mathf.Exp(-6f * dt);
            _foreAngle = Mathf.LerpAngle(_foreAngle, 0f, relax);
            _handAngle = Mathf.LerpAngle(_handAngle, 0f, relax);

            if (_returning)
            {
                speed = Mathf.Max(speed, returnSpeed);
                if (Vector2.Distance(Position, goal) < 0.8f) _returning = false;
            }
            Vector2 wanted = Vector2.ClampMagnitude(goalVelocity + (goal - Position) * FollowPower, speed);
            float limit = _acceleration * Mathf.Max(speed, _velocity.magnitude);
            _velocity = Vector2.MoveTowards(_velocity, wanted, limit * dt);
            Position += _velocity * dt;

            float sway = _sway * Mathf.Sin(_downClock / _downSeconds * Mathf.PI);
            Angle = Mathf.SmoothDampAngle(Angle, headAngle + sway, ref _angleSpeed, 0.12f, Mathf.Infinity, dt);
        }

        private Vector2 Goal(Vector2 head, float angle)
        {
            float side = Mathf.Lerp(_sideRange.x, _sideRange.y, Wave(_sideClock / _sideSeconds));
            float down = Mathf.Lerp(_downRange.x, _downRange.y, Wave(_downClock / _downSeconds));
            // 0から1へ上がって0へ戻る、なめらかな山。寄らない間は0。
            float near = _nearClock > 0f ? Wave(_nearClock / _nearSeconds - 0.25f) : 0f;
            side -= _nearDistance * near;
            return head + (Vector2)(Quaternion.Euler(0f, 0f, angle) * new Vector3(_side * side, -down));
        }

        // 1周で 0.5 → 1 → 0.5 → 0 → 0.5 と変わる波。
        private static float Wave(float turns) => 0.5f + 0.5f * Mathf.Sin(turns * Mathf.PI * 2f);

        /// <summary>少し先で止まり、技の指示を待つ。</summary>
        internal void Hold()
        {
            IsHeld = true;
            _returning = false;
            _holdPoint = Position + _velocity * 0.1f;
            _fromShoulder = Shoulder;
            _fromAngle = Angle;
            _fromFore = _foreAngle;
            _fromHand = _handAngle;
        }

        /// <summary>技が腕の位置を決める。Hold している間だけ使う。</summary>
        internal void Place(Vector2 point, float dt)
        {
            _velocity = (point - Position) / dt;
            Position = _holdPoint = point;
            _placed = true;
        }

        /// <summary>
        /// 手のひらが palm に届くように、腕全体の形を決める。Hold している間だけ使う。
        /// 肩は anchor に置く。遠くて届かないときは、腕ごと手のほうへ寄る。
        /// </summary>
        /// <param name="rate">0なら技が始まったときの姿勢、1なら指定した姿勢。間は混ぜる。</param>
        internal void ReachTo(Vector2 palm, Vector2 anchor, float rate, float dt)
        {
            float upper = _elbow.magnitude;
            float lower = _wrist.magnitude + _palm.magnitude; // 前腕から手のひらまでは、まっすぐ伸ばす
            Vector2 way = palm - anchor;
            Vector2 direction = way.sqrMagnitude > 0.001f ? way.normalized : Vector2.down;
            float length = Mathf.Clamp(way.magnitude, Mathf.Abs(upper - lower) + 0.1f, (upper + lower) * 0.995f);
            Vector2 shoulder = palm - direction * length;

            // 三角形の3辺の長さが決まるので、余弦定理で肩の角度を出す。
            float cos = (upper * upper + length * length - lower * lower) / (2f * upper * length);
            float bend = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
            float upperWay = AngleOf(direction) + _side * bend;
            Vector2 elbow = shoulder + Turn(Vector2.right * upper, upperWay);
            float lowerWay = AngleOf(palm - elbow);

            float angle = upperWay - AngleOf(_elbow);
            float fore = lowerWay - AngleOf(_wrist) - angle;
            float hand = lowerWay - AngleOf(_palm) - angle - fore;

            Angle = Mathf.LerpAngle(_fromAngle, angle, rate);
            _foreAngle = Mathf.LerpAngle(_fromFore, fore, rate);
            _handAngle = Mathf.LerpAngle(_fromHand, hand, rate);
            Place(Vector2.Lerp(_fromShoulder, shoulder, rate) - Turn(_viewOffset, Angle), dt);
        }

        /// <summary>技を終えて、頭のそばへ戻り始める。</summary>
        internal void Release()
        {
            if (!IsHeld) return;
            IsHeld = false;
            _returning = true;
        }

        internal void Show(Vector2 shake)
        {
            Quaternion rotation = Quaternion.Euler(0f, 0f, Angle);
            Vector3 point = (Vector3)(Position + shake) + rotation * _viewOffset;
            point.z = _view.position.z;
            _view.SetPositionAndRotation(point, rotation);
            _fore.localRotation = Quaternion.Euler(0f, 0f, _foreAngle);
            foreach (var hand in _hands) hand.localRotation = Quaternion.Euler(0f, 0f, _handAngle);
        }

        internal float Delay => _delay;
    }
}
