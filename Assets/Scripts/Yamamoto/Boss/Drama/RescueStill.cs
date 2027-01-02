using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 救済の後の一枚絵。灯から魂が天へ昇るのを見送り、明るくなった堂からシスターと灯が順に帰る。
    /// 画面は Resources/RescueStill.prefab。使うときに作り、終わったら丸ごと消す。
    /// 位置は 2560×2880 の絵の左上から数え、t は始まりからの秒数。画面に映るのは、そのうちの縦1440。
    /// 絵は「奥の建築・像・地形」の3層で、どれも同じ大きさ。Prefabの欄を入れ替えるだけで差し替えられる。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RescueStill : MonoBehaviour
    {
        /// <summary>全体の秒数。</summary>
        public const float Length = 17.2f;
        /// <summary>最後の暗転が始まる時刻と、かかる秒数。灯の余光が消える15.2秒から暗転までは、無人の堂を静止で見せる。</summary>
        public const float DarkenAt = 16f, DarkenSeconds = 1.2f;

        private const int SortingOrder = 35; // ゲーム画面より手前、ポーズ画面（40）より奥
        private const float ScreenHeight = RescueStillPainter.Height;
        private const float StartTop = 1440f; // 始まりの画面の上端。ここから0まで上がる

        // ---- 時刻 ----
        private const float LampMoveAt = 2.5f, ReleaseAt = 3.8f; // 灯が中央へ動き、着いたら魂を放す
        private const float RiseAt = 5.3f, RiseEnd = 9.3f; // カメラの上昇
        private const float ReturnAt = 10.8f, ReturnEnd = 11.8f; // 始まりの構図へのクロスフェード
        private const float TransferAt = 12.8f, TransferEnd = 13.9f; // シスターが金の粒にほどける間
        private const float RiftAt = 14.3f; // 灯の裂け目が開く

        private const int TransferFrames = 16;
        private const int Dusts = 32;
        private const int SoulCount = 112;

        [SerializeField, Tooltip("絵を映す場所")] private RawImage _screen;
        [SerializeField] private Shader _paintShader;
        [SerializeField] private Shader _showShader;

        [Header("背景の3層。どれも 2560×2880、奥の建築のほかは透過")]
        [SerializeField, Tooltip("奥の堂と床")] private Texture2D _back;
        [SerializeField, Tooltip("像、光輪、祭壇、段")] private Texture2D _statue;
        [SerializeField, Tooltip("手前の崩れた壁と足場、右上の張り出し")] private Texture2D _ground;
        [SerializeField, Range(0.8f, 1.2f), Tooltip("カメラが1動くときに動く量。像は1。奥ほど小さく")] private float _backMove = 0.96f;
        [SerializeField, Range(0.8f, 1.2f)] private float _groundMove = 1.05f;

        [Header("シスター")]
        [SerializeField, Tooltip("横4×縦5コマ。1コマの大きさは自由")] private Texture2D _sister;
        [SerializeField, Tooltip("横4×縦4コマ。ほどけていく絵")] private Texture2D _transfer;
        [SerializeField, Tooltip("1コマを描く場所")] private Rect _sisterPlace = new Rect(500f, 2126f, 278f, 520f);
        [SerializeField, Tooltip("足の裏の真ん中")] private Vector2 _feet = new Vector2(634f, 2633f);
        [SerializeField, Tooltip("横が秒、縦がコマの番号")] private AnimationCurve _sisterFrames;

        [Header("灯")]
        [SerializeField, Tooltip("本編の灯")] private Texture2D _lantern;
        [SerializeField, Tooltip("灯の絵の中で使うコマ（左上から、ピクセル）")] private Rect _lanternFrame = new Rect(150f, 0f, 30f, 49f);
        [SerializeField, Tooltip("描く大きさ")] private Vector2 _lampSize = new Vector2(78f, 128f);
        [SerializeField, Tooltip("始まりの中心")] private Vector2 _lampStart = new Vector2(1792f, 2304f);
        [SerializeField, Tooltip("魂を放す中心。画面の横50%、上から62%")] private Vector2 _lampCenter = new Vector2(1280f, 2333f);
        [SerializeField, Tooltip("灯が帰る裂け目")] private Texture2D _rift;

        [Header("リザルトの背景")]
        [SerializeField, Range(0f, 1f), Tooltip("文字を読みやすくするために重ねる暗さ")] private float _resultShade = 0.5f;

        /// <summary>始まってからの秒数。</summary>
        public float Clock { get; private set; }
        /// <summary>最後まで流れたか。</summary>
        public bool IsOver { get; private set; }

        // 灯から昇る魂の1粒。
        private struct Soul
        {
            public float Start, Seconds; // 出る時刻と、昇り切るまでの秒数
            public float Angle; // 灯を真上から見たときの出口。右が0度、手前が90度、左が180度、奥が270度
            public float Drift, Phase, Size;
            public bool IsFront => Mathf.Sin(Angle) > 0f;
        }

        private RescueStillPainter _painter;
        private RescueStillPainter _highPainter; // クロスフェードで消えていく、上の画面を描く筆
        private RescueStillPainter _brush; // 今使っている筆
        private Material _show;
        private Soul[] _souls;
        private bool _isBackground;
        private float _top; // 画面の上端が、絵の何ピクセル目か

        /// <summary>parent の一番奥に、画面いっぱいに作る。素材がないときは null。</summary>
        public static RescueStill Create(Transform parent)
        {
            var prefab = Resources.Load<RescueStill>("RescueStill");
            if (prefab == null)
            {
                Debug.LogError("救済の絵（Resources/RescueStill）がありません。絵を出さずに続けます。");
                return null;
            }
            RescueStill still = Instantiate(prefab, parent, false);
            still.transform.SetAsFirstSibling();
            return still;
        }

        private void Awake()
        {
            _painter = new RescueStillPainter(_paintShader);
            _show = new Material(_showShader);
            _screen.texture = _painter.Picture;
            _screen.material = _show;
            _souls = MakeSouls();
        }

        /// <summary>最初から最後まで流す。ポーズの間は一緒に止まる。</summary>
        public IEnumerator Play()
        {
            PutBehindPause();
            Clock = 0f;
            IsOver = false;
            while (Clock < Length)
            {
                Draw(Clock);
                yield return null;
                Clock += Mathf.Min(Time.deltaTime, 0.1f); // 読み込みで1フレームが長くなっても、飛ばさない
            }
            Clock = Length;
            Draw(Clock);
            IsOver = true;
        }

        // 親の演出画面はポーズ画面より手前なので、絵だけを奥へ下げる。
        private void PutBehindPause()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;
        }

        /// <summary>リザルトの背景にする。誰もいない明るい堂を、少し暗くして見せ続ける。</summary>
        public void ShowEmptyHall()
        {
            _isBackground = true;
            Draw(ReturnEnd);
        }

        // 画面の切り替えなどで絵が消えたときだけ、描き直す。
        private void Update()
        {
            if (_isBackground && !_painter.Picture.IsCreated()) Draw(ReturnEnd);
        }

        // ---- 1フレームの絵 ----

        private void Draw(float t)
        {
            float returned = Step(ReturnAt, ReturnEnd, t); // 始まりの構図へ戻った割合
            if (returned <= 0f)
            {
                DrawScene(_painter, t, StartTop * (1f - Step(RiseAt, RiseEnd, t)));
            }
            else
            {
                if (returned < 1f)
                {
                    if (_highPainter == null) _highPainter = new RescueStillPainter(_paintShader);
                    DrawScene(_highPainter, t, 0f);
                    _highPainter.End();
                }
                DrawScene(_painter, t, StartTop);
                _painter.Top = 0f;
                if (returned < 1f) _painter.Painted(_highPainter.Picture, 1f - returned);
                else ReleaseHighPainter();
            }

            float dark = Mathf.Max(1f - Step(0f, 0.5f, t), Step(DarkenAt, DarkenAt + DarkenSeconds, t));
            if (_isBackground) dark = _resultShade;
            _painter.Top = 0f;
            _painter.Box(new Rect(0f, 0f, RescueStillPainter.Width, ScreenHeight), Color.black, dark);
            _painter.End();
        }

        // 奥から手前の順に描く。
        private void DrawScene(RescueStillPainter brush, float t, float top)
        {
            _brush = brush;
            _top = top;
            _brush.Begin();
            float bright = Step(6f, RiseEnd, t); // 柔らかな白になった割合
            Color light = HallLight(t, bright);
            Vector2 lamp = LampPoint(t);
            // シスターへ届く金の光。
            float gold = Step(12f, 12.7f, t) * (1f - Step(13f, 13.8f, t));

            DrawLayer(_back, _backMove, light);
            DrawSkyLight(t, bright); // 像の後ろに差す。像が中から光って見えないようにする
            DrawLayer(_statue, 1f, light);
            DrawLayer(_ground, _groundMove, Color.LerpUnclamped(light, NearLight, 0.6f));
            DrawHaze(bright);
            MoveWithCamera(_backMove); // 床は奥の絵にあるので、床に落ちる光と影も同じだけ動かす
            DrawFloorLight(t, bright, lamp);
            MoveWithCamera(_groundMove);
            if (_isBackground) return;
            DrawSoulLight(t, lamp);
            DrawGoldPath(t, gold);
            DrawFootLight(t);
            DrawSister(t, bright, gold);
            DrawDust(t);
            // 灯の奥から出た魂、灯、手前から出た魂の順に重ねる。
            DrawSouls(t, lamp, false);
            DrawLamp(t, lamp);
            DrawSouls(t, lamp, true);
        }

        // これから描く物が、カメラの動きに対してどれだけ動くか。始まりの構図では全部の層がぴったり合う。
        private void MoveWithCamera(float move) => _brush.Top = Round(StartTop - (StartTop - _top) * move);

        private void DrawLayer(Texture2D picture, float move, Color light)
        {
            MoveWithCamera(move);
            _brush.Image(picture, new Rect(0f, 0f, picture.width, picture.height), new Rect(0f, 0f, 2560f, 2880f), light);
        }

        // 手前の岩に残す色。堂の光に染まりすぎず、焦げ茶のまま見えるようにする。
        private static readonly Color NearLight = new Color(0.9f, 0.9f, 0.92f);

        // 絵に掛ける色。暗い堂が、魂の水色に染まり、柔らかな白へ変わる。
        private static Color HallLight(float t, float bright)
        {
            var dark = new Color(0.72f, 0.76f, 0.88f);
            var blue = new Color(0.9f, 1.18f, 1.32f);
            var white = new Color(1.55f, 1.5f, 1.38f);
            return Color.LerpUnclamped(Color.LerpUnclamped(dark, blue, Step(ReleaseAt, 6f, t)), white, bright);
        }

        private Vector2 LampPoint(float t)
        {
            float move = Step(LampMoveAt, ReleaseAt, t);
            Vector2 point = Vector2.Lerp(_lampStart, _lampCenter, move);
            point.y += 6f * Mathf.Sin(t * 3f) * (1f - move) - 80f * Mathf.Sin(move * Mathf.PI);
            return new Vector2(Round(point.x), Round(point.y));
        }

        // 画面の上の外から差す光。光の元は映さない。
        private void DrawSkyLight(float t, float bright)
        {
            MoveWithCamera(1f);
            float open = Step(RiseAt, RiseEnd, t);
            foreach (Vector2 shaft in Shafts) DrawShaft(shaft.x, shaft.y, 0.13f * open);
            Shine(1256f, 1240f, 900f, 1500f, new Color32(214, 236, 245, 255), 0.18f * bright);
            Shine(1256f, -250f, 1500f, 1000f, new Color32(255, 251, 234, 255), 0.75f * bright);
        }

        // 手前の薄い明かり。上ほど明るい。
        private void DrawHaze(float bright)
        {
            MoveWithCamera(1f);
            Shine(1280f, -250f, 1500f, 560f, new Color32(255, 251, 234, 255), 0.35f * bright);
            var edges = new Vector2(0f, 2560f);
            _brush.Band(0f, 2880f, edges, edges, new Color32(255, 250, 238, 255), new Color32(255, 246, 226, 255), 0.1f * bright);
        }

        // 上の端の左の位置と幅。
        private static readonly Vector2[] Shafts =
        {
            new Vector2(880f, 84f), new Vector2(1028f, 18f), new Vector2(1136f, 174f),
            new Vector2(1340f, 52f), new Vector2(1464f, 146f), new Vector2(1670f, 32f)
        };

        // 下へ行くほど広がって消える筋。
        private void DrawShaft(float left, float width, float alpha)
        {
            const float Tall = 2700f, Middle = 1280f, Spread = 2.1f;
            _brush.Band(0f, Tall, new Vector2(left, left + width),
                new Vector2(Middle + (left - Middle) * Spread, Middle + (left + width - Middle) * Spread),
                new Color32(255, 255, 245, 255), new Color32(140, 223, 255, 0), alpha);
        }

        // 床と祭壇に当たる光。
        private void DrawFloorLight(float t, float bright, Vector2 lamp)
        {
            Shine(1280f, 2560f, 1150f, 300f, new Color32(200, 226, 236, 255), 0.34f * bright);
            if (_isBackground) return;
            float warm = LampWarmth(t);
            _brush.Light(lamp.x, 2556f, 100f, 15f, new Color32(3, 3, 23, 255), 0.5f * LampSize(t));
            _brush.Light(lamp.x, 2548f, 260f, 44f, new Color32(255, 188, 80, 255), 0.6f * warm);
        }

        // 魂を放している間は、灯のまわりが水色になる。
        private void DrawSoulLight(float t, Vector2 lamp)
        {
            float blue = Step(ReleaseAt, 4.6f, t) * (1f - Step(7.5f, RiseEnd, t));
            Shine(lamp.x, lamp.y + 60f, 620f, 460f, new Color32(104, 226, 255, 255), 0.3f * blue);
        }

        // 灯の大きさ。裂け目に入ると0になる。
        private static float LampSize(float t) => 1f - Step(RiftAt + 0.15f, RiftAt + 0.4f, t);
        // 灯が消えた後の余光。RiftAt の0.9秒後に完全に消える。
        private static float Afterglow(float t) =>
            Step(RiftAt, RiftAt + 0.2f, t) * (1f - Step(RiftAt + 0.4f, RiftAt + 0.9f, t));
        private static float LampWarmth(float t) => 0.35f * LampSize(t) + 0.46f * Afterglow(t);

        // 灯から足元へ、床と段差が順に光る。
        private void DrawGoldPath(float t, float gold)
        {
            _brush.Light(_lampCenter.x, _lampCenter.y, 190f, 190f, new Color32(255, 211, 99, 255), gold * 0.7f);
            float end = 1f - Step(13.3f, 13.9f, t);
            for (int i = 0; i < 5; i++)
            {
                float delay = 0.12f * i;
                Vector2 point = Vector2.Lerp(new Vector2(_lampCenter.x, 2556f), _feet, 0.22f * i);
                _brush.Light(point.x, point.y, 210f, 58f, new Color32(255, 182, 72, 255),
                    0.5f * Step(12f + delay, 12.3f + delay, t) * end);
            }
        }

        // 足元の影と、ほどけるときの照り返し。
        private void DrawFootLight(float t)
        {
            float shadow = 1f - Step(13.6f, TransferEnd, t);
            _brush.Light(_feet.x, _feet.y, 106f, 16f, new Color32(7, 7, 22, 255), 0.8f * shadow);
            float bounce = Step(TransferAt, TransferEnd, t) * (1f - Step(TransferEnd, 14.6f, t));
            _brush.Light(_feet.x, _feet.y - 4f, 170f, 34f, new Color32(255, 198, 92, 255), 0.46f * bounce);
        }

        private void DrawSister(float t, float bright, float gold)
        {
            if (t >= TransferEnd) return;
            if (t >= TransferAt)
            {
                int cell = Mathf.Min((int)((t - TransferAt) / (TransferEnd - TransferAt) * TransferFrames), TransferFrames - 1);
                _brush.Image(_transfer, Cell(_transfer, cell, 4, 4), _sisterPlace, Color.white);
                return;
            }
            int pose = Mathf.Clamp((int)Round(_sisterFrames.Evaluate(t)), 0, 19);
            float blueEdge = 0.46f * Step(ReleaseAt, 5.2f, t) * (1f - Step(9f, ReturnAt, t));
            _brush.Sister(_sister, Cell(_sister, pose, 4, 5), _sisterPlace, bright, blueEdge, 0.88f * gold);
        }

        // 左上から数えて index 番目のコマ。
        private static Rect Cell(Texture2D sheet, int index, int columns, int rows)
        {
            float width = sheet.width / columns, height = sheet.height / rows;
            return new Rect(index % columns * width, index / columns * height, width, height);
        }

        // 頭から順にほどけた、金の粒。
        private void DrawDust(float t)
        {
            if (t < TransferAt) return;
            float tall = _sisterPlace.height * 0.94f;
            float middle = _feet.y - tall * 0.5f;
            for (int i = 0; i < Dusts; i++)
            {
                float angle = i * 2.399963f, r = Mathf.Sqrt((i + 0.5f) / Dusts);
                float birth = TransferAt + 0.1f + 0.8f * (0.5f + Mathf.Sin(angle) * r * 0.48f); // 高い所ほど先
                float p = Mathf.Clamp01((t - birth) / 1.1f);
                if (p <= 0f || p >= 1f) continue;
                float x = Even(_feet.x + Mathf.Cos(angle) * r * 66f * (1f + 0.5f * p) + 26f * Mathf.Sin(4f * p + i) * p);
                float y = Even(middle + Mathf.Sin(angle) * r * tall * 0.48f - 620f * p * p);
                float size = Even(11f * (1.3f - 0.6f * p));
                float alpha = 0.95f * Step(0f, 0.08f, p) * (1f - Step(0.6f, 1f, p));
                _brush.Light(x, y, size * 1.9f, size * 1.9f, new Color32(255, 173, 54, 255), alpha * 0.45f);
                _brush.Box(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), new Color32(255, 205, 86, 255), alpha);
                _brush.Box(new Rect(x - size * 0.5f, y - size * 0.5f, size * 0.6f, size * 0.6f), new Color32(255, 241, 172, 255), alpha);
            }
        }

        // 灯の光、裂け目、灯の順。
        private void DrawLamp(float t, Vector2 lamp)
        {
            float size = LampSize(t), after = Afterglow(t), warm = LampWarmth(t);
            _brush.Light(lamp.x, lamp.y, 300f, 340f, new Color32(255, 183, 66, 255), 0.5f * warm);
            _brush.Light(lamp.x, lamp.y, 106f, 126f, new Color32(255, 226, 139, 255), 0.6f * size);
            _brush.Light(lamp.x, lamp.y, 112f, 276f, new Color32(255, 211, 85, 255), 0.42f * after);

            float open = Step(RiftAt, RiftAt + 0.15f, t) * (1f - Step(RiftAt + 0.4f, RiftAt + 0.65f, t));
            if (open > 0f)
            {
                float w = Mathf.Max(2f, Even(70f * open)), h = Mathf.Max(2f, Even(184f * Mathf.Sqrt(open)));
                _brush.Image(_rift, new Rect(0f, 0f, _rift.width, _rift.height), new Rect(lamp.x - w, lamp.y - h, w * 2f, h * 2f), Color.white);
            }
            if (size <= 0f) return;
            Vector2 half = _lampSize * (0.5f * size);
            _brush.Image(_lantern, _lanternFrame, new Rect(lamp.x - half.x, lamp.y - half.y, half.x * 2f, half.y * 2f),
                new Color(1f, 1f, 1f, Step(0.015f, 0.24f, size)));
        }

        // 灯の横と手前と奥から少し散って出て、そのまま1つずつ画面の上へ抜ける。像には集まらない。
        private void DrawSouls(float t, Vector2 lamp, bool front)
        {
            if (t < ReleaseAt || t > ReturnAt) return;
            foreach (Soul soul in _souls)
            {
                float p = (t - soul.Start) / soul.Seconds;
                if (soul.IsFront != front || p < 0f || p > 1f) continue;
                float side = Mathf.Cos(soul.Angle), near = Mathf.Sin(soul.Angle); // near は手前が1、奥が-1
                float scatter = 1f - (1f - Mathf.Clamp01(p / 0.14f)) * (1f - Mathf.Clamp01(p / 0.14f)); // 出口で少し散る
                float away = Step(0.06f, 0.7f, p);
                float x = lamp.x + side * (34f + 92f * scatter) + soul.Drift * away
                    + 26f * Mathf.Sin(soul.Phase + 7f * p) * away;
                float y = lamp.y + near * (26f + 44f * scatter) - 2520f * (0.3f * p + 0.7f * p * p);
                x += AwayFromFace(x, y);
                float size = Even(soul.Size * (1f + 0.25f * near)); // 手前ほど大きい
                float alpha = Step(0f, 0.03f, p) * (front ? 1f : 0.8f);
                Shine(x, y, size * 4f, size * 6f, new Color32(84, 230, 255, 255), 0.6f * alpha);
                x = Even(x);
                y = Even(y);
                _brush.Box(new Rect(x - size * 0.5f, y + size * 0.5f, size, size * 1.6f), new Color32(101, 238, 255, 255), 0.4f * alpha);
                _brush.Box(new Rect(x - size * 0.5f, y - size * 0.5f, size, size), new Color32(190, 255, 254, 255), alpha);
            }
        }

        // 像の顔の前だけは、よけて通る。暗い頭巾の中で光ると、像に吸い込まれて見えるため。
        private static float AwayFromFace(float x, float y)
        {
            const float Middle = 1280f, HalfWidth = 170f;
            float away = x - Middle;
            if (Mathf.Abs(away) >= HalfWidth) return 0f;
            float side = away < 0f ? -1f : 1f;
            return side * (HalfWidth - Mathf.Abs(away)) * 0.85f * (1f - Step(560f, 1000f, y));
        }

        // 毎回同じ散らばり方になるように、決まった数から順に作る。
        private static Soul[] MakeSouls()
        {
            long seed = 482;
            float Next()
            {
                seed = seed * 16807 % 2147483647;
                return (float)(seed / 2147483647.0);
            }

            var souls = new Soul[SoulCount];
            for (int i = 0; i < SoulCount; i++)
            {
                souls[i] = new Soul
                {
                    Start = ReleaseAt + 3f * i / (SoulCount - 1),
                    Seconds = 3.1f + 0.8f * Next(),
                    Angle = i * 2.399963f, // 続けて同じ側から出ないように回す
                    Drift = (Next() + Next() - 1f) * 620f, // 中央に多く、両脇にも届く
                    Phase = 6f * Next(),
                    Size = 8f + 2f * Mathf.Floor(Next() * 4f)
                };
            }
            return souls;
        }

        private void Shine(float x, float y, float width, float height, Color color, float alpha) =>
            _brush.Light(x, y, width, height, color, alpha, true);

        // from から to までの間に、0から1へなめらかに増える値。
        private static float Step(float from, float to, float t)
        {
            float rate = Mathf.Clamp01((t - from) / (to - from));
            return rate * rate * (3f - 2f * rate);
        }

        private static float Round(float value) => Mathf.Floor(value + 0.5f);
        private static float Even(float value) => Round(value * 0.5f) * 2f;

        private void ReleaseHighPainter()
        {
            _highPainter?.Dispose();
            _highPainter = null;
        }

        private void OnDestroy()
        {
            _painter?.Dispose();
            ReleaseHighPainter();
            if (_show != null) Destroy(_show);
        }
    }
}
