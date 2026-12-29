using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>種別ごとの Prefab と出現の重み。重みはステージ全体の割合として使う。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Enemy Spawn Settings")]
    public sealed class EnemySpawnSettings : ScriptableObject
    {
        [System.Serializable]
        public sealed class Entry
        {
            public EnemyKind kind;

            [Tooltip("共通親 Prefab の Variant。HP・射撃などの能力はこの Prefab 側に持たせる")]
            public EnemyData prefab;

            [Min(0f), Tooltip("出現の重み。0 で出さない。合計で割った割合になる")]
            public float weight = 1f;
        }

        public List<Entry> entries = new List<Entry>
        {
            new Entry { kind = EnemyKind.Mini, weight = 5f },
            new Entry { kind = EnemyKind.Adult, weight = 3f },
            new Entry { kind = EnemyKind.Crow, weight = 2f },
        };

        [Min(0f), Tooltip("これより近い出現地点は重複とみなし、後のほうを使わない")]
        public float minSpacing = 0.5f;
    }
}
