using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>ステージに出す敵の種別。重みと Prefab は EnemySpawnSettings で決める。</summary>
    public enum EnemyKind
    {
        [InspectorName("ミニ")] Mini,
        [InspectorName("大人")] Adult,
        [InspectorName("カラス")] Crow
    }
}
