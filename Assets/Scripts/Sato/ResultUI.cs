using UnityEngine;
using TMPro;
using UnityEngine.SceneManagement;

public class ResultUI : MonoBehaviour
{
    [SerializeField] private TMP_Text resultTitle;
    [SerializeField] private TMP_Text scoreText;

    [SerializeField] private string titleSceneName = "TitleScene";

    private void Start()
    {
        // 勝敗を表示
        resultTitle.text = ResultData.IsClear
            ? "GAME CLEAR!"
            : "GAME OVER";

        // 最終スコアを表示
        scoreText.text = $"Score: {ResultData.TotalScore}";
    }

    // リトライ
    // リトライ
    public void Retry()
    {
        SceneManager.LoadScene("GameScene");
    }

    // タイトルへ戻る
    public void ReturnToTitle()
    {
        SceneManager.LoadScene(titleSceneName);
    }
}
