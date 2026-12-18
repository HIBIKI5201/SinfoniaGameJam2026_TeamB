using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yamamoto.Integration;

public class TitleManager : MonoBehaviour
{
    [SerializeField] private GameBalanceSettings settings;
    [SerializeField] private MenuNavigation menu;
    [SerializeField] private GameObject home, difficultyPanel, guide;
    [SerializeField] private Button play, help, quit, back, optionsButton;
    [SerializeField] private GameOptions options;
    [SerializeField] private TMP_Text gravityHint;
    [SerializeField] private Button[] choices;
    [SerializeField] private TMP_Text[] details;
    [SerializeField] private GameObject[] pages;
    [SerializeField] private Button previous, next, close;
    [SerializeField] private TMP_Text pageNumber, rules, contract;
    [SerializeField] private Image lantern;
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float frameRate;

    // リトライ時には同じ難易度を使う。設定Assetは変更しない。
    public static Difficulty? Selected { get; private set; }
    private static bool played;
    private bool isGameStarting;
    private int page;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        played = false;
        Selected = null;
    }

    private void Start()
    {
        Time.timeScale = 1;
        Cursor.visible = true;
        help.onClick.AddListener(OpenGuide);
        quit.onClick.AddListener(Quit);
        optionsButton.onClick.AddListener(() =>
        {
            home.SetActive(false);
            options.Open(() => Home(2));
        });
        back.onClick.AddListener(() => Home(0));
        for (int i = 0; i < choices.Length; i++)
        {
            var difficulty = (Difficulty)i;
            choices[i].onClick.AddListener(() => Choose(difficulty));
        }
        previous.onClick.AddListener(() => ShowPage(page - 1, 0));
        next.onClick.AddListener(() => ShowPage(page + 1, 1));
        close.onClick.AddListener(CloseGuide);
        Home(0);
    }

    private void Update()
    {
        if (home.activeSelf)
            lantern.sprite = frames[(int)(Time.unscaledTime * frameRate) % frames.Length];
        if (Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
        if (options.IsOpen) options.Close();
        else if (guide.activeSelf) CloseGuide();
        else if (difficultyPanel.activeSelf) Home(0);
    }

    private void Home(int selected)
    {
        guide.SetActive(false);
        difficultyPanel.SetActive(false);
        home.SetActive(true);
        menu.Show(selected, play, help, optionsButton, quit);
    }

    // 既存のゲーム開始ボタンから呼ぶ。
    public void StartGame()
    {
        if (isGameStarting || !home.activeSelf) return;
        for (int i = 0; i < choices.Length; i++)
        {
            var value = settings.For((Difficulty)i);
            float speed = settings.overrideSpeed ? settings.comparisonSpeed : value.speed;
            details[i].text = $"初期ソウル<pos=68%>{value.startSouls:#,0}\n" +
                $"ソウルノルマ<pos=68%>{value.quota:#,0}\n" +
                $"スクロール速度<pos=68%>{speed:0.00}\n" +
                $"スコア倍率<pos=68%>×{value.scoreRate:0.0}";
        }
        home.SetActive(false);
        difficultyPanel.SetActive(true);
        menu.Show(1, choices[0], choices[1], choices[2], back);
    }

    private void Choose(Difficulty difficulty)
    {
        if (isGameStarting || !difficultyPanel.activeSelf) return;
        Selected = difficulty;
        isGameStarting = true;
        if (played) LoadGame();
        else OpenGuide();
    }

    private void OpenGuide()
    {
        home.SetActive(false);
        difficultyPanel.SetActive(false);
        guide.SetActive(true);
        var value = settings.For(isGameStarting ? Selected.Value : Difficulty.Normal);
        gravityHint.text = GameOptions.InvertQE
            ? "Q は反時計回り、E は時計回りに重力を90度ずつ予約。"
            : "Q は時計回り、E は反時計回りに重力を90度ずつ予約。";
        rules.text = $"契約を{value.contracts}回成功させるとゲームクリアです。";
        contract.text = $"{value.interval}秒ごとに契約が行われます。ソウルがノルマに届かないとゲームオーバーです。\n" +
            $"契約に成功するとノルマ分を支払い、残ったソウルの{settings.carry * 100:0.##}%を持ち越します。\n" +
            $"さらにライフが1つ回復します。ライフの上限は{value.maxLives}です。\n" +
            $"所持ソウルが{settings.recoveryLimit}未満のときは、{settings.recoveryPeriod:0.##}秒ごとに1ソウル回復します。\n" +
            $"契約を{value.contracts}回成功させて生き延びましょう！";
        close.GetComponentInChildren<TMP_Text>().text = isGameStarting ? "閉じて開始" : "閉じる";
        ShowPage(0, 1);
    }

    private void ShowPage(int number, int selected)
    {
        page = number;
        for (int i = 0; i < pages.Length; i++) pages[i].SetActive(i == page);
        pageNumber.text = $"{page + 1} / {pages.Length}";
        previous.interactable = page > 0;
        next.interactable = page < pages.Length - 1;
        if (!next.interactable) selected = 2;
        if (!previous.interactable) selected = 1;
        menu.Show(selected, previous, next, close);
    }

    private void CloseGuide()
    {
        if (isGameStarting) LoadGame();
        else Home(1);
    }

    private void LoadGame()
    {
        played = true;
        menu.Hide();
        SceneManager.LoadScene("GameScene");
    }

    private void Quit()
    {
#if !UNITY_EDITOR
        Application.Quit();
#endif
    }
}
