using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>ステージに出す敵の種別。Prefab は EnemySpawnSettings、割合は GameBalance の難易度ごとの設定で決める。</summary>
    public enum EnemyKind
    {
        [InspectorName("子供スケルトン")] ChildSkeleton = 0,
        [InspectorName("大人スケルトン")] AdultSkeleton = 1,
        [InspectorName("カラス")] Crow = 2
    }
}
