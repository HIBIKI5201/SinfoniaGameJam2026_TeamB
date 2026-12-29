using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// 幽霊専用の出現地点。この位置が浮遊の中心になる。
    /// 通常敵の EnemySpawnPoint とは別の部品なので、種別の抽選には入らない。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GhostSpawnPoint : MonoBehaviour
    {
        [SerializeField, Tooltip("ここに出す幽霊の Prefab")]
        private GhostControler _prefab;
        public GhostControler Prefab => _prefab;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.7f, 0.6f, 1f);
            Gizmos.DrawWireSphere(transform.position, 0.5f);
        }
    }
}
