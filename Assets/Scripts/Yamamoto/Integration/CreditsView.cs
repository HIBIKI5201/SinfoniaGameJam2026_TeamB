using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>
    /// クレジット画面と、そこから開くライセンス画面。枠とスクロールは共用し、見出し・文面・ボタンを切り替える。
    /// 画面は Resources/CreditsView.prefab、文面は Resources の CreditsText・FontLicenses・ThirdPartyNotices・UnityNotices。
    /// 文面はビルドに含まれるので、Web版でも外部のファイルや通信を使わない。タイトルへ戻る処理はTitleManagerが決める。
    /// </summary>
    public sealed class CreditsView : MonoBehaviour
    {
        // 1つの文面と、それを開くボタン。
        [Serializable]
        private sealed class Page
        {
            public string Title;
            public Button Button;
            [Tooltip("「■」で始まる行は見出しになる")] public TextAsset Text;
            [NonSerialized] public RectTransform Content;
        }

        private const string HeadingMark = "■";
        // ダブルクリックで、切り替わった直後の画面のボタンまで押さないための待ち時間（秒）。
        private const float ClickDelay = 0.25f;

        [SerializeField, Tooltip("クレジットの文面。ボタンは使わない")] private Page _credits;
        [SerializeField, Tooltip("ライセンス画面で切り替える文面")] private Page[] _licenses;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField, Tooltip("文面を並べる入れ物の見本。文面ごとに複製して使う")] private RectTransform _content;
        [SerializeField, Tooltip("見出しと本文の見本。複製して使う")] private TMP_Text _heading, _body;
        [SerializeField, Tooltip("クレジット画面のボタン")] private Button _openLicense, _back;
        [SerializeField, Tooltip("ライセンス画面のボタン")] private Button _licenseBack;
        [SerializeField, Tooltip("キーを押している間に動く速さ（1920×1080基準・1秒あたり）")]
        private float _keySpeed = 1400f;

        private MenuNavigation _menu;
        private float _switchedAt;
        private bool _inLicense;

        /// <summary>クレジット画面の「戻る」が押されたとき。</summary>
        public event Action Closed;

        private void Awake()
        {
            _openLicense.onClick.AddListener(() => { if (CanClick) OpenLicense(); });
            _back.onClick.AddListener(() => { if (CanClick) Closed?.Invoke(); });
            _licenseBack.onClick.AddListener(() => { if (CanClick) CloseLicense(); });
            foreach (var page in _licenses)
                page.Button.onClick.AddListener(() => { if (CanClick) Show(page); });
        }

        private bool CanClick => Time.unscaledTime - _switchedAt >= ClickDelay;

        /// <summary>クレジットを、一番上から読める状態で開く。</summary>
        public void Open(MenuNavigation menu)
        {
            _menu = menu;
            gameObject.SetActive(true);
            ShowCredits(_back);
        }

        /// <summary>ライセンス画面ならクレジットへ戻してtrueを返す。クレジット画面なら何もしない。</summary>
        public bool CloseLicense()
        {
            if (!_inLicense) return false;
            ShowCredits(_openLicense);
            return true;
        }

        private void ShowCredits(Button selected)
        {
            SetButtons(false);
            Show(_credits);
            _menu.ShowSideBySide(selected == _openLicense ? 0 : 1, _openLicense, _back);
        }

        private void OpenLicense()
        {
            SetButtons(true);
            Show(_licenses[0]);
            var buttons = new List<Button>();
            foreach (var page in _licenses) buttons.Add(page.Button);
            buttons.Add(_licenseBack);
            _menu.ShowSideBySide(0, buttons.ToArray());
        }

        private void SetButtons(bool license)
        {
            _inLicense = license;
            _switchedAt = Time.unscaledTime;
            _openLicense.gameObject.SetActive(!license);
            _back.gameObject.SetActive(!license);
            _licenseBack.gameObject.SetActive(license);
            foreach (var page in _licenses) page.Button.gameObject.SetActive(license);
        }

        // 書体の差し替え（CanteraFonts）が済んだ見本を使うため、文面は最初に開いたときに並べる。
        private void Show(Page page)
        {
            if (_scroll.content != null) _scroll.content.gameObject.SetActive(false);
            if (page.Content == null)
            {
                page.Content = Instantiate(_content, _content.parent);
                AddText(page.Content, page.Text.text);
            }
            page.Content.gameObject.SetActive(true);
            page.Content.anchoredPosition = Vector2.zero;
            _scroll.content = page.Content;
            _title.text = page.Title;
        }

        // 長い文面を1つの文字にまとめると重くなるので、空行で区切って並べる。
        private void AddText(RectTransform content, string text)
        {
            var lines = new List<string>();
            foreach (string line in text.Replace("\r", "").Split('\n'))
            {
                bool isHeading = line.StartsWith(HeadingMark);
                if (isHeading || string.IsNullOrWhiteSpace(line))
                {
                    AddBlock(content, _body, lines);
                    if (isHeading) AddBlock(content, _heading, new List<string> { line });
                }
                else lines.Add(line);
            }
            AddBlock(content, _body, lines);
        }

        private void AddBlock(RectTransform content, TMP_Text sample, List<string> lines)
        {
            if (lines.Count == 0) return;
            var block = Instantiate(sample, content);
            block.text = string.Join("\n", lines);
            block.gameObject.SetActive(true);
            lines.Clear();
        }

        // ホイールとつまみはScrollRectが受け持つ。ここではキーで動かす。
        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            float direction = 0f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) direction += 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) direction -= 1f;
            if (direction == 0f) return;

            float bottom = Mathf.Max(0f, _scroll.content.rect.height - _scroll.viewport.rect.height);
            float y = _scroll.content.anchoredPosition.y + direction * _keySpeed * Time.unscaledDeltaTime;
            _scroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(y, 0f, bottom));
        }
    }
}
