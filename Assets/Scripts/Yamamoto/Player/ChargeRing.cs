using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Player
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ChargeRing : MaskableGraphic
    {
        private float _amount;
        private bool _low;

        public void Set(float amount, bool low)
        {
            if (_amount == amount && _low == low) return;
            _amount = amount;
            _low = low;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float radius = rectTransform.rect.width * 0.35f;
            Arc(mesh, radius, 4, 1, new Color(0.03f, 0.09f, 0.16f, 0.62f));
            Arc(mesh, radius, 2, _low ? 1f : _amount, _low ? new Color(1f, 0.2f, 0.14f) : Color.cyan);
        }

        private static void Arc(VertexHelper mesh, float radius, float width, float fraction, Color color)
        {
            int start = mesh.currentVertCount;
            int count = Mathf.CeilToInt(80 * fraction);
            for (int i = 0; i <= count; i++)
            {
                float angle = Mathf.Min(i / 80f, fraction) * (Mathf.PI * 2f);
                Vector3 direction = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle));
                mesh.AddVert(direction * (radius - width * 0.5f), color, Vector2.zero);
                mesh.AddVert(direction * (radius + width * 0.5f), color, Vector2.zero);
                if (i == 0) continue;
                int p = start + i * 2;
                mesh.AddTriangle(p - 2, p - 1, p);
                mesh.AddTriangle(p, p - 1, p + 1);
            }
        }
    }
}
