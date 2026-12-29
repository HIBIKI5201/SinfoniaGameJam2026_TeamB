using System.Collections;
using UnityEngine;
using TMPro;

public class CountdownManager : MonoBehaviour
{
    [SerializeField] private TMP_Text countdownText;
    [SerializeField] private GameManager gameManager;

    private bool _started, _showingGo;
    public void Begin()
    {
        if (_started) return;
        _started = true;
        StartCoroutine(CountDown());
    }

    public void ShowError(string message) => countdownText.text = message;

    // ポーズでHUDごと隠れると、下のCountDownは途中で止まる。GO!が残らないように、隠す前に消す。
    public void HideGo()
    {
        if (_showingGo) countdownText.text = "";
        _showingGo = false;
    }

    private IEnumerator CountDown()
    {
        countdownText.gameObject.SetActive(true);

        countdownText.text = "Ready?";
        yield return new WaitForSeconds(1f);

        countdownText.text = "GO!";
        _showingGo = true;
        gameManager.StartGame();
        yield return new WaitForSeconds(1f);

        HideGo();
    }
}
