using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>
    /// 神の目を使っている間だけ、画面に映っている生きた敵を、絵の形に沿って赤く光らせる。
    /// 見るのは敵の一覧（EnemyData.Active）だけなので、灯・宝箱・味方には付かない。
    /// 敵の絵は変えず、上から「薄い赤・輪郭・外の光」だけを重ねる。色や濃さは Resources/EnemyGlow.mat で変えられる。
    /// 同じ画像を使う敵をまとめて1枚のメッシュで描き、敵ごとの部品は作らない。
    /// </summary>
    [DefaultExecutionOrder(240)] // カメラ（200）と幽霊の絵の向き（230）が決まった後
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CameraController))]
    public sealed class EnemyGlow : MonoBehaviour
    {
        // 地形（0）や敵の絵（4〜9）より手前なので、壁に重なっても見える。
        // 瘴気と進路の矢印の板（20）、危険の印（21）、進路のキー（22）よりは奥。
        private const int SortingOrder = 19;
        private const float PulseSeconds = 2f; // 外の光が明滅する周期（実際の秒数）

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int PulseId = Shader.PropertyToID("_Pulse");
        private static readonly int ReachId = Shader.PropertyToID("_Reach");

        /// <summary>今、光らせている敵の数。</summary>
        public int Count { get; private set; }

        // 敵の絵と、明滅をずらす量（0〜1）
        private struct Target
        {
            public SpriteRenderer Picture;
            public float Phase;
        }

        private readonly Dictionary<EnemyData, Target> _targets = new Dictionary<EnemyData, Target>();
        private readonly Dictionary<Texture, GlowMesh> _meshes = new Dictionary<Texture, GlowMesh>();
        private CameraController _view;
        private DivineEyeController _eye;
        private Material _material;
        private Transform _root;
        private float _reach; // 光が絵の外へ届く距離（1080p基準のピクセル）

        private void Awake()
        {
            _view = GetComponent<CameraController>();
            _material = new Material(Resources.Load<Material>("EnemyGlow"));
            _reach = _material.GetFloat(ReachId);
            // 頂点はワールドの位置で書くので、カメラの子にはしない。
            _root = new GameObject("Enemy glow").transform;
        }

        internal void Bind(DivineEyeController eye)
        {
            if (_eye != null) _eye.OnDivineEyeStateChanged -= OnEyeChanged;
            _eye = eye;
            Hide();
            if (_eye != null) _eye.OnDivineEyeStateChanged += OnEyeChanged;
        }

        private void OnEyeChanged(bool active)
        {
            _targets.Clear(); // どの絵を光らせるかは、開くたびに調べ直す
            if (!active) Hide(); // 解除、復帰、やり直しのどれでも、その場で消す
        }

        private void LateUpdate()
        {
            if (_eye == null || !_eye.IsDivineEyeActive || _eye.Paused)
            {
                Hide();
                return;
            }

            // ゲームの時間が遅くなっていても、明滅は実際の時間で進める。
            _material.SetFloat(PulseId, Mathf.Repeat(Time.unscaledTime / PulseSeconds, 1f));
            foreach (var mesh in _meshes.Values) mesh.Begin();
            Count = 0;
            float pixel = _view.CurrentOrthographicSize / 540f; // 1080p基準の1ピクセルの、ワールドでの長さ
            foreach (var enemy in EnemyData.Active)
            {
                if (enemy.IsDead) continue;
                var target = TargetOf(enemy);
                var picture = target.Picture;
                if (picture == null || !picture.enabled || picture.sprite == null || picture.color.a <= 0.01f) continue;
                Add(picture, target.Phase, pixel);
            }
            foreach (var mesh in _meshes.Values) mesh.End();
        }

        // 敵の本体や当たり判定にも確認用の絵が付いている。動く絵（Animator付き）だけを光らせる。
        private Target TargetOf(EnemyData enemy)
        {
            if (_targets.TryGetValue(enemy, out var target)) return target;
            var animator = enemy.GetComponentInChildren<Animator>();
            target.Picture = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
            // 0.618（黄金比）ずつ進めると、何体いても明滅がそろわない。
            target.Phase = Mathf.Repeat(_targets.Count * 0.618f, 1f);
            _targets.Add(enemy, target);
            return target;
        }

        private void Add(SpriteRenderer picture, float phase, float pixel)
        {
            Sprite sprite = picture.sprite;
            Transform body = picture.transform;
            Rect rect = sprite.rect; // 画像の中の、このコマの範囲
            Vector2 size = rect.size / sprite.pixelsPerUnit;
            Vector2 middle = size * 0.5f - sprite.pivot / sprite.pixelsPerUnit;
            if (picture.flipX) middle.x = -middle.x;
            if (picture.flipY) middle.y = -middle.y;
            Vector2 center = body.TransformPoint(middle);
            // 絵と同じ向きの、中心から右端と上端まで。
            Vector2 right = body.TransformVector(new Vector3(size.x * 0.5f, 0f, 0f));
            Vector2 up = body.TransformVector(new Vector3(0f, size.y * 0.5f, 0f));
            float width = right.magnitude, height = up.magnitude;
            if (width <= 0f || height <= 0f) return;
            float margin = _reach * pixel;
            if (!IsOnScreen(center, width + height + margin * 2f)) return;

            // 光がはみ出す分だけ四角を広げ、画像の座標も同じ割合で広げる。
            Vector2 grow = new Vector2(1f + margin / width, 1f + margin / height);
            Texture texture = sprite.texture;
            var texel = new Vector2(1f / texture.width, 1f / texture.height);
            var frame = new Vector4(rect.xMin * texel.x, rect.yMin * texel.y, rect.xMax * texel.x, rect.yMax * texel.y);
            Vector2 half = new Vector2(frame.z - frame.x, frame.w - frame.y) * 0.5f;
            // 画面の1ピクセル分の、画像の座標での長さ
            var step = new Vector4(half.x / width * pixel, half.y / height * pixel, phase, picture.color.a);
            Vector2 uvRight = new Vector2(picture.flipX ? -half.x : half.x, 0f) * grow.x;
            Vector2 uvUp = new Vector2(0f, picture.flipY ? -half.y : half.y) * grow.y;
            var uvCenter = new Vector2((frame.x + frame.z) * 0.5f, (frame.y + frame.w) * 0.5f);
            MeshOf(texture).AddQuad(center, right * grow.x, up * grow.y, uvCenter, uvRight, uvUp, frame, step);
            Count++;
        }

        private GlowMesh MeshOf(Texture texture)
        {
            if (_meshes.TryGetValue(texture, out var mesh)) return mesh;
            mesh = new GlowMesh(_root, _material, texture);
            _meshes.Add(texture, mesh);
            return mesh;
        }

        private bool IsOnScreen(Vector2 center, float reach)
        {
            Vector2 point = transform.InverseTransformPoint(center);
            float height = _view.CurrentOrthographicSize;
            return Mathf.Abs(point.x) < height * CameraController.GameAspect + reach && Mathf.Abs(point.y) < height + reach;
        }

        private void Hide()
        {
            Count = 0;
            foreach (var mesh in _meshes.Values) mesh.Hide();
        }

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            if (_eye != null) _eye.OnDivineEyeStateChanged -= OnEyeChanged;
            foreach (var mesh in _meshes.Values) mesh.Dispose();
            if (_root != null) Destroy(_root.gameObject);
            Destroy(_material);
        }

        /// <summary>同じ画像を使う敵の、光の四角をまとめたメッシュ。毎フレーム頂点だけを書き直す。</summary>
        private sealed class GlowMesh
        {
            private readonly List<Vector3> _points = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<Vector4> _frames = new List<Vector4>();
            private readonly List<Vector4> _steps = new List<Vector4>();
            private readonly List<int> _triangles = new List<int>();
            private readonly Mesh _mesh;
            private readonly MeshRenderer _renderer;

            public GlowMesh(Transform root, Material material, Texture texture)
            {
                _mesh = new Mesh { name = "Enemy glow" };
                _mesh.MarkDynamic();
                var part = new GameObject(texture.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(root, false);
                part.GetComponent<MeshFilter>().sharedMesh = _mesh;
                _renderer = part.GetComponent<MeshRenderer>();
                _renderer.sharedMaterial = material;
                _renderer.sortingOrder = SortingOrder;
                _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                // 素材は共通のまま、画像だけを変える。
                var block = new MaterialPropertyBlock();
                block.SetTexture(MainTexId, texture);
                _renderer.SetPropertyBlock(block);
            }

            public void Begin()
            {
                _points.Clear();
                _uvs.Clear();
                _frames.Clear();
                _steps.Clear();
                _triangles.Clear();
            }

            public void AddQuad(Vector2 center, Vector2 right, Vector2 up,
                Vector2 uvCenter, Vector2 uvRight, Vector2 uvUp, Vector4 frame, Vector4 step)
            {
                int first = _points.Count;
                AddCorner(center - right - up, uvCenter - uvRight - uvUp, frame, step);
                AddCorner(center + right - up, uvCenter + uvRight - uvUp, frame, step);
                AddCorner(center + right + up, uvCenter + uvRight + uvUp, frame, step);
                AddCorner(center - right + up, uvCenter - uvRight + uvUp, frame, step);
                _triangles.Add(first);
                _triangles.Add(first + 2);
                _triangles.Add(first + 1);
                _triangles.Add(first);
                _triangles.Add(first + 3);
                _triangles.Add(first + 2);
            }

            private void AddCorner(Vector2 point, Vector2 uv, Vector4 frame, Vector4 step)
            {
                _points.Add(point);
                _uvs.Add(uv);
                _frames.Add(frame);
                _steps.Add(step);
            }

            public void End()
            {
                _mesh.Clear();
                _mesh.SetVertices(_points);
                _mesh.SetUVs(0, _uvs);
                _mesh.SetUVs(1, _frames);
                _mesh.SetUVs(2, _steps);
                _mesh.SetTriangles(_triangles, 0);
                _renderer.enabled = _points.Count > 0;
            }

            public void Hide()
            {
                if (_renderer != null) _renderer.enabled = false;
            }

            public void Dispose() => Destroy(_mesh);
        }
    }
}
