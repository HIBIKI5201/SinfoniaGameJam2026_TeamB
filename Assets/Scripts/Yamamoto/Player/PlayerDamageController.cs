using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>通常被弾と敵本体の接触だけを扱う。残機と勝敗の確定は進行側に委譲。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerLastStand), typeof(BoxCollider2D))]
    public sealed class PlayerDamageController : MonoBehaviour
    {
        [Header("被弾・操作制限（ゲーム内秒）")]
        [SerializeField, Min(0)] private float _startProtection = 2f;
        [SerializeField, Min(0)] private float _hitProtection = 1.5f;
        [SerializeField, Min(0)] private float _inputLock = 0.2f;
        [Header("衝突・ノックバック")]
        [SerializeField] private bool _bodyDamage = true;
        [SerializeField, Min(0), Tooltip("被弾時の初速。大きいほど遠くへ飛ぶ（ユニット/秒）")]
        private float _strength = 14.47f;
        [SerializeField, Min(1), Tooltip("被弾の外力を毎秒減らす量。大きいほど短く止まる")]
        private float _knockbackDecay = 60f;
        [SerializeField, Min(0), Tooltip("被弾時に与える初速の上限。歩行・落下・射撃の速度は制限しない")]
        private float _maxKnockbackSpeed = 18f;
        [SerializeField, Range(0, 1), Tooltip("反重力方向へ加える補正")] private float _lift;

        internal float Strength
        {
            get => _strength;
            set => _strength = Mathf.Clamp(value, 0f, _maxKnockbackSpeed);
        }
        internal float Decay => _knockbackDecay;
        internal float MaxKnockbackSpeed => _maxKnockbackSpeed;
        internal float Lift => _lift;
        internal float InputLock => _inputLock;
        /// <summary>被弾後の無敵の倍率。本編で難易度ごとに変え、開始前に渡す。</summary>
        internal float HitProtectionRate { get; set; } = 1f;

        public bool Playing { get; private set; }
        public PlayerDamageReceiver Receiver { get; private set; }
        public PlayerLastStand Boost { get; private set; }
        public Vector2 LastImpulse { get; private set; }
        public float LockRemaining => Mathf.Max(0f, (float)(_unlock - Time.timeAsDouble));
        public event Action<PlayerDamageInfo> Damaged;
        public event Action<bool> InvincibilityChanged;
        public event Action Died;

        private PlayerMovement _movement;
        private PlayerShooter _shooter;
        private BoxCollider2D _box;
        private Action _takeLife;
        private bool _locked, _protected;
        private double _unlock;
        private readonly List<Collider2D> _nearby = new List<Collider2D>(32);
        private readonly List<Collider2D> _ignored = new List<Collider2D>(8);

        private void Awake()
        {
            // 旧検証シーンはPrefabに対する追加コンポーネントとして既に持っている。
            if (!TryGetComponent(out PlayerDamageReceiver receiver))
                receiver = gameObject.AddComponent<PlayerDamageReceiver>();
            Receiver = receiver;
            Boost = GetComponent<PlayerLastStand>();
            _box = GetComponent<BoxCollider2D>();
            _movement = GetComponent<PlayerMovement>();
            _shooter = GetComponent<PlayerShooter>();
        }

        internal void Begin(Action takeLife, int lives)
        {
            if (Playing) return;
            _takeLife = takeLife;
            Playing = true;
            LastImpulse = Vector2.zero;
            Receiver.BeginPlay(Accept, _hitProtection * HitProtectionRate);
            Receiver.ProtectFor(_startProtection);
            SetProtected(Receiver.IsInvincible);
            LivesChanged(lives);
        }

        internal void LivesChanged(int lives) => Boost.SetActive(Playing && lives == 0);

        internal void Finish(bool died)
        {
            if (!Playing) return;
            Playing = false;
            Receiver.EndPlay();
            SetProtected(false);
            RestorePairs();
            _takeLife = null;
            _unlock = 0;
            if (_locked) _movement.SetMovementLocked(false);
            _locked = false;
            Boost.SetActive(false);
            _movement.ResetKnockback();
            if (died) Died?.Invoke();
        }

        public bool TryProjectile(Vector2 origin, Vector2 velocity) =>
            Request(DamageSource.Projectile, origin, velocity);

        public bool TryTrap(Vector2 origin, Vector2 direction) =>
            Request(DamageSource.Trap, origin, direction);

        private bool Request(DamageSource source, Vector2 origin, Vector2 direction) =>
            Playing && Receiver.TryTakeDamage(new PlayerDamageInfo(source, origin, direction, _strength));

        private void Accept(PlayerDamageInfo hit)
        {
            Vector2 direction = hit.Source == DamageSource.Body ?
                (Vector2)_box.bounds.center - hit.SourceWorldPosition : hit.Direction;
            Vector2 up = _movement.Axes.UpDirection;
            direction = direction.normalized + up * _lift;
            if (direction.sqrMagnitude < 0.0001f || !float.IsFinite(direction.sqrMagnitude)) direction = up;
            LastImpulse = direction.normalized * Mathf.Min(hit.KnockbackPower, _maxKnockbackSpeed);

            _shooter.CancelCharge();
            if (_movement.Hanging)
            {
                // 蔦につかまっているときは手を離すだけ。ノックバックと操作制限は発生させない。
                LastImpulse = Vector2.zero;
                _movement.Vine.ReleaseByDamage();
            }
            else
            {
                _locked = _inputLock > 0;
                _unlock = Time.timeAsDouble + _inputLock;
                if (_locked)
                {
                    _movement.LockForDamage();
                    GetComponent<PlayerInputHandler>().RequireRelease();
                }
                if (hit.EnableKnockback) _movement.StartDamageImpulse(LastImpulse, _knockbackDecay);
            }
            Damaged?.Invoke(hit);
            // TakeDamageが同期的に終了を通知することがある。
            _takeLife?.Invoke();
            if (!Playing) return;
            SetProtected(Receiver.IsInvincible);
            if (_protected) IgnoreNearby();
        }

        /// <summary>場外復帰の後すぐ動けるように、被弾の操作制限だけを解く。</summary>
        internal void ClearInputLock()
        {
            if (!_locked) return;
            _locked = false;
            _unlock = 0;
            _movement.SetMovementLocked(false);
        }

        /// <summary>場外復帰の無敵。0なら残り時間のまま。より長い無敵が残っていれば短くしない。</summary>
        internal void ProtectAfterRecovery(float seconds)
        {
            if (seconds > 0f) Receiver.ProtectFor(Mathf.Max(seconds, Receiver.Remaining), true);
            SetProtected(Receiver.IsInvincible);
            if (_protected) IgnoreNearby();
        }

        private void SetProtected(bool value)
        {
            if (_protected == value) return;
            _protected = value;
            InvincibilityChanged?.Invoke(value);
        }

        private void Update()
        {
            if (!Playing || Time.timeScale <= 0f) return;
            if (_locked && LockRemaining <= 0.00001f)
            {
                _locked = false;
                _movement.SetMovementLocked(false);
            }
            if (_protected && !Receiver.IsInvincible) EndProtection();
        }

        private void FixedUpdate()
        {
            if (!Playing || Time.timeScale <= 0f) return;
            if (Receiver.IsInvincible)
            {
                SetProtected(true);
                IgnoreNearby();
            }
            else if (_protected) EndProtection();
        }

        private static bool LiveBody(Collider2D other)
        {
            if (other == null || other.isTrigger || !other.isActiveAndEnabled) return false;
            var body = other.attachedRigidbody;
            return body != null && body.TryGetComponent<EnemyData>(out var enemy) &&
                enemy.isActiveAndEnabled && !enemy.IsDead && enemy.CurrentHP > 0;
        }

        private void OnCollisionEnter2D(Collision2D collision) => Touch(collision.collider);
        private void OnCollisionStay2D(Collision2D collision) => Touch(collision.collider);

        private void Touch(Collider2D other)
        {
            if (Playing && _bodyDamage && Receiver.CanTakeDamage && LiveBody(other))
                Request(DamageSource.Body, other.bounds.center, Vector2.zero);
        }

        // 自分が無効化したペアだけを所有。敵同士や他システムが無効化済みのペアは触らない。
        private void IgnoreNearby()
        {
            if (!_box.isActiveAndEnabled) return;
            var filter = new ContactFilter2D { useTriggers = false };
            Physics2D.OverlapBox(_box.bounds.center, (Vector2)_box.bounds.size + Vector2.one * 2f,
                0f, filter, _nearby);
            foreach (var other in _nearby)
            {
                if (!LiveBody(other) || Physics2D.GetIgnoreCollision(_box, other)) continue;
                Physics2D.IgnoreCollision(_box, other);
                if (!_ignored.Contains(other)) _ignored.Add(other);
            }
        }

        private void EndProtection()
        {
            SetProtected(false);
            // 押し出しが入る前に実形状で再判定。再受理したら次の無敵へ継続。
            for (int i = _ignored.Count - 1; i >= 0 && Receiver.CanTakeDamage; i--)
            {
                var other = _ignored[i];
                if (LiveBody(other) && _box.Distance(other).isOverlapped) Touch(other);
            }
            if (!Receiver.IsInvincible) RestorePairs();
        }

        private void RestorePairs()
        {
            foreach (var other in _ignored)
                if (_box != null && other != null && Physics2D.GetIgnoreCollision(_box, other))
                    Physics2D.IgnoreCollision(_box, other, false);
            _ignored.Clear();
            _nearby.Clear();
        }

        private void OnDisable() => Finish(false);
    }
}
