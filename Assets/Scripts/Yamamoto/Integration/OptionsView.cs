using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Yamamoto.AudioTools;

namespace Yamamoto.Integration
{
    /// <summary>
    /// オプション画面の見た目。Resources/OptionsPanel.prefab に付いている。
    /// 設定の保存と反映はGameOptionsが行い、ここでは表示、スクロール、SEの試聴だけを扱う。
    /// </summary>
    public sealed class OptionsView : MonoBehaviour
    {
        /// <summary>一覧の1項目。</summary>
        [Serializable]
        private sealed class Row
        {
            public Selectable Control;
            [Tooltip("見出しと補足説明まで含む範囲。キーで選んだとき、ここ全体が見えるようにする")]
            public RectTransform Area;
            [Tooltip("選択中だけ明るくする背景")] public Image Back;
        }

        /// <summary>ON・OFFのボタン。金の縁は変えず、中の色と文字を替える。</summary>
        [Serializable]
        private sealed class SwitchButton
        {
            public Button Button;
            public Image Face;
            public TMP_Text Label;

            public void Show(bool on)
            {
                Face.color = on ? Gold : Gray;
                Label.color = on ? Navy : Ivory;
                Label.text = on ? "ON" : "OFF";
            }
        }

        private static readonly Color Gold = new Color32(230, 195, 126, 255);
        private static readonly Color Gray = new Color32(92, 96, 106, 255);
        private static readonly Color Navy = new Color32(12, 19, 35, 255);
        private static readonly Color Ivory = new Color32(255, 247, 220, 255);
        private static readonly Color Selected = new Color32(52, 74, 112, 255);
        private static readonly Color Unselected = new Color32(25, 39, 63, 255);

        [SerializeField] private ScrollRect _scroll;
        [SerializeField, Tooltip("上から並んでいる順")] private Row[] _rows;
        [SerializeField] private Slider _bgm, _se;
        [SerializeField] private TMP_Text _bgmLevel, _seLevel, _invertNote;
        [SerializeField] private SwitchButton _invert, _reserve, _routeKeys;
        [SerializeField] private Button _back;

        [Header("SE音量の試聴")]
        [SerializeField] private GroupAudioPlayer _audio;
        [SerializeField, Tooltip("ボタンの決定音")] private AudioGroup _sample;
        [SerializeField, Min(0.06f), Tooltip("続けて動かしたときに鳴らす間隔（秒）")]
        private float _sampleInterval = 0.2f;

        private bool _sampleRequested;
        private float _nextSample;

        public Slider Bgm => _bgm;
        public Slider Se => _se;
        public Button InvertButton => _invert.Button;
        public Button ReserveButton => _reserve.Button;
        public Button RouteKeysButton => _routeKeys.Button;
        public Button Back => _back;

        /// <summary>キーで選ぶ順番。最後は「戻る」。</summary>
        public Selectable[] Controls
        {
            get
            {
                var controls = new Selectable[_rows.Length + 1];
                for (int i = 0; i < _rows.Length; i++) controls[i] = _rows[i].Control;
                controls[_rows.Length] = _back;
                return controls;
            }
        }

        public void Show(bool invert, bool reserve, bool routeKeys)
        {
            _bgmLevel.text = $"{_bgm.value:0}%";
            _seLevel.text = $"{_se.value:0}%";
            _invert.Show(invert);
            _reserve.Show(reserve);
            _routeKeys.Show(routeKeys);
            _invertNote.text = invert
                ? "Q：右を下にする ／ E：左を下にする"
                : "Q：左を下にする ／ E：右を下にする";
        }

        public void ScrollToTop() => _scroll.content.anchoredPosition = Vector2.zero;

        /// <summary>キーで操作した項目が隠れていれば、補足説明まで見える所へ動かす。</summary>
        public void Follow(Selectable control)
        {
            foreach (var row in _rows)
            {
                if (row.Control != control) continue;
                float height = _scroll.viewport.rect.height;
                float top = -row.Area.anchoredPosition.y; // 一覧の上端からの距離
                float bottom = top + row.Area.rect.height;
                float y = _scroll.content.anchoredPosition.y;
                if (top < y) y = top;
                else if (bottom > y + height) y = bottom - height;
                _scroll.content.anchoredPosition = new Vector2(0f, y);
                return;
            }
        }

        /// <summary>今のSE音量で決定音を鳴らす。続けて呼ばれても、間隔を空けて最後の音量まで鳴らす。</summary>
        public void RequestPreview() => _sampleRequested = true;

        private void Update()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            foreach (var row in _rows)
                row.Back.color = row.Control.gameObject == selected ? Selected : Unselected;

            // ポーズ中も鳴らすので、止まらない時計で間隔を測る。
            if (!_sampleRequested || Time.unscaledTime < _nextSample) return;
            _sampleRequested = false;
            _nextSample = Time.unscaledTime + _sampleInterval;
            _audio.StopSe(_sample); // 前の試聴の余韻と重ねない
            _audio.PlaySe(_sample);
        }

        private void OnDisable() => _sampleRequested = false;
    }
}
