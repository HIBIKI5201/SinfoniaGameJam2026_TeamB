using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 救済の絵を描く筆。四角形を頼まれた順にためて、最後に 2560×1440 の絵へまとめて描く。
    /// 位置は左上が原点で、下へ行くほど y が増える。
    /// </summary>
    internal sealed class RescueStillPainter : IDisposable
    {
        // シェーダーと同じ番号。
        private const float Plain = 0f, Glow = 1f, Cutout = 2f, SisterPicture = 3f, Finished = 4f;

        /// <summary>描く絵の大きさ。</summary>
        public const int Width = 2560, Height = 1440;

        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int DstBlend = Shader.PropertyToID("_DstBlend");
        private static readonly int SisterLight = Shader.PropertyToID("_SisterLight");

        // 続けて描ける四角形のまとまり。
        private struct Batch
        {
            public Material Material;
            public Texture Texture;
            public int First, Count;
        }

        /// <summary>描き上がった絵。</summary>
        public RenderTexture Picture { get; }

        private readonly Material _over, _screen;
        private readonly Mesh _mesh = new Mesh { name = "RescueStill" };
        private readonly CommandBuffer _commands = new CommandBuffer { name = "RescueStill" };
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector3> _uvs = new List<Vector3>(); // zは塗り方の番号
        private readonly List<int> _indices = new List<int>();
        private readonly List<Batch> _batches = new List<Batch>();

        /// <summary>画面の上端が絵の何ピクセル目か。途中で変えると、その後に描く物だけがずれる。</summary>
        public float Top { get; set; }

        public RescueStillPainter(Shader shader)
        {
            // 見本と同じ明るさになるように、sRGBの数字のまま重ねる。
            Picture = new RenderTexture(Width, Height, 0, GraphicsFormat.R8G8B8A8_UNorm) { name = "RescueStill", filterMode = FilterMode.Bilinear };
            _over = new Material(shader); // 普通に重ねる
            _over.SetFloat(DstBlend, (float)BlendMode.OneMinusSrcAlpha);
            _screen = new Material(shader); // 光として足す
            _screen.SetFloat(DstBlend, (float)BlendMode.OneMinusSrcColor);
            _mesh.MarkDynamic();
        }

        /// <summary>描き始める。</summary>
        public void Begin()
        {
            _points.Clear();
            _colors.Clear();
            _uvs.Clear();
            _indices.Clear();
            _batches.Clear();
        }

        /// <summary>絵の一部（ピクセル）を place に描く。light は絵に掛ける色で、1より大きいと明るくなる。</summary>
        public void Image(Texture picture, Rect part, Rect place, Color light) =>
            AddPicture(_over, picture, part, place, light, Cutout);

        /// <summary>別の筆で描き上げた画面を、全体に重ねる。</summary>
        public void Painted(RenderTexture picture, float alpha)
        {
            var whole = new Rect(0f, 0f, Width, Height);
            AddPicture(_over, picture, whole, whole, new Color(1f, 1f, 1f, alpha), Finished);
        }

        /// <summary>シスターを、堂の明るさと縁の光に合わせて塗る。1回の絵の中で1度だけ使う。</summary>
        public void Sister(Texture picture, Rect part, Rect place, float bright, float blueEdge, float goldEdge)
        {
            _over.SetVector(SisterLight, new Vector4(bright, blueEdge, goldEdge, 0f));
            AddPicture(_over, picture, part, place, Color.white, SisterPicture);
        }

        /// <summary>1色の四角。</summary>
        public void Box(Rect place, Color color, float alpha)
        {
            if (alpha <= 0f) return;
            color.a = Mathf.Clamp01(alpha);
            Band(place.yMin, place.yMax, new Vector2(place.xMin, place.xMax), new Vector2(place.xMin, place.xMax), color, color, 1f, _over);
        }

        /// <summary>中心から外へ薄くなる楕円の光。width と height は半径。</summary>
        public void Light(float x, float y, float width, float height, Color color, float alpha, bool adds = false)
        {
            if (alpha <= 0f) return;
            color.a = Mathf.Clamp01(alpha);
            Use(adds ? _screen : _over, null);
            AddPoint(x - width, y - height, color, -1f, -1f, Glow);
            AddPoint(x + width, y - height, color, 1f, -1f, Glow);
            AddPoint(x + width, y + height, color, 1f, 1f, Glow);
            AddPoint(x - width, y + height, color, -1f, 1f, Glow);
            CloseQuad();
        }

        /// <summary>上下で色と幅が違う帯を、光として足す。edges は左端と右端。</summary>
        public void Band(float top, float bottom, Vector2 topEdges, Vector2 bottomEdges, Color topColor, Color bottomColor, float alpha)
        {
            if (alpha > 0f) Band(top, bottom, topEdges, bottomEdges, topColor, bottomColor, alpha, _screen);
        }

        private void Band(float top, float bottom, Vector2 topEdges, Vector2 bottomEdges, Color topColor, Color bottomColor,
            float alpha, Material material)
        {
            topColor.a *= alpha;
            bottomColor.a *= alpha;
            Use(material, null);
            AddPoint(topEdges.x, top, topColor, 0f, 0f, Plain);
            AddPoint(topEdges.y, top, topColor, 0f, 0f, Plain);
            AddPoint(bottomEdges.y, bottom, bottomColor, 0f, 0f, Plain);
            AddPoint(bottomEdges.x, bottom, bottomColor, 0f, 0f, Plain);
            CloseQuad();
        }

        private void AddPicture(Material material, Texture picture, Rect part, Rect place, Color color, float kind)
        {
            Use(material, picture);
            // Unityの絵は下が原点なので、上下を入れ替える。
            float left = part.xMin / picture.width, right = part.xMax / picture.width;
            float top = 1f - part.yMin / picture.height, bottom = 1f - part.yMax / picture.height;
            AddPoint(place.xMin, place.yMin, color, left, top, kind);
            AddPoint(place.xMax, place.yMin, color, right, top, kind);
            AddPoint(place.xMax, place.yMax, color, right, bottom, kind);
            AddPoint(place.xMin, place.yMax, color, left, bottom, kind);
            CloseQuad();
        }

        // 重ね方か絵が変わるときだけ、新しいまとまりを始める。
        private void Use(Material material, Texture picture)
        {
            if (_batches.Count > 0)
            {
                Batch last = _batches[_batches.Count - 1];
                if (last.Material == material && (picture == null || last.Texture == picture)) return;
            }
            _batches.Add(new Batch { Material = material, Texture = picture, First = _indices.Count });
        }

        private void AddPoint(float x, float y, Color color, float u, float v, float kind)
        {
            _points.Add(new Vector3(x / Width, (y - Top) / Height, 0f));
            _colors.Add(color);
            _uvs.Add(new Vector3(u, v, kind));
        }

        private void CloseQuad()
        {
            int first = _points.Count - 4;
            foreach (int corner in Corners) _indices.Add(first + corner);
            Batch last = _batches[_batches.Count - 1];
            last.Count += Corners.Length;
            _batches[_batches.Count - 1] = last;
        }

        private static readonly int[] Corners = { 0, 1, 2, 0, 2, 3 };

        /// <summary>ためた四角形を、順番どおりに描く。</summary>
        public void End()
        {
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uvs);
            _mesh.subMeshCount = _batches.Count;
            for (int i = 0; i < _batches.Count; i++)
                _mesh.SetIndices(_indices, _batches[i].First, _batches[i].Count, MeshTopology.Triangles, i, false);

            _commands.Clear();
            _commands.SetRenderTarget(Picture);
            _commands.ClearRenderTarget(false, true, Color.black);
            for (int i = 0; i < _batches.Count; i++)
            {
                _block.SetTexture(MainTex, _batches[i].Texture != null ? _batches[i].Texture : Texture2D.whiteTexture);
                _commands.DrawMesh(_mesh, Matrix4x4.identity, _batches[i].Material, i, 0, _block);
            }
            Graphics.ExecuteCommandBuffer(_commands);
        }

        public void Dispose()
        {
            _commands.Dispose();
            Picture.Release();
            UnityEngine.Object.Destroy(Picture);
            UnityEngine.Object.Destroy(_mesh);
            UnityEngine.Object.Destroy(_over);
            UnityEngine.Object.Destroy(_screen);
        }
    }
}
