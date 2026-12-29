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
        public bool IsGrounded => isActiveAndEnabled && !Hanging && !_turnPending && !_jumpStarted && HasSupport(Axes);

        /// <summary>通常移動を制限する。被弾中の正当なジャンプは許可する。</summary>
        public bool IsMovementLocked { get; private set; }

        /// <summary>現在の移動要求。左が-1、右が+1、無入力は0。</summary>
        public float HorizontalInput { get; private set; }

        /// <summary>入力を止める際、解除後に古い移動要求を持ち越さない。</summary>
        /// <param name="locked">trueで操作を停止する。重力や外力は止めない。</param>
        public void SetMovementLocked(bool locked)
        {
            _damageLock = false;
            IsMovementLocked = locked;
            if (locked)
            {
                HorizontalInput = 0f;
                ClearJumpInput();
            }
        }

        /// <summary>次の物理更新から使う左右入力を設定する。</summary>
        /// <param name="horizontalInput">画面左-1から右+1まで。</param>
        public void SetHorizontalInput(float horizontalInput)
        {
            HorizontalInput = IsMovementLocked ? 0f : Mathf.Clamp(horizontalInput, -1f, 1f);
        }

        /// <summary>床による支持と、操作上のジャンプ許可を分ける。</summary>
        public bool CanJump => AcceptsJump && !_jumpStarted &&
            (IsGrounded || _coyote > 0f || (_hadSupport && CanLeaveFloor && _coyoteSeconds > 0f));
        public float CoyoteRemaining => _hadSupport && !IsGrounded && CanLeaveFloor ? _coyoteSeconds : _coyote;
        private bool CanLeaveFloor => !_airborneJump && !_recoil && _knockback == Vector2.zero;
        public float BufferRemaining => _buffer;
        internal float SeamDistance => _seamDistance;
        internal float GravityAcceleration => _gravityAcceleration;
        internal float AirDeceleration => _airDeceleration;
        public float LastStepHeight { get; private set; }
        public bool Recoiling => _recoil;

        /// <summary>実際にジャンプしたときに通知する。引数は踏み切り時の接地状態。</summary>
        internal event System.Action<bool> Jumped;
        /// <summary>PlaceAtで置き直したときに通知する。そこまでの移動を、歩きや落下と数えないため。</summary>
        internal event System.Action Placed;

        private bool _damageLock;

        /// <summary>つかまり蔦の処理。プレイヤーに付いていなければnull。</summary>
        internal PlayerVineGrab Vine { get; set; }
        /// <summary>蔦につかまっている間は、移動・重力・ジャンプの通常処理を止める。</summary>
        internal bool Hanging => Vine != null && Vine.Holding;

        /// <summary>つかまる前の移動・反動・ジャンプの権利を残さない。</summary>
        internal void BeginHang()
        {
            HorizontalInput = 0f;
            _knockback = Vector2.zero;
            _damageImpulse = false;
            ResetHover();
            ClearJumpInput();
            _recoil = _jumpStarted = false;
            // 手を離した後に、歩いて離地したときのジャンプ猶予を与えない。
            _airborneJump = true;
        }

        /// <summary>手を離した直後に、地上と同じ強さで1回だけ跳ぶ。</summary>
        internal void JumpFromVine() => Jump();

        internal void LockForDamage()
        {
            // 有効だった離地猶予だけを保存。空中で被弾しても権利は増やさない。
            float remaining = IsGrounded ? _coyoteSeconds : CoyoteRemaining;
            SetMovementLocked(true);
            _damageLock = true;
            _coyote = remaining;
            ResetHover();
        }

        private bool AcceptsJump => isActiveAndEnabled && (!IsMovementLocked || _damageLock) && Time.timeScale > 0f &&
            !_gravity.IsRotating && !_gravity.IsDivineEyeActive && !_turnPending && !Hanging &&
            (_shooter == null || !_shooter.Ended);

        // TryJump は従来どおり即時の成否を返す。先行入力は押下イベントからだけ登録する。
        public bool TryJump()
        {
            if (!CanJump) return false;
            Jump();
            return true;
        }

        internal bool RequestJump()
        {
            if (!AcceptsJump) return false;
            if (TryJump()) return true;
            if (!_jumpStarted && LandingSoon())
            {
                _buffer = _bufferSeconds;
                _waitingForFloor = true;
            }
            return false;
        }

        // 聖靴と同じキーなので、落下中の押し直しに限り着地を予測する。
        // 予測は入力の振り分けだけに使い、実際の支持が得られるまでは跳ばない。
        private bool LandingSoon()
        {
            if (_bufferSeconds <= 0f) return false;
            Vector2 down = Axes.GravityDirection;
            Vector2 velocity = _body.linearVelocity;
            if (Vector2.Dot(velocity, down) < 0f) return false;
            float t = _bufferSeconds;
            Vector2 path = velocity * t + down * (0.5f * _gravityAcceleration * t * (t + Time.fixedDeltaTime));
            Vector2 size = Vector2.Scale(_outerSize, transform.lossyScale);
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_groundLayers);
            Vector2 start = _body.position + down * (size.y * 0.5f - 0.02f);
            path += down * 0.025f;
            Physics2D.BoxCast(start, new Vector2(size.x * 0.94f, 0.02f), Axes.RotationAngle,
                path.normalized, filter, _hits, path.magnitude);
            return SupportedHit(-down, Mathf.Cos(_maxSlopeAngle * Mathf.Deg2Rad));
        }

        internal bool WaitingForFloor => _waitingForFloor;

        internal bool TakeBufferedJump()
        {
            bool jumped = _bufferedJump;
            _bufferedJump = false;
            return jumped;
        }

        private void Jump()
        {
            // 猶予ジャンプでは落下速度や聖靴の上昇速度を重ねない。横方向の慣性は維持。
            ResetHover();
            bool grounded = IsGrounded;
            if (!grounded || _damageLock)
            {
                if (_damageLock) _knockback = Axes.RightDirection * Vector2.Dot(Axes.RightDirection, _knockback);
                Vector2 up = Axes.UpDirection;
                _body.linearVelocity -= up * Vector2.Dot(_body.linearVelocity, up);
            }
            _waitingForFloor = false;
            _jumpStarted = true;
            _hadSupport = false;
            _coyote = _buffer = _recent = 0f;
            _recoil = false;
            _airborneJump = true;
            _body.AddForce(Axes.UpDirection * _jumpImpulse, ForceMode2D.Impulse);
            Jumped?.Invoke(grounded);
        }

        internal void ClearJumpInput()
        {
            _waitingForFloor = _bufferedJump = false;
            _coyote = _buffer = _recent = 0f;
            _hadSupport = false;
        }

        private void OnTurn(int direction)
        {
            _hoverLeft = 0f;
            ClearJumpInput();
            _turnPending = true;
        }

        private void ResetMotionState()
        {
            ResetHover();
            ClearJumpInput();
            _recoil = _airborneJump = _jumpStarted = false;
            // 再配置直後には直前の床の接触点が1ステップ残ることがある。
            _turnPending = true;
            LastStepHeight = 0f;
        }

        /// <summary>発射時の上方向だけ補正する。通常ジャンプの速さを制限しない。</summary>
        public bool ApplyRecoil(Vector2 up, float addition, float minimum, float maximum)
        {
            if (IsMovementLocked || !isActiveAndEnabled) return false;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_groundLayers);
            _collider.GetContacts(filter, _contacts);
            foreach (var contact in _contacts)
                if (IsTerrain(contact.collider) && Vector2.Dot(contact.normal, up) < -0.5f)
                    return false;

            Vector2 velocity = _body.linearVelocity;
            float speed = Vector2.Dot(velocity, up);
            if (speed >= maximum) return false;
            float target = Mathf.Clamp(speed + addition, minimum, maximum);
            // 離地と同じ描画フレームの発射でも、物理更新前の猶予を一度だけ確定する。
            if (_hadSupport && !IsGrounded && CanLeaveFloor)
            {
                _hadSupport = false;
                _coyote = _coyoteSeconds;
            }
            _body.linearVelocity = velocity + up * (target - speed);
            _hoverLeft = 0f;
            _recoil = target > 0f;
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
        [SerializeField, Tooltip("このレイヤー上のTilemapとそのCompositeだけを地形にする")]
        private LayerMask _groundLayers = 1;
        [SerializeField, Range(0f, 89f)] private float _maxSlopeAngle = 45f;
        [SerializeField, Range(0f, 0.15f), Tooltip("歩行中に足裏の小さな隙間を調べる距離（ユニット）")]
        private float _seamDistance = 0.075f;
        [Header("地形補助（距離はユニット）")]
        [SerializeField, Range(0f, 0.08f), Tooltip("外寸を維持して角を丸める半径。再生中も変更可能")]
        private float _edgeRadius = 0.02f;
        [SerializeField, Tooltip("歩行中の足元の突起だけを補助する")] private bool _stepEnabled = true;
        [SerializeField, Range(0f, 0.15f), Tooltip("足裏からの許容段差。0で無効")]
        private float _stepLimit = 0.048f;
        [SerializeField, Tooltip("床を確認できたときだけ、凹凸による小さな跳ねを抑える")]
        private bool _followGround = true;
        [SerializeField, Tooltip("ノックバック中の段差補助。操作ロックが常に優先")]
        private ForceAssist _knockbackAssist = ForceAssist.Off;
        [SerializeField, Tooltip("聖靴反動中の段差補助。上昇中は常に無効")]
        private ForceAssist _recoilAssist = ForceAssist.Off;

        [Header("ジャンプ猶予（ゲーム内秒）")]
        [SerializeField, Range(0f, 0.3f), Tooltip("歩いて離地した直後、1度だけジャンプできる時間")]
        private float _coyoteSeconds = 0.15f;
        [SerializeField, Range(0f, 0.2f), Tooltip("着地前の押下を保持する時間。長押しで更新しない")]
        private float _bufferSeconds = 0.10f;

        internal enum ForceAssist { Off, Half, Tiny, Walking }
        private readonly TerrainStepProbe _step = new TerrainStepProbe();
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
        private bool _waitingForFloor, _bufferedJump;
        private bool _airborneJump, _turnPending, _recoil;
        private float _buffer, _coyote, _recent;
        private PlayerShooter _shooter;
        private Vector2 _outerSize;
        private float _appliedRadius = -1f;

        // 比較シーン用。値はインスタンスごとに切り替え、Prefabや他のプレイヤーに書き戻さない。
        internal enum TerrainMode { Original, H3, Improved }
        private TerrainMode _mode = TerrainMode.Improved;
        internal void ConfigureTerrain(TerrainMode mode, float coyote, float buffer, bool steps, bool follow)
        {
            _mode = mode;
            _edgeRadius = mode == TerrainMode.Original ? 0f : 0.02f;
            _seamDistance = mode == TerrainMode.Original ? 0.04f : 0.075f;
            _stepLimit = mode == TerrainMode.H3 ? 0.085f : 0.048f;
            _stepEnabled = steps && mode != TerrainMode.Original;
            _followGround = follow && mode == TerrainMode.Improved;
            _coyoteSeconds = Mathf.Clamp(coyote, 0f, 0.3f);
            _bufferSeconds = Mathf.Clamp(buffer, 0f, 0.2f);
            ApplyRadius();
            ResetMotionState();
        }

        private void OnValidate()
        {
            _edgeRadius = Limit(_edgeRadius, 0.08f);
            _stepLimit = Limit(_stepLimit, 0.15f);
            _seamDistance = Limit(_seamDistance, 0.15f);
            _coyoteSeconds = Limit(_coyoteSeconds, 0.3f);
            _bufferSeconds = Limit(_bufferSeconds, 0.2f);
        }

        private static float Limit(float value, float max) => float.IsFinite(value) ? Mathf.Clamp(value, 0f, max) : 0f;

        private void ApplyRadius()
        {
            float radius = Mathf.Min(_edgeRadius, 0.45f * Mathf.Min(_outerSize.x, _outerSize.y));
            if (_appliedRadius == radius) return;
            _appliedRadius = radius;
            _collider.edgeRadius = 0f;
            _collider.size = _outerSize - Vector2.one * (2f * radius);
            _collider.edgeRadius = radius;
        }

        private static float AssistedLimit(ForceAssist mode, float limit)
        {
            switch (mode)
            {
                case ForceAssist.Walking: return limit;
                case ForceAssist.Half: return limit * 0.5f;
                case ForceAssist.Tiny: return Mathf.Min(limit, 0.03f);
                default: return 0f;
            }
        }

        // 物理衝突で止められた速度を、次の発動で復活させない。
        private Vector2 _knockback;
        private DivineEyeController _eye;
        // 旧ピースと、同じオブジェクト上で地形を合成する新ピースの両方を扱う。
        internal static bool IsTerrain(Collider2D surface) =>
            surface is TilemapCollider2D ||
            surface is CompositeCollider2D && surface.TryGetComponent<TilemapCollider2D>(out _);

        private bool _damageImpulse;
        private float _damageDecay;

        internal void StartDamageImpulse(Vector2 velocity, float decay)
        {
            _knockback = velocity;
            _body.linearVelocity = velocity;
            _damageDecay = Mathf.Max(1f, decay);
            _damageImpulse = true;
        }

        public Vector2 KnockbackVelocity => _knockback;
        internal float EyeGravityMultiplier { get; set; } = 1f;

        public void ApplyKnockback(Vector2 worldVelocity)
        {
            if (worldVelocity == Vector2.zero) return;
            ClearJumpInput();
            _knockback += worldVelocity;
            _body.linearVelocity += worldVelocity;
        }

        internal void ResetKnockback()
        {
            _knockback = Vector2.zero;
            _damageImpulse = false;
            ResetMotionState();
        }

        /// <summary>場外復帰用。向きを変えず、速度0で指定位置に置く。</summary>
        internal void PlaceAt(Vector2 point)
        {
            transform.position = new Vector3(point.x, point.y, transform.position.z);
            _body.position = point;
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0f;
            HorizontalInput = 0f;
            ResetKnockback();
            Physics2D.SyncTransforms();
            Placed?.Invoke();
        }

        private void LimitKnockback()
        {
            Vector2 actual = _body.linearVelocity;
            _knockback.x = Mathf.Clamp(_knockback.x, Mathf.Min(actual.x, 0f), Mathf.Max(actual.x, 0f));
            _knockback.y = Mathf.Clamp(_knockback.y, Mathf.Min(actual.y, 0f), Mathf.Max(actual.y, 0f));
        }

        [Header("聖靴連射終了時の滞空補助")]
        [SerializeField] private bool _hoverEnabled = true;
        [SerializeField, Min(0)] private float _hoverSeconds = 0.2f;
        [SerializeField, Range(0, 1)] private float _hoverGravity = 0.4f;
        private float _hoverLeft;
        private bool _hoverUsed;

        private void ResetHover()
        {
            _hoverLeft = 0f;
            _hoverUsed = false;
        }

        // 同じ滞空中に押し直しても補助を重ねない。
        internal void EndHover()
        {
            if (!_hoverEnabled || _hoverUsed || !AcceptsJump || IsGrounded) return;
            _hoverUsed = true;
            _hoverLeft = _hoverSeconds;
        }

        internal void BeginEye()
        {
            HorizontalInput = 0f;
            _hoverLeft = 0f;
            ClearJumpInput();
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
            _outerSize = _collider.size + Vector2.one * (2f * _collider.edgeRadius);
            _shooter = GetComponent<PlayerShooter>();
            ApplyRadius();
        }

        private void OnEnable()
        {
            _gravity.TurnStarted += OnTurn;
        }

        private void OnDisable()
        {
            HorizontalInput = 0f;
            _gravity.TurnStarted -= OnTurn;
            ResetMotionState();
        }

        private void FixedUpdate()
        {
            ApplyRadius();
            if (Hanging) return;
            // 接触で失った外力を先に除き、同じ方向の再加速をノックバックと誤認しない。
            if (_knockback != Vector2.zero) LimitKnockback();
            LastStepHeight = 0f;
            bool rotating = _gravity.IsRotating;
            bool grounded = IsGrounded;
            float dt = Time.fixedDeltaTime;
            if (!rotating && _turnPending)
            {
                // 終端の姿勢を物理計算するまでは直前の接触を使わない。
                _turnPending = false;
                grounded = false;
            }
            bool free = AcceptsJump;
            if (grounded)
            {
                ResetHover();
                _airborneJump = false;
            }
            if (grounded || Vector2.Dot(_body.linearVelocity, Axes.UpDirection) < -0.8f) _recoil = false;

            if (!free) ClearJumpInput();
            else
            {
                // 正常な離地でのみ開始する。反動中の残り時間も同じ物理時計で減らす。
                if (!grounded && _hadSupport && CanLeaveFloor)
                    _coyote = _coyoteSeconds;
                _coyote = grounded || _coyote <= dt + 0.00001f ? 0f : _coyote - dt;
                _recent = grounded ? 0.04f : Mathf.Max(0f, _recent - dt);
                if (_waitingForFloor && grounded)
                {
                    Jump();
                    _bufferedJump = true;
                    grounded = false;
                }
                // 直前の物理ステップ終端（期限ちょうど）の接地も受け付ける。
                if (_buffer + 0.00001f < dt) _waitingForFloor = false;
                _buffer = Mathf.Max(0f, _buffer - dt);
                _hadSupport = grounded;
            }
            _jumpStarted = false;
            float speed = grounded ? _groundSpeed : _airSpeed;
            float acceleration = grounded ? _groundAcceleration : _airAcceleration;
            float deceleration = grounded ? _groundDeceleration : _airDeceleration;
            float rate = HorizontalInput == 0f ? deceleration : acceleration;

            Vector2 right = Axes.RightDirection;
            Vector2 velocity = _body.linearVelocity;
            // 被弾時だけ専用の減衰を使い、壁で失った速度を再適用しない。
            if (_damageImpulse && _knockback != Vector2.zero)
            {
                Vector2 reduced = Vector2.MoveTowards(_knockback, Vector2.zero, _damageDecay * dt);
                velocity += reduced - _knockback;
                _knockback = reduced;
                _body.linearVelocity = velocity;
                // 操作復帰後の残りの外力に、無入力の歩行ブレーキを重ねない。
                if (IsMovementLocked || HorizontalInput == 0f) rate = 0f;
            }
            else _damageImpulse = false;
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
            if (_hoverLeft > 0f && _hoverEnabled && _hoverSeconds > 0f)
            {
                multiplier *= Mathf.Lerp(1f, _hoverGravity, _hoverLeft / _hoverSeconds);
                _hoverLeft = Mathf.Max(0f, _hoverLeft - dt);
            }
            _body.AddForce(Axes.GravityDirection * (_gravityAcceleration * _body.mass * multiplier));
            bool walking = free && HorizontalInput != 0f && !_airborneJump;
            bool improved = _mode == TerrainMode.Improved;
            float vertical = Vector2.Dot(_body.linearVelocity, Axes.UpDirection);
            if (walking && grounded && improved && _followGround && !_recoil &&
                _knockback == Vector2.zero && vertical > 0.01f && vertical < 3f)
            {
                // 足裏に床がある場合だけ、丸い角が小突起から受けた上向きの成分を抑える。
                _body.linearVelocity -= Axes.UpDirection * vertical;
            }
            if (walking && _stepEnabled && (grounded || (improved && _recent > 0f)))
            {
                float limit = _stepLimit;
                if (_knockback != Vector2.zero) limit = AssistedLimit(_knockbackAssist, limit);
                if (_recoil) limit = AssistedLimit(_recoilAssist, limit);
                LastStepHeight = _step.Lift(Axes, _body, _collider, limit, HorizontalInput,
                    _gravityAcceleration, _contacts, grounded, improved);
            }
            if (HorizontalInput != 0f) _visual.flipX = HorizontalInput < 0f;
        }

        private bool HasSupport(PlayerAxes axes)
        {
            Vector2 up = axes.UpDirection;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(_groundLayers);
            _collider.GetContacts(filter, _contacts);
            float minDot = Mathf.Cos(_maxSlopeAngle * Mathf.Deg2Rad);
            bool improved = _mode == TerrainMode.Improved;

            if ((_airborneJump || _recoil || _knockback != Vector2.zero) && Vector2.Dot(_body.linearVelocity, up) > 0.01f)
            {
                return false;
            }

            foreach (ContactPoint2D contact in _contacts)
            {
                if (!IsTerrain(contact.collider)) continue;
                if (Vector2.Dot(contact.normal, up) < minDot) continue;
                if (Vector2.Dot(_body.linearVelocity, contact.normal) > 0.01f) continue;
                return true;
            }

            if (_seamDistance <= 0f || (!improved && !_hadSupport)) return false;

            // 着地の再判定はジャンプ中のフラグや直近の接地履歴に依存させない。
            // 歩行時の継ぎ目は補助する。落下中は実接触を待ち、着地前にジャンプを消費しない。
            bool following = _hadSupport || (_recent > 0f && !_airborneJump);
            float distanceBelowFeet = following ? _seamDistance :
                Mathf.Min(_seamDistance, Physics2D.defaultContactOffset);
            float upwardSpeed = Vector2.Dot(_body.linearVelocity, up);
            if (improved && (_recoil || _gravity.IsRotating || _knockback != Vector2.zero ||
                (following ? upwardSpeed > 3f : Mathf.Abs(upwardSpeed) > 0.01f))) return false;

            Vector2 size = Vector2.Scale(_outerSize, transform.lossyScale);
            Vector2 center = _body.position - up * (size.y * 0.25f);
            Vector2 strip = new Vector2(size.x * 0.9f, 0.02f);
            float distance = size.y * 0.25f - strip.y * 0.5f + distanceBelowFeet;
            Physics2D.BoxCast(center, strip, axes.RotationAngle, -up, filter, _hits, distance);

            if (SupportedHit(up, minDot))
            {
                return true;
            }

            if (!improved)
            {
                return false;
            }

            // 壁と同じTilemapにある床では幅のあるCastの先頭が側面になることがある。
            Vector2 foot = _body.position - up * (size.y * 0.5f - 0.08f);
            for (int n = -1; n <= 1; n++)
            {
                Vector2 point = foot + axes.RightDirection * (size.x * 0.43f * n);
                Physics2D.Raycast(point, -up, filter, _hits, 0.08f + distanceBelowFeet);
                if (SupportedHit(up, minDot)) return true;
            }

            return false;
        }

        private bool SupportedHit(Vector2 up, float minDot)
        {
            foreach (RaycastHit2D hit in _hits)
                if (hit.distance > 0f && IsTerrain(hit.collider) &&
                    Vector2.Dot(hit.normal, up) >= minDot) return true;
            return false;
        }
    }
}
