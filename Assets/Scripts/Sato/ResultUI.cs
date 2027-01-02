using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Yamamoto.Boss;
using Yamamoto.Integration;

public class ResultUI : MonoBehaviour
{
    // ゲーム中の連打のまま押さないよう、画面が出てから操作を受けるまでの時間（秒）。
    private const float DefeatDelay = 0.5f;
    private const float ClearDelay = 0.3f;

    [SerializeField] private MenuNavigation menu;
    [SerializeField] private string titleSceneName = "TitleScene";
    private ResultView view;
    private CanvasGroup group;
    private bool ready, leaving;

    // 書体の差し替え（CanteraFonts）はAwakeの後なので、ここで作った文字にも効く。
    private void Awake()
    {
        // Sceneにある以前の表示は使わず、非表示のまま残す。背景の色だけを引き継ぐ。
        foreach (Transform other in transform.parent)
            if (other != transform) other.gameObject.SetActive(false);
        view = Instantiate(Resources.Load<ResultView>("ResultView"), transform.parent, false);
        group = view.GetComponent<CanvasGroup>();
        ShowRescuedHall();
    }

    // ボスを救済したときだけ、演出の最後と同じ、誰もいない明るい堂を背景にする。
    private void ShowRescuedHall()
    {
        if (ResultData.Boss == null || !ResultData.Boss.IsSlain) return;
        var hall = RescueStill.Create(transform.parent);
        if (hall == null) return;
        // 元の背景より手前、文字より奥に置く。
        hall.transform.SetAsLastSibling();
        view.transform.SetAsLastSibling();
        hall.ShowEmptyHall();
    }

    private IEnumerator Start()
    {
        Time.timeScale = 1;
        Cursor.visible = true;
        view.Retry.onClick.AddListener(Retry);
        view.Title.onClick.AddListener(ReturnToTitle);
        view.Show();
        // 敗北は再挑戦、クリアはタイトルへを選んでおく。
        menu.Show(ResultData.IsClear ? 1 : 0, view.Retry, view.Title);

        // 待つ間は、キーもマウスも受けない。
        menu.enabled = false;
        group.blocksRaycasts = false;
        var interlude = FindFirstObjectByType<ReturnInterlude>();
        while (interlude != null) yield return null;
        if (ResultData.Boss != null) yield return CountScore();
        yield return new WaitForSecondsRealtime(ResultData.IsClear ? ClearDelay : DefeatDelay);
        menu.enabled = true;
        group.blocksRaycasts = true;
        ready = true;
    }

    // 得点を順に足す。クリックか決定キーで、すぐに最後まで見せる。
    private IEnumerator CountScore()
    {
        view.BossBoard.Play();
        while (view.BossBoard.IsCounting)
        {
            yield return null;
            var keys = Keyboard.current;
            bool skip = Mouse.current?.leftButton.wasPressedThisFrame == true ||
                (keys != null && (keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame));
            if (skip) view.BossBoard.Finish();
        }
    }

    private void Update()
    {
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) ReturnToTitle();
    }

    public void Retry() => Load("GameScene");
    public void ReturnToTitle() => Load(titleSceneName);

    private void Load(string scene)
    {
        if (!ready || leaving) return;
        leaving = true;
        menu.Hide();
        SceneManager.LoadScene(scene);
    }
}
