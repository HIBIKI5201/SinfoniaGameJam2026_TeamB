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
        private bool resumeRequested, pauseRequested, helpRequested, leaving;
        private float previousSpeed;
        private GameTopBar bar;

        private bool IsOpen => panel.activeSelf || options.IsOpen || bar.HelpPanel.activeSelf;

        private void Start()
        {
            var font = hud.transform.Find("TimerText").GetComponent<TMP_Text>().font;
            bar = GameTopBar.Create(hud.transform, font);
            bar.Pause.onClick.AddListener(() => pauseRequested = true);
            bar.Help.onClick.AddListener(() => helpRequested = true);
            bar.HelpBack.onClick.AddListener(() => resumeRequested = true);
            resume.onClick.AddListener(() => resumeRequested = true);
            title.onClick.AddListener(ReturnToTitle);
            optionsButton.onClick.AddListener(() =>
            {
                panel.SetActive(false);
                options.Open(() =>
                {
                    panel.SetActive(true);
                    menu.Show(1, resume, optionsButton, title);
                });
            });
        }

        private void LateUpdate()
        {
            bool escape = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
            bool pause = pauseRequested, help = helpRequested, close = resumeRequested;
            pauseRequested = helpRequested = resumeRequested = false;
            if (leaving || game.CurrentState != GameState.Playing ||
                SceneManager.GetActiveScene() != gameObject.scene) return;
            if (!IsOpen)
            {
                if (escape || pause) Open(false);
                else if (help) Open(true);
            }
            else if (!escape && !close) return;
            else if (options.IsOpen) options.Close();
            else Close();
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
            score.ShowSummary(game.Difficulty, timer, contracts);
            menu.Show(0, resume, optionsButton, title);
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
