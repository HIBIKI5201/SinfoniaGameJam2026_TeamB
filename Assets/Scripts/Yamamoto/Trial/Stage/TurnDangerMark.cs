using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練用の危険予告。足場のない向きに、白い✕を重ねた赤い矢印を出す。
    /// ✕があるので「そちらへ進め」という案内には見えない。判定は TurnDangerNotifier に任せる。
    /// </summary>
    [DefaultExecutionOrder(235)] // TurnDangerNotifierとカメラの後
    public sealed class TurnDangerMark : MonoBehaviour
    {
        private const int Size = 32; // 絵の一辺（ドット）

        [SerializeField, Tooltip("シスターの中心から印までの距離")] private float _distance = 1.35f;
        [SerializeField, Tooltip("印の大きさ")] private float _scale = 0.7f;
        [SerializeField, Tooltip("宝箱と印の間にあける幅")] private float _chestGap = 0.1f;
        [SerializeField, Tooltip("宝箱がこの距離まで近づいたら、少しずつずらし始める")] private float _chestRange = 0.8f;

        // 左が下（Q）、右が下（E）、上が下（反転）。
        private static readonly int[] Turns = { -1, 1, 2 };
        private static readonly Vector2[] Sides = { Vector2.left, Vector2.right, Vector2.up };

        private readonly SpriteRenderer[] _marks = new SpriteRenderer[3];
        private TurnDangerNotifier _danger;
        private DivineEyeController _eye;
        private GravityController _gravity;
        private CameraController _camera;
        private SpriteRenderer[] _chests;
        private Texture2D _image;
        private Sprite _sprite;

        private void Awake()
        {
            _danger = GetComponent<TurnDangerNotifier>();
            _eye = GetComponent<DivineEyeController>();
            _gravity = GetComponent<GravityController>();
            _camera = FindFirstObjectByType<CameraController>();
            _chests = System.Array.ConvertAll(FindObjectsByType<Chest>(FindObjectsSortMode.None), chest => chest.GetComponentInChildren<SpriteRenderer>());
            _image = DrawMark();
            _sprite = Sprite.Create(_image, new Rect(0, 0, Size, Size), Vector2.one * 0.5f, Size);
            for (int i = 0; i < _marks.Length; i++)
            {
                _marks[i] = new GameObject("Turn danger mark").AddComponent<SpriteRenderer>();
                _marks[i].sprite = _sprite;
                _marks[i].sortingOrder = 21; // 瘴気（20）より手前
                _marks[i].transform.localScale = Vector3.one * _scale;
                _marks[i].enabled = false;
            }
        }

        private void LateUpdate()
        {
            // 重力を変えられない間は出さない。
            bool show = TrialDisplay.TurnDanger && _eye.GravityReady && !_gravity.IsRotating && Time.timeScale > 0f;
            for (int i = 0; i < _marks.Length; i++)
            {
                TurnDanger danger = _danger.Get(Turns[i]);
                _marks[i].enabled = show && danger != TurnDanger.None;
                if (_marks[i].enabled) Place(_marks[i], Sides[i], danger);
            }
        }

        private void Place(SpriteRenderer mark, Vector2 side, TurnDanger danger)
        {
            // すぐ画面の外へ落ちる向きは点滅させる。
            bool dim = (danger & TurnDanger.OutOfArea) != 0 && Mathf.Repeat(Time.time * 4f, 1f) > 0.5f;
            mark.color = new Color(1f, 1f, 1f, dim ? 0.35f : 1f);

            Vector2 outward = _camera.ScreenAxes.ScreenToWorld(side);
            Vector2 center = (Vector2)transform.position + outward * _distance;
            // 左右の印は画面の上へ、上の印は画面の右へよける。指す向きは変えない。
            Vector2 aside = _camera.ScreenAxes.ScreenToWorld(side == Vector2.up ? Vector2.right : Vector2.up);
            center += aside * ChestShift(center, outward, aside);
            // 絵の矢印は下向き。外側を指すように回す。
            float angle = Vector2.SignedAngle(Vector2.down, outward);
            mark.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, 0f, angle));
        }

        // 宝箱に「触るな」と読めないように、印を宝箱からずらす長さを返す。
        // 近づくほど少しずつ大きくなるので、印が急に跳ばない。
        private float ChestShift(Vector2 center, Vector2 outward, Vector2 aside)
        {
            float half = _scale * 0.5f, shift = 0f;
            foreach (var chest in _chests)
            {
                if (chest == null) continue;
                Bounds box = chest.bounds;
                Vector2 toChest = (Vector2)box.center - center;
                float gap = Mathf.Abs(Vector2.Dot(toChest, outward)) - half - HalfAlong(box, outward);
                float need = Vector2.Dot(toChest, aside) + HalfAlong(box, aside) + half + _chestGap;
                // needが0以下なら、もう宝箱の外側にある。大きすぎるときは、宝箱の反対側にいて重ならない。
                if (gap >= _chestRange || need <= 0f || need > 2f * (half + HalfAlong(box, aside) + _chestGap)) continue;
                shift = Mathf.Max(shift, need * Mathf.Clamp01(1f - gap / _chestRange));
            }
            return shift;
        }

        // 四角の中心から、その向きの端までの長さ。画面は90度ずつしか回らない。
        private static float HalfAlong(Bounds box, Vector2 direction) =>
            Mathf.Abs(box.extents.x * direction.x) + Mathf.Abs(box.extents.y * direction.y);

        // 下向きの赤い三角形に、白い✕を重ねた絵を作る。
        private static Texture2D DrawMark()
        {
            var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var red = new Color(0.9f, 0.15f, 0.12f);
            float middle = (Size - 1) * 0.5f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float side = Mathf.Abs(x - middle);
                    bool arrow = side <= (y + 1) * 0.5f;
                    // ✕の中心は、三角形の太い側へ少し寄せる。
                    float up = Mathf.Abs(y - Size * 0.62f);
                    bool cross = Mathf.Abs(side - up) < 2.2f && side < 9f;
                    image.SetPixel(x, y, cross ? Color.white : arrow ? red : Color.clear);
                }
            image.Apply();
            return image;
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
            Destroy(_sprite);
            Destroy(_image);
        }
    }
}
