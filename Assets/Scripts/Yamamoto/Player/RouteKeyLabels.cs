using TMPro;
using UnityEngine;
using Yamamoto.Integration;

namespace Yamamoto.Player
{
    /// <summary>
    /// 神の目で進路を選べる間、4方向の矢印の外に出すW・A・S・D。
    /// カメラの子に置くので、重力を変えた後もWはいつも画面の上に出る。
    /// </summary>
    internal sealed class RouteKeyLabels
    {
        // 大きさ（1080p基準のピクセル）
        private const float LetterSize = 44f;
        private const float Gap = 30f; // 矢印の先から文字の中心まで
        private const float ReservedScale = 1.25f;
        private const float CurrentAlpha = 0.4f;
        private const int SortingOrder = 22; // 瘴気と矢印の板（20）、危険の印（21）より手前

        private static readonly Color Ivory = new Color32(255, 244, 220, 255);
        private static readonly Color Rim = new Color32(38, 20, 10, 240);

        private static readonly string[] Letters = { "W", "A", "S", "D" };
        private static readonly Vector2[] Ways = { Vector2.up, Vector2.left, Vector2.down, Vector2.right };

        private readonly CanteraIndicatorSettings _settings;
        private readonly Material _outline;
        private readonly GameObject _root;
        private readonly TextMeshPro[] _faces = new TextMeshPro[4];
        private readonly TextMeshPro[] _rims = new TextMeshPro[4];

        public RouteKeyLabels(Transform camera, CanteraIndicatorSettings settings)
        {
            _settings = settings;
            _root = new GameObject("Route keys");
            _root.transform.SetParent(camera, false);
            _root.transform.localPosition = Vector3.forward;
            // 英字だけなので、TextMeshProに付属の書体を使う。
            var font = TMP_Settings.defaultFontAsset;
            _outline = ComboPopup.OutlineMaterial(font);
            for (int i = 0; i < 4; i++)
            {
                _rims[i] = Label(i, font, _outline, 0);
                _faces[i] = Label(i, font, font.material, 1);
            }
            Hide();
        }

        /// <param name="axes">今の画面の向き。</param>
        /// <param name="heading">灯が今進んでいるワールドの向き。</param>
        /// <param name="reserved">選んだ進路（画面の向き）。未選択ならゼロ。</param>
        /// <param name="pixel">1080p基準の1ピクセルの、ワールドでの長さ。</param>
        public void Draw(PlayerAxes axes, Vector2 heading, Vector2 reserved, float pixel)
        {
            _root.SetActive(true);
            _root.transform.localScale = Vector3.one * pixel;
            float distance = _settings.offset + _settings.enlargedSize * 0.5f + Gap;
            for (int i = 0; i < 4; i++)
            {
                // 今の向きと同じキーを選んだときは、予約の見た目を優先する。
                bool chosen = Ways[i] == reserved;
                bool current = Vector2.Dot(axes.ScreenToWorld(Ways[i]), heading) > 0.9f;
                float alpha = current && !chosen ? CurrentAlpha : 1f;
                Paint(_faces[i], chosen ? _settings.gold : Ivory, alpha, distance * Ways[i], chosen);
                Paint(_rims[i], Rim, alpha * Rim.a, distance * Ways[i], chosen);
            }
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }

        public void Dispose() => Object.Destroy(_outline);

        private static void Paint(TextMeshPro text, Color color, float alpha, Vector2 position, bool chosen)
        {
            color.a = alpha;
            text.color = color;
            text.transform.localPosition = position;
            text.transform.localScale = Vector3.one * (chosen ? ReservedScale : 1f);
        }

        private TextMeshPro Label(int index, TMP_FontAsset font, Material material, int order)
        {
            var text = new GameObject(Letters[index]).AddComponent<TextMeshPro>();
            text.transform.SetParent(_root.transform, false);
            text.rectTransform.sizeDelta = Vector2.one * (LetterSize * 2f);
            text.font = font;
            text.fontSharedMaterial = material;
            text.fontSize = LetterSize * 10f; // TextMeshPro は、10で1ユニットの高さになる
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.alignment = TextAlignmentOptions.Capline;
            text.text = Letters[index];
            text.sortingOrder = SortingOrder + order;
            return text;
        }
    }
}
