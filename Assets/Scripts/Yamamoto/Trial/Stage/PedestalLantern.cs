using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 台座に置かれた、まだ授かっていないカンテラの絵と光。
    /// 本物のカンテラは授与までカメラの目印として使われるので、見た目だけを別に置く。
    /// </summary>
    public sealed class PedestalLantern : MonoBehaviour
    {
        [SerializeField, Tooltip("授与したら隠す絵。同じ場所に本物のカンテラが現れる")] private Renderer _picture;
        [SerializeField] private SpriteRenderer _glow;
        [SerializeField] private Color _color = new Color(1f, 0.78f, 0.35f);
        [SerializeField, Range(0f, 1f), Tooltip("会話の前の弱い光")] private float _idle = 0.3f;
        [SerializeField, Range(0f, 1f), Tooltip("神が話している間の強い光")] private float _speaking = 0.8f;
        [SerializeField, Range(0f, 1f), Tooltip("台座に着いたときと授与の瞬間の光")] private float _flash = 1f;
        [SerializeField, Min(0.1f), Tooltip("光の直径（ユニット）")] private float _size = 5f;

        private float _now, _target;
        private Texture2D _texture;
        private Sprite _sprite;

        /// <summary>中心から外へ薄くなる丸い光の絵。奉納の魂にも使う。</summary>
        public Sprite RoundLight => _sprite;

        private void Awake()
        {
            CreateGlow();
            Rest();
            _now = _target;
        }

        /// <summary>始めの状態に戻す。</summary>
        public void Rest()
        {
            _picture.enabled = true;
            _target = _idle;
        }

        public void SetSpeaking(bool speaking) => _target = speaking ? _speaking : _idle;

        /// <summary>一瞬だけ最大まで光らせる。その後は今の明るさへ戻る。</summary>
        public void Flash() => _now = _flash;

        /// <summary>シスターに授けた。</summary>
        public void Give()
        {
            _picture.enabled = false;
            _target = _speaking;
            Flash();
        }

        private void Update()
        {
            // 会話でゲームが止まっている間も光らせるため、実際の時間で動かす。
            _now = Mathf.Lerp(_now, _target, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            float wave = 1f + Mathf.Sin(Time.unscaledTime * 3f) * 0.06f;
            _color.a = Mathf.Clamp01(_now * wave);
            _glow.color = _color;
            _glow.transform.localScale = Vector3.one * (_size * (0.7f + 0.3f * _now) * wave);
        }

        // 中心から外へ薄くなる丸い光。画像ファイルを増やさず、ここで1回だけ作る。
        private void CreateGlow()
        {
            const int size = 64;
            _texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * (size * 0.5f)) / (size * 0.5f);
                float alpha = Mathf.Clamp01(1f - distance);
                _texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
            }
            _texture.Apply();
            _sprite = Sprite.Create(_texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
            _glow.sprite = _sprite;
        }

        private void OnDestroy()
        {
            Destroy(_sprite);
            Destroy(_texture);
        }
    }
}
