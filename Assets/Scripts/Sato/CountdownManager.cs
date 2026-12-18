using System.Collections;
using UnityEngine;
using TMPro;

public class CountdownManager : MonoBehaviour
{
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private GameManager gameManager;

    private bool _started;
    public void Begin()
    {
        if (_started) return;
        _started = true;
        StartCoroutine(CountDown());
    }

    public void ShowError(string message) => countdownText.text = message;

    private IEnumerator CountDown()
    {
        countdownText.gameObject.SetActive(true);

        for (int i = 3; i >= 1; i--)
        {
            countdownText.text = i.ToString();
            yield return new WaitForSeconds(1f);
        }

        countdownText.text = "GO!";
        gameManager.StartGame();
        yield return new WaitForSeconds(1f);

        countdownText.text = "";
    }
}
