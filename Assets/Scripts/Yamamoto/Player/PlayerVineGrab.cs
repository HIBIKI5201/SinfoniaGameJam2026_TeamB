using System;
using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Player
{
    /// <summary>蔦から手を離した理由。</summary>
    public enum VineLeave { TimeUp, Move, Jump, Turn, Damage, Interrupted }

    /// <summary>
    /// 落下中に蔦へつかまり、離れるまでの状態と時間を管理する。
    /// 重力の更新（-100）より後、通常の移動（0）より先に動く。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMovement), typeof(VineGrabView))]
    public sealed class PlayerVineGrab : MonoBehaviour
    {
        // 体を保持位置へ寄せる速さの上限。落下がこれより速ければ、その速さまで許す。
        private const float PullSpeed = 10f;

        [SerializeField] private GrabVineSettings _settings;

        public GrabVineSettings Settings => _settings;

        /// <summary>生成した後に付けた場合の設定。渡されるまでは蔦につかまらない。</summary>
        public void Configure(GrabVineSettings settings) => _settings = settings;

        public bool Holding { get; private set; }
        /// <summary>つかまっている残り時間。重力の回転中は減らない。</summary>
        public float HoldRemaining => Holding ? Mathf.Max(0f, _settings.holdSeconds - _held) : 0f;
        public float CooldownRemaining => Mathf.Max(0f, (float)(_readyAt - Time.timeAsDouble));
        public event Action Caught;
        public event Action<VineLeave> Left;

        internal bool Turning => _gravity.IsRotating;
        /// <summary>つかまった時点の両手の位置と体の角度。回転中の姿勢を蔦に固定するために使う。</summary>
        internal Vector2 HandPoint { get; private set; }
        internal float BodyAngle { get; private set; }

        private PlayerMovement _movement;
        private GravityController _gravity;
        private PlayerShooter _shooter;
        private Rigidbody2D _body;
        private GroupAudioPlayer _audio;
        private Vector2 _bodyPoint;
        private float _held, _pullSpeed;
        private double _readyAt;
        private int _caughtFrame;

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            _gravity = GetComponent<GravityController>();
            _shooter = GetComponent<PlayerShooter>();
            _body = GetComponent<Rigidbody2D>();
        }

        private void OnEnable()
        {
            _movement.Vine = this;
            _gravity.TurnFinished += OnTurnFinished;
        }

        private void OnDisable()
        {
            _gravity.TurnFinished -= OnTurnFinished;
            if (_movement.Vine == this) _movement.Vine = null;
            Holding = false;
            _readyAt = 0;
        }

        private void FixedUpdate()
        {
            if (_settings == null) return;
            // ゲーム終了などで操作できなくなったら、手を離して既存の処理に任せる。
            bool stopped = _movement.IsMovementLocked || (_shooter != null && _shooter.Ended);
            if (Holding && stopped) Leave(VineLeave.Interrupted);
            else if (Holding) Hold();
            else if (!stopped && !_gravity.IsRotating) TryCatch();
        }

        private void TryCatch()
        {
            if (CooldownRemaining > 0f) return;
            Vector2 up = _gravity.UpDirection;
            float speed = -Vector2.Dot(_body.linearVelocity, up);
            if (speed < _settings.minimumFallSpeed) return;

            // 今回の物理更新で重力により増える分も含め、通り過ぎる前に見つける。
            float fall = speed * Time.fixedDeltaTime + 0.02f;
            Vector2 hand = _body.position + up * _settings.handHeight;
            if (!GrabVine.TryFind(hand, up, fall, _settings.reachBelow, out float height)) return;

            Holding = true;
            _held = 0f;
            _caughtFrame = Time.frameCount;
            // 横位置はそのままで、両手の高さだけを蔦に合わせる。
            _bodyPoint = _body.position - up * height;
            HandPoint = hand - up * height;
            BodyAngle = _gravity.Axes.RotationAngle;
            _pullSpeed = Mathf.Max(PullSpeed, speed + 1f);
            _movement.BeginHang();
            if (_shooter != null) _shooter.StopBoots();
            PullToVine();
            Caught?.Invoke();
            PlayCaughtSe();
        }

        private void PlayCaughtSe()
        {
            if (_settings.caughtSe == null) return;
            if (_audio == null) _audio = FindFirstObjectByType<GroupAudioPlayer>();
            if (_audio != null) _audio.PlaySe(_settings.caughtSe);
        }

        private void Hold()
        {
            if (_gravity.IsRotating)
            {
                // 回転中は時間を止める。壁を避ける位置の補正は重力側に任せる。
                _body.linearVelocity = Vector2.zero;
                return;
            }
            _held += Time.fixedDeltaTime;
            if (_held + 0.0001f >= _settings.holdSeconds)
            {
                Leave(VineLeave.TimeUp);
                _body.linearVelocity = Vector2.zero;
                return;
            }
            PullToVine();
        }

        // 位置を直接書き換えず速度で寄せるので、壁をすり抜けない。
        private void PullToVine()
        {
            Vector2 velocity = (_bodyPoint - _body.position) / Time.fixedDeltaTime;
            _body.linearVelocity = Vector2.ClampMagnitude(velocity, _pullSpeed);
        }

        /// <summary>つかまった後の新しい入力で手を離す。回転中の入力は受け付けない。</summary>
        /// <returns>ジャンプで離れたらtrue。聖靴の長押しへつなぐために使う。</returns>
        internal bool TryLeave(PlayerCommands commands)
        {
            if (!Holding || _gravity.IsRotating) return false;
            if (commands.BootsPressed)
            {
                Leave(VineLeave.Jump);
                _movement.JumpFromVine();
                return true;
            }
            // つかまったのと同じフレームの押下は、つかまる前の操作とみなす。
            if (commands.MovePressed != 0 && Time.frameCount != _caughtFrame)
            {
                Leave(VineLeave.Move);
                _body.linearVelocity = _gravity.RightDirection * (commands.MovePressed * _settings.moveOffSpeed);
            }
            return false;
        }

        private void Leave(VineLeave reason)
        {
            Holding = false;
            _readyAt = Time.timeAsDouble + _settings.cooldownSeconds;
            Left?.Invoke(reason);
        }

        private void OnTurnFinished(bool success)
        {
            // 途中で塞がれて元の向きに戻った場合は、つかまったままにする。
            if (!Holding || !success) return;
            Leave(VineLeave.Turn);
            _body.linearVelocity = Vector2.zero;
        }

        /// <summary>受理された被弾で手を離す。敵に押された速度も残さず、その場から落とす。</summary>
        internal void ReleaseByDamage()
        {
            Leave(VineLeave.Damage);
            _body.linearVelocity = Vector2.zero;
        }

        /// <summary>場外復帰で手を離す。体を蔦へ引き戻さないよう、転移の前に呼ぶ。</summary>
        internal void ReleaseForRecovery() => Leave(VineLeave.Interrupted);

        /// <summary>時間切れ前の点滅で、今が白い側ならtrue。warningは点滅期間中かどうか。</summary>
        internal bool IsWhite(out bool warning)
        {
            float length = Mathf.Min(_settings.warningSeconds, _settings.holdSeconds);
            float time = length - HoldRemaining;
            warning = Holding && length > 0f && time > 0f;
            if (!warning || Turning) return false;
            // 点滅の速さがblinkStartからblinkEndまで一定の割合で上がるときの、通算の回数。
            float count = _settings.blinkStart * time +
                (_settings.blinkEnd - _settings.blinkStart) * time * time / (2f * length);
            return count % 1f < 0.5f;
        }
    }
}
