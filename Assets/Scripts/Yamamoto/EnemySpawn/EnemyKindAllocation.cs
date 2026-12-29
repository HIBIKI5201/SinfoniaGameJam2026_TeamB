using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>重み付きで整数の体数を配る計算。シーンに依存しないので単体で確かめやすい。</summary>
    public static class EnemyKindAllocation
    {
        private const float Epsilon = 0.0001f;

        /// <summary>
        /// total 体を weights の比で分ける（最大剰余方式）。
        /// まず切り捨てで配り、足りない分を端数の大きい種別から1体ずつ足す。合計は必ず total になる。
        /// 重みが 0 以下・NaN の種別には配らない。使える重みが1つもなければ全部 0。
        /// </summary>
        public static int[] Split(int total, IReadOnlyList<float> weights)
        {
            var counts = new int[weights.Count];
            if (total <= 0) return counts;

            float sum = 0f;
            foreach (float weight in weights)
                if (IsUsable(weight)) sum += weight;
            if (sum <= 0f) return counts;

            // 端数。配れない種別と、もう1体足した種別は -1 にして候補から外す。
            var remainders = new float[weights.Count];
            int given = 0;
            for (int i = 0; i < weights.Count; i++)
            {
                if (!IsUsable(weights[i]))
                {
                    remainders[i] = -1f;
                    continue;
                }
                float exact = total * weights[i] / sum;
                counts[i] = Mathf.FloorToInt(exact);
                remainders[i] = exact - counts[i];
                given += counts[i];
            }

            while (given < total)
            {
                int best = PickLargest(remainders);
                if (best < 0) break;
                counts[best]++;
                remainders[best] = -1f;
                given++;
            }
            return counts;
        }

        /// <summary>端数がいちばん大きい番号。同じ大きさが並んだら、その中からランダムに選ぶ。</summary>
        private static int PickLargest(float[] remainders)
        {
            int best = -1;
            int ties = 0;
            for (int i = 0; i < remainders.Length; i++)
            {
                if (remainders[i] < 0f) continue;
                if (best < 0 || remainders[i] > remainders[best] + Epsilon)
                {
                    best = i;
                    ties = 1;
                }
                else if (Mathf.Abs(remainders[i] - remainders[best]) <= Epsilon)
                {
                    // 同点が n 個目なら 1/n の確率で入れ替える。最後まで見ると全員が同じ確率になる。
                    ties++;
                    if (Random.Range(0, ties) == 0) best = i;
                }
            }
            return best;
        }

        /// <summary>リストの順番をランダムに並べ替える（Fisher–Yates）。</summary>
        public static void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        public static bool IsUsable(float weight) => float.IsFinite(weight) && weight > 0f;
    }
}
