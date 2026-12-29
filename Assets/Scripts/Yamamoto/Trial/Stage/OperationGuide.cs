using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 地形の近くに出す操作案内。ゲームは止めない。
    /// 達成するとキーが金色になり、少し残ってから消える。
    /// </summary>
    [DefaultExecutionOrder(800)] // カメラが動いた後に位置を合わせる
    public sealed class OperationGuide : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private RectTransform _panel;
        [SerializeField, Tooltip("重なったときに案内を薄くする相手（シスターの絵）")] private Renderer _avoid;
        [SerializeField] private CanvasGroup _group;
        [SerializeField, Range(0f, 1f)] private float _overlapAlpha = 0.2f;
        [SerializeField] private Image[] _keys;
        [SerializeField] private TMP_Text[] _keyLabels;
        [SerializeField, Tooltip("2つのキーの間に出す文字")] private TMP_Text _between;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private Color _keyColor = new Color(0.2f, 0.23f, 0.36f);
        [SerializeField] private Color _doneColor = new Color(1f, 0.8f, 0.3f);
        [SerializeField] private Color _keyTextColor = new Color(1f, 0.97f, 0.88f);
        [SerializeField] private Color _doneTextColor = new Color(0.16f, 0.1f, 0.04f);
        [SerializeField, Min(0f), Tooltip("達成してから消えるまで（実際の秒数）")] private float _doneSeconds = 0.6f;

        /// <summary>表示中で、まだ達成していないか。</summary>
        public bool Waiting => _anchor != null && !_done;

        /// <summary>達成後の余韻も含めて、案内が残っているか。</summary>
        public bool Showing => _anchor != null;

        /// <summary>ポーズ画面や会話の間だけ隠す。</summary>
        public bool Hidden { get; set; }

        private Transform _anchor;
        private bool _done;
        private float _remaining;

        private void Awake() => Clear();

        /// <param name="anchor">案内を出す場所（ワールド）。この点が案内の中心になる。</param>
        public void Show(Transform anchor, string firstKey, string between, string secondKey, string text)
        {
            Open(anchor, text, true);
            _keyLabels[0].text = firstKey;
            _between.text = between;
            _keyLabels[1].text = secondKey;
            Paint(_keyColor, _keyTextColor);
        }

        /// <summary>キーを出さず、文章だけを出す。</summary>
        public void ShowText(Transform anchor, string text) => Open(anchor, text, false);

        private void Open(Transform anchor, string text, bool withKeys)
        {
            _anchor = anchor;
            _done = false;
            _label.text = text;
            _between.gameObject.SetActive(withKeys);
            foreach (var key in _keys) key.gameObject.SetActive(withKeys);
        }

        /// <summary>課題を達成した。</summary>
        /// <returns>この呼び出しで達成になったらtrue。成功音はこのときだけ鳴らす。</returns>
        public bool Complete()
        {
            if (!Waiting) return false;
            _done = true;
            _remaining = _doneSeconds;
            Paint(_doneColor, _doneTextColor);
            return true;
        }

        public void Clear()
        {
            _anchor = null;
            _done = false;
            _panel.gameObject.SetActive(false);
        }

        private void Paint(Color key, Color text)
        {
            foreach (var image in _keys) image.color = key;
            foreach (var label in _keyLabels) label.color = text;
        }

        private void LateUpdate()
        {
            if (_anchor == null) return;
            if (_done && !Hidden)
            {
                _remaining -= Time.unscaledDeltaTime;
                if (_remaining <= 0f)
                {
                    Clear();
                    return;
                }
            }
            _panel.gameObject.SetActive(!Hidden);
            if (Hidden) return;
            Vector2 screen = _camera.WorldToScreenPoint(_anchor.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_panel.parent, screen, null, out Vector2 point);
            _panel.anchoredPosition = point;
            _group.alpha = CoversPlayer(screen) ? _overlapAlpha : 1f;
        }

        // 案内がシスターの絵に重なっているか。画面のピクセルで比べる。
        private bool CoversPlayer(Vector2 center)
        {
            Vector2 size = Vector2.Scale(_panel.rect.size, _panel.lossyScale);
            Vector2 min = _camera.WorldToScreenPoint(_avoid.bounds.min);
            Vector2 max = _camera.WorldToScreenPoint(_avoid.bounds.max);
            return new Rect(center - size * 0.5f, size).Overlaps(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
        }
    }
}
