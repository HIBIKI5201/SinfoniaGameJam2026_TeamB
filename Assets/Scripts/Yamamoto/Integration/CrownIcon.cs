using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>ランキングで、ボスを討伐した記録に付ける小さな王冠。絵のファイルは使わず、形を直接描く。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CrownIcon : MaskableGraphic
    {
        private static readonly Color Edge = new Color32(96, 52, 12, 255);
        // 左下から時計回り。横と高さは0から1
        private static readonly Vector2[] Outline =
        {
            new Vector2(0.1f, 0f), new Vector2(0f, 0.75f), new Vector2(0.28f, 0.42f), new Vector2(0.5f, 1f),
            new Vector2(0.72f, 0.42f), new Vector2(1f, 0.75f), new Vector2(0.9f, 0f)
        };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = rectTransform.rect;
            Draw(mesh, area, Edge * color);
            // 縁を残して、内側に金色を重ねる。
            float line = area.height * 0.12f;
            Draw(mesh, new Rect(area.x + line * 1.2f, area.y + line, area.width - line * 2.4f, area.height - line * 2.6f), color);
        }

        // 下の辺の中央から扇形に張る。
        private static void Draw(VertexHelper mesh, Rect area, Color32 tint)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(new Vector3(area.center.x, area.yMin), tint, Vector2.zero);
            foreach (var point in Outline)
                mesh.AddVert(area.min + Vector2.Scale(point, area.size), tint, Vector2.zero);
            for (int i = 1; i < Outline.Length; i++) mesh.AddTriangle(first, first + i, first + i + 1);
        }
    }
}
