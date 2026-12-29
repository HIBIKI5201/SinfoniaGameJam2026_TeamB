using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// ステージピースに置く敵の出現地点。この Transform の位置が敵の足元、上向き（緑の矢印）が敵の頭の向きになる。
    /// 向きを Transform から読むので、ピースが回転して置かれても重力が一緒に回る。
    /// 種別は地点ごとに抽選せず、EnemySpawner がステージ全体でまとめて割り当てる。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemySpawnPoint : MonoBehaviour
    {
        [SerializeField, Tooltip("オフ: 画面の右（壁に立つときは上）へ歩き始める。オン: その逆。ピースの回転では変わらない")]
        private bool _flip;

        /// <summary>この地点の敵の重力方向。上向きに最も近い上下左右から決める。</summary>
        public EnemyMovement.GravityDirectionName Gravity
        {
            get
            {
                Vector2 up = transform.up;
                if (Mathf.Abs(up.x) > Mathf.Abs(up.y))
                    return up.x > 0f ? EnemyMovement.GravityDirectionName.Left : EnemyMovement.GravityDirectionName.Right;
                return up.y >= 0f ? EnemyMovement.GravityDirectionName.Down : EnemyMovement.GravityDirectionName.Up;
            }
        }
        public bool Flip => _flip;

        /// <summary>敵の足元のワールド座標。</summary>
        public Vector2 Foot => transform.position;

        /// <summary>この地点に置かれている敵。1地点1体を守るため Spawner が書き込む。</summary>
        public EnemyData Occupant { get; internal set; }

        /// <summary>重力方向から「上」（足元から頭へ向かう向き）を求める。EnemyMovement.SetGravity と同じ向き。</summary>
        public static Vector2 UpOf(EnemyMovement.GravityDirectionName gravity)
        {
            switch (gravity)
            {
                case EnemyMovement.GravityDirectionName.Up: return Vector2.down;
                case EnemyMovement.GravityDirectionName.Left: return Vector2.right;
                case EnemyMovement.GravityDirectionName.Right: return Vector2.left;
                default: return Vector2.up;
            }
        }

        private void OnDrawGizmos()
        {
            Vector2 foot = Foot;
            Vector2 up = UpOf(Gravity);
            Gizmos.color = Occupant ? Color.green : new Color(1f, 0.5f, 0f);
            Gizmos.DrawWireSphere(foot, 0.15f);
            Gizmos.DrawLine(foot, foot + up);
            // 歩き始める向き。EnemyMovement は床と天井では X、壁では Y の正方向を「反転なし」とする。
            Vector2 walk = (up.x == 0f ? Vector2.right : Vector2.up) * (_flip ? -1f : 1f);
            Gizmos.DrawLine(foot + up * 0.5f, foot + up * 0.5f + walk * 0.4f);
        }
    }
}
