using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 攻撃の予告、光線、瘴気を描くための板。毎フレーム Clear → 形を足す → Apply の順に使う。
    /// 形はすべてワールド座標で書く。当たり判定は持たない。
    /// </summary>
    public sealed class NakigaraMark : MonoBehaviour
    {
        public static readonly Color Danger = new Color(0.55f, 0.02f, 0.06f, 0.45f);
        public static readonly Color DangerEdge = new Color(0.95f, 0.12f, 0.15f, 0.85f);
        private const float EdgeWidth = 0.07f;

        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _triangles = new List<int>();
        private Mesh _mesh;

        /// <summary>1枚作る。ボスが動いても形がずれないように、ボスの子にはしない。</summary>
        public static NakigaraMark Create(string name, Material material, int order)
        {
            var mark = new GameObject(name).AddComponent<NakigaraMark>();
            mark._mesh = new Mesh { name = name };
            mark._mesh.MarkDynamic();
            mark.gameObject.AddComponent<MeshFilter>().sharedMesh = mark._mesh;
            var picture = mark.gameObject.AddComponent<MeshRenderer>();
            picture.sharedMaterial = material;
            picture.sortingOrder = order;
            return mark;
        }

        public void Clear()
        {
            _points.Clear();
            _colors.Clear();
            _triangles.Clear();
        }

        /// <summary>足した形を画面に出す。何も足していなければ消える。</summary>
        public void Apply()
        {
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
        }

        public void Hide()
        {
            Clear();
            Apply();
        }

        /// <summary>点を順につないだ帯。</summary>
        public void Band(IReadOnlyList<Vector2> line, float width, Color color)
        {
            for (int i = 0; i < line.Count; i++) Rib(line, i, width, color);
        }

        /// <summary>帯の i 番目の点を足す。点ごとに色を変えたいときに、0から順に全部の点で呼ぶ。</summary>
        public void Rib(IReadOnlyList<Vector2> line, int i, float width, Color color)
        {
            Vector2 way = WayAt(line, i);
            Vector2 side = new Vector2(-way.y, way.x).normalized * (width * 0.5f);
            Add(line[i] + side, color);
            Add(line[i] - side, color);
            if (i == 0) return;
            int n = _points.Count;
            Triangle(n - 4, n - 3, n - 2);
            Triangle(n - 3, n - 1, n - 2);
        }

        /// <summary>
        /// 攻撃の予告の帯。中の塗りは実際の判定と同じ太さで、両端の細い線だけを神の目の倍率で太らせる。
        /// </summary>
        public void Warning(IReadOnlyList<Vector2> line, float width, float zoom, float strength = 1f)
        {
            Band(line, width, Fade(Danger, strength));
            Edges(line, width, zoom, strength);
        }

        /// <summary>帯の両端の線だけ。</summary>
        public void Edges(IReadOnlyList<Vector2> line, float width, float zoom, float strength = 1f)
        {
            Border(line, width * 0.5f, zoom, strength);
            Border(line, -width * 0.5f, zoom, strength);
        }

        private readonly List<Vector2> _border = new List<Vector2>();
        private void Border(IReadOnlyList<Vector2> line, float offset, float zoom, float strength)
        {
            _border.Clear();
            for (int i = 0; i < line.Count; i++)
            {
                Vector2 way = WayAt(line, i);
                _border.Add(line[i] + new Vector2(-way.y, way.x).normalized * offset);
            }
            Band(_border, EdgeWidth * zoom, Fade(DangerEdge, strength));
        }

        // i 番目の点での、線の向き。最初と最後が同じ点の輪なら、つなぎ目もなめらかにする。
        private static Vector2 WayAt(IReadOnlyList<Vector2> line, int i)
        {
            int last = line.Count - 1;
            if ((i == 0 || i == last) && last > 2 && Vector2.Distance(line[0], line[last]) < 0.001f)
                return line[1] - line[last - 1];
            return line[Mathf.Min(i + 1, last)] - line[Mathf.Max(i - 1, 0)];
        }

        /// <summary>攻撃の予告の、へこみのない形。中の塗りは corners の形そのもので、縁の線だけを神の目の倍率で太らせる。</summary>
        public void Area(IReadOnlyList<Vector2> corners, float zoom, float strength = 1f)
        {
            _closed.Clear();
            _closed.AddRange(corners);
            _closed.Add(corners[0]); // 最初の点へ戻して閉じる
            Fan(corners[0], _closed, Fade(Danger, strength));
            Band(_closed, EdgeWidth * zoom, Fade(DangerEdge, strength));
        }

        private readonly List<Vector2> _closed = new List<Vector2>();

        /// <summary>1点から広がる扇形。ends は外側の点を順に並べたもの。</summary>
        public void Fan(Vector2 center, IReadOnlyList<Vector2> ends, Color color)
        {
            int first = _points.Count;
            Add(center, color);
            for (int i = 0; i < ends.Count; i++)
            {
                Add(ends[i], color);
                if (i > 0) Triangle(first, first + i, first + i + 1);
            }
        }

        /// <summary>丸。中心と外側で色を変えられる。</summary>
        public void Disc(Vector2 center, float radius, Color inside, Color outside)
        {
            const int Corners = 20;
            int first = _points.Count;
            Add(center, inside);
            for (int i = 0; i <= Corners; i++)
            {
                float turn = i * Mathf.PI * 2f / Corners;
                Add(center + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * radius, outside);
                if (i > 0) Triangle(first, first + i, first + i + 1);
            }
        }

        /// <summary>輪。内側と外側で色を変えられる。wave は縁の揺れの大きさ、phase は揺れの進み具合。</summary>
        public void Ring(Vector2 center, float inside, float outside, Color insideColor, Color outsideColor,
            float wave = 0f, float phase = 0f)
        {
            const int Corners = 72;
            int first = _points.Count;
            for (int i = 0; i <= Corners; i++)
            {
                float turn = i * Mathf.PI * 2f / Corners;
                var way = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                float shake = wave * (Mathf.Sin(turn * 5f + phase) + 0.6f * Mathf.Sin(turn * 9f - phase * 1.7f));
                Add(center + way * (inside + shake), insideColor);
                Add(center + way * (outside + shake), outsideColor);
                if (i == 0) continue;
                int n = first + i * 2;
                Triangle(n - 2, n - 1, n);
                Triangle(n - 1, n + 1, n);
            }
        }

        public static Color Fade(Color color, float strength)
        {
            color.a *= strength;
            return color;
        }

        private void Add(Vector2 point, Color color)
        {
            _points.Add(point);
            _colors.Add(color);
        }

        private void Triangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        private void OnDestroy() => Destroy(_mesh);
    }
}
