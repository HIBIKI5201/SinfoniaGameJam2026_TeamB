
using TMPro;
using UnityEngine;

public class ScoreUI : MonoBehaviour
{
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private TMP_Text scoreText;

    private void Update()
    {
        if (scoreManager == null || scoreText == null) return;

        scoreText.text = "SCORE: " + scoreManager.TotalScore;
    }
}
