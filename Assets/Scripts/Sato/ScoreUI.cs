using UnityEngine;
using TMPro;
using Yamamoto.Integration;

public class ScoreUI : MonoBehaviour
{
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private TMP_Text scoreText;

    public void ShowSummary(Difficulty difficulty, GameTimer timer, ContractManager contracts)
    {
        scoreText.text = MenuNavigation.Summary(difficulty, scoreManager.TotalScore,
            timer.ElapsedTimeSeconds, contracts.CompletedContractCount, timer.RequiredContracts);
    }
}
