using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yamamoto.Integration;

public class ResultUI : MonoBehaviour
{
    [SerializeField] private TMP_Text resultTitle;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text reasonText;
    [SerializeField] private MenuNavigation menu;
    [SerializeField] private Button retry, title;
    [SerializeField] private string titleSceneName = "TitleScene";
    private bool leaving;

    private void Start()
    {
        Cursor.visible = true;
        resultTitle.text = ResultData.IsClear ? "GAME CLEAR!" : "GAME OVER";
        reasonText.gameObject.SetActive(!ResultData.IsClear);
        reasonText.text = ResultData.Reason switch
        {
            DefeatReason.Life => "ライフがなくなりました。",
            DefeatReason.Contract => "契約に必要なソウルが不足しました。",
            DefeatReason.Miasma => "瘴気に飲み込まれました。",
            _ => ""
        };
        scoreText.text = MenuNavigation.Summary(ResultData.Difficulty, ResultData.TotalScore,
            ResultData.ElapsedTime, ResultData.ContractSuccessCount, ResultData.RequiredContracts);
        menu.Show(0, retry, title);
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) ReturnToTitle();
    }

    public void Retry() => Load("GameScene");
    public void ReturnToTitle() => Load(titleSceneName);

    private void Load(string scene)
    {
        if (leaving) return;
        leaving = true;
        menu.Hide();
        SceneManager.LoadScene(scene);
    }
}
