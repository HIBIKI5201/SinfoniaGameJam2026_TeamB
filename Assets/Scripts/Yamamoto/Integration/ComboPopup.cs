using TMPro;
using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 撃破した場所の少し上に出る「2Combo!」。はずんで、少し浮いて、消える。
    /// 重力を変えて画面が回っても、文字はいつも画面の上を向く。
    /// </summary>
    [DefaultExecutionOrder(560)] // カメラが動いた後
    public sealed class ComboPopup : MonoBehaviour
    {
        // 動き（秒）
        private const float PeakTime = 0.08f, SettleTime = 0.15f, RiseTime = 0.4f, EndTime = 0.6f;
        private const float StartScale = 0.6f, PeakScale = 1.25f;

        // 大きさ（1080p基準のピクセル）
        private const float NumberSize = 76f;
        private const float Offset = 58f; // 撃破地点から文字の下の端まで
        private const float Rise = 26f;

        // 瘴気（20）と危険の印（21）より手前、敵の弾（60〜63）より奥。照準とHUDはさらに手前。
        private const int SortingOrder = 22;

        private static readonly Color OutlineColor = new Color32(38, 20, 10, 240);
        private static readonly Color GlowColor = new Color32(255, 222, 130, 255);

        private Camera _camera;
        private Vector3 _point;
        private TextMeshPro _text, _outline, _glow; // _glow は20以上だけ
        private float _time, _size, _width;

        public static ComboPopup Create(Camera camera, TMP_FontAsset font, Material outline, Material glow,
            Vector3 point, int count)
        {
            var popup = new GameObject($"Combo {count}").AddComponent<ComboPopup>();
            popup._camera = camera;
            popup._point = point;
            popup.Build(font, outline, glow, count);
            popup.Place();
            return popup;
        }

        /// <summary>同じ文字を太く描く材質。後ろに重ねて暗い縁にする。</summary>
        public static Material OutlineMaterial(TMP_FontAsset font) => Thick(font, 0.5f, 0f);

        /// <summary>さらに太くぼかした材質。20以上の光に使う。</summary>
        public static Material GlowMaterial(TMP_FontAsset font) => Thick(font, 1f, 0.3f);

        /// <summary>画面上で文字どうしが重なるか。</summary>
        public bool Overlaps(ComboPopup other)
        {
            Vector2 gap = Quaternion.Inverse(_camera.transform.rotation) * (transform.position - other.transform.position);
            gap /= Pixel;
            return Mathf.Abs(gap.x) < (_width + other._width) * 0.5f &&
                Mathf.Abs(gap.y) < NumberSize * (_size + other._size) * 0.5f;
        }

        // 1080p基準の1ピクセルの、ワールドでの長さ。視野が変わっても文字の大きさを変えない。
        private float Pixel => _camera.orthographicSize / 540f;

        private void LateUpdate()
        {
            // 神の目で遅くなっている間も同じ速さで動かし、ポーズ中は止める。
            if (Time.timeScale > 0f) _time += Time.unscaledDeltaTime;
            if (!_camera || _time >= EndTime) Destroy(gameObject);
            else Place();
        }

        private void Place()
        {
            float rise = Rise * Mathf.Sin(Mathf.Clamp01(_time / RiseTime) * Mathf.PI * 0.5f);
            transform.rotation = _camera.transform.rotation;
            transform.position = _point + transform.up * ((Offset + rise) * Pixel);
            transform.localScale = Vector3.one * (Pixel * _size * Bounce(_time));

            float alpha = 1f - Mathf.InverseLerp(RiseTime, EndTime, _time);
            _text.alpha = alpha;
            _outline.alpha = alpha * alpha * OutlineColor.a; // 縁だけが後に残って見えないよう、先に消す
            if (_glow) _glow.alpha = alpha * alpha * GlowColor.a;
        }

        private static float Bounce(float time)
        {
            if (time < PeakTime) return Mathf.Lerp(StartScale, PeakScale, time / PeakTime);
            return Mathf.Lerp(PeakScale, 1f, (time - PeakTime) / (SettleTime - PeakTime));
        }

        // ---- 組み立て ----

        private void Build(TMP_FontAsset font, Material outline, Material glow, int count)
        {
            Color color;
            if (count >= 20) (color, _size) = (new Color32(255, 250, 228, 255), 1.3f); // 白金
            else if (count >= 10) (color, _size) = (new Color32(255, 164, 48, 255), 1.2f); // オレンジゴールド
            else if (count >= 5) (color, _size) = (new Color32(255, 205, 64, 255), 1.1f); // 金
            else (color, _size) = (new Color32(255, 232, 158, 255), 1f); // 淡い金

            if (count >= 20) _glow = Label("Glow", font, glow, 0, $"{count}<size=48%>Combo!", GlowColor);
            _outline = Label("Outline", font, outline, 1, $"{count}<size=48%>Combo!", OutlineColor);
            _text = Label("Text", font, font.material, 2, $"{count}<size=48%><color=#FFF4DC>Combo!", color);
            _width = _text.preferredWidth * _size;
        }

        private TextMeshPro Label(string label, TMP_FontAsset font, Material material, int order, string content, Color color)
        {
            var text = new GameObject(label).AddComponent<TextMeshPro>();
            text.transform.SetParent(transform, false);
            text.rectTransform.pivot = new Vector2(0.5f, 0f);
            text.rectTransform.sizeDelta = new Vector2(600f, NumberSize);
            text.font = font;
            text.fontSharedMaterial = material;
            text.fontSize = NumberSize * 10f; // TextMeshPro は、10で1ユニットの高さになる
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.alignment = TextAlignmentOptions.Bottom;
            text.color = color;
            text.text = content;
            text.sortingOrder = SortingOrder + order;
            return text;
        }

        private static Material Thick(TMP_FontAsset font, float dilate, float softness)
        {
            var material = new Material(font.material);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, dilate);
            material.SetFloat(ShaderUtilities.ID_OutlineSoftness, softness);
            return material;
        }
    }
}
