using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yamamoto.Dialogue;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 演出の画面表示。暗転、右上のTab案内、ボスの名前、撃破後の帰還の声。
    /// ポーズで時間が止まっている間は、一緒に止まる。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossDramaView : MonoBehaviour
    {
        [SerializeField, Tooltip("画面全体の黒")] private Image _black;
        [SerializeField, Tooltip("右上のTabの案内")] private GameObject _guide;
        [Header("ボスの名前")]
        [SerializeField, Tooltip("黒いグラデーション、線、名前、ルビをまとめたもの")] private CanvasGroup _title;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _ruby;
        [SerializeField, Tooltip("白光明朝。再生中に文字の絵を作るので、書体の絵のファイルは増えない")] private Font _titleFont;
        [SerializeField, Tooltip("名前のうち、ルビを振る部分")] private string _rubyBase = "泣骸";
        [SerializeField, Tooltip("ルビと名前の間（1920×1080での長さ）")] private float _rubyGap = 2f;
        [Header("帰還の声")]
        [SerializeField, Tooltip("本編の帰還演出と同じ灯")] private Image _lantern;
        [SerializeField] private Sprite[] _frames;
        [SerializeField, Min(1f)] private float _frameRate = 14f;
        [SerializeField] private TMP_Text _voice;
        [SerializeField] private string[] _lines = { "ほう……。", "随分と多くの魂を集めたものだ。", "よろしい。帰還して休むがよい。" };
        [SerializeField, Tooltip("文字を見せる秒数。_linesと同じ数だけ並べる")] private float[] _lineSeconds = { 0.9f, 1.4f, 1.6f };
        [SerializeField, Tooltip("撤退したときの声")] private string[] _retreatLines = { "……そこまでだ。", "ここで失うのは惜しい。", "契約は既に果たされた。帰還するぞ。" };
        [SerializeField, Tooltip("撤退の文字を見せる秒数。_retreatLinesと同じ数だけ並べる")] private float[] _retreatSeconds = { 1.1f, 1.2f, 1.7f };
        [SerializeField, Min(0f)] private float _textFadeSeconds = 0.18f;
        [SerializeField, Min(0f)] private float _lanternSeconds = 0.4f;

        /// <summary>名前が今どれだけ見えているか。</summary>
        public float TitleAlpha => _title.alpha;
        /// <summary>暗転の濃さ。</summary>
        public float Black => _black.color.a;
        /// <summary>今出ている帰還の台詞。出ていなければ空。</summary>
        public string VoiceText => _voice.alpha > 0f ? _voice.text : "";
        public bool IsGuideShown => _guide.activeSelf;

        private TMP_FontAsset _font;
        private RescueStill _rescue;

        private void Awake()
        {
            if (_titleFont != null)
            {
                _font = TMP_FontAsset.CreateFontAsset(_titleFont);
                _name.font = _ruby.font = _font;
            }
            PlaceRuby();
            Clear();
        }

        // ルビを、振る文字の真上に置く。
        private void PlaceRuby()
        {
            _name.ForceMeshUpdate(true);
            int first = _name.text.IndexOf(_rubyBase, System.StringComparison.Ordinal);
            if (first < 0) return;
            var letters = _name.textInfo.characterInfo;
            int last = first + _rubyBase.Length - 1;
            float middle = (letters[first].bottomLeft.x + letters[last].topRight.x) * 0.5f;
            float top = Mathf.Max(letters[first].topRight.y, letters[last].topRight.y);
            _ruby.rectTransform.position = _name.rectTransform.TransformPoint(new Vector3(middle, top + _rubyGap, 0f));
        }

        /// <summary>全部消す。</summary>
        public void Clear()
        {
            SetBlack(0f);
            ShowGuide(false);
            SetTitle(0f);
            SetAlpha(_lantern, 0f);
            _voice.alpha = 0f;
        }

        public void SetBlack(float alpha) => SetAlpha(_black, alpha);
        public void ShowGuide(bool visible) => _guide.SetActive(visible);

        public void SetTitle(float alpha)
        {
            _title.alpha = alpha;
            _title.gameObject.SetActive(alpha > 0f);
        }

        /// <summary>今の濃さから、seconds 秒かけて暗転を alpha にする。</summary>
        public IEnumerator FadeBlack(float alpha, float seconds)
        {
            float from = Black;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetBlack(Mathf.Lerp(from, alpha, t / seconds));
                yield return null;
            }
            SetBlack(alpha);
        }

        /// <summary>救済の絵を、暗転と文字の奥に用意する。素材がないときは null。</summary>
        internal RescueStill ShowRescue()
        {
            HideRescue();
            _rescue = RescueStill.Create(transform);
            return _rescue;
        }

        internal void HideRescue()
        {
            if (_rescue != null) Destroy(_rescue.gameObject);
            _rescue = null;
        }

        /// <summary>真っ暗な中に灯と神の声を順に出す。新しくTabを押すと、残りを飛ばす。</summary>
        /// <param name="retreat">撤退の声を出すならtrue、撃破の声ならfalse。</param>
        public IEnumerator ShowReturn(bool retreat)
        {
            string[] lines = retreat ? _retreatLines : _lines;
            float[] seconds = retreat ? _retreatSeconds : _lineSeconds;
            // 前の演出を飛ばしたTabで、続けて飛ばさないように1フレーム待つ。
            yield return null;
            for (float t = 0f; t < _lanternSeconds; t += Time.deltaTime)
            {
                SetAlpha(_lantern, t / _lanternSeconds);
                if (Skipped) yield break;
                yield return null;
            }
            for (int i = 0; i < lines.Length; i++)
            {
                _voice.text = lines[i];
                float all = seconds[i] + _textFadeSeconds * 2f;
                for (float t = 0f; t < all; t += Time.deltaTime)
                {
                    float alpha = Mathf.Clamp01(Mathf.Min(t, all - t) / Mathf.Max(0.001f, _textFadeSeconds));
                    _voice.alpha = alpha;
                    // 最後の台詞と一緒に、灯も消える。
                    SetAlpha(_lantern, i == lines.Length - 1 && t > all * 0.5f ? alpha : 1f);
                    if (Skipped) yield break;
                    yield return null;
                }
            }
        }

        private static bool Skipped => Time.timeScale > 0f && DialogueInput.SkipPressed();

        /// <summary>帰還の灯と文字だけを消す。暗転は残す。</summary>
        public void HideReturn()
        {
            SetAlpha(_lantern, 0f);
            _voice.alpha = 0f;
        }

        private void Update() => _lantern.sprite = _frames[(int)(Time.time * _frameRate) % _frames.Length];

        private static void SetAlpha(Graphic picture, float alpha)
        {
            Color color = picture.color;
            color.a = alpha;
            picture.color = color;
        }

        private void OnDestroy()
        {
            if (_font != null) Destroy(_font);
        }
    }
}
