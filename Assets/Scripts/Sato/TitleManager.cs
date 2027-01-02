using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;
using Yamamoto.Integration;
using Yamamoto.Trial;

public class TitleManager : MonoBehaviour
{
    // ホームのボタンを並べる範囲の中心と間隔（1920×1080基準）。
    private const float ButtonsCenterY = -219f;
    private const float FourButtonGap = 14f;
    private const float ThreeButtonGap = 26f;
    private static readonly Vector2 TrialButtonSize = new Vector2(560, 124);
    // クレジットは遊ぶためのボタンの列に入れず、ランキングの下に置く。
    private static readonly Vector2 CreditsButtonPosition = new Vector2(643, -368);
    private static readonly Vector2 CreditsButtonSize = new Vector2(400, 72);
    // 「ゲーム開始」の連打で、開いた直後のカードまで押さないための待ち時間（秒）。
    private const float ChooseDelay = 0.25f;

    [SerializeField] private GameBalanceSettings settings;
    [SerializeField] private MenuNavigation menu;
    [SerializeField] private GameObject home;
    // Sceneの「遊び方」ボタンを、試練の入口として使う。
    [SerializeField, FormerlySerializedAs("help")] private Button trial;
    [SerializeField] private Button play, quit, optionsButton;
    [SerializeField] private GameOptions options;
    [SerializeField] private Image lantern;
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float frameRate;

    // リトライ時には同じ難易度を使う。設定Assetは変更しない。
    public static Difficulty? Selected { get; private set; }
    private Button[] homeButtons;
    private TrialAdvice advice;
    private DifficultyView difficultyView;
    private Button creditsButton;
    private CreditsView creditsView;
    private float difficultyOpenedAt;
    private bool leaving;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => Selected = null;

    // 書体の差し替え（CanteraFonts）はAwakeの後なので、ここで作った文字にも効く。
    private void Awake()
    {
        var label = trial.GetComponentInChildren<TMP_Text>();
        label.text = "<size=46>導姫の試練</size>\n<line-height=60%><size=26>チュートリアル</size>";
        label.rectTransform.anchoredPosition = new Vector2(0, -7); // 2段の文字を枠の中央に見せる
        ((RectTransform)trial.transform).sizeDelta = TrialButtonSize;
        AddCreditsButton();
        // ブラウザーのゲームは自分で終了できないので、Web版には終了ボタンを出さない。
        ArrangeHome(Application.platform != RuntimePlatform.WebGLPlayer);

        advice = Instantiate(Resources.Load<TrialAdvice>("TrialAdvice"), home.transform.parent, false);
        advice.gameObject.SetActive(false);
        // Sceneにある以前の難易度画面は使わず、非表示のまま残す。
        difficultyView = Instantiate(Resources.Load<DifficultyView>("DifficultyView"), home.transform.parent, false);
        difficultyView.gameObject.SetActive(false);
        creditsView = Instantiate(Resources.Load<CreditsView>("CreditsView"), home.transform.parent, false);
        creditsView.gameObject.SetActive(false);
    }

    private void Start()
    {
        Time.timeScale = 1;
        Cursor.visible = true;
        // 「ゲーム開始」はSceneのボタンからStartGameを呼ぶ。
        trial.onClick.AddListener(OpenTrial);
        optionsButton.onClick.AddListener(OpenOptions);
        quit.onClick.AddListener(Quit);
        creditsButton.onClick.AddListener(OpenCredits);
        creditsView.Closed += () => Home(creditsButton);
        difficultyView.Back.onClick.AddListener(() => Home(play));
        difficultyView.Chosen += Choose;
        advice.Accept.onClick.AddListener(() =>
        {
            TrialAdvice.MarkAnswered();
            OpenTrial();
        });
        advice.Skip.onClick.AddListener(() =>
        {
            TrialAdvice.MarkAnswered();
            ShowDifficulty();
        });
        Home(play);
        // Web版は起動時に1回だけ、クリックを待つ画面を重ねる。
        if (WebStartScreen.IsNeeded)
            WebStartScreen.Show(lantern, play.GetComponentInChildren<TMP_Text>().font, menu);
    }

