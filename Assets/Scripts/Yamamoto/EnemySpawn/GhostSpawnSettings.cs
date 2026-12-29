using UnityEngine;
using Yamamoto.Integration;

namespace Yamamoto.EnemySpawn
{
    /// <summary>本編で、GhostSpawnPoint の中から何体の幽霊を出すか。通常敵の配分（EnemySpawnSettings）とは別に決める。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Ghost Spawn Settings")]
    public sealed class GhostSpawnSettings : ScriptableObject
    {
        [Header("出す数（7×7＝49ピースのマップで決めた値。ほかの大きさでも同じ数を使う）")]
        [Min(0)] public int easy = 2;
        [Min(0)] public int normal = 4;
        [Min(0)] public int hard = 6;

        [Header("地点の選び方")]
        [Min(0f), Tooltip("プレイヤーの開始地点からこの距離までの地点は使わない。始まってすぐカンテラに触れないようにする")]
        public float startClear = 8f;
        [Min(0f), Tooltip("幽霊どうしをこの距離より近くに出さない")]
        public float minSpacing = 4f;

        public int CountFor(Difficulty difficulty) => difficulty == Difficulty.Easy ? easy :
            difficulty == Difficulty.Hard ? hard : normal;
    }
}
