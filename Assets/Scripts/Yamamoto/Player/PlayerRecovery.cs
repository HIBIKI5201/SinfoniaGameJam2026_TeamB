using System;
using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Player
{
    /// <summary>
    /// 場外が確定したときに、敗北か、カンテラの近くへの復帰かを決めて実行する。
    /// 契約の精算（230・240）より後、敗北の確定（500）より前に動くので、契約失敗が必ず優先される。
    /// </summary>
    [DefaultExecutionOrder(400), DisallowMultipleComponent]
    public sealed class PlayerRecovery : MonoBehaviour
    {
        // 処理落ちの1フレームで演出が飛ばないようにする上限。
        private const float LongestFrame = 0.1f;

        /// <summary>転移中。ゲーム時間は止まっている。</summary>
        public bool Active { get; private set; }
        /// <summary>場外は確定したが、まだ復帰できていない。Last Standの発動を待たせる。</summary>
        internal bool HoldsLastStand { get; private set; }
        /// <summary>空きがなく、復帰先を探し続けている。</summary>
        public bool Waiting { get; private set; }
        public Vector2 Destination { get; private set; }
        public bool OnFloor { get; private set; }
        /// <summary>直前の復帰が、練習地点への巻き戻しだったか。試練以外では常にfalse。</summary>
        public bool Rewound { get; private set; }

        /// <summary>
        /// 試練用。近くに安全な足場がないとき、周りを練習地点の状態に戻して体を置く位置を返す。
        /// 本編ではnullのままで、空中への復帰や空き待ちになる。
        /// </summary>
        internal Func<Vector2> Rewind { get; set; }
        /// <summary>試練用。穴の底など、復帰先にしない場所。本編ではnull。</summary>
        internal Predicate<Vector2> Avoid { get; set; }

        /// <summary>ボス部屋の範囲。入れると部屋の中だけに戻し、戻せる場所がなければ残機に関係なく敗北を通知する。</summary>
        internal Rect? Room { get; set; }

        /// <summary>復帰後の無敵の倍率。本編で難易度ごとに変える。</summary>
        internal float ProtectionRate { get; set; } = 1f;

        /// <summary>転移の開始。引数はライフを減らしたか。</summary>
        public event Action<bool> Started;
        /// <summary>再構築の完了。</summary>
        public event Action Finished;

        private RecoverySettings _settings;
        private GameManager _game;
        private LifeManager _life;
        private MiasmaDetector _area;
        private PlayerDamageController _damage;
        private PlayerDamageVfx _damageView;
        private PlayerMovement _movement;
        private PlayerShooter _shooter;
        private PlayerInputHandler _input;
        private DivineEyeController _eye;
        private GravityController _gravity;
        private BoxCollider2D _box;
        private PlayerAnimationController _animation;
        private SpriteRenderer _visual;
        private RecoverySpot _spot;
        private RecoveryLight _light;
        private GroupAudioPlayer _audio;
        private bool _requested, _mustRewind, _grantsProtection;
        private float _elapsed, _speed;

        private void Awake()
        {
            _settings = Resources.Load<RecoverySettings>("RecoverySettings");
            if (_settings == null) _settings = ScriptableObject.CreateInstance<RecoverySettings>();
            _damage = GetComponent<PlayerDamageController>();
            _damageView = GetComponent<PlayerDamageVfx>();
            _movement = GetComponent<PlayerMovement>();
            _shooter = GetComponent<PlayerShooter>();
            _input = GetComponent<PlayerInputHandler>();
            _eye = GetComponent<DivineEyeController>();
            _gravity = GetComponent<GravityController>();
            _box = GetComponent<BoxCollider2D>();
            _animation = GetComponentInChildren<PlayerAnimationController>();
            _visual = _animation.GetComponent<SpriteRenderer>();
        }

        /// <summary>ゲーム開始時に1回呼ぶ。マップの生成は終わっていること。</summary>
        internal void Begin(GameManager game, LifeManager life, MiasmaDetector area)
        {
            Stop();
            _game = game;
            _life = life;
            _area = area;
            _audio = FindFirstObjectByType<GroupAudioPlayer>();
            if (_area != null) _spot = new RecoverySpot(_settings, _box, _area.Lamp, Room) { Avoid = Avoid };
            // 初めて落ちた瞬間に引っかからないよう、光と音をここで用意しておく。
            _light ??= new RecoveryLight(_settings);
            LoadSound(_settings.dissolveSe);
            LoadSound(_settings.rebuildSe);
        }

        private static void LoadSound(AudioGroup group)
        {
            if (group == null) return;
            for (int i = 0; i < group.Count; i++)
            {
                var clip = group.GetClip(i);
                if (clip != null) clip.LoadAudioData();
            }
        }

        /// <summary>場外の確定を受け取る。契約の精算を待ち、同じフレームのLateUpdateで処理する。</summary>
        internal void Request() => _requested = true;

        /// <summary>試練用。足場を探さずに、必ず練習地点へ戻す。</summary>
        internal void RequestRewind() => _requested = _mustRewind = true;

        private void LateUpdate()
        {
            if (Active)
            {
                Advance();
                return;
            }
            // 空きを待っている間に自力で戻れたら、そこで終わりにする。
            if (Waiting && _area.IsInside) Waiting = false;
            if (!_requested) return;
            _requested = false;
            if (_spot == null || _game.CurrentState != GameState.Playing || _game.DefeatPending || !_damage.Playing) return;
            Confirm();
        }

        private void Confirm()
        {
            var receiver = _damage.Receiver;
            bool free = Waiting || _area.ProtectedAtExit || receiver.IsInvincible;
            if (!free && _life.RemainingLives <= 0)
            {
                // 先に敗因を瘴気で予約する。後から届くライフ切れの通知では上書きされない。
                _game.RequestDefeat(DefeatReason.Miasma);
                _life.TakeDamage();
                return;
            }

            // 復帰の無敵で免除されたときは、残り時間を引き継ぐだけで付け直さない。
            bool byRecovery = receiver.IsInvincible ? receiver.IsRecoveryProtection : _area.RecoveryProtectedAtExit;
            _grantsProtection = Waiting || !free || !byRecovery;
            // 必ず練習地点へ戻すときは、足場を探さない。
            bool mustRewind = _mustRewind && Rewind != null;
            Vector2 point = default;
            bool onFloor = false;
            bool found = !mustRewind && _spot.TryFind(_area.Frame.Current, _gravity.Axes, out point, out onFloor);
            Rewound = Rewind != null && (mustRewind || !found || !onFloor);
            _mustRewind = false;
            if (!found && !Rewound && Waiting)
            {
                _area.Rearm();
                return;
            }

            if (!found && Room.HasValue)
            {
                _game.RequestDefeat(DefeatReason.Miasma);
                return;
            }

            HoldsLastStand = true;
            if (!free) _life.TakeDamage();
            ClearActions();
            Vector2 from = _box.bounds.center;
            if (Rewound)
            {
                point = Rewind();
                found = onFloor = true;
            }
            if (found) StartTransfer(from, point, onFloor, !free && !_life.Unlimited);
            else WaitForSpace();
        }

        // 転移の前からの操作を残さない。重力・進路・魂・飛んでいる弾と各待ち時間には触らない。
        private void ClearActions()
        {
            _eye.CancelForRecovery();
            if (_movement.Hanging) _movement.Vine.ReleaseForRecovery();
            _shooter.StopForRecovery();
            _damage.ClearInputLock();
            _movement.ResetKnockback();
            if (TryGetComponent<ComboManager>(out var combo)) combo.MissCombo();
        }

        private void StartTransfer(Vector2 from, Vector2 point, bool onFloor, bool lostLife)
        {
            Waiting = false;
            Active = true;
            Destination = point;
            OnFloor = onFloor;
            _elapsed = 0f;
            // 神の目は終了済みなので、ここで覚えるのは神の目を使う前の速さ。
            _speed = Time.timeScale;
            Time.timeScale = 0f;
            _eye.InRecovery = true;
            ShowPlayer(false);
            Vector2 scale = _box.transform.lossyScale;
            _light.Show(from, point, _movement.Axes.RightDirection * (_box.size.x * 0.5f * scale.x),
                _movement.Axes.UpDirection * (_box.size.y * 0.5f * scale.y));
            if (_audio != null) _audio.PlaySe(_settings.dissolveSe);
            Started?.Invoke(lostLife);
        }

        private void Advance()
        {
            if (_eye.Paused) return;
            // 転移だけは止まったゲーム時間ではなく、実際の時間で進める。
            _elapsed += Mathf.Min(Time.unscaledDeltaTime, LongestFrame);
            if (_elapsed < _settings.transferSeconds) _light.Move(_elapsed / _settings.transferSeconds);
            else FinishTransfer();
        }

        private void FinishTransfer()
        {
            _movement.PlaceAt(Destination);
            EndStop();
            _animation.ResetSpawnPose();
            _input.ResumeAfterRecovery();
            _area.Rearm();
            Settle();
            if (_audio != null) _audio.PlaySe(_settings.rebuildSe);
            Finished?.Invoke();
        }

        // 画面内のどこにも空きがないとき。動かさず時間も止めず、空くまで追加消費なしで探し続ける。
        private void WaitForSpace()
        {
            Waiting = true;
            Settle();
            _area.Rearm();
        }

        // 無敵を付け、待たせていたLast Standを必要なら発動する。
        private void Settle()
        {
            _damage.ProtectAfterRecovery(_grantsProtection ? _settings.protectionSeconds * ProtectionRate : 0f);
            HoldsLastStand = false;
            _damage.LivesChanged(_life.RemainingLives);
        }

        // 終了・リトライ・破棄で中断しても、時間の停止と非表示を残さない。
        private void EndStop()
        {
            if (!Active) return;
            Active = false;
            Time.timeScale = _speed;
            _eye.InRecovery = false;
            _light.Hide();
            ShowPlayer(true);
        }

        private void ShowPlayer(bool visible)
        {
            if (TryGetComponent<VineGrabView>(out var vine)) vine.Hide();
            if (_visual != null) _visual.enabled = visible;
            if (_damageView != null) _damageView.Show(visible);
            _shooter.ShowRosary(visible);
        }

        /// <summary>ゲーム終了や切断で呼ぶ。途中の転移は復帰させずに打ち切る。</summary>
        internal void Stop()
        {
            EndStop();
            _requested = _mustRewind = Waiting = HoldsLastStand = false;
            _spot = null;
        }

        private void OnDisable() => Stop();
        private void OnDestroy() => _light?.Dispose();
    }
}
