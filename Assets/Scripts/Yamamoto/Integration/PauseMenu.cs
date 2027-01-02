using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yamamoto.Player;
using Yamamoto.Trial;

namespace Yamamoto.Integration
{
    // このフレームの入力・契約・敗北の処理が済んでから停止を切り替える。
    [DefaultExecutionOrder(700)]
    public sealed class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameManager game;
        [SerializeField] private GameTimer timer;
        [SerializeField] private ContractManager contracts;
        [SerializeField] private ScoreUI score;
        [SerializeField] private GameObject hud, panel;
        [SerializeField] private Button resume, title, optionsButton;
        [SerializeField] private GameOptions options;
        private DivineEyeController eye;
        [SerializeField] private MenuNavigation menu;

        // ボタンは押された印だけを残し、Escと同じ場所（LateUpdate）でまとめて処理する。
        private bool resumeRequested, pauseRequested, helpRequested, titleRequested, leaving;
        private bool confirming; // 撤退の確認を出しているか
        private TMP_Text resumeLabel, titleLabel;
        private string resumeText, titleText; // もとのボタンの文字
        private CanvasGroup hudGroup, barGroup;
        private float previousSpeed;
        private GameTopBar bar;
        private readonly WebPage page = new WebPage();

        private bool IsOpen => panel.activeSelf || options.IsOpen || bar.HelpPanel.activeSelf;

        private void Start()
        {
            var font = hud.transform.Find("TimerText").GetComponent<TMP_Text>().font;
            bar = GameTopBar.Create(hud.transform, font);
            bar.Pause.onClick.AddListener(() => pauseRequested = true);
            bar.Help.onClick.AddListener(() => helpRequested = true);
            bar.HelpBack.onClick.AddListener(() => resumeRequested = true);
            resume.onClick.AddListener(() => resumeRequested = true);
            title.onClick.AddListener(() => titleRequested = true);
            resumeLabel = resume.GetComponentInChildren<TMP_Text>(true);
            titleLabel = title.GetComponentInChildren<TMP_Text>(true);
            resumeText = resumeLabel.text;
            titleText = titleLabel.text;
            hudGroup = hud.AddComponent<CanvasGroup>();
            barGroup = bar.Buttons.AddComponent<CanvasGroup>();
            optionsButton.onClick.AddListener(() =>
            {
                panel.SetActive(false);
                options.Open(() =>
                {
                    panel.SetActive(true);
                    ShowMenu(1);
                });
            });
        }

        private void LateUpdate()
        {
            bool escape = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
            bool pause = pauseRequested, help = helpRequested, close = resumeRequested;
            bool leave = titleRequested;
            if (page.NeedsPause()) pause = true;
            pauseRequested = helpRequested = resumeRequested = titleRequested = false;
            if (!CanOperate) return;
            if (!IsOpen)
            {
                if (escape || pause) Open(false);
                else if (help) Open(true);
            }
            else if (leave) PressTitle();
            else if (!escape && !close) return;
            else if (options.IsOpen) options.Close();
            else if (confirming) ShowSummary(); // 撤退をやめて、ポーズ画面に戻る
            else Close();
        }

        private bool CanOperate => !leaving && game.CurrentState == GameState.Playing &&
            SceneManager.GetActiveScene() == gameObject.scene;

        // Web版だけ：別のタブや画面へ移ったら、その場で止める。戻っても自動では再開しない。
        // 次のフレームを待つと、離したことになった右ボタンで神の目が確定するので、ここで処理する。
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && WebPage.IsWeb) PauseForFocusLoss();
        }

        internal void PauseForFocusLoss()
        {
            var current = FindFirstObjectByType<DivineEyeController>();
            if (current) current.DiscardReservation();
            // すでに開いている画面はそのまま残す。
            if (bar != null && CanOperate && !IsOpen) Open(false);
        }

        private void Open(bool helpOnly)
        {
            var countdown = FindFirstObjectByType<CountdownManager>();
            if (countdown) countdown.HideGo();
            eye = FindFirstObjectByType<DivineEyeController>();
            if (eye) eye.Paused = true;
            previousSpeed = Time.timeScale;
            Time.timeScale = 0;
            hud.SetActive(false);
            bar.Buttons.SetActive(false);
            var shooter = FindFirstObjectByType<PlayerShooter>();
            if (shooter && shooter.Crosshair) shooter.Crosshair.Hide();
            Cursor.visible = true;
            if (helpOnly)
            {
                bar.SetHelp(TrialHelpText.WriteAll(timer.RequiredContracts, contracts.ContractCost));
                bar.HelpPanel.SetActive(true);
                menu.Show(0, bar.HelpBack);
                return;
            }
            panel.SetActive(true);
            ShowSummary();
        }

        private static BossEncounter Boss => BossEncounter.Current && BossEncounter.Current.IsActive ? BossEncounter.Current : null;

        private void ShowSummary()
        {
            confirming = false;
            score.ShowSummary(game.Difficulty, timer, contracts);
            resumeLabel.text = resumeText;
            titleLabel.text = Boss ? "撤退する" : titleText;
            optionsButton.gameObject.SetActive(true);
            // ボス戦の演出の間は撤退できない。演出はTabで飛ばせる。
            title.gameObject.SetActive(!Boss || Boss.IsFighting);
            ShowMenu(0);
        }

        private void ShowMenu(int first)
        {
            if (title.gameObject.activeSelf) menu.Show(first, resume, optionsButton, title);
            else menu.Show(first, resume, optionsButton);
        }

        private void PressTitle()
        {
            if (!Boss)
            {
                ReturnToTitle();
                return;
            }
            if (confirming)
            {
                confirming = false;
                Close();
                Boss.Retreat();
                return;
            }
            confirming = true;
            score.ShowMessage("ボス戦から撤退しますか？\n\n<size=80%>契約は果たしているので\nクリアとして記録されます</size>");
            resumeLabel.text = "戻る";
            optionsButton.gameObject.SetActive(false);
            menu.Show(0, resume, title);
        }

        /// <summary>ボス戦の演出の間だけ、HUDと左上のボタンを隠す。</summary>
        internal void SetHudVisible(bool visible)
        {
            foreach (var group in new[] { hudGroup, barGroup })
            {
                group.alpha = visible ? 1f : 0f;
                group.blocksRaycasts = visible;
            }
        }

        private void Close()
        {
            menu.Hide();
            panel.SetActive(false);
            bar.HelpPanel.SetActive(false);
            hud.SetActive(true);
            bar.Buttons.SetActive(true);
            if (eye) eye.Paused = false;
            Time.timeScale = previousSpeed;
        }

        private void ReturnToTitle()
        {
            if (leaving) return;
            leaving = true;
            menu.Hide();
            SceneManager.LoadScene("TitleScene");
        }

        private void OnDestroy()
        {
            if (leaving || (eye && eye.Paused)) Time.timeScale = 1;
        }
    }
}
