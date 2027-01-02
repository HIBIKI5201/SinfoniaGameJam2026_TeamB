using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 行けない場所を瘴気で覆う。ボス部屋の外は濃くして地形を隠し、本編のマップの外は薄くして遺跡を少し見せる。
    /// その場所に固定した1枚の板で、当たり判定はない。色と濃さは Resources/BossRoomMist.mat で決める。
    /// </summary>
    internal sealed class BossRoomMist : MonoBehaviour
    {
        private const int BossOrder = 1; // 周りの地形（1まで）より手前、攻撃の予告（2）、ボス、シスター、灯より奥
        private const int MainOrder = -7; // 外周の景色（-8まで）より手前、本編の地形（0から）より奥
        private const float Front = -0.5f; // 同じ順番の苔や草より手前に描くための奥行き
        private const float Reach = 200f; // 部屋の縁から、板の端まで。灯が遠くへ行っても途切れない長さ

        private Material _material;
        private Mesh _mesh;
        private float _flow;

        /// <summary>ボス部屋の外側に瘴気を出す。シーンが終わるまで残る。</summary>
        public static void Create(Rect room)
        {
            var source = Resources.Load<Material>("BossRoomMist");
            if (source != null) Create("ボス部屋の外の瘴気", source, room, source.GetFloat("_Density"), BossOrder);
        }

        /// <summary>本編のマップの外側に、薄い瘴気を出す。ボス部屋へ入れ替えるときに、戻り値を破棄する。</summary>
        public static GameObject CreateForMain(Rect map)
        {
            var source = Resources.Load<Material>("BossRoomMist");
            if (source == null) return null;
            // 縁の薄い霧も本編へ入らないように、その幅だけ外側から始める。
            float reach = source.GetFloat("_Reach");
            map.min -= Vector2.one * reach;
            map.max += Vector2.one * reach;
            return Create("本編の外の瘴気", source, map, source.GetFloat("_MainDensity"), MainOrder);
        }

        private static GameObject Create(string name, Material source, Rect room, float density, int order)
        {
            var mist = new GameObject(name).AddComponent<BossRoomMist>();
            mist.transform.position = new Vector3(room.center.x, room.center.y, Front);
            mist.Build(source, room.size * 0.5f, density, order);
            return mist.gameObject;
        }

        private void Build(Material source, Vector2 half, float density, int order)
        {
            _material = new Material(source);
            _material.SetVector("_RoomHalf", half);
            _material.SetFloat("_Density", density);
            Vector2 far = half + Vector2.one * Reach;
            half -= Vector2.one * _material.GetFloat("_Reach"); // 薄い霧が壁にかかる分だけ、内側から描く
            // 前半の4点が内側の角、後半の4点が外側の角。
            _mesh = new Mesh
            {
                name = "Mist",
                vertices = new Vector3[]
                {
                    new Vector2(-half.x, -half.y), new Vector2(half.x, -half.y), new Vector2(half.x, half.y), new Vector2(-half.x, half.y),
                    new Vector2(-far.x, -far.y), new Vector2(far.x, -far.y), new Vector2(far.x, far.y), new Vector2(-far.x, far.y)
                },
                triangles = new[] { 0,1,5, 0,5,4, 1,2,6, 1,6,5, 2,3,7, 2,7,6, 3,0,4, 3,4,7 }
            };
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var picture = gameObject.AddComponent<MeshRenderer>();
            picture.sharedMaterial = _material;
            picture.sortingOrder = order;
        }

        private void Update()
        {
            _flow += Time.deltaTime; // ポーズ中は止まる
            _material.SetFloat("_Flow", _flow);
        }

        private void OnDestroy()
        {
            Destroy(_material);
            Destroy(_mesh);
        }
    }
}
