using UnityEngine;
using Yamamoto.Boss;

namespace Yamamoto.Integration
{
    /// <summary>本編の最後に出すボスの設定。Resources/BossEncounter.asset に置く。</summary>
    [CreateAssetMenu(menuName = "Sinfonia/Boss Encounter")]
    public sealed class BossEncounterSettings : ScriptableObject
    {
        [Tooltip("ボスの候補")] public BossRoster roster;
        [Tooltip("戦う部屋。3×3ピースと同じ大きさ")] public BossStage stage;
        [Tooltip("登場、撃破、撤退の演出")] public BossDrama drama;

        [Header("得点（難易度の倍率を掛ける前）")]
        [Min(0)] public int killScore = 3000;
        [Min(0), Tooltip("腕1本ごと")] public int partScore = 1000;
        [Tooltip("撃破までの秒数（X）と倍率（Y）。間は直線でつなぐ。Xの小さい順に並べる")]
        public Vector2[] timeRates =
        {
            new Vector2(30f, 3f), new Vector2(45f, 2.5f), new Vector2(60f, 2f), new Vector2(90f, 1.5f), new Vector2(120f, 1f)
        };

        /// <summary>撃破までの秒数から、撃破の得点に掛ける倍率を求める。</summary>
        public float TimeRate(float seconds)
        {
            if (seconds <= timeRates[0].x) return timeRates[0].y;
            for (int i = 1; i < timeRates.Length; i++)
            {
                Vector2 before = timeRates[i - 1], after = timeRates[i];
                if (seconds <= after.x)
                    return Mathf.Lerp(before.y, after.y, Mathf.InverseLerp(before.x, after.x, seconds));
            }
            return timeRates[timeRates.Length - 1].y;
        }
    }
}
