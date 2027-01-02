using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>本編で、GhostSpawnPoint からどの地点を選ぶか。出す数は GameBalance の難易度ごとの設定で決める。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Ghost Spawn Settings")]
    public sealed class GhostSpawnSettings : ScriptableObject
    {
        [Header("地点の選び方")]
        [Min(0f), Tooltip("プレイヤーの開始地点からこの距離までの地点は使わない。始まってすぐカンテラに触れないようにする")]
        public float startClear = 8f;
        [Min(0f), Tooltip("幽霊どうしをこの距離より近くに出さない")]
        public float minSpacing = 4f;
    }
}
