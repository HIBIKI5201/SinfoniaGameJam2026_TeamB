using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 傷ついた体から、大人スケルトンが生まれる。技の順番とは関係なく、いつでも起きる。
    /// 本体と両腕が受けたダメージを足していき、5たまるごとに1回抽選する。ボスのHPは使わない。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain), typeof(NakigaraSummons))]
    public sealed class NakigaraAdults : MonoBehaviour
    {
        [SerializeField, Tooltip("飛び散る頭蓋骨の欠片")] private NakigaraShard _shard;
        [SerializeField, Min(0.1f), Tooltip("このダメージがたまるごとに1回抽選する")] private float _damagePerRoll = 5f;
        [SerializeField, Tooltip("第1・第2・第3形態で生まれる確率（％）")] private float[] _chance = { 2f, 5f, 8f };
        [SerializeField, Tooltip("やさしい難易度での確率（％）")] private float[] _easyChance = { 1f, 2.5f, 4f };
        [SerializeField, Tooltip("欠片が飛ぶ速さの最小と最大")] private Vector2 _speed = new Vector2(3f, 5.5f);

        /// <summary>まだ抽選に使っていないダメージ。</summary>
        public float Damage { get; private set; }
        /// <summary>やり直してからの抽選の回数と、当たった回数、上限で見送った回数。検証用。</summary>
        public int Rolls { get; private set; }
        public int Hits { get; private set; }
        public int Skipped { get; private set; }

        private NakigaraBrain _boss;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            var battle = GetComponent<BossBattle>();
            battle.Damaged += OnDamaged;
            battle.StateChanged += state =>
            {
                if (state != BossState.Waiting) return;
                Damage = 0f;
                Rolls = Hits = Skipped = 0;
            };
        }

        /// <summary>今の形態と難易度での確率（％）。</summary>
        public float Chance
        {
            get
            {
                float[] table = _boss.IsEasy ? _easyChance : _chance;
                return table[Mathf.Clamp(_boss.Battle.Form, 1, table.Length) - 1];
            }
        }

        private void OnDamaged(BossPart part, float loss)
        {
            if (_boss.Battle.Body.IsBroken) return; // 撃破の一撃では生まれない
            Damage += loss;
            while (Damage >= _damagePerRoll)
            {
                Damage -= _damagePerRoll;
                Rolls++;
                if (Random.value * 100f >= Chance) continue;
                Hits++;
                if (!Drop(part)) Skipped++;
            }
        }

        /// <summary>抽選なしで1つ飛ばす。上限ならfalse。当たりを後で出し直すことはしない。</summary>
        public bool Drop(BossPart part)
        {
            Vector2 from = _boss.Motion.PositionOf(PartOf(part)) + Random.insideUnitCircle * 0.5f;
            Vector2 way = Quaternion.Euler(0f, 0f, Random.Range(-60f, 60f)) * _boss.Motion.Up;
            if (!_boss.Summons.DropShard(_shard, from, way * Random.Range(_speed.x, _speed.y))) return false;
            _boss.Effects.Chips(from, 8);
            return true;
        }

        private NakigaraParts PartOf(BossPart part) =>
            part == _boss.Motion.LeftArm.Part ? NakigaraParts.LeftArm :
            part == _boss.Motion.RightArm.Part ? NakigaraParts.RightArm : NakigaraParts.Head;
    }
}
