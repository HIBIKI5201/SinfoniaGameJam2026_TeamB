using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>ホーム画面の背景・聖女と、この端末の上位5記録。入力は既存のメニューが受け持つ。</summary>
    public sealed class TitlePresentation : MonoBehaviour
    {
        [Header("遺跡（奥から順）")]
        [SerializeField] private Sprite[] ruins;
        [SerializeField] private Color tint = new Color(0.63f, 0.69f, 0.85f);
        [SerializeField, Range(0.2f, 1.5f)] private float brightness = 1f;

        [Header("聖女（足元基準・1920×1080）")]
        [SerializeField] private Sprite[] idle;
        [SerializeField] private float frameRate = 5f;
        [SerializeField, Range(1f, 9f)] private float scale = 6.5f;
        [SerializeField] private Vector2 feet = new Vector2(-625, -365);

        [Header("タイトル装飾（1920×1080）")]
        [SerializeField] private Vector2 frameSize = new Vector2(752, 286);
        [SerializeField] private float frameY = 140;
        [SerializeField, Range(0.35f, 0.5f)] private float panelOpacity = 0.48f;
        [SerializeField, Range(105, 135)] private float titleSize = 126;
        [SerializeField, Range(34, 50)] private float rubySize = 44;

        [Header("ランキング")]
        [SerializeField] private Sprite paper;
        [SerializeField] private TMP_FontAsset font;

        [Header("タイトルの瘴気")]
        [SerializeField] private Sprite smoke;
        [SerializeField] private Shader mistShader;
        [SerializeField] private Color mistColor = new Color(0.27f, 0.08f, 0.47f);
        [SerializeField, Range(0, 1)] private float opacity = 0.07f;
        [SerializeField, Range(0, 100)] private int amount = 62;
        [SerializeField, Range(0, 3)] private float speed = 1f;
        [SerializeField, Range(0, 1)] private float lanternClearing = 0.96f;

        private readonly Image[] layers = new Image[4];
        private Image saint;
        private TitleMist mist;
        private static readonly Color Ink = new Color32(58, 32, 22, 255);
        private static readonly Color Red = new Color32(123, 39, 23, 255);
        private static readonly Color StampRed = new Color32(176, 32, 24, 255);
        // 1位から順に、金・銀・銅。
        private static readonly Color[] Medals =
        {
            new Color32(226, 176, 54, 255), new Color32(178, 184, 194, 255), new Color32(190, 118, 66, 255)
        };
        private Texture2D disc;

        private void Awake()
        {
            var scene = Rect("Temple", transform, 0, 0, 1920, 1080);
            scene.SetAsFirstSibling();
            // 最奥の画像がないときも、残っている遺跡と瘴気を単色の上に重ねる。
            int count = Mathf.Min(layers.Length, ruins?.Length ?? 0);
            if (count == 0 || !ruins[0])
                Picture("Night", scene, null, 0, 0, 1920, 1080).color = new Color32(37, 36, 64, 255);
            for (int i = 0; i < count; i++)
            {
                if (!ruins[i]) continue;
                layers[i] = Picture(ruins[i].name, scene, ruins[i], 0, 0, 1920, 1080);
            }

            mist = Rect("Title mist", scene, 0, 0, 1920, 1080).gameObject.AddComponent<TitleMist>();
            mist.Initialize(smoke, mistShader);
            saint = Picture("Battle Nun", scene, idle[0], 0, 0, 80, 105);
            saint.rectTransform.pivot = idle[0].pivot / idle[0].rect.size;
            BuildTitle(scene);
            BuildRanking(scene);
            Update();
        }

        private void Update()
        {
            Color color = tint * brightness;
            color.a = 1;
            foreach (var layer in layers)
                if (layer) layer.color = color;
            saint.sprite = idle[(int)(Time.unscaledTime * frameRate) % idle.Length];
            saint.rectTransform.anchoredPosition = feet;
            saint.rectTransform.sizeDelta = idle[0].rect.size * scale;
            mist.SetFog(mistColor, opacity, amount, speed, lanternClearing, feet, scale);
        }

        private void BuildTitle(Transform scene)
        {
            // Templeは既存のカンテラ本体、Title、Rubyより奥。光だけを枠の手前に分ける。
            var panel = Picture("Title shade", scene, null, 0, frameY, frameSize.x - 40, frameSize.y - 40);
            panel.color = new Color(0.035f, 0.012f, 0.080f, panelOpacity);
            var frame = Resources.Load<Sprite>("CanteraUI/91376_1");
            if (frame)
            {
                var border = Picture("Gold frame", scene, frame, 0, frameY, frameSize.x, frameSize.y);
                border.type = Image.Type.Sliced;
                border.pixelsPerUnitMultiplier = 1.95f;
                border.fillCenter = false;
                var line = transform.Find("Rule");
                if (line) line.gameObject.SetActive(false);
            }

            var glow = Picture("Lantern glow", scene, null, 0, 0, 1920, 1080);
            mist.BindLanternGlow(glow);

            var heading = Resources.Load<TMP_FontAsset>("CanteraUI/HakkouTitle");
            if (!heading) return;
            // 白光明朝の全角送りは0.65em。「導姫」の中央は7文字の中心から左へ2.5文字。
            SetTitle("Title", heading, titleSize, new Vector2(0, frameY - 34), new Color32(255, 248, 226, 255));
            SetTitle("Ruby", heading, rubySize, new Vector2(-2.5f * 0.65f * titleSize, frameY + 64),
                new Color32(255, 222, 147, 255));
        }

        private void SetTitle(string child, TMP_FontAsset heading, float size, Vector2 position, Color color)
        {
            var text = transform.Find(child).GetComponent<TMP_Text>();
            text.font = heading;
            text.fontSize = size;
            text.fontStyle = FontStyles.Normal;
            text.rectTransform.anchoredPosition = position;
            text.alignment = TextAlignmentOptions.Midline;
            text.color = color;
        }

        private void BuildRanking(Transform scene)
        {
            var panel = Picture("Ranking", scene, paper, 643, -38, 516, 550);
            if (paper) panel.type = Image.Type.Sliced;
            else panel.color = new Color32(235, 216, 177, 255);
            var root = panel.transform;
            Label(root, "Heading", "スコアランキング", 0, 195, 458, 39, Ink);
            Rule(root, 146);
            var records = LocalRanking.Load();
            for (int i = 0; i < 5; i++)
            {
                var entry = i < records.Count ? records[i] : null;
                int y = 106 - i * 72;
                var row = Rect("Rank " + (i + 1), root, 0, y, 440, 74);
                if (i < Medals.Length) Medal(row, -194, Medals[i]);
                Label(row, "Place", (i + 1).ToString(), -194, 0, 38, 32, i < Medals.Length ? Ink : Red);
                Label(row, "Points", entry?.Score.ToString("#,0") ?? "---", -99, 0, 134, 33, Ink,
                    TextAlignmentOptions.MidlineRight);
                if (entry != null)
                {
                    Label(row, "Level", entry.Difficulty.ToString().ToUpperInvariant(), 36, 0, 140, 22, Ink);
                    if (entry.IsClear) Stamp(row, 174);
                    if (entry.IsBossSlain) Crown(row, 107);
                }
                if (i < 4) Rule(root, y - 36, 1);
            }
            Rule(root, -218);
        }

        // 暗い縁の上に、少し小さい色の円を重ねる。
        private void Medal(Transform row, float x, Color color)
        {
            Disc(row, x, 50, Ink);
            Disc(row, x, 45, color);
        }

        private void Disc(Transform row, float x, float size, Color color)
        {
            if (!disc) disc = Circle(64);
            var picture = Rect("Medal", row, x, 0, size, size).gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            picture.texture = disc;
            picture.color = color;
        }

        // 縁だけをなめらかにした白い円。
        private static Texture2D Circle(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var center = Vector2.one * (size * 0.5f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size * 0.5f - 1f - distance)));
            }
            texture.Apply();
            return texture;
        }

        // 赤い枠と文字を少し傾けて、はんこに見せる。
        private void Stamp(Transform row, float x)
        {
            const float width = 98, height = 42, line = 4;
            var stamp = Rect("Clear", row, x, 0, width, height);
            stamp.localRotation = Quaternion.Euler(0, 0, 8);
            Picture("Top", stamp, null, 0, (height - line) / 2, width, line).color = StampRed;
            Picture("Bottom", stamp, null, 0, (line - height) / 2, width, line).color = StampRed;
            Picture("Left", stamp, null, (line - width) / 2, 0, line, height).color = StampRed;
            Picture("Right", stamp, null, (width - line) / 2, 0, line, height).color = StampRed;
            Label(stamp, "Text", "CLEAR", 0, 0, width, 22, StampRed);
        }

        // ボスを討伐した記録の印。
        private void Crown(Transform row, float x)
        {
            var crown = Rect("Boss crown", row, x, 0, 25, 21).gameObject.AddComponent<CrownIcon>();
            crown.raycastTarget = false;
            crown.color = new Color32(255, 205, 70, 255);
        }

        private void OnDestroy()
        {
            if (disc) Destroy(disc);
        }

        private void Rule(Transform parent, float y, int thickness = 2)
        {
            var rule = Picture("Rule", parent, null, 0, y, 428, thickness);
            rule.color = new Color(0.32f, 0.14f, 0.06f, thickness == 1 ? 0.23f : 0.75f);
        }

        private void Label(Transform parent, string name, string value, float x, float y, float width,
            float size, Color ink, TextAlignmentOptions align = TextAlignmentOptions.Midline)
        {
            var label = Rect(name, parent, x, y, width, 64).gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.font = font;
            label.fontSize = size;
            label.alignment = align;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = ink;
            label.fontStyle = FontStyles.Bold;
            label.text = value;
        }

        private static Image Picture(string name, Transform parent, Sprite sprite,
            float x, float y, float width, float height)
        {
            var image = Rect(name, parent, x, y, width, height).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            return image;
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }
    }
}
