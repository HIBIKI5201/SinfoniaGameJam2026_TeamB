using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// ボスの中で、独立したHPを持つ1か所（本体、左腕、右腕など）。
    /// HPは通常の敵と同じ EnemyData に持たせるので、プレイヤーの弾は変更なしで当たる。
    /// 当たり判定は子に Trigger の Collider2D で置く。このオブジェクトが無効の間は当たらない。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyData))]
    public sealed class BossPart : MonoBehaviour
    {
        [SerializeField, Tooltip("画面や記録に出す名前")] private string _label;
        [SerializeField, Min(1f)] private float _maxHP = 75f;

        public string Label => _label;
        public float MaxHP => _maxHP * _rate;
        public float HP => Data.CurrentHP;
        public bool IsBroken => Data.IsDead;

        internal EnemyData Data { get; private set; }

        private float _lastHP;
        private float _rate = 1f; // 難易度による倍率

        /// <summary>BossBattle が最初に1回呼ぶ。</summary>
        internal void Prepare()
        {
            Data = GetComponent<EnemyData>();
            Restore();
        }

        /// <summary>難易度による倍率を決めて、HPを満タンに戻す。</summary>
        internal void SetHealthRate(float rate)
        {
            _rate = rate;
            Restore();
        }

        /// <summary>HPを満タンに戻し、壊れていない状態にする。</summary>
        internal void Restore()
        {
            Data.ConfigureHP(MaxHP);
            Data.EnemyInitialized();
            Data.SetSoulCount(0); // ボスの部位は、通常の敵の魂の報酬を出さない
            _lastHP = MaxHP;
        }

        /// <summary>弾が当たるかどうかを切り替える。壊れた部位は開かない。</summary>
        internal void SetHittable(bool hittable) => gameObject.SetActive(hittable && !IsBroken);

        /// <summary>前回呼んだときから減ったHPを返す。</summary>
        internal float TakeLoss()
        {
            float loss = _lastHP - HP;
            _lastHP = HP;
            return loss;
        }
    }
}
