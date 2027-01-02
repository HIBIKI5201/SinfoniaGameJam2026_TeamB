using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 神の目を使っている間だけ、泣骸の体と腕と骨のトゲを、通常の敵と同じ赤で光らせる。
    /// 通常の敵の EnemyGlow は「動く絵が1枚の敵」用なので、絵が多いボスはここで描く。光り方の素材は同じものを使う。
    /// </summary>
    [DefaultExecutionOrder(240)] // 体の絵の位置が決まった後
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraGlow : MonoBehaviour
    {
        private const int SortingOrder = 19;    // EnemyGlow と同じ
        private const float PulseSeconds = 2f;
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int PulseId = Shader.PropertyToID("_Pulse");
        private static readonly int ReachId = Shader.PropertyToID("_Reach");

        [SerializeField, Tooltip("光らせる体と腕の絵。霧、涙、予兆の瞳は入れない")] private SpriteRenderer[] _pictures;

        /// <summary>今、光らせている絵の数。検証用。</summary>
        public int Count { get; private set; }

        // 絵1枚分の、光る四角
        private sealed class Quad
        {
            public GameObject Body;
            public Mesh Mesh;
            public MeshRenderer Picture;
            public MaterialPropertyBlock Block;
        }

        private readonly List<Quad> _quads = new List<Quad>();
        private readonly Vector3[] _points = new Vector3[4];
        private readonly Vector2[] _uvs = new Vector2[4];
        private readonly Vector4[] _frames = new Vector4[4], _steps = new Vector4[4];
        private static readonly int[] Triangles = { 0, 2, 1, 0, 3, 2 };
        private NakigaraBrain _boss;
        private Material _material;
        private float _reach;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            _material = new Material(Resources.Load<Material>("EnemyGlow"));
            _reach = _material.GetFloat(ReachId);
        }

        private void LateUpdate()
        {
            Count = 0;
            var eye = _boss.Battle.Eye;
            if (_boss.Battle.State == BossState.Fighting && eye != null && eye.IsDivineEyeActive && !eye.Paused)
            {
                _material.SetFloat(PulseId, Mathf.Repeat(Time.unscaledTime / PulseSeconds, 1f));
                foreach (var picture in _pictures) Show(picture, 0f);
                foreach (var spike in _boss.Spikes.All) Show(spike.Picture, 0.5f);
            }
            for (int i = 0; i < _quads.Count; i++) _quads[i].Picture.enabled = i < Count;
        }

        // phase は明滅をずらす量。体の絵は、全部そろえて1つに見せる。
        private void Show(SpriteRenderer picture, float phase)
        {
            if (!picture.enabled || !picture.gameObject.activeInHierarchy) return;
            Sprite sprite = picture.sprite;
            Transform body = picture.transform;
            Vector2 size = sprite.rect.size / sprite.pixelsPerUnit;
            Vector2 right = body.TransformVector(new Vector3(size.x * 0.5f, 0f));
            Vector2 up = body.TransformVector(new Vector3(0f, size.y * 0.5f));
            if (right == Vector2.zero || up == Vector2.zero) return;
            Vector2 center = body.TransformPoint(size * 0.5f - sprite.pivot / sprite.pixelsPerUnit);

            // 光がはみ出す分だけ、四角と画像の座標を同じ割合で広げる。
            float pixel = _boss.Pixel, margin = _reach * pixel;
            float growX = 1f + margin / right.magnitude, growY = 1f + margin / up.magnitude;
            Texture texture = sprite.texture;
            Rect rect = sprite.rect;
            var frame = new Vector4(rect.xMin / texture.width, rect.yMin / texture.height,
                rect.xMax / texture.width, rect.yMax / texture.height);
            Vector2 half = new Vector2(frame.z - frame.x, frame.w - frame.y) * 0.5f;
            Vector2 middle = new Vector2(frame.x, frame.y) + half;
            var step = new Vector4(half.x / right.magnitude * pixel, half.y / up.magnitude * pixel, phase, picture.color.a);
            for (int i = 0; i < 4; i++)
            {
                float x = i == 1 || i == 2 ? growX : -growX, y = i >= 2 ? growY : -growY;
                _points[i] = center + right * x + up * y;
                _uvs[i] = middle + new Vector2(half.x * x, half.y * y);
                _frames[i] = frame;
                _steps[i] = step;
            }

            Quad quad = QuadAt(Count++);
            quad.Mesh.Clear();
            quad.Mesh.SetVertices(_points);
            quad.Mesh.SetUVs(0, _uvs);
            quad.Mesh.SetUVs(1, _frames);
            quad.Mesh.SetUVs(2, _steps);
            quad.Mesh.SetTriangles(Triangles, 0);
            quad.Block.SetTexture(MainTexId, texture);
            quad.Picture.SetPropertyBlock(quad.Block);
        }

        private Quad QuadAt(int index)
        {
            if (index < _quads.Count) return _quads[index];
            // 頂点はワールドの位置で書くので、ボスの子にはしない。
            var body = new GameObject("泣骸の赤い光", typeof(MeshFilter), typeof(MeshRenderer));
            var quad = new Quad
            {
                Body = body,
                Mesh = new Mesh { name = "泣骸の赤い光" },
                Picture = body.GetComponent<MeshRenderer>(),
                Block = new MaterialPropertyBlock()
            };
            quad.Mesh.MarkDynamic();
            body.GetComponent<MeshFilter>().sharedMesh = quad.Mesh;
            quad.Picture.sharedMaterial = _material;
            quad.Picture.sortingOrder = SortingOrder;
            _quads.Add(quad);
            return quad;
        }

        private void OnDestroy()
        {
            foreach (var quad in _quads)
            {
                if (quad.Body != null) Destroy(quad.Body);
                Destroy(quad.Mesh);
            }
            Destroy(_material);
        }
    }
}
