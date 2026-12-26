using TMPro;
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
        private TMP_Text liveScore;
        private int displayedScore = -1;

        private void Start()
        {
            CreateScoreDisplay();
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

        // 既存のHUDと共に表示・非表示にする。所持ソウルと別に総合スコアを表示。
        private void CreateScoreDisplay()
        {
            Transform root = hud.transform;
            var panel = root.Find("LifeText Panel") as RectTransform;
            var text = root.Find("Soul Text");
            if (!panel || !text || !text.TryGetComponent(out TMP_Text template)) return;

            var background = Instantiate(panel, root);
            background.name = "LiveScore Panel";
            background.anchoredPosition = new Vector2(440, -78);
            liveScore = Instantiate(template, root);
            liveScore.name = "LiveScore";
            var rect = liveScore.rectTransform;
            rect.anchorMin = rect.anchorMax = background.anchorMin;
            rect.anchoredPosition = background.anchoredPosition;
            rect.sizeDelta = new Vector2(245, 105);
            RefreshScore();
        }

        private void RefreshScore()
        {
            if (!liveScore || !ScoreManager.Instance) return;
            int current = ScoreManager.Instance.TotalScore;
            if (current == displayedScore) return;
            displayedScore = current;
            liveScore.text = $"総合スコア\n{current:#,0}";
        }

        private void LateUpdate()
        {
            RefreshScore();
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
