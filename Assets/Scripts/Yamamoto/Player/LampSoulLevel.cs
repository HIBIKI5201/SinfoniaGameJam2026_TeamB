using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>
    /// カンテラの後ろの灰色の円。所持／必要のソウルの分だけ、画面の下から水が満ちる。
    /// カメラの子にするので、重力を変えて画面が回っても水面は水平のまま。
    /// </summary>
    [DefaultExecutionOrder(560)] // カメラが動き、HUDが数値を渡した後
    public sealed class LampSoulLevel : MonoBehaviour
    {
        private const int TextureSize = 128;
        private const int SortingOrder = 5; // 試練の灯の光（4）より手前、シスター（6）とカンテラ（8）より奥
        private const float RingGap = 5f; // 金の輪との間（1080p基準）
        private const float MoveSeconds = 0.2f; // 水面が新しい高さに着くまで

        private static readonly Color Back = new Color(0.36f, 0.38f, 0.43f, 0.82f);
        private static readonly Color Water = new Color(0.35f, 0.8f, 1f, 0.95f);
        private static readonly Color Gold = new Color(1f, 0.79f, 0.24f, 0.95f);

        private CameraController _camera;
        private CanteraController _lamp;
        private MiasmaRenderer _ring;
        private Texture2D _texture;
        private Material _material;
        private MeshRenderer _back, _water;
        private Mesh _backMesh, _waterMesh;
        private float _from, _target, _level, _time;
        private bool _shown, _full;
        private float _appear; // 現れ具合。輪や矢印と一緒に0から現れ、一緒に消える

        /// <summary>今見えている水の高さ。0で空、1で満タン。</summary>
        public float Level => _level;

        /// <summary>カメラとカンテラがまだなければnullを返す。</summary>
        public static LampSoulLevel Create()
        {
            var camera = FindFirstObjectByType<CameraController>();
            var lamp = FindFirstObjectByType<CanteraController>();
            if (!camera || !lamp) return null;
            var level = new GameObject("Lamp Soul Level").AddComponent<LampSoulLevel>();
            level.transform.SetParent(camera.transform, false);
            level.Build(camera, lamp);
            return level;
        }

        /// <summary>所持と必要を渡す。隠れていたときは、動かさずにその高さから始める。</summary>
        public void Set(int have, int need)
        {
            _full = have >= need;
            float next = need > 0 ? Mathf.Clamp01((float)have / need) : 1f;
            if (!_shown)
            {
                _shown = true;
                _from = _target = _level = next;
                _time = MoveSeconds;
                Draw(); // 作られたフレームはLateUpdateが呼ばれないので、輪より1フレーム遅れないように描く
            }
            else if (!Mathf.Approximately(next, _target))
            {
                _from = _level;
                _target = next;
                _time = 0f;
            }
        }

        public void Hide()
        {
            _shown = false;
            if (_appear > 0f) SetAppear(0f);
            _back.enabled = _water.enabled = false;
        }

        private void LateUpdate()
        {
            if (!_shown || !_lamp) return;
            // 神の目で遅くなっている間も同じ速さで動かし、ポーズ中は止める。
            if (Time.timeScale > 0f) _time += Time.unscaledDeltaTime;
            Draw();
        }

        private void Draw()
        {
            _level = Mathf.Lerp(_from, _target, _time / MoveSeconds);

            // 輪と同じように、拡大しても画面上の大きさを変えない。
            float pixel = _camera.CurrentOrthographicSize / 540f;
            transform.position = _lamp.transform.position;
            transform.localScale = Vector3.one * ((_ring.Indicator.auraRadius - RingGap) * pixel);

            // 灯のまわりの表示が出ている間は、輪が現れる分だけ濃くする。進路の待ち時間に輪が消えても、薄くはしない。
            // 演出などで表示ごと消えるときは、輪と一緒に消える。
            float ring = _ring.RingVisibility;
            float next = _ring.LampShown ? Mathf.Max(_appear, ring) : Mathf.Min(_appear, ring);
            if (next != _appear) SetAppear(next);
            Fill(_waterMesh, _level, Faded(_full ? Gold : Water));
            _back.enabled = _appear > 0f;
            _water.enabled = _appear > 0f && _level > 0f;
        }

        private void SetAppear(float amount)
        {
            _appear = amount;
            Fill(_backMesh, 1f, Faded(Back));
        }

        private Color Faded(Color color)
        {
            color.a *= _appear;
            return color;
        }

        // ---- 組み立て ----

        private void Build(CameraController camera, CanteraController lamp)
        {
            _camera = camera;
            _lamp = lamp;
            _ring = camera.GetComponent<MiasmaRenderer>();
            _texture = Circle();
            _material = new Material(lamp.GetComponentInChildren<SpriteRenderer>(true).sharedMaterial) { mainTexture = _texture };
            _back = Part("Back", out _backMesh);
            _water = Part("Water", out _waterMesh);
            // 並び順は同じなので、灰色の円を少し奥に置いて水を手前に見せる。
            _back.transform.localPosition = Vector3.forward * 0.01f;
            Hide();
        }

        private MeshRenderer Part(string label, out Mesh mesh)
        {
            var part = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform, false);
            mesh = new Mesh { name = label };
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var picture = part.GetComponent<MeshRenderer>();
            picture.sharedMaterial = _material;
            picture.sortingOrder = SortingOrder;
            picture.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            picture.receiveShadows = false;
            return picture;
        }

        // 円の絵を、下からheightの割合だけ切り取った四角に貼る。上の辺が水面になる。
        private static void Fill(Mesh mesh, float height, Color color)
        {
            // メッシュの色は自動で変換されないので、スプライトと同じ見え方に合わせる。
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear;
            float top = height * 2f - 1f;
            mesh.Clear();
            mesh.vertices = new[] { new Vector3(-1f, -1f), new Vector3(1f, -1f), new Vector3(1f, top), new Vector3(-1f, top) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, new Vector2(1f, height), new Vector2(0f, height) };
            mesh.colors = new[] { color, color, color, color };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        }

        // 縁だけをなめらかにした白い円。
        private static Texture2D Circle()
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            const float half = TextureSize * 0.5f;
            for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(half - 1f - distance)));
            }
            texture.Apply();
            return texture;
        }

        private void OnDestroy()
        {
            Destroy(_texture);
            Destroy(_material);
            Destroy(_backMesh);
            Destroy(_waterMesh);
        }
    }
}
