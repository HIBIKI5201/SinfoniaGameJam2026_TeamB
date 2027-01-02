using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練用のポーズ画面。止め方は本編の PauseMenu と同じ。
    /// 会話で止まっているときに開いて閉じても、会話の停止はそのまま続く。
    /// 操作説明は、画面左上のボタンから直接開くこともできる。そのときは閉じると元の場面へ戻る。
    /// </summary>
    [DefaultExecutionOrder(700)] // このフレームの入力と試練の処理が済んでから切り替える
    public sealed class TrialPauseMenu : MonoBehaviour
    {
        [SerializeField] private DivineEyeController _eye;
        [SerializeField] private MenuNavigation _menu;
        [SerializeField] private GameOptions _options;
        [SerializeField] private GameObject _panel, _helpPanel;
        [SerializeField] private Button _resume, _retry, _help, _optionsButton, _title, _helpBack;
        [Header("画面左上のボタン")]
        [SerializeField] private Button _pauseButton;
        [SerializeField] private Button _helpButton;

        public event Action<bool> OpenChanged;
        public event Action RetryRequested;
        public event Action TitleRequested;

        public bool IsOpen { get; private set; }
        /// <summary>クリア後の暗転中などはfalseにして、開けないようにする。</summary>
        public bool CanOpen
        {
            get => _canOpen;
            set
            {
                _canOpen = value;
                _pauseButton.gameObject.SetActive(value);
                _helpButton.gameObject.SetActive(value);
            }
        }

        private bool _canOpen;
        // ボタンは押された印だけを残し、Escと同じ場所（LateUpdate）でまとめて処理する。
        private bool _resumeRequested, _pauseRequested, _helpRequested;
        private bool _directHelp; // 左上のボタンから操作説明だけを開いているか
        private float _previousSpeed;
        private readonly WebPage _page = new WebPage();

        private void Start()
        {
            _resume.onClick.AddListener(() => _resumeRequested = true);
            _retry.onClick.AddListener(() => CloseAnd(RetryRequested));
            _title.onClick.AddListener(() => CloseAnd(TitleRequested));
            _help.onClick.AddListener(OpenHelp);
            _helpBack.onClick.AddListener(() => _resumeRequested = true);
            _pauseButton.onClick.AddListener(() => _pauseRequested = true);
            _helpButton.onClick.AddListener(() => _helpRequested = true);
            _optionsButton.onClick.AddListener(() =>
            {
                _panel.SetActive(false);
                _options.Open(() => ShowPanel(3));
            });
        }

        private void LateUpdate()
        {
            bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool pause = _pauseRequested, help = _helpRequested, resume = _resumeRequested;
            _pauseRequested = _helpRequested = _resumeRequested = false;
            if (_page.NeedsPause()) pause = true;
            if (!IsOpen)
            {
                if (!CanOpen) return;
                if (escape || pause) Open(false);
                else if (help) Open(true);
            }
            else if (!escape && !resume) return;
            else if (_options.IsOpen) _options.Close();
            else if (_helpPanel.activeSelf) CloseHelp();
            else Close();
        }

        // Web版だけ：別のタブや画面へ移ったら、その場で止める。戻っても自動では再開しない。
        // 次のフレームを待つと、離したことになった右ボタンで神の目が確定するので、ここで処理する。
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && WebPage.IsWeb) PauseForFocusLoss();
        }

        internal void PauseForFocusLoss()
        {
            _eye.DiscardReservation();
            // すでに開いている画面はそのまま残す。
            if (CanOpen && !IsOpen) Open(false);
        }

        private void Open(bool helpOnly)
        {
            IsOpen = true;
            _eye.Paused = true;
            _previousSpeed = Time.timeScale;
            Time.timeScale = 0f;
            Cursor.visible = true;
            OpenChanged?.Invoke(true);
            _directHelp = helpOnly;
            if (helpOnly) OpenHelp();
            else ShowPanel(0);
        }

        private void Close()
        {
            IsOpen = false;
            _menu.Hide();
            _panel.SetActive(false);
            _eye.Paused = false;
            Time.timeScale = _previousSpeed;
            OpenChanged?.Invoke(false);
        }

        private void CloseAnd(Action next)
        {
            if (!IsOpen) return;
            Close();
            next?.Invoke();
        }

        private void ShowPanel(int selected)
        {
            _panel.SetActive(true);
            _menu.Show(selected, _resume, _retry, _help, _optionsButton, _title);
        }

        private void OpenHelp()
        {
            _panel.SetActive(false);
            _helpPanel.SetActive(true);
            _menu.Show(0, _helpBack);
        }

        private void CloseHelp()
        {
            _helpPanel.SetActive(false);
            if (_directHelp) Close();
            else ShowPanel(2);
        }

        private void OnDestroy()
        {
            if (IsOpen) Time.timeScale = 1f;
        }
    }
}
