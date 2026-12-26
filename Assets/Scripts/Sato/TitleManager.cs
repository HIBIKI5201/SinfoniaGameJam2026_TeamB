using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yamamoto.Integration;
using Yamamoto.Player;

public class TitleManager : MonoBehaviour
{
    [SerializeField] private GameBalanceSettings settings;
    [SerializeField] private MenuNavigation menu;
    [SerializeField] private GameObject home, difficultyPanel, guide;
    [SerializeField] private Button play, help, quit, back, optionsButton;
    [SerializeField] private GameOptions options;
    [SerializeField] private Button[] choices;
    [SerializeField] private TMP_Text[] details;
    [SerializeField] private GameObject[] pages;
    [SerializeField] private Button previous, next, close;
    [SerializeField] private TMP_Text pageNumber;
    [SerializeField] private DivineEyeController guidePlayer;
    [SerializeField] private TMP_Text rulesInterval, rulesClear, bootsCost, rosaryCost;
    [SerializeField] private TMP_Text routeDelay, gravityDelay, gravityQ, gravityE;
    [SerializeField] private TMP_Text contractCheck, carryOver, lifeLimit, recovery, contractGoal;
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
        UpdateGuide(settings.For(isGameStarting ? Selected.Value : Difficulty.Normal));
        close.GetComponentInChildren<TMP_Text>().text = isGameStarting ? "閉じて開始" : "閉じる";
        ShowPage(0, 1);
    }

    private void UpdateGuide(DifficultySettings value)
    {
        // 本編と同じプレイヤーPrefabから通常時の消費量と待ち時間を参照する。
        var shooter = guidePlayer.GetComponent<PlayerShooter>();
        rulesInterval.text = $"{value.interval}秒ごとに、定められた数のソウルを神に捧げます。";
        rulesClear.text = $"{value.contracts}回の契約に成功する。";
        bootsCost.text = $"◆ 聖靴　消費：{shooter.Boots.cost}ソウル／発";
        rosaryCost.text = $"◆ ロザリオ　消費：{shooter.Rosary.cost}ソウル／発";
        routeDelay.text = $"一度進路を変更すると、再使用まで{guidePlayer.DirectionDelay:0.##}秒かかります。";
        gravityDelay.text = $"一度重力を変更すると、再使用まで{guidePlayer.Settings.gravityDelay:0.##}秒かかります。";

        const string leftDown = "向かって左を下にする";
        const string rightDown = "向かって右を下にする";
        gravityQ.text = GameOptions.InvertQE ? rightDown : leftDown;
        gravityE.text = GameOptions.InvertQE ? leftDown : rightDown;

        contractCheck.text = $"{value.interval}秒ごとに、ソウルの所持量が確認されます。";
        carryOver.text = $"- 残ったソウルの{settings.carry * 100:0.##}%を次の契約へ持ち越します。";
        lifeLimit.text = $"- ライフが1つ回復します（最大{value.maxLives}つ）。";
        string period = Mathf.Approximately(settings.recoveryPeriod, 1f)
            ? "毎秒" : $"{settings.recoveryPeriod:0.##}秒ごとに";
        recovery.text = $"所持ソウルが{settings.recoveryLimit}未満の場合、{period}1ソウルずつ自然回復します。";
        contractGoal.text = $"{value.contracts}回の契約を果たし、遺跡を生き延びよう！";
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
        // 同じクリックの決定音が出力されてから終了する。
        if (!IsInvoking(nameof(ExitGame))) Invoke(nameof(ExitGame), 0.2f);
#endif
    }

    private void ExitGame()
    {
        Application.Quit();
    }
}
