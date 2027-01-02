using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Boss
{
    /// <summary>
    /// シスターの弾が頭や腕に当たると、その場所から子供スケルトンが飛び出す。崩れると、通常の子供1体分の魂になる。
    /// ロザリオは当たるたび、聖靴のような連射は間隔をあけて出す。飛び出した後の動きは NakigaraCounter が受け持つ。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain), typeof(NakigaraCounter))]
    public sealed class NakigaraHitChildren : MonoBehaviour
    {
        [SerializeField, Tooltip("1回に飛び出す人数の最小と最大")] private Vector2Int _count = new Vector2Int(2, 3);
        [SerializeField, Min(0f), Tooltip("ロザリオ以外の弾で、次に飛び出すまでの秒数")] private float _rapidSeconds = 1f;
        [SerializeField, Min(1), Tooltip("離れている途中の子供がこの人数を超えていれば、飛び出させない")] private int _limit = 40;

        /// <summary>やり直してから、飛び出した回数と人数。検証用。</summary>
        public int Times { get; private set; }
        public int Total { get; private set; }

        private NakigaraBrain _boss;
        private PlayerShooter _shooter;
        private float _rapidWait;
        private float _formChangedAt = -1f;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            var battle = GetComponent<BossBattle>();
            battle.FormChanged += _ => _formChangedAt = Time.time;
            battle.StateChanged += state =>
            {
                if (state != BossState.Waiting) return;
                Times = Total = 0;
                _rapidWait = 0f;
                _formChangedAt = -1f;
            };
        }

        /// <summary>弾の命中を受け取り始める。</summary>
        internal void Bind(PlayerShooter shooter)
        {
            if (_shooter != null) _shooter.Struck -= OnStruck;
            _shooter = shooter;
            _shooter.Struck += OnStruck;
        }

        private void OnDestroy()
        {
            if (_shooter != null) _shooter.Struck -= OnStruck;
        }

        private void Update() => _rapidWait -= Time.deltaTime;

        private void OnStruck(SoulShot shot, EnemyData enemy, bool killed)
        {
            // 腕の破壊、頭の欠け、撃破では、それぞれの演出で子供が離れるので重ねない。
            if (!IsPart(enemy) || killed || _boss.Battle.State != BossState.Fighting || _formChangedAt == Time.time) return;
            if (_boss.Counter.Leaving >= _limit) return;
            if (!shot.Rosary)
            {
                if (_rapidWait > 0f) return;
                _rapidWait = _rapidSeconds;
            }
            int count = Random.Range(_count.x, _count.y + 1);
            Times++;
            Total += count;
            _boss.Counter.LeaveHit(shot.Position, count, SoulsOfChild);
        }

        private bool IsPart(EnemyData enemy)
        {
            if (enemy == _boss.Battle.Body.Data) return true;
            foreach (var part in _boss.Battle.Parts)
                if (enemy == part.Data) return true;
            return false;
        }

        // 通常の子供スケルトン1体を、今のコンボの倍率で倒したときの魂。
        private int SoulsOfChild => _boss.Balance == null ? 0 : ComboManager.Reward(
            _boss.Balance.Current.enemyReward, _boss.Combo != null ? _boss.Combo.Multiplier : 1f);
    }
}
