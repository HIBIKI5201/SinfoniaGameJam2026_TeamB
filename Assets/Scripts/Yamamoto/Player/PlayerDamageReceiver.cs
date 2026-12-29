using System;
using UnityEngine;

namespace Yamamoto.Player
{
    public enum DamageSource { Body, Projectile, Trap }

    /// <summary>通常被弾の発生源。敵の攻撃力を残機数には変換しない。</summary>
    public readonly struct PlayerDamageInfo
    {
        public DamageSource Source { get; }
        public Vector2 Direction { get; }

        public PlayerDamageInfo(DamageSource source, Vector2 position, Vector2 direction, float strength)
            : this(position, true, strength)
        {
            Source = source;
            Direction = direction;
        }

        public Vector2 SourceWorldPosition { get; }
        public bool EnableKnockback { get; }
        public float KnockbackPower { get; }

        /// <param name="sourceWorldPosition">接触時の発生源のワールドXY。</param>
        /// <param name="enableKnockback">受理し生存した場合にノックバックさせるか。</param>
        /// <param name="knockbackPower">非負の力積の大きさ。無効時は0として扱う。</param>
        public PlayerDamageInfo(Vector2 sourceWorldPosition, bool enableKnockback, float knockbackPower)
        {
            if (!float.IsFinite(sourceWorldPosition.x) || !float.IsFinite(sourceWorldPosition.y))
                throw new ArgumentException("発生源の座標が不正です。", nameof(sourceWorldPosition));
            if (!float.IsFinite(knockbackPower) || knockbackPower < 0f)
                throw new ArgumentOutOfRangeException(nameof(knockbackPower));

            Source = DamageSource.Body;
            Direction = Vector2.zero;
            SourceWorldPosition = sourceWorldPosition;
            EnableKnockback = enableKnockback;
            KnockbackPower = enableKnockback ? knockbackPower : 0f;
        }
    }

    /// <summary>敵や罠からの通常被弾のみを仲介する。残機・勝敗・瘴気は管理しない。</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerDamageReceiver : MonoBehaviour
    {
        public float Remaining => Mathf.Max(0f, (float)(_nextHitTime - Time.timeAsDouble));
        public bool IsInvincible => Protected || Remaining > 0f;
        public bool CanTakeDamage => isActiveAndEnabled && _requestLifeLoss != null && Time.timeScale > 0f &&
            _lastHitFrame != Time.frameCount && !IsInvincible;

        internal bool Protected { get; set; }
        /// <summary>残っている無敵が、場外復帰で付いたものか。</summary>
        internal bool IsRecoveryProtection => _fromRecovery && Remaining > 0f;
        internal void ProtectFor(float seconds, bool recovery = false)
        {
            _nextHitTime = Time.timeAsDouble + seconds;
            _fromRecovery = recovery;
        }

        /// <summary>ゲーム開始時に1回、前回の通知先と無敵状態を置き換える。</summary>
        /// <param name="requestLifeLoss">被弾1回を受け取る残機側の処理。致死時は直ちにEndPlayを呼ぶ。</param>
        /// <param name="invincibleSeconds">被弾後の無敵時間（ゲーム内秒）。0でも同一フレームは重複不可。</param>
        public void BeginPlay(Action<PlayerDamageInfo> requestLifeLoss, float invincibleSeconds)
        {
            if (requestLifeLoss == null)
                throw new ArgumentNullException(nameof(requestLifeLoss));
            if (!float.IsFinite(invincibleSeconds) || invincibleSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(invincibleSeconds));

            _requestLifeLoss = requestLifeLoss;
            _invincibleSeconds = invincibleSeconds;
            Protected = false;
            _nextHitTime = 0d;
            _lastHitFrame = -1;
        }

        /// <param name="damageInfo">敵や罠が接触時に渡す被弾情報。</param>
        /// <returns>致死を含む通常被弾の受理でtrue。未開始・無効・無敵・終了時はfalse。</returns>
        public bool TryTakeDamage(PlayerDamageInfo damageInfo)
        {
            if (!CanTakeDamage) return false;

            // 通知中に別の接触処理から呼ばれても残機を重ねて減らさない。
            _lastHitFrame = Time.frameCount;
            ProtectFor(_invincibleSeconds);
            _requestLifeLoss(damageInfo);
            return true;
        }

        /// <summary>ゲーム終了を確定した時点で呼び、以降の通常被弾と古い通知先を遮断する。</summary>
        public void EndPlay()
        {
            _requestLifeLoss = null;
            Protected = false;
            _nextHitTime = 0d;
        }

        private Action<PlayerDamageInfo> _requestLifeLoss;
        private float _invincibleSeconds;
        private double _nextHitTime;
        private bool _fromRecovery;
        private int _lastHitFrame;

        private void OnDisable()
        {
            EndPlay();
        }
    }
}
