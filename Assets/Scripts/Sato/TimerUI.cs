using TMPro;
using UnityEngine;

[DefaultExecutionOrder(550)]
public class TimerUI : MonoBehaviour
{
    [SerializeField] private GameTimer gameTimer;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private ContractManager contractManager;
    private int _seconds = -1, _left = -1;
    private Color _color;

    private void LateUpdate()
    {
        if (!gameTimer || !timerText) return;
        int seconds = Mathf.CeilToInt(gameTimer.UntilNext);
        int left = contractManager ? contractManager.Remaining : gameTimer.RequiredContracts;
        Color color = Color.white;
        if (seconds <= 10 && contractManager)
            color = contractManager.CanPayAtSettlement ? new Color32(255, 210, 95, 255)
                : new Color32(255, 100, 107, 255);

        if (seconds == _seconds && left == _left && color == _color) return;
        _seconds = seconds;
        _left = left;
        _color = color;
        string time = $"{seconds / 60:00}:{seconds % 60:00}";
        timerText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>次の契約まで　{time}</color>\n残り契約　{left}回";
    }
}
