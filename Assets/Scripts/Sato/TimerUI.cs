
using TMPro;
using UnityEngine;

public class TimerUI : MonoBehaviour
{
    [SerializeField] private GameTimer gameTimer;
    [SerializeField] private TMP_Text timerText;

    // 1契約あたりの時間（秒）
    private const int ContractInterval = 120;

    private void Update()
    {
        if (gameTimer == null || timerText == null) return;

        int elapsedSeconds =
            Mathf.FloorToInt(gameTimer.ElapsedTimeSeconds);

        // 6分経過したら00:00で止める
        if (elapsedSeconds >= 360)
        {
            timerText.text = "00:00";
            return;
        }

        // 2分ごとの経過時間
        int cycleElapsed = elapsedSeconds % ContractInterval;

        // 契約までの残り時間
        int remainingSeconds = ContractInterval - cycleElapsed;

        int minutes = remainingSeconds / 60;
        int seconds = remainingSeconds % 60;

        timerText.text = $"{minutes:00}:{seconds:00}";
    }
}
