
using UnityEngine;
using TMPro;

public class ResultUI : MonoBehaviour
{
    [SerializeField] private TMP_Text resultTitle;
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_Text lifeText;
    [SerializeField] private TMP_Text contractText;

    private void Start()
    {
        // 勝敗を表示
        resultTitle.text = ResultData.IsClear
            ? "GAME CLEAR!"
            : "GAME OVER";

        // 残り時間を表示
        int minutes = Mathf.FloorToInt(ResultData.RemainingTime / 60);
        int seconds = Mathf.FloorToInt(ResultData.RemainingTime % 60);

        timeText.text = $"Time: {minutes:00}:{seconds:00}";

        // 残機を表示
        lifeText.text = $"Life: {ResultData.RemainingLife}";

        // 最終スコアを表示
        contractText.text = $"Score: {ResultData.TotalScore}";
    }
}
