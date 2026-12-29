using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>
    /// 危険予告の見た目を比べるための試作。完成版の表示とは入れ替える前提で、判定には関わらない。
    /// Marks：シスターの左・右・上に印を出す。Edges：次に下になる画面の端を赤くする。
    /// </summary>
    [DefaultExecutionOrder(235)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TurnDangerNotifier))]
    public sealed class TurnDangerView : MonoBehaviour
    {
        public enum Look { Marks, Edges }

        [SerializeField] private Look _look = Look.Marks;
        [SerializeField, Tooltip("シスターの中心から印までの距離")] private float _distance = 1.35f;
        [SerializeField] private Color _color = new Color(1f, 0.25f, 0.2f, 0.9f);

        public Look Style { get => _look; set => _look = value; }

        // 左が下（Q）、右が下（E）、上が下（反転）。
        private static readonly int[] Turns = { -1, 1, 2 };
        private static readonly Vector2[] Sides = { Vector2.left, Vector2.right, Vector2.up };

        private readonly SpriteRenderer[] _marks = new SpriteRenderer[3];
        private TurnDangerNotifier _danger;
        private DivineEyeController _eye;
        private GravityController _gravity;
        private CameraController _camera;
        private Texture2D _arrowImage, _plainImage;
        private Sprite _arrow, _plain;

        private void Awake()
        {
            _danger = GetComponent<TurnDangerNotifier>();
            _eye = GetComponent<DivineEyeController>();
            _gravity = GetComponent<GravityController>();
            _arrow = CreateSprite(16, true, out _arrowImage);
            _plain = CreateSprite(1, false, out _plainImage);
            for (int i = 0; i < _marks.Length; i++)
            {
                _marks[i] = new GameObject("Turn danger").AddComponent<SpriteRenderer>();
                _marks[i].sortingOrder = 21; // 瘴気（20）より手前
                _marks[i].enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (_camera == null) _camera = FindFirstObjectByType<CameraController>();
            // 重力を変えられない待ち時間には出さない。
            bool show = _camera != null && _eye.GravityReady && !_gravity.IsRotating && Time.timeScale > 0f;
            for (int i = 0; i < _marks.Length; i++)
            {
                TurnDanger danger = _danger.Get(Turns[i]);
                _marks[i].enabled = show && danger != TurnDanger.None;
                if (_marks[i].enabled) Place(_marks[i], Sides[i], danger);
            }
        }

        private void Place(SpriteRenderer mark, Vector2 side, TurnDanger danger)
        {
            Color color = _color;
            // すぐ場外へ出る向きは点滅させて、足場がないだけの向きと分ける。
            if ((danger & TurnDanger.OutOfArea) != 0 && Mathf.Repeat(Time.unscaledTime * 4f, 1f) > 0.5f) color.a *= 0.35f;
            mark.color = color;

            PlayerAxes axes = _camera.ScreenAxes;
            Vector2 outward = axes.ScreenToWorld(side);
            Vector2 center;
            if (_look == Look.Marks)
            {
                mark.sprite = _arrow;
                mark.transform.localScale = Vector3.one * 0.45f;
                center = (Vector2)transform.position + outward * _distance;
            }
            else
            {
                SafeArea area = _camera.GetComponent<SafeAreaProvider>().ActivityArea;
                bool vertical = side.y != 0f;
                float half = (vertical ? area.Height : area.Width) * 0.5f;
                mark.sprite = _plain;
                mark.transform.localScale = new Vector3(vertical ? area.Width : area.Height, 0.14f, 1f);
                center = area.CenterPosition + outward * (half - 0.07f);
            }
            // 矢印の絵は下向き。外側を指すように回す。
            float angle = Vector2.SignedAngle(Vector2.down, outward);
            mark.transform.SetPositionAndRotation(new Vector3(center.x, center.y, transform.position.z), Quaternion.Euler(0f, 0f, angle));
        }

        // 画像素材を増やさないよう、1ユニット四方の下向き三角形または塗りつぶしをその場で作る。
        private static Sprite CreateSprite(int size, bool triangle, out Texture2D image)
        {
            image = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool inside = !triangle || Mathf.Abs(x + 0.5f - size * 0.5f) <= (y + 1) * 0.5f;
                    image.SetPixel(x, y, inside ? Color.white : Color.clear);
                }
            image.Apply();
            return Sprite.Create(image, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
        }

        private void OnDisable()
        {
            foreach (var mark in _marks)
                if (mark != null) mark.enabled = false;
        }

        private void OnDestroy()
        {
            foreach (var mark in _marks)
                if (mark != null) Destroy(mark.gameObject);
            Destroy(_arrow);
            Destroy(_plain);
            Destroy(_arrowImage);
            Destroy(_plainImage);
        }
    }
}
