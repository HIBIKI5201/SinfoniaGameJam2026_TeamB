using UnityEngine;
using Yamamoto.Boss;

namespace Yamamoto.Tests
{
    /// <summary>
    /// 技の順番を確かめるための、無害な模擬行動。ダメージは与えない。検証シーンにだけ置き、本番の技には入れない。
    /// </summary>
    public sealed class NakigaraTestAttack : NakigaraAttack
    {
        private enum Style
        {
            [InspectorName("使う場所で突く")] Lunge,
            [InspectorName("印を投げる")] Throw
        }

        private const float PullBack = 0.3f;

        [Header("模擬行動")]
        [SerializeField] private Style _style;
        [SerializeField, Min(1), Tooltip("続けて行う回数。2回目からは狙い直す")] private int _times = 1;
        [SerializeField, Min(0.05f), Tooltip("1回の動きの秒数")] private float _strikeSeconds = 0.35f;
        [SerializeField, Min(0f), Tooltip("次の回までの秒数")] private float _gapSeconds = 0.4f;
        [SerializeField, Min(0f), Tooltip("突く距離の上限（ユニット）")] private float _reach = 4f;

        private static readonly NakigaraParts[] Each =
            { NakigaraParts.Head, NakigaraParts.LeftArm, NakigaraParts.RightArm };

        private readonly Vector2[] _from = new Vector2[3];
        private readonly Vector2[] _to = new Vector2[3];
        private int _done;

        /// <summary>最初に決めた、突く先または投げる先。検証で、途中で変わらないことを確かめるために公開する。</summary>
        public Vector2 AimPoint { get; private set; }
        /// <summary>この回までに投げた印の数。</summary>
        public int Thrown { get; private set; }

        public override void Aim(NakigaraBrain boss)
        {
            _done = 0;
            TakeAim(boss);
        }

        private void TakeAim(NakigaraBrain boss)
        {
            AimPoint = boss.Sister;
            for (int i = 0; i < Each.Length; i++)
            {
                _from[i] = boss.Motion.PositionOf(Each[i]);
                _to[i] = _from[i] + Vector2.ClampMagnitude(AimPoint - _from[i], _reach);
            }
        }

        public override void Warn(NakigaraBrain boss, float rate)
        {
            // 使う場所が、狙いと反対へゆっくり引く。どこで攻撃するかが動きで分かる。
            Move(boss, i => Pulled(i, rate));
        }

        public override bool IsBlocked(NakigaraBrain boss)
        {
            foreach (var part in Each)
                if ((boss.Working(Parts) & part) != 0 && boss.IsWall(boss.Motion.PositionOf(part))) return true;
            return false;
        }

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            float time = elapsed - _done * (_strikeSeconds + _gapSeconds);
            if (time >= _strikeSeconds + _gapSeconds)
            {
                _done++;
                time = 0f;
                TakeAim(boss); // 連続技だけは、次の回の前に狙い直す
            }

            bool moving = time < _strikeSeconds;
            Live = moving && _style == Style.Lunge ? boss.Working(Parts) : NakigaraParts.None;
            if (_style == Style.Lunge)
            {
                float rate = Mathf.SmoothStep(0f, 1f, time / _strikeSeconds);
                float pull = _done == 0 ? 1f : 0f;
                Move(boss, i => Vector2.Lerp(Pulled(i, pull), _to[i], rate));
            }
            else if (Thrown <= _done) Throw(boss);

            if (moving || _done < _times - 1) return false;
            return true;
        }

        public override void Finish()
        {
            base.Finish();
            Thrown = 0;
        }

        private Vector2 Pulled(int index, float rate) =>
            _from[index] - (_to[index] - _from[index]).normalized * (PullBack * rate);

        private void Move(NakigaraBrain boss, System.Func<int, Vector2> point)
        {
            NakigaraParts parts = boss.Working(Parts);
            for (int i = 0; i < Each.Length; i++)
                if ((parts & Each[i]) != 0) boss.Motion.Place(Each[i], point(i));
        }

        private void Throw(NakigaraBrain boss)
        {
            Thrown = _done + 1;
            foreach (var part in Each)
            {
                if ((boss.Working(Parts) & part) == 0) continue;
                Vector2 from = boss.Motion.PositionOf(part);
                if (boss.IsWall(from)) continue; // 2回目以降も、壁の中からは投げない
                NakigaraTestMark.Create(boss.Battle, from, (AimPoint - from).normalized);
            }
        }
    }
}
