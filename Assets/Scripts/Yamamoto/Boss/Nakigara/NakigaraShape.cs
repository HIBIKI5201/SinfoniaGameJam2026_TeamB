using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 攻撃の形（ひし形、四角）を作り、重なっているかを調べる計算。
    /// 形は、角の点を順に並べた配列で表す。へこみのない形だけを扱う。
    /// </summary>
    public static class NakigaraShape
    {
        /// <summary>way の向きに長いひし形。size は、長さと太さ。</summary>
        public static void Diamond(Vector2[] corners, Vector2 center, Vector2 way, Vector2 size)
        {
            Vector2 along = way * (size.x * 0.5f), side = new Vector2(-way.y, way.x) * (size.y * 0.5f);
            corners[0] = center + along;
            corners[1] = center + side;
            corners[2] = center - along;
            corners[3] = center - side;
        }

        /// <summary>way を横とした四角。size は、横と縦。</summary>
        public static void Box(Vector2[] corners, Vector2 center, Vector2 way, Vector2 size)
        {
            Vector2 along = way * (size.x * 0.5f), side = new Vector2(-way.y, way.x) * (size.y * 0.5f);
            corners[0] = center + along + side;
            corners[1] = center - along + side;
            corners[2] = center - along - side;
            corners[3] = center + along - side;
        }

        /// <summary>way を横とした楕円。size は、横と縦。角の点を corners の数だけ、輪郭の上に並べる。</summary>
        public static void Ellipse(Vector2[] corners, Vector2 center, Vector2 way, Vector2 size)
        {
            Vector2 along = way * (size.x * 0.5f), side = new Vector2(-way.y, way.x) * (size.y * 0.5f);
            for (int i = 0; i < corners.Length; i++)
            {
                float turn = i * Mathf.PI * 2f / corners.Length;
                corners[i] = center + along * Mathf.Cos(turn) + side * Mathf.Sin(turn);
            }
        }

        /// <summary>2つの形が重なっているか。間に1本でも線を引ければ、重なっていない。</summary>
        public static bool Overlaps(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b) =>
            !HasGap(a, b) && !HasGap(b, a);

        // 形の辺ごとに、その辺と垂直な向きから見て、2つの影が離れているかを調べる。
        private static bool HasGap(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b)
        {
            for (int i = 0; i < a.Count; i++)
            {
                Vector2 edge = a[(i + 1) % a.Count] - a[i];
                var normal = new Vector2(-edge.y, edge.x);
                Shadow(a, normal, out float minA, out float maxA);
                Shadow(b, normal, out float minB, out float maxB);
                if (maxA < minB || maxB < minA) return true;
            }
            return false;
        }

        private static void Shadow(IReadOnlyList<Vector2> shape, Vector2 way, out float min, out float max)
        {
            min = float.PositiveInfinity;
            max = float.NegativeInfinity;
            foreach (Vector2 corner in shape)
            {
                float value = Vector2.Dot(corner, way);
                min = Mathf.Min(min, value);
                max = Mathf.Max(max, value);
            }
        }

        /// <summary>丸と重なっているか。</summary>
        public static bool Touches(IReadOnlyList<Vector2> shape, Vector2 center, float radius)
        {
            bool inside = true;
            float turn = 0f;
            for (int i = 0; i < shape.Count; i++)
            {
                Vector2 from = shape[i], edge = shape[(i + 1) % shape.Count] - from, way = center - from;
                Vector2 near = from + edge * Mathf.Clamp01(Vector2.Dot(way, edge) / edge.sqrMagnitude);
                if (Vector2.Distance(near, center) <= radius) return true;
                // 全部の辺から見て同じ側にあれば、形の内側にいる。
                float side = edge.x * way.y - edge.y * way.x;
                if (turn == 0f) turn = side;
                else if (side * turn < 0f) inside = false;
            }
            return inside;
        }
    }
}
