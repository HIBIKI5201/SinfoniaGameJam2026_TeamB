using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>物理更新後の速度と接地から、VisualのSpriteアニメーションだけを選ぶ。</summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class PlayerAnimationController : MonoBehaviour
    {
        /// <summary>出現・復帰時、足元の小さな隙間を埋める間だけ待機姿勢を保つ。移動とジャンプはすぐ反映する。</summary>
        public void ResetSpawnPose()
        {
            _spawnIdleUntil = Time.time + 0.1f;
        }

        [SerializeField, Min(0.01f), Tooltip("歩行を開始する横速度（ユニット/秒）")]
        private float _walkStartSpeed = 0.25f;
        [SerializeField, Min(0f), Tooltip("歩行を止める横速度（ユニット/秒）")]
        private float _walkStopSpeed = 0.10f;
        [SerializeField, Min(0.01f), Tooltip("歩行クリップを等速で再生する横速度（ユニット/秒）")]
        private float _walkReferenceSpeed = 5.5f;

        // Player.controller の Motion と対応する値。
        private enum Motion { Idle = 0, Walk = 1, Jump = 2, Fall = 3 }

        private static readonly int MotionId = Animator.StringToHash("Motion");
        private static readonly int WalkRateId = Animator.StringToHash("WalkRate");
        private Animator _animator;
        private PlayerMovement _movement;
        private DivineEyeController _eye;
        private Rigidbody2D _body;
        private float _spawnIdleUntil;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _movement = GetComponentInParent<PlayerMovement>();
            _eye = GetComponentInParent<DivineEyeController>();
            _body = _movement.GetComponent<Rigidbody2D>();
        }

        private void OnEnable()
        {
            ResetSpawnPose();
        }

        private void OnValidate()
        {
            _walkStopSpeed = Mathf.Min(_walkStopSpeed, _walkStartSpeed);
        }

        private void LateUpdate()
        {
            if (!_animator.isActiveAndEnabled) return;

            PlayerAxes axes = _movement.Axes;
            Vector2 velocity = _body.linearVelocity;
            float speed = Mathf.Abs(Vector2.Dot(velocity, axes.RightDirection));
            bool grounded = _movement.IsGrounded;
            float upward = Vector2.Dot(velocity, axes.UpDirection);

            Motion current = (Motion)_animator.GetInteger(MotionId);
            Motion next;
            if (speed >= _walkStartSpeed || upward > 0.1f) _spawnIdleUntil = 0f;
            if (_eye != null && _eye.IsDivineEyeActive)
            {
                next = grounded ? Motion.Idle : upward > 0.1f ? Motion.Jump : Motion.Fall;
            }
            else if (Time.time < _spawnIdleUntil)
            {
                next = Motion.Idle;
            }
            else if (!grounded)
            {
                // 歩いて落ちた場合や天井で止められた場合は踏み切りを再生しない。
                next = upward > 0.1f ? Motion.Jump : Motion.Fall;
            }
            else
            {
                // 開始と停止で異なる閾値を使い、小さな揺れで絵が往復するのを防ぐ。
                bool walking = current == Motion.Walk ? speed > _walkStopSpeed : speed >= _walkStartSpeed;
                next = walking ? Motion.Walk : Motion.Idle;
                if (walking)
                    _animator.SetFloat(WalkRateId, Mathf.Clamp(speed / _walkReferenceSpeed, 0.25f, 1.5f));
            }

            if (next == current) return;

            _animator.SetInteger(MotionId, (int)next);
            // 入力側のLateUpdateで成立したジャンプも、そのフレームに反映する。
            _animator.Update(0f);
        }
    }
}
