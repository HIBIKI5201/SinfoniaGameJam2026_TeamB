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
    /// 長い文面はページに分け、見ているページの分だけ文字を作る。文面は全部つなぐと原文と同じになる。
    /// 画面は Resources/CreditsView.prefab、文面は Resources の CreditsText・FontLicenses・ThirdPartyNotices・
    /// UnityNotices（パッケージ）・UnityPlayerNotices-（エンジン本体）・MusyngKite_Notice。
    /// 文面はビルドに含まれるので、Web版でも外部のファイルや通信を使わない。タイトルへ戻る処理はTitleManagerが決める。
    /// </summary>
    public sealed class CreditsView : MonoBehaviour
    {
        // 1つの文面と、それを開くボタン。
        [Serializable]
        private sealed class Document
        {
            public string Title;
            public Button Button;
            [Tooltip("「■」で始まる行は見出しになる。空なら、エンジン本体の通知を使う")] public TextAsset Text;
            [NonSerialized] public List<List<string>> Pages;
        }

        // エンジン本体の通知はビルドの種類ごとに内容が違うので、合うものだけを読み込む。
#if UNITY_WEBGL
        private const string EngineNotices = "UnityPlayerNotices-WebGL";
#elif ENABLE_IL2CPP
        private const string EngineNotices = "UnityPlayerNotices-Windows-IL2CPP";
#else
        private const string EngineNotices = "UnityPlayerNotices-Windows-Mono";
#endif
        private const string HeadingMark = "■";
        // 1ページの文字数の目安。これを超えた段落の後で、次のページに分ける。
        private const int PageLength = 15000;
        // ダブルクリックで、切り替わった直後の画面のボタンまで押さないための待ち時間（秒）。
        private const float ClickDelay = 0.25f;

        [SerializeField, Tooltip("クレジットの文面。ボタンは使わない")] private Document _credits;
        [SerializeField, Tooltip("ライセンス画面で切り替える文面")] private Document[] _licenses;
        [SerializeField] private TMP_Text _title;
        [SerializeField, Tooltip("見出しの左右の線。ページ送りのボタンを出す間は隠す")] private GameObject[] _titleRules;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField, Tooltip("文面を並べる入れ物の見本。ページごとに複製して使う")] private RectTransform _content;
        [SerializeField, Tooltip("見出しと本文の見本。複製して使う")] private TMP_Text _heading, _body;
        [SerializeField, Tooltip("クレジット画面のボタン")] private Button _openLicense, _back;
        [SerializeField, Tooltip("ライセンス画面のボタン")] private Button _licenseBack;
        [SerializeField, Tooltip("2ページ以上ある文面だけに出すボタン")] private Button _previous, _next;
        [SerializeField, Tooltip("キーを押している間に動く速さ（1920×1080基準・1秒あたり）")]
        private float _keySpeed = 1400f;

        private MenuNavigation _menu;
        private float _switchedAt;
        private bool _inLicense;
        private Document _document;
        private int _page;

        /// <summary>クレジット画面の「戻る」が押されたとき。</summary>
        public event Action Closed;

        private void Awake()
        {
            _openLicense.onClick.AddListener(() => { if (CanClick) OpenLicense(); });
            _back.onClick.AddListener(() => { if (CanClick) Closed?.Invoke(); });
            _licenseBack.onClick.AddListener(() => { if (CanClick) CloseLicense(); });
            foreach (var document in _licenses)
                document.Button.onClick.AddListener(() => { if (CanClick) ShowLicense(document, 0, document.Button); });
            _previous.onClick.AddListener(() => ShowLicense(_document, _page - 1, _previous));
            _next.onClick.AddListener(() => ShowLicense(_document, _page + 1, _next));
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
            ShowPage(_credits, 0);
            _menu.ShowSideBySide(selected == _openLicense ? 0 : 1, _openLicense, _back);
        }

        private void OpenLicense()
        {
            SetButtons(true);
            ShowLicense(_licenses[0], 0, _licenses[0].Button);
        }

        private void SetButtons(bool license)
        {
            _inLicense = license;
            _switchedAt = Time.unscaledTime;
            _openLicense.gameObject.SetActive(!license);
            _back.gameObject.SetActive(!license);
            _licenseBack.gameObject.SetActive(license);
            foreach (var document in _licenses) document.Button.gameObject.SetActive(license);
        }

        private void ShowLicense(Document document, int page, Button selected)
        {
            ShowPage(document, page);
            var buttons = new List<Button>();
            foreach (var license in _licenses) buttons.Add(license.Button);
            buttons.Add(_licenseBack);
            if (document.Pages.Count > 1)
            {
                buttons.Add(_previous);
                buttons.Add(_next);
                // 最初と最後のページで押せなくなるボタンは、選んだままにしない。
                if (!selected.interactable) selected = selected == _next ? _previous : _next;
            }
            _menu.ShowSideBySide(buttons.IndexOf(selected), buttons.ToArray());
        }

        // 書体の差し替え（CanteraFonts）が済んだ見本を使うため、文字は開いたときに作る。
        private void ShowPage(Document document, int page)
        {
            if (document.Pages == null)
                document.Pages = Split(document.Text ? document.Text : Resources.Load<TextAsset>(EngineNotices));
            _document = document;
            _page = page;

            // 前のページの文字は残さない。Destroyはフレームの最後なので、先に隠す。
            if (_scroll.content != null)
            {
                _scroll.content.gameObject.SetActive(false);
                Destroy(_scroll.content.gameObject);
            }
            _scroll.content = Instantiate(_content, _content.parent);
            foreach (string block in document.Pages[page])
            {
                var text = Instantiate(IsHeading(block) ? _heading : _body, _scroll.content);
                text.text = block;
                text.gameObject.SetActive(true);
            }
            _scroll.content.gameObject.SetActive(true);
            _scroll.content.anchoredPosition = Vector2.zero;

            int count = document.Pages.Count;
            _title.text = count > 1
                ? $"{document.Title}\n<size=60%>{page + 1} / {count} ページ</size>"
                : document.Title;
            foreach (var rule in _titleRules) rule.SetActive(count == 1);
            _previous.gameObject.SetActive(count > 1);
            _next.gameObject.SetActive(count > 1);
            _previous.interactable = page > 0;
            _next.interactable = page < count - 1;
        }

        private static bool IsHeading(string line) => line.StartsWith(HeadingMark);

        // 1つの文字に長い文面をまとめると重くなるので、空行と見出しで段落に区切り、ページへ振り分ける。
        private static List<List<string>> Split(TextAsset asset)
        {
            var blocks = new List<string>();
            var lines = new List<string>();
            void EndBlock()
            {
                if (lines.Count > 0) blocks.Add(string.Join("\n", lines));
                lines.Clear();
            }
            foreach (string line in asset.text.Replace("\r", "").Split('\n'))
            {
                bool isHeading = IsHeading(line);
                if (isHeading || string.IsNullOrWhiteSpace(line)) EndBlock();
                if (isHeading) blocks.Add(line);
                else if (!string.IsNullOrWhiteSpace(line)) lines.Add(line);
            }
            EndBlock();

            var pages = new List<List<string>> { new List<string>() };
            int length = 0;
            for (int i = 0; i < blocks.Count; i++)
            {
                // 見出しだけがページの最後に残らないよう、見出しの直後では分けない。
                if (length >= PageLength && !IsHeading(blocks[i - 1]))
                {
                    pages.Add(new List<string>());
                    length = 0;
                }
                pages[pages.Count - 1].Add(blocks[i]);
                length += blocks[i].Length;
            }
            return pages;
        }

        // ホイールとつまみはScrollRectが受け持つ。ここではキーで動かす。
        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            // ボタンを押したことにして、決定音もそろえる。
            if (keyboard.qKey.wasPressedThisFrame) TurnByKey(_previous);
            else if (keyboard.eKey.wasPressedThisFrame) TurnByKey(_next);

            float direction = 0f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) direction += 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) direction -= 1f;
            if (direction == 0f) return;

            float bottom = Mathf.Max(0f, _scroll.content.rect.height - _scroll.viewport.rect.height);
            float y = _scroll.content.anchoredPosition.y + direction * _keySpeed * Time.unscaledDeltaTime;
            _scroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(y, 0f, bottom));
        }

        private static void TurnByKey(Button button)
        {
            if (button.gameObject.activeSelf && button.interactable) button.onClick.Invoke();
        }
    }
}