    private void Update()
    {
        if (home.activeSelf)
            lantern.sprite = frames[(int)(Time.unscaledTime * frameRate) % frames.Length];
        if (leaving || Keyboard.current?.escapeKey.wasPressedThisFrame != true) return;
        if (options.IsOpen) options.Close();
        else if (advice.gameObject.activeSelf || difficultyView.gameObject.activeSelf) Home(play);
        else if (creditsView.gameObject.activeSelf)
        {
            // ライセンス画面からはクレジットへ、クレジットからはホームへ戻る。
            if (!creditsView.CloseLicense()) Home(creditsButton);
        }
    }

    // Sceneは変えず、オプションのボタンを複製して作る。
    private void AddCreditsButton()
    {
        creditsButton = Instantiate(optionsButton, optionsButton.transform.parent);
        creditsButton.name = "Credits Button";
        creditsButton.GetComponentInChildren<TMP_Text>().text = "クレジット";
        var rect = (RectTransform)creditsButton.transform;
        rect.anchoredPosition = CreditsButtonPosition;
        rect.sizeDelta = CreditsButtonSize;
    }

    /// <summary>ホームのボタンを上から並べる。終了ボタンを外すと、残りを同じ範囲の中央に置き直す。</summary>
    private void ArrangeHome(bool canQuit)
    {
        quit.gameObject.SetActive(canQuit);
        homeButtons = canQuit
            ? new[] { play, trial, optionsButton, quit }
            : new[] { play, trial, optionsButton };
        float gap = canQuit ? FourButtonGap : ThreeButtonGap;

        float total = gap * (homeButtons.Length - 1);
        foreach (var button in homeButtons) total += ((RectTransform)button.transform).rect.height;

        float top = ButtonsCenterY + total / 2;
        foreach (var button in homeButtons)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(0, top - rect.rect.height / 2);
            top -= rect.rect.height + gap;
        }
        // 位置は固定なので、並べ終えてから選ぶ順番の最後に加える。
        homeButtons = homeButtons.Append(creditsButton).ToArray();
    }

    private void Home(Button selected)
    {
        advice.gameObject.SetActive(false);
        difficultyView.gameObject.SetActive(false);
        creditsView.gameObject.SetActive(false);
        home.SetActive(true);
        menu.Show(System.Array.IndexOf(homeButtons, selected), homeButtons);
    }

    // 既存のゲーム開始ボタンから呼ぶ。
    public void StartGame()
    {
        if (leaving || !home.activeSelf || advice.gameObject.activeSelf) return;
        if (!TrialAdvice.IsNeeded)
        {
            ShowDifficulty();
            return;
        }
        advice.gameObject.SetActive(true);
        menu.Show(0, advice.Accept, advice.Skip);
    }

    private void ShowDifficulty()
    {
        if (leaving) return;
        advice.gameObject.SetActive(false);
        home.SetActive(false);
        difficultyOpenedAt = Time.unscaledTime;
        difficultyView.Open(settings, menu);
    }

    private void Choose(Difficulty difficulty)
    {
        if (leaving || !difficultyView.gameObject.activeSelf ||
            Time.unscaledTime - difficultyOpenedAt < ChooseDelay) return;
        leaving = true;
        Selected = difficulty;
        menu.Hide();
        SceneManager.LoadScene("GameScene");
    }

    private void OpenOptions()
    {
        if (leaving) return;
        home.SetActive(false);
        options.Open(() => Home(optionsButton));
    }

    private void OpenCredits()
    {
        if (leaving) return;
        home.SetActive(false);
        creditsView.Open(menu);
    }

    // 初回は第1試練、2回目からは試練選択へ進む（分けるのは試練側）。
    private void OpenTrial()
    {
        if (leaving) return;
        leaving = true;
        // シーンを変えるとSEが止まるので、決定音が聞こえてから移る。
        Invoke(nameof(LoadTrial), 0.2f);
    }

    private void LoadTrial() => TrialEntrance.Open();

    private void Quit()
    {
#if !UNITY_EDITOR
        if (leaving) return;
        leaving = true;
        // 同じクリックの決定音が出力されてから終了する。
        Invoke(nameof(ExitGame), 0.2f);
#endif
    }

    private void ExitGame()
    {
        Application.Quit();
    }
}
