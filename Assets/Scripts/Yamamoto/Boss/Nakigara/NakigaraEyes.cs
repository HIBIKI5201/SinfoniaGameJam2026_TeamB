using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸の眼窩にたまる瘴気と、頬を伝う涙。どちらも絵だけで、当たり判定はない。
    /// 原画の涙（Head の子の Tears）は隠し、写しの画素を使ってここで描き直す。原画のファイルは変えない。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NakigaraEyes : MonoBehaviour
    {
        private const int Width = 109, Height = 112; // 頭の絵と同じ幅。涙が顎へ垂れる分だけ縦に長い
        private const float FrameSeconds = 1f / 14f;
        private const int LastRow = 43;

        [SerializeField, Tooltip("頭の絵")] private SpriteRenderer _head;
        [SerializeField, Tooltip("隠す、原画の涙")] private SpriteRenderer _originalTears;
        [SerializeField, Tooltip("眼窩の形。左は赤、右は緑。読み取りを許可した絵")] private Texture2D _mask;
        [SerializeField, Tooltip("涙の写し。読み取りを許可した絵")] private Texture2D _tears;
        [SerializeField, Tooltip("頭の絵の左上から、涙の絵の左上まで（ドット）")] private Vector2Int _tearsAt = new Vector2Int(15, 58);
        [Header("形態ごと")]
        [SerializeField, Tooltip("第1・第2・第3形態で、眼窩にたまる高さ")] private float[] _levels = { 0.25f, 0.25f, 0.25f };
        [SerializeField, Tooltip("涙が次に流れるまでの秒数の最小と最大。第1、第2の順。第3は絶えず流れる")]
        private Vector2[] _waits = { new Vector2(3f, 5.5f), new Vector2(0.5f, 1.3f) };
        [SerializeField, Min(1f), Tooltip("涙が伝う速さ（ドット毎秒）")] private float _speed = 52f;
        [SerializeField, Min(0.02f), Tooltip("第3形態で、顎下の涙が瘴気の粒になる間隔（秒）")] private float _dropSeconds = 0.09f;
        [Header("瘴気の色")]
        [SerializeField] private Color32 _deep = new Color32(48, 18, 78, 255);
        [SerializeField] private Color32 _body = new Color32(88, 36, 142, 255);
        [SerializeField] private Color32 _surface = new Color32(196, 128, 255, 255);

        /// <summary>今、眼窩にたまっている高さ。0で空、1でいっぱい。</summary>
        public float Level { get; private set; }
        /// <summary>左右どちらかの涙が見えているか。</summary>
        public bool IsCrying => _left.Shows || _right.Shows;
        /// <summary>片側の最後の涙が、流れ終わったか。</summary>
        public bool IsLastTearOver { get; private set; }

        // 片目の涙。Head は先端、Tail は切れた後ろの端（涙の絵の上からのドット）。
        private sealed class Tear
        {
            public float Head, Tail, Wait;
            public bool Shows => Head > Tail;
        }

        private readonly Tear _left = new Tear(), _right = new Tear();
        private SpriteRenderer _picture;
        private Texture2D _canvas;
        private Sprite _sprite;
        private Color32[] _pixels, _maskPixels, _tearPixels;
        private int _form;       // 0なら涙を流さない
        /// <summary>慟哭の間、どの形態でも涙を絶えず流すか。</summary>
        public bool Weeps { get; set; }
        private int Flow => Weeps && _form > 0 ? 3 : _form; // 涙の流れ方
        private float _goal, _levelSpeed, _clock, _slow = 1f;
        private bool _last;
        private float _nextDrop;
        private NakigaraEffects _effects;
        private float _leftX, _rightX; // 目の左右のまん中
        private int _leftTop, _leftBottom, _rightTop, _rightBottom;

        private void Awake()
        {
            _originalTears.enabled = false;
            _effects = GetComponent<NakigaraEffects>();
            _maskPixels = _mask.GetPixels32();
            _tearPixels = _tears.GetPixels32();
            _leftX = FindRange(true, out _leftTop, out _leftBottom);
            _rightX = FindRange(false, out _rightTop, out _rightBottom);
            _pixels = new Color32[Width * Height];
            _canvas = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Sprite head = _head.sprite;
            float fromTop = head.rect.height - head.pivot.y; // 頭の回転の中心が、上から何ドット目か
            _sprite = Sprite.Create(_canvas, new Rect(0, 0, Width, Height),
                new Vector2(head.pivot.x / Width, (Height - fromTop) / Height), head.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            _picture = new GameObject("瘴気と涙").AddComponent<SpriteRenderer>();
            _picture.transform.SetParent(_head.transform, false);
            _picture.sharedMaterial = _head.sharedMaterial;
            _picture.sprite = _sprite;
            _picture.sortingOrder = _originalTears.sortingOrder;
        }

        private bool IsEye(int x, int y, bool left)
        {
            if (y >= _mask.height) return false;
            Color32 color = _maskPixels[(_mask.height - 1 - y) * _mask.width + x];
            return color.a > 0 && (left ? color.r > 0 : color.g > 0);
        }

        // 目の上端と下端を調べ、左右のまん中を返す。
        private float FindRange(bool left, out int top, out int bottom)
        {
            int first = Width, last = 0;
            top = Height;
            bottom = 0;
            for (int y = 0; y < _mask.height; y++)
                for (int x = 0; x < Width; x++)
                {
                    if (!IsEye(x, y, left)) continue;
                    top = Mathf.Min(top, y);
                    bottom = Mathf.Max(bottom, y);
                    first = Mathf.Min(first, x);
                    last = Mathf.Max(last, x);
                }
            return (first + last) * 0.5f;
        }

        /// <summary>その形態の見た目にする。</summary>
        public void ShowForm(int form)
        {
            _form = form;
            _last = false;
            _slow = 1f;
            Fill(_levels[Mathf.Clamp(form, 1, _levels.Length) - 1], 0.4f);
        }

        /// <summary>空の眼窩にし、涙も消す。</summary>
        public void Empty()
        {
            _form = 0;
            Level = _goal = 0f;
            _last = false;
            _left.Head = _left.Tail = _right.Head = _right.Tail = 0f;
        }

        /// <summary>seconds 秒かけて、たまる高さを level にする。涙はそのまま。</summary>
        public void Fill(float level, float seconds)
        {
            _goal = level;
            _levelSpeed = Mathf.Abs(level - Level) / Mathf.Max(0.01f, seconds);
        }

        /// <summary>第1形態の高さ。ここまでたまると、縁を越えて涙になる。</summary>
        public float FirstLevel => _levels[0];

        /// <summary>目のまん中の、ワールドでの場所。</summary>
        public Vector2 EyeCenter(bool left)
        {
            float middle = left ? (_leftTop + _leftBottom) * 0.5f : (_rightTop + _rightBottom) * 0.5f;
            return PointOf(left ? _leftX : _rightX, middle);
        }

        // 頭の絵の左上から数えたドットの、ワールドでの場所。
        private Vector2 PointOf(float x, float y) =>
            _picture.transform.TransformPoint(new Vector2(x + 0.5f - _sprite.pivot.x, Height - 0.5f - y - _sprite.pivot.y) / _sprite.pixelsPerUnit);

        /// <summary>縁を越えた最初の涙を、両目から流す。</summary>
        public void Overflow()
        {
            _left.Head = _right.Head = 0.1f;
            _left.Tail = _right.Tail = 0f;
            _left.Wait = _right.Wait = 1.2f;
            _form = 1;
        }

        /// <summary>もう片方を止め、右目だけから最後の1滴をゆっくり流す。</summary>
        public void ShedLastTear(float seconds)
        {
            _form = 0;
            _last = true;
            IsLastTearOver = false;
            _left.Head = _left.Tail = _right.Tail = 0f;
            _right.Head = 0.1f;
            _slow = LastRow / Mathf.Max(0.1f, seconds) / _speed;
            Fill(0f, seconds);
        }

        /// <summary>薄くする。1で元の濃さ。</summary>
        public void Fade(float alpha) => _picture.color = new Color(1f, 1f, 1f, alpha);

        public void Show(bool visible) => _picture.enabled = visible;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Level = Mathf.MoveTowards(Level, _goal, _levelSpeed * dt);
            Step(_left, dt);
            Step(_right, dt);
            Drip(dt);
            _clock += dt;
            if (_clock < FrameSeconds || !_picture.enabled) return;
            _clock %= FrameSeconds;
            Draw();
        }

        // 絶えず流れる涙は、顎の下で瘴気の粒になって散る。
        private void Drip(float dt)
        {
            if (Flow < 3 || !_picture.enabled) return;
            _nextDrop -= dt;
            if (_nextDrop > 0f) return;
            _nextDrop = _dropSeconds;
            bool left = Random.value < 0.5f;
            if ((left ? _left : _right).Head < LastRow) return;
            float x = _tearsAt.x + (left ? 7f : (64f + _tears.width) * 0.5f);
            _effects.Puff(PointOf(x + Random.Range(-4f, 4f), _tearsAt.y + LastRow + 3f), 1);
        }

        private void Step(Tear tear, float dt)
        {
            if (_last)
            {
                if (tear != _right || IsLastTearOver) return;
                // 先端の後ろを短く残し、1滴だけに見せる。
                tear.Head += _speed * _slow * dt;
                tear.Tail = Mathf.Max(0f, tear.Head - 12f);
                if (tear.Head < LastRow) return;
                tear.Head = tear.Tail = 0f;
                IsLastTearOver = true;
                return;
            }
            if (tear.Shows)
            {
                tear.Head = Mathf.Min(LastRow + 1f, tear.Head + _speed * dt);
                if (Flow >= 3) return; // 絶えず流れるので、後ろを切らない
                tear.Wait -= dt;
                if (tear.Wait > 0f || tear.Head < LastRow) return;
                tear.Tail += _speed * dt;
                if (!tear.Shows && _form > 0) tear.Wait = NextWait();
                return;
            }
            if (_form == 0) return;
            tear.Wait -= dt;
            if (tear.Wait > 0f && Flow < 3) return;
            tear.Head = 0.1f;
            tear.Tail = 0f;
            tear.Wait = 0.9f; // 流れ始めてから切れるまで
        }

        private float NextWait()
        {
            Vector2 wait = _waits[Mathf.Clamp(_form, 1, _waits.Length) - 1];
            return Random.Range(wait.x, wait.y);
        }

        private void Draw()
        {
            System.Array.Clear(_pixels, 0, _pixels.Length);
            DrawPool(true, _leftTop, _leftBottom);
            DrawPool(false, _rightTop, _rightBottom);
            DrawTear(_left, 0, 14);
            DrawTear(_right, 64, _tears.width);
            _canvas.SetPixels32(_pixels);
            _canvas.Apply();
        }

        private void Set(int x, int y, Color32 color)
        {
            if (x >= 0 && x < Width && y >= 0 && y < Height) _pixels[(Height - 1 - y) * Width + x] = color;
        }

        private void DrawPool(bool left, int top, int bottom)
        {
            if (Level <= 0.005f) return;
            float time = Time.time;
            for (int x = 0; x < Width; x++)
            {
                float wave = Mathf.Sin(x * 0.45f + time * 3.1f) + 0.7f * Mathf.Sin(x * 0.21f - time * 2.3f);
                int line = Mathf.RoundToInt(bottom + 1 - Level * (bottom - top + 1) + wave * 0.9f);
                for (int y = Mathf.Max(top, line); y <= bottom; y++)
                {
                    if (!IsEye(x, y, left)) continue;
                    int depth = y - line;
                    // ゆっくり流れる濃淡。
                    bool light = Mathf.PerlinNoise(x * 0.16f + time * 0.7f, y * 0.22f - time * 0.5f) > 0.52f;
                    Set(x, y, depth == 0 ? _surface : depth == 1 || light ? _body : _deep);
                }
            }
        }

        private void DrawTear(Tear tear, int from, int to)
        {
            if (!tear.Shows) return;
            for (int y = Mathf.Max(4, (int)tear.Tail); y <= Mathf.Min(LastRow, (int)tear.Head); y++)
                for (int x = from; x < to; x++)
                {
                    Color32 color = _tearPixels[(_tears.height - 1 - y) * _tears.width + x];
                    if (color.a == 0) continue;
                    // 光る粒が下へ流れて見えるように、ときどき明るくする。
                    if (Mathf.Repeat(y - Time.time * 30f, 15f) < 2f) color = Color32.Lerp(color, new Color32(245, 225, 255, 255), 0.6f);
                    Set(_tearsAt.x + x, _tearsAt.y + y, color);
                }
        }

        private void OnDestroy()
        {
            Destroy(_sprite);
            Destroy(_canvas);
        }
    }
}
