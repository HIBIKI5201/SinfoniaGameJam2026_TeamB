using UnityEngine;
using TMPro;
using Yamamoto.Integration;

public class ScoreUI : MonoBehaviour
{
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private TMP_Text scoreText;

    /// <summary>集計の代わりに、確認の文を出す。</summary>
    public void ShowMessage(string message) => scoreText.text = message;

    public void ShowSummary(Difficulty difficulty, GameTimer timer, ContractManager contracts)
    {
        scoreText.text = MenuNavigation.Summary(difficulty, scoreManager.TotalScore,
            timer.ElapsedTimeSeconds, contracts.CompletedContractCount, timer.RequiredContracts);
    }
}
