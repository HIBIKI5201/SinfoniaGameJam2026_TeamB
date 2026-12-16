using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>射撃要求1回につき1個を作り、支払い成功後に同じインスタンスを弾へ渡す。</summary>
    public sealed class SoulShot
    {
        /// <summary>最初の有効な敵へダメージを渡す直前にtrueになる。</summary>
        public bool HasHit { get; private set; }

        /// <summary>射撃側が発射条件を確認し、弾を有効化する前に1回だけ支払いを試みる。</summary>
        /// <param name="souls">初期化済みの魂管理。</param>
        /// <param name="soulCost">1発に必要な正の魂の量。</param>
        /// <param name="projectile">準備した弾の単一のTrigger。敵側のテスト用タグは併用しない。</param>
        /// <returns>消費が成立した時のみtrue。失敗時、再入時、再試行時はfalse。</returns>
        public bool TrySpend(SoulManager souls, int soulCost, Collider2D projectile)
        {
            if (_attempted) return false;
            _attempted = true;

            if (souls == null || soulCost <= 0 || projectile == null || !projectile.isTrigger)
                return false;

            // EnemyHitBoxのBullet用固定ダメージと弾側の処理が重なる構成では発射しない。
            if (projectile.CompareTag("Bullet")) return false;

            // OnSoulChangedから再入する可能性があるため、試行済みの確定は消費より先。
            _paid = souls.TryConsumeSoul(soulCost);
            return _paid;
        }

        /// <summary>非貫通の弾から、接触した敵の親子で共有するHPへ一度だけ渡す。</summary>
        /// <param name="contact">弾のOnTriggerEnter2Dに届いた相手のCollider。</param>
        /// <param name="damageAmount">正のHPダメージ。</param>
        /// <param name="combo">魂報酬用の非負の倍率。HPダメージには掛けない。</param>
        /// <returns>支払い済みで、生きた敵への初回の命中を受理した時のみtrue。</returns>
        public bool TryHit(Collider2D contact, int damageAmount, float combo)
        {
            if (!_paid || HasHit || contact == null || damageAmount <= 0 ||
                !float.IsFinite(combo) || combo < 0f)
                return false;

            var enemy = contact.GetComponentInParent<EnemyData>();
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || enemy.CurrentHP <= 0f)
                return false;

            HasHit = true;
            enemy.TakeDamage(damageAmount, combo);
            return true;
        }

        private bool _attempted;
        private bool _paid;
    }
}
