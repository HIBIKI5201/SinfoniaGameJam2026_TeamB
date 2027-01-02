using UnityEngine;
using UnityEngine.Tilemaps;

namespace Yamamoto.Boss
{
    /// <summary>
    /// ボスステージ1つ分のPrefabの根元に付ける。地形・背景・蔦は子に入っていて、
    /// 使う側はここから開始位置を受け取る。原点はステージの中心。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossStage : MonoBehaviour
    {
        [SerializeField, Tooltip("プレイヤーの体の中心")] private Transform _playerStart;
        [SerializeField, Tooltip("X軸の向きが、灯の最初の進路になる")] private Transform _lampStart;
        [SerializeField, Tooltip("ボスの原画の中心")] private Transform _bossPoint;
        [SerializeField, Tooltip("縦横の長さ（ユニット）")] private Vector2 _size = new Vector2(42f, 42f);

        [SerializeField, Tooltip("部屋の外側を埋める石の絵。本編では周りに元の地形が見えるので隠す")] private Renderer _outside;

        public Vector2 Size => _size;

        /// <summary>部屋の外側の石の絵を隠す。当たり判定は元からない。</summary>
        public void HideOutside()
        {
            if (_outside != null) _outside.enabled = false;
        }

        public Vector2 PlayerStart => _playerStart.position;
        public Vector2 LampStart => _lampStart.position;
        public Vector2 LampDirection => _lampStart.right;
        public Vector2 BossPoint => _bossPoint.position;

        /// <summary>石壁の層。戦闘中に作る壁を、同じ地形として扱わせるのに使う。</summary>
        public int TerrainLayer => GetComponentInChildren<TilemapCollider2D>().gameObject.layer;

        private TilemapCollider2D[] _walls;

        /// <summary>その点が石壁の中か。当たり判定は壁の輪郭だけなので、マス目を直接調べる。</summary>
        public bool IsWall(Vector2 point)
        {
            _walls ??= GetComponentsInChildren<TilemapCollider2D>();
            foreach (var wall in _walls)
            {
                var map = wall.GetComponent<Tilemap>();
                if (map.HasTile(map.WorldToCell(point))) return true;
            }
            return false;
        }

        /// <summary>
        /// その点から石壁に当たるまでの長さ。太さのある光線を飛ばして調べる。
        /// 蔦のような、すり抜けられる物では止まらない。壁がなければ max を返す。
        /// stoneOnly なら、戦闘中にできた子供スケルトンの壁を数えない。
        /// </summary>
        public float ClearLength(Vector2 from, Vector2 direction, float radius, float max, bool stoneOnly = false)
        {
            float nearest = max;
            int count = Physics2D.CircleCast(from, radius, direction, SolidOnly, _castHits, max);
            for (int i = 0; i < count; i++)
            {
                Collider2D wall = _castHits[i].collider;
                if (!(wall is TilemapCollider2D) && !(wall is CompositeCollider2D)) continue;
                if (stoneOnly && !wall.transform.IsChildOf(transform)) continue;
                nearest = Mathf.Min(nearest, _castHits[i].distance);
            }
            return nearest;
        }

        /// <summary>
        /// その点に半径 radius の円を置くと、石壁に重なるか。ClearLength と同じ壁を同じ太さで調べるので、
        /// ここが true の点から出した光線の長さは0になる。
        /// </summary>
        public bool IsCovered(Vector2 point, float radius) =>
            IsWall(point) || ClearLength(point, Vector2.right, radius, 0.01f) <= 0f;

        /// <summary>その点からまっすぐ進んで石壁に当たる場所と、壁の表面の向き。当たらなければfalse。</summary>
        public bool FindWall(Vector2 from, Vector2 direction, float length, out Vector2 point, out Vector2 normal,
            bool stoneOnly = false)
        {
            float nearest = float.PositiveInfinity;
            point = normal = Vector2.zero;
            int count = Physics2D.Raycast(from, direction, SolidOnly, _castHits, length);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = _castHits[i];
                if (!(hit.collider is TilemapCollider2D) && !(hit.collider is CompositeCollider2D)) continue;
                if (stoneOnly && !hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance >= nearest) continue;
                nearest = hit.distance;
                point = hit.point;
                normal = hit.normal;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        private static readonly ContactFilter2D SolidOnly = new ContactFilter2D { useTriggers = false };
        private readonly System.Collections.Generic.List<RaycastHit2D> _castHits =
            new System.Collections.Generic.List<RaycastHit2D>();

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position, _size);
        }
    }
}
