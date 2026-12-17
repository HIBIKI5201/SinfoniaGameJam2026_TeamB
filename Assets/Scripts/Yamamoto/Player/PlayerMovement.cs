using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Yamamoto.Player
{
    /// <summary>重力に直交する移動、地形との接触、地上ジャンプを担当する。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(GravityController))]
    public sealed class PlayerMovement : MonoBehaviour
    {
        /// <summary>移動・ジャンプ・接地で共有するワールドXYの方向基準。</summary>
        public PlayerAxes Axes => _gravity.Axes;

        /// <summary>現在の上方向に体を支えている地形があるか。</summary>
        public bool IsGrounded => isActiveAndEnabled && !_jumpStarted && HasSupport(Axes);

        /// <summary>通常移動とジャンプを受け付けない間はtrue。</summary>
        public bool IsMovementLocked { get; private set; }

        /// <summary>現在の移動要求。左が-1、右が+1、無入力は0。</summary>
        public float HorizontalInput { get; private set; }

        /// <summary>入力を止める際、解除後に古い移動要求を持ち越さない。</summary>
        /// <param name="locked">trueで操作を停止する。重力や外力は止めない。</param>
        public void SetMovementLocked(bool locked)
        {
            IsMovementLocked = locked;
            if (locked) HorizontalInput = 0f;
        }

        /// <summary>次の物理更新から使う左右入力を設定する。</summary>
        /// <param name="horizontalInput">画面左-1から右+1まで。</param>
        public void SetHorizontalInput(float horizontalInput)
        {
            HorizontalInput = IsMovementLocked ? 0f : Mathf.Clamp(horizontalInput, -1f, 1f);
        }

        /// <summary>接地中に限り、重力と反対向きに力積を加える。</summary>
        /// <returns>この呼び出しでジャンプした場合だけtrue。</returns>
        public bool TryJump()
        {
            if (IsMovementLocked || !IsGrounded) return false;

            // 接触点が次の物理計算まで残っても、再度ジャンプさせない。
            _jumpStarted = true;
            _hadSupport = false;
            _body.AddForce(Axes.UpDirection * _jumpImpulse, ForceMode2D.Impulse);
            return true;
        }

        /// <summary>発射時の上方向だけ補正する。通常ジャンプの速さを制限しない。</summary>
        public bool ApplyRecoil(Vector2 up, float addition, float minimum, float maximum)
        {
            if (IsMovementLocked || !isActiveAndEnabled) return false;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_groundLayers);
            _collider.GetContacts(filter, _contacts);
            foreach (var contact in _contacts)
                if (contact.collider is TilemapCollider2D && Vector2.Dot(contact.normal, up) < -0.5f)
                    return false;

            Vector2 velocity = _body.linearVelocity;
            float speed = Vector2.Dot(velocity, up);
            if (speed >= maximum) return false;
            float target = Mathf.Clamp(speed + addition, minimum, maximum);
            _body.linearVelocity = velocity + up * (target - speed);
            return true;
        }

        [Header("地上（速度はユニット/秒、加減速はユニット/秒²）")]
        [SerializeField, Min(0f)] private float _groundSpeed = 5.5f;
        [SerializeField, Min(0f)] private float _groundAcceleration = 45f;
        [SerializeField, Min(0f)] private float _groundDeceleration = 60f;

        [Header("空中（速度はユニット/秒、加減速はユニット/秒²）")]
        [SerializeField, Min(0f)] private float _airSpeed = 5.5f;
        [SerializeField, Min(0f)] private float _airAcceleration = 25f;
        [SerializeField, Min(0f)] private float _airDeceleration = 20f;

        [Header("ジャンプ・接地")]
        [SerializeField, Min(0.01f), Tooltip("ジャンプの力積（N·s）")] private float _jumpImpulse = 10.5f;
        [SerializeField, Tooltip("このレイヤー上のTilemapCollider2Dだけを地形にする")]
        private LayerMask _groundLayers = 1;
        [SerializeField, Range(0f, 89f)] private float _maxSlopeAngle = 45f;
        [SerializeField, Min(0f), Tooltip("足裏から地形の継ぎ目を確認する距離（ユニット）")]
        private float _seamDistance = 0.04f;
        [SerializeField] private SpriteRenderer _visual;

        [SerializeField, Min(0f), Tooltip("プレイヤー専用の重力加速度（ユニット/秒²）")]
        private float _gravityAcceleration = 29.43f;

        private readonly List<ContactPoint2D> _contacts = new List<ContactPoint2D>(8);
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(4);
        private bool _hadSupport;
        private GravityController _gravity;
        private Rigidbody2D _body;
        private BoxCollider2D _collider;
        private bool _jumpStarted;

        // 物理衝突で止められた速度を、次の発動で復活させない。
        private Vector2 _knockback;
        private DivineEyeController _eye;
        public Vector2 KnockbackVelocity => _knockback;
        internal float EyeGravityMultiplier { get; set; } = 1f;

        public void ApplyKnockback(Vector2 worldVelocity)
        {
            _knockback += worldVelocity;
            _body.linearVelocity += worldVelocity;
        }

        internal void ResetKnockback() => _knockback = Vector2.zero;

        private void LimitKnockback()
        {
            Vector2 actual = _body.linearVelocity;
            _knockback.x = Mathf.Clamp(_knockback.x, Mathf.Min(actual.x, 0f), Mathf.Max(actual.x, 0f));
            _knockback.y = Mathf.Clamp(_knockback.y, Mathf.Min(actual.y, 0f), Mathf.Max(actual.y, 0f));
        }

        internal void BeginEye()
        {
            HorizontalInput = 0f;
            LimitKnockback();
            _body.linearVelocity = _knockback;
        }

        private void Awake()
        {
            _eye = GetComponent<DivineEyeController>();
            _gravity = GetComponent<GravityController>();
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = 0f;
            _collider = GetComponent<BoxCollider2D>();
        }

        private void OnDisable()
        {
            HorizontalInput = 0f;
            _jumpStarted = false;
            _hadSupport = false;
        }

        private void FixedUpdate()
        {
            bool grounded = IsGrounded;
            _hadSupport = grounded;
            _jumpStarted = false;
            float speed = grounded ? _groundSpeed : _airSpeed;
            float acceleration = grounded ? _groundAcceleration : _airAcceleration;
            float deceleration = grounded ? _groundDeceleration : _airDeceleration;
            float rate = HorizontalInput == 0f ? deceleration : acceleration;

            Vector2 right = Axes.RightDirection;
            Vector2 velocity = _body.linearVelocity;
            float current = Vector2.Dot(velocity, right);
            float next = Mathf.MoveTowards(current, HorizontalInput * speed, rate * Time.fixedDeltaTime);
            // 速度全体を作り直さず、重力に直交する成分の差だけを適用する。
            if (next != current) _body.linearVelocity = velocity + right * (next - current);

            if (_knockback != Vector2.zero)
            {
                // 横減速は上で適用済み。外力の記録だけを二重に減速させない。
                LimitKnockback();
            }
            float multiplier = _eye != null && _eye.IsDivineEyeActive ? EyeGravityMultiplier : 1f;
            _body.AddForce(Axes.GravityDirection * (_gravityAcceleration * _body.mass * multiplier));
            if (HorizontalInput != 0f) _visual.flipX = HorizontalInput < 0f;
        }

        private bool HasSupport(PlayerAxes axes)
        {
            Vector2 up = axes.UpDirection;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_groundLayers);
            _collider.GetContacts(filter, _contacts);
            float minDot = Mathf.Cos(_maxSlopeAngle * Mathf.Deg2Rad);
            foreach (ContactPoint2D contact in _contacts)
            {
                if (!(contact.collider is TilemapCollider2D)) continue;
                if (Vector2.Dot(contact.normal, up) < minDot) continue;
                // 離陸直後など、前回の接触面から離れている間は支えに数えない。
                if (Vector2.Dot(_body.linearVelocity, contact.normal) > 0.01f) continue;
                return true;
            }
            // タイルのわずかな凹凸で接触が抜けたときだけ足裏の下を調べる。
            // 空中からの着地を先取りせず、足場を離れた後の猶予時間も設けない。
            if (!_hadSupport || _seamDistance <= 0f) return false;

            Vector2 size = _collider.size * (Vector2)transform.lossyScale;
            Vector2 center = _body.position + axes.GravityDirection * (size.y * 0.25f);
            Vector2 strip = new Vector2(size.x * 0.9f, 0.02f);
            float distance = size.y * 0.25f - strip.y * 0.5f + _seamDistance;
            Physics2D.BoxCast(center, strip, axes.RotationAngle, axes.GravityDirection,
                filter, _hits, distance);
            foreach (RaycastHit2D hit in _hits)
            {
                // 開始時点で壁と重なると、法線にキャストの逆方向が返るため除く。
                if (hit.distance > 0f && hit.collider is TilemapCollider2D &&
                    Vector2.Dot(hit.normal, up) >= minDot) return true;
            }
            return false;
        }
    }
}
