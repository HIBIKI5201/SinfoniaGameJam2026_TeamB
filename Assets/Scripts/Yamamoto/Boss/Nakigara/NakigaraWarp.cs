using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 画面に描き終わった絵を1枚写し取り、それをずらして描き直すことで、空間のゆがみを見せる。
    /// 描く処理は出ている間だけカメラに足すので、描画の設定（Renderer）は変えない。当たり判定はない。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NakigaraWarp : MonoBehaviour
    {
        private static readonly int ZoomId = Shader.PropertyToID("_Zoom");

        [SerializeField, Tooltip("シェーダー NakigaraWarp の素材")] private Material _material;

        /// <summary>広がりながら消えるゆがみ1つ分。中心は出した後も動かせる。</summary>
        public sealed class Pulse
        {
            public Vector2 Center;
            internal float Radius, Seconds, Left, Power;
            internal bool IsRing;
        }

        private const int RingPatches = 20;
        private readonly List<Pulse> _pulses = new List<Pulse>();
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector3> _uvs = new List<Vector3>(); // x・yが板の中の場所、zが強さ
        private readonly List<int> _triangles = new List<int>();
        private Mesh _mesh;
        private WarpPass _pass;

        private void Awake()
        {
            _mesh = new Mesh { name = "空間のゆがみ" };
            _mesh.MarkDynamic();
            _material = new Material(_material); // 倍率を書き込むので、素材のファイルは変えずに写しを使う
            _pass = new WarpPass(_mesh, _material);
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += OnCamera;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnCamera;

        private void OnCamera(ScriptableRenderContext context, Camera view)
        {
            if (_triangles.Count == 0 || view.cameraType != CameraType.Game) return;
            view.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }

        public void Clear()
        {
            _points.Clear();
            _uvs.Clear();
            _triangles.Clear();
        }

        /// <summary>ゆがませる四角を1枚足す。right と up は、中心から端までの長さと向き。</summary>
        public void Add(Vector2 center, Vector2 right, Vector2 up, float strength)
        {
            int first = _points.Count;
            AddCorner(center - right - up, 0f, 0f, strength);
            AddCorner(center + right - up, 1f, 0f, strength);
            AddCorner(center + right + up, 1f, 1f, strength);
            AddCorner(center - right + up, 0f, 1f, strength);
            _triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        /// <summary>radius まで広がりながら、seconds 秒で消えるゆがみを足す。ring なら、中心を空けた輪が広がる。</summary>
        public Pulse AddPulse(Vector2 center, float radius, float seconds, float power, bool ring = false)
        {
            var pulse = new Pulse { Center = center, Radius = radius, Seconds = seconds, Left = seconds, Power = power, IsRing = ring };
            _pulses.Add(pulse);
            return pulse;
        }

        // 足したゆがみを1フレーム分進めて、板を足す。Clear と Apply の間に呼ぶ。
        internal void StepPulses(float dt)
        {
            for (int i = _pulses.Count - 1; i >= 0; i--)
            {
                Pulse pulse = _pulses[i];
                pulse.Left -= dt;
                if (pulse.Left <= 0f)
                {
                    _pulses.RemoveAt(i);
                    continue;
                }
                float left = pulse.Left / pulse.Seconds;
                float radius = pulse.Radius * (1f - left * left), power = pulse.Power * Mathf.Min(1f, left * 1.6f);
                if (pulse.IsRing) AddRing(pulse.Center, radius, power);
                else Add(pulse.Center, Vector2.right * (radius * 0.6f + pulse.Radius * 0.4f),
                    Vector2.up * (radius * 0.6f + pulse.Radius * 0.4f), power);
            }
        }

        private void AddRing(Vector2 center, float radius, float power)
        {
            float wide = Mathf.PI * radius / RingPatches * 1.5f;
            for (int i = 0; i < RingPatches; i++)
            {
                float turn = i * Mathf.PI * 2f / RingPatches;
                var outward = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                Add(center + outward * radius, outward * Mathf.Min(0.9f, radius * 0.5f), new Vector2(-outward.y, outward.x) * wide, power);
            }
        }

        private void AddCorner(Vector2 point, float x, float y, float strength)
        {
            _points.Add(point);
            _uvs.Add(new Vector3(x, y, strength));
        }

        public void Apply(float zoom)
        {
            _material.SetFloat(ZoomId, zoom);
            _mesh.Clear();
            _mesh.SetVertices(_points);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetTriangles(_triangles, 0);
        }

        public void Hide()
        {
            _pulses.Clear();
            Clear();
            _mesh.Clear();
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
        }

        /// <summary>写し取る → ゆがませた板を描く、の2段階。</summary>
        private sealed class WarpPass : ScriptableRenderPass
        {
            private static readonly int CopyId = Shader.PropertyToID("_WarpCopy");

            private sealed class Data
            {
                public TextureHandle Copy;
                public Mesh Mesh;
                public Material Material;
                public MaterialPropertyBlock Block;
            }

            private readonly Mesh _mesh;
            private readonly Material _material;
            private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

            public WarpPass(Mesh mesh, Material material)
            {
                _mesh = mesh;
                _material = material;
                renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
                requiresIntermediateTexture = true; // 画面へ直接描いていると、写し取れない
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                TextureHandle screen = frame.Get<UniversalResourceData>().activeColorTexture;
                TextureDesc size = graph.GetTextureDesc(screen);
                size.name = "_WarpCopy";
                size.clearBuffer = false;
                size.msaaSamples = MSAASamples.None;
                TextureHandle copy = graph.CreateTexture(size);
                graph.AddBlitPass(screen, copy, Vector2.one, Vector2.zero);

                using (var pass = graph.AddRasterRenderPass<Data>("Nakigara warp", out var data))
                {
                    data.Copy = copy;
                    data.Mesh = _mesh;
                    data.Material = _material;
                    data.Block = _block;
                    pass.UseTexture(copy);
                    pass.SetRenderAttachment(screen, 0);
                    pass.SetRenderFunc((Data d, RasterGraphContext context) =>
                    {
                        d.Block.SetTexture(CopyId, d.Copy);
                        context.cmd.DrawMesh(d.Mesh, Matrix4x4.identity, d.Material, 0, 0, d.Block);
                    });
                }
            }
        }
    }
}
