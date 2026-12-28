using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Dialogue
{
    /// <summary>
    /// 吹き出し1つの表示。文字の量に合わせて大きさを決め、しっぽの先を話者の頭上に合わせる。
    /// 画面の外へはみ出すときは左右を反転し、それでも足りなければ内側へ寄せる。
    /// 頭上に入らないときは、話者を隠さないように横へ出す。
    /// </summary>
    [DefaultExecutionOrder(800)] // カメラが動いた後に位置を合わせる
    public sealed class DialogueBubble : MonoBehaviour
    {
        [Serializable]
        public sealed class Anchor
        {
            public DialogueSpeaker speaker;
            public Transform target;
            [Tooltip("targetから、しっぽの先まで（ワールドの長さ、targetの向き基準）")] public Vector2 offset = new Vector2(0f, 0.75f);
            [Tooltip("オン：吹き出しを左へ広げる。右にいる相手を隠したくないときに使う")] public bool extendsLeft;
        }

        [SerializeField, Tooltip("空ならMainCameraを使う")] private Camera _camera;
        [SerializeField] private Anchor[] _anchors = Array.Empty<Anchor>();
        [SerializeField] private RectTransform _panel;
        [SerializeField] private Image _image;
        [SerializeField] private TMP_Text _text;
        [SerializeField, Tooltip("全文が出て、次へ送れるときの印")] private Graphic _nextMark;
        [Header("画面の端から空ける距離（1920×1080での長さ）")]
        [SerializeField, Min(0f)] private float _sideMargin = 48f;
        [SerializeField, Min(0f), Tooltip("右上のスキップボタンより下になる値にする")] private float _topMargin = 96f;
        [SerializeField, Min(0f)] private float _bottomMargin = 64f;
        [SerializeField, Min(0f), Tooltip("頭上に入らず横へ出すときに、話者の中心から空ける距離")] private float _besideGap = 90f;
        [SerializeField, Min(0f)] private float _motionSeconds = 0.35f;
        [SerializeField, Min(0f)] private float _motionSize = 14f;

        private RectTransform _root;
        private Canvas _canvas;
        private DialogueLine _line;
        private Vector2 _tail;
        private float _motionTime;

        private void Awake() => Setup();

        private void Setup()
        {
            if (_root != null) return;
            _canvas = GetComponentInParent<Canvas>().rootCanvas;
            _root = (RectTransform)_canvas.transform;
        }

        /// <summary>台詞を入れ替えて大きさを決める。文字はまだ出さない。</summary>
        /// <returns>文字数。</returns>
        internal int Open(DialogueLine line)
        {
            Setup();
            _line = line;
            _motionTime = 0f;
            var speaker = line.speaker;
            _panel.gameObject.SetActive(true);
            _text.text = line.text;
            _text.color = speaker.textColor;
            Vector2 text = _text.GetPreferredValues(line.text, speaker.maxTextWidth, 0f);
            text.x = Mathf.Min(text.x + 2f, speaker.maxTextWidth);
            Fit(speaker, text);
            _text.maxVisibleCharacters = 0;
            _text.ForceMeshUpdate();
            Follow();
            return _text.textInfo.characterCount;
        }

        /// <summary>先頭からcount文字を見せる。</summary>
        /// <returns>最後に出した文字。</returns>
        internal char Show(int count)
        {
            _text.maxVisibleCharacters = count;
            return count > 0 && count <= _text.textInfo.characterCount ? _text.textInfo.characterInfo[count - 1].character : ' ';
        }

        internal void SetVisible(bool visible, bool canAdvance)
        {
            if (_panel == null) return; // Sceneを閉じる途中
            _panel.gameObject.SetActive(visible);
            _nextMark.enabled = canAdvance;
        }

        private void Fit(DialogueSpeaker speaker, Vector2 text)
        {
            Vector2 art = speaker.bubble.rect.size;
            float scale;
            Vector2 size;
            if (speaker.keepAspect)
            {
                Vector2 inner = art - new Vector2(speaker.padding.x + speaker.padding.z, speaker.padding.y + speaker.padding.w);
                scale = Mathf.Max(text.x / inner.x, text.y / inner.y, 0.5f);
                size = art * scale;
                _image.type = Image.Type.Simple;
            }
            else
            {
                scale = 1f / speaker.borderScale;
                Vector4 border = speaker.bubble.border * scale;
                size = text + new Vector2(speaker.padding.x + speaker.padding.z, speaker.padding.y + speaker.padding.w) * scale;
                size = Vector2.Max(size, new Vector2(border.x + border.z + 40f, border.y + border.w + 20f));
                _image.type = Image.Type.Sliced;
                _image.pixelsPerUnitMultiplier = speaker.borderScale;
            }
            _image.sprite = speaker.bubble;
            _text.alignment = speaker.keepAspect ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft;
            // 送りの印は、四角い吹き出しでは右下、雲形では中央の下に出す。
            float side = speaker.keepAspect ? 0.5f : 1f;
            _nextMark.rectTransform.anchorMin = _nextMark.rectTransform.anchorMax = new Vector2(side, 0f);
            _panel.sizeDelta = size;
            _tail = speaker.tail * scale;
            Vector4 pad = speaker.padding * scale;
            _text.rectTransform.offsetMin = new Vector2(pad.x, pad.y);
            _text.rectTransform.offsetMax = new Vector2(-pad.z, -pad.w);
        }

        private void LateUpdate()
        {
            if (_line == null || !_panel.gameObject.activeSelf) return;
            _motionTime += Time.unscaledDeltaTime;
            Follow();
            if (_nextMark.enabled)
            {
                Color color = _nextMark.color;
                color.a = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
                _nextMark.color = color;
            }
        }

        private void Follow()
        {
            var anchor = Array.Find(_anchors, a => a.speaker == _line.speaker);
            var view = _camera != null ? _camera : Camera.main;
            if (anchor == null || anchor.target == null || view == null) return;

            Vector2 screen = view.WorldToScreenPoint(anchor.target.TransformPoint(anchor.offset));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out Vector2 point);
            Rect area = _root.rect;
            area.xMin += _sideMargin;
            area.xMax -= _sideMargin;
            area.yMin += _bottomMargin;
            area.yMax -= _topMargin;
            Vector2 size = _panel.sizeDelta;

            // しっぽは絵の左寄り。向きを変えるときは絵だけを左右反転する。文字は反転しない。
            bool fitsRight = point.x - _tail.x + size.x <= area.xMax;
            bool fitsLeft = point.x - (size.x - _tail.x) >= area.xMin;
            bool flip = anchor.extendsLeft ? fitsLeft || !fitsRight : fitsLeft && !fitsRight;
            _image.rectTransform.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
            Vector2 corner = point - new Vector2(flip ? size.x - _tail.x : _tail.x, _tail.y);
            if (corner.y + size.y > area.yMax)
            {
                // 頭上に入らない。空いている側の横へ出す。
                bool left = point.x - _besideGap - size.x >= area.xMin && (anchor.extendsLeft || point.x + _besideGap + size.x > area.xMax);
                corner.x = left ? point.x - _besideGap - size.x : point.x + _besideGap;
            }
            corner.x = Mathf.Clamp(corner.x, area.xMin, Mathf.Max(area.xMin, area.xMax - size.x));
            corner.y = Mathf.Clamp(corner.y, area.yMin, Mathf.Max(area.yMin, area.yMax - size.y));
            _panel.anchoredPosition = corner + Motion();
        }

        private Vector2 Motion()
        {
            if (_motionTime >= _motionSeconds || _line.motion == DialogueMotion.None) return Vector2.zero;
            float t = _motionTime / _motionSeconds;
            return _line.motion == DialogueMotion.Hop
                ? new Vector2(0f, Mathf.Sin(t * Mathf.PI) * _motionSize)
                : new Vector2(Mathf.Sin(t * Mathf.PI * 8f) * _motionSize * 0.5f * (1f - t), 0f);
        }

        /// <summary>話者がどこにいるかを、実行中に変える。</summary>
        public void SetTarget(DialogueSpeaker speaker, Transform target)
        {
            var anchor = Array.Find(_anchors, a => a.speaker == speaker);
            if (anchor != null) anchor.target = target;
        }
    }
}
