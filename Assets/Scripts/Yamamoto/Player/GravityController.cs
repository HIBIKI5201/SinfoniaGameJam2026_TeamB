using System;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>プレイヤー専用の重力と姿勢を、同じ固定時間刻みで更新する。</summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    [DisallowMultipleComponent]
    public sealed class GravityController : MonoBehaviour
    {
        /// <summary>回転要求の最新の判定。回転途中の障害物による中断も含む。</summary>
        public enum TurnResult { Ready, Turning, Completed, Blocked, Busy, Invalid, EyeActive, Returning }

        /// <summary>現在の重力に対応するワールドXYの座標基準。</summary>
        public PlayerAxes Axes { get; private set; } = new PlayerAxes(Vector2.down);
        /// <summary>現在の下方向の単位ベクトル。</summary>
        public Vector2 GravityDirection => Axes.GravityDirection;
        /// <summary>現在の上方向の単位ベクトル。</summary>
        public Vector2 UpDirection => Axes.UpDirection;
        /// <summary>現在の右方向の単位ベクトル。</summary>
        public Vector2 RightDirection => Axes.RightDirection;
        /// <summary>回転または安全な復帰処理の途中ならtrue。</summary>
        public bool IsRotating { get; private set; }
        /// <summary>予約した全回転の進捗。完了で1、初期状態・取り消しで0。</summary>
        public float Progress { get; private set; }
        /// <summary>前回の要求または進行結果。</summary>
        public TurnResult LastResult { get; private set; }
        /// <summary>現在または直前の回転の補正距離合計（ユニット）。</summary>
        public float CorrectionDistance { get; private set; }
        /// <summary>神の目側から設定した操作制限。</summary>
        public bool IsDivineEyeActive => _eye != null && _eye.IsDivineEyeActive;
        private DivineEyeController _eye;
        private PlayerMovement _movement;

        /// <summary>途中角も含め、方向が変化したときに新しい重力の単位ベクトルを通知。</summary>
        public event Action<Vector2> OnGravityDirectionChanged;

        // 事前検査を通った回転につき1回。途中で経路が塞がった場合は0で演出を止める。
        internal event Action<int> TurnStarted;
        internal event Action<bool> TurnFinished;

        /// <summary>指定した回転にかかる秒数。</summary>
        internal float TurnSeconds(int quarterTurns) =>
            Mathf.Max(Time.fixedDeltaTime, Mathf.Abs(quarterTurns) * _rotationSeconds);

        /// <summary>現在の中心で指定角度の回転できるか事前検査し、成功時だけ開始する。</summary>
        /// <param name="quarterTurns">90度単位で反時計回りが正、時計回りが負。最大3単位。</param>
        /// <returns>開始時はtrue。拒否した要求は持ち越さない。</returns>
        public bool TryRotateGravity(int quarterTurns)
        {
            if (!isActiveAndEnabled || quarterTurns == 0 || quarterTurns < -3 || quarterTurns > 3)
                return Reject(TurnResult.Invalid);
            if (IsRotating || (_movement != null && _movement.IsMovementLocked)) return Reject(TurnResult.Busy);
            if (IsDivineEyeActive) return Reject(TurnResult.EyeActive);

            _from = _quarter * 90f;
            _to = _from + quarterTurns * 90f;
            CorrectionDistance = 0f;
            if (!_clearance.TryPath(_body.position, _from, _to, _maxCorrection, out _, out _))
                return Reject(TurnResult.Blocked);

            _step = quarterTurns;
            _elapsed = 0f;
            _duration = TurnSeconds(quarterTurns);
            Progress = 0f;
            _returning = false;
            IsRotating = true;
            LastResult = TurnResult.Turning;
            TurnStarted?.Invoke(Math.Sign(quarterTurns));
            return true;
        }

        /// <summary>神の目側との排他制御。回転中の開始だけを拒否する。</summary>
        /// <param name="active">神の目を使用中ならtrue。</param>
        /// <returns>状態を受け付けたときtrue。</returns>
        public bool TrySetDivineEyeActive(bool active)
        {
            return _eye != null && _eye.TrySet(active);
        }

        /// <summary>初期配置専用。安全な開始地点へ配置した後、下向き重力に戻す。速度は変えない。</summary>
        public void ResetGravity() => SetGravity(0);

        /// <summary>回転の演出なしで向きを決める。安全な位置に置き直すときだけ使う。</summary>
        /// <param name="quarter">0が下。反時計回りに90度ずつ。</param>
        internal void SetGravity(int quarter)
        {
            _quarter = (quarter % 4 + 4) % 4;
            IsRotating = false;
            _returning = false;
            if (_eye != null) _eye.ResetState();
            Progress = 0f;
            CorrectionDistance = 0f;
            LastResult = TurnResult.Ready;
            SetPose(_body.position, _quarter * 90f, Cardinal(_quarter));
            // Updateからの再配置でも、直前の補間姿勢を1フレーム表示しない。
            Vector2 point = _body.position;
            transform.SetPositionAndRotation(new Vector3(point.x, point.y, transform.position.z),
                Quaternion.Euler(0f, 0f, _quarter * 90f));
        }

        [SerializeField, Min(0.02f), Tooltip("90度回転の所要秒数")] private float _rotationSeconds = 0.2f;
        [SerializeField, Range(0f, 0.75f), Tooltip("片道の補正合計の上限（ユニット）。中断時には復帰用に同じ距離まで許可")]
        private float _maxCorrection = 0.65f;

        private Rigidbody2D _body;
        private RotationClearance _clearance;
        private int _quarter;
        private int _step;
        public float StartAngle => _from;
        public float TargetAngle => _returning ? _from : _to;
        private float _from;
        private float _to;
        private float _elapsed;
        private float _duration;
        private bool _returning;

        private void Awake()
        {
            _eye = GetComponent<DivineEyeController>();
            _movement = GetComponent<PlayerMovement>();
            _body = GetComponent<Rigidbody2D>();
            _clearance = new RotationClearance(GetComponent<BoxCollider2D>());
            _quarter = (Mathf.RoundToInt(_body.rotation / 90f) % 4 + 4) % 4;
            Axes = new PlayerAxes(Cardinal(_quarter));
        }

        private void FixedUpdate()
        {
            if (!IsRotating) return;

            float current = Mathf.Lerp(_from, _to, Progress);
            _elapsed += Time.fixedDeltaTime;
            float next = _elapsed + 0.000001f >= _duration ? 1f : _elapsed / _duration;
            float angle = Mathf.Lerp(_from, _to, next);
            float remaining = Mathf.Max(0f, _maxCorrection - CorrectionDistance);

            // 移動や落下で開始後に近づいた壁も毎回確認する。
            if (_returning || !_clearance.TryPath(_body.position, current, angle, remaining,
                out Vector2 position, out float correction))
            {
                CancelTurn(current);
                return;
            }

            CorrectionDistance += correction;
            Progress = next;
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * Vector2.down;
            if (next >= 1f)
            {
                _quarter = (_quarter + _step + 4) % 4;
                direction = Cardinal(_quarter);
                angle = _quarter * 90f;
                IsRotating = false;
                LastResult = TurnResult.Completed;
            }
            SetPose(position, angle, direction);
            if (!IsRotating) TurnFinished?.Invoke(true);
        }

        private void CancelTurn(float current)
        {
            if (!_returning) TurnStarted?.Invoke(0);
            // 往路の残量がなくても復帰できるよう、逆経路には独立した上限を設ける。
            // 動く障害物に挟まれている間も、姿勢と方向を揃えたまま毎回再検査する。
            if (!_clearance.TryPath(_body.position, current, _from, _maxCorrection, out Vector2 position, out float cost))
            {
                _returning = true;
                LastResult = TurnResult.Returning;
                return;
            }
            CorrectionDistance += cost;
            Progress = 0f;
            IsRotating = false;
            _returning = false;
            LastResult = TurnResult.Blocked;
            SetPose(position, _from, Cardinal(_quarter));
            TurnFinished?.Invoke(false);
        }

        private void SetPose(Vector2 position, float angle, Vector2 direction)
        {
            Vector2 previous = GravityDirection;
            if (_body.position != position) _body.position = position;
            _body.rotation = angle;
            Axes = new PlayerAxes(direction);
            if (previous != GravityDirection) OnGravityDirectionChanged?.Invoke(GravityDirection);
        }

        private bool Reject(TurnResult reason)
        {
            LastResult = reason;
            return false;
        }

        private static Vector2 Cardinal(int quarter)
        {
            switch (quarter)
            {
                case 1: return Vector2.right;
                case 2: return Vector2.up;
                case 3: return Vector2.left;
                default: return Vector2.down;
            }
        }
    }
}
