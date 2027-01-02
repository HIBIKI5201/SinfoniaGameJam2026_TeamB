using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>種別ごとの Prefab。出現の割合は GameBalance の難易度ごとの設定で決める。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Enemy Spawn Settings")]
    public sealed class EnemySpawnSettings : ScriptableObject
    {
        [System.Serializable]
        public sealed class Entry
        {
            public EnemyKind kind;

            [Tooltip("共通親 Prefab の Variant。HP・射撃などの能力はこの Prefab 側に持たせる")]
            public EnemyData prefab;
        }

        public List<Entry> entries = new List<Entry>
        {
            new Entry { kind = EnemyKind.AdultSkeleton },
            new Entry { kind = EnemyKind.ChildSkeleton },
            new Entry { kind = EnemyKind.Crow },
        };

        [Min(0f), Tooltip("これより近い出現地点は重複とみなし、後のほうを使わない")]
        public float minSpacing = 0.5f;

        [Tooltip("神の目を開いても見えない遠くの敵の、動きと物理を休ませる")]
        public bool sleepFarEnemies;
    }
}
