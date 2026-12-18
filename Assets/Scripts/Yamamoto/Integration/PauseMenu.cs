using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yamamoto.Player;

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

        private bool resumeRequested, leaving;
        private float previousSpeed;

        private void Start()
        {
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
            if (leaving || game.CurrentState != GameState.Playing ||
                SceneManager.GetActiveScene() != gameObject.scene) return;
            if (!resumeRequested && Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
            resumeRequested = false;
            if (options.IsOpen)
            {
                options.Close();
                return;
            }
            if (panel.activeSelf)
            {
                menu.Hide();
                panel.SetActive(false);
                hud.SetActive(true);
                if (eye) eye.Paused = false;
                Time.timeScale = previousSpeed;
                return;
            }
            eye = FindFirstObjectByType<DivineEyeController>();
            if (eye) eye.Paused = true;
            previousSpeed = Time.timeScale;
            Time.timeScale = 0;
            hud.SetActive(false);
            panel.SetActive(true);
            score.ShowSummary(game.Difficulty, timer, contracts);
            var shooter = FindFirstObjectByType<PlayerShooter>();
            if (shooter && shooter.Crosshair) shooter.Crosshair.Hide();
            Cursor.visible = true;
            menu.Show(0, resume, optionsButton, title);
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
