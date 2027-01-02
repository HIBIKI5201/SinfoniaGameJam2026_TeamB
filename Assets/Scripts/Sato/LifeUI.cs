using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yamamoto.Integration;

/// <summary>
/// 画面の左下に出すプレイヤーのライフ。本編、試練、ボス戦で同じものを使う。
/// 札は最大ライフの数だけ広げ、失った分は暗いハートで残す。残り1の間は、枠を赤く明滅させる。
/// </summary>
public class LifeUI : MonoBehaviour
{
    // 大きさ（1920×1080基準）
    private const float Margin = 24f;     // 画面の端との間
    private const float Padding = 34f;    // 札の端からハートまで
    private const float HeartWidth = 46f; // ハート1つ分の幅
    private const float FontSize = 40f;
    private const float BlinkSeconds = 1.4f;

    private static readonly Color Normal = new Color32(255, 87, 102, 255);
    private static readonly Color Boosted = new Color32(255, 210, 95, 255);
    private static readonly Color Lost = new Color32(84, 70, 92, 255);
    private static readonly Color DangerFrame = new Color(1f, 0.4f, 0.4f); // 絵に掛ける色。紺の地はほとんど変わらない

    [SerializeField] private LifeManager lifeManager;
    [SerializeField] private TMP_Text lifeText;

    private Yamamoto.Player.PlayerLastStand boost;
    private HudPlate plate;
    private Image frame;

    private void Awake()
    {
        // 札はもとの文字の子に置く。試練がもとの文字を出し入れすると、札も一緒に切り替わる。
        var area = lifeText.rectTransform;
        area.anchorMin = area.anchorMax = area.pivot = area.anchoredPosition = area.sizeDelta = Vector2.zero;
        lifeText.text = "";
        var oldPanel = area.parent.Find("LifeText Panel");
        if (oldPanel) oldPanel.GetComponent<Image>().enabled = false;

        plate = HudPlate.Create(area, "Life", lifeText.font, Vector2.zero,
            new Vector2(Margin, Margin), new Vector2(0f, HudPlate.RowHeight), FontSize);
        frame = plate.GetComponent<Image>();
        lifeManager.OnLifeChanged += OnLifeChanged;
        lifeManager.OnGameOver += Refresh;
    }

    private void Start() => Refresh();

    public void Bind(Yamamoto.Player.PlayerLastStand lastStand)
    {
        if (boost) boost.Changed -= OnBoost;
        boost = lastStand;
        if (boost) boost.Changed += OnBoost;
        Refresh();
    }

    private void OnBoost(bool active) => Refresh();
    private void OnLifeChanged(int lives) => Refresh();

    private void Refresh()
    {
        // Sceneを閉じる途中は、札が先に消えていることがある。
        if (!plate) return;
        int life = lifeManager.Life, maximum = lifeManager.MaxLife;
        plate.SetWidth(maximum * HeartWidth + Padding * 2f);
        Color color = (boost ? boost.Active : life == 1) ? Boosted : Normal;
        plate.Text.text = $"<mspace={HeartWidth}>{Hearts(life, color)}{Hearts(maximum - life, Lost)}</mspace>";
    }

    private static string Hearts(int count, Color color) =>
        count <= 0 ? "" : $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{new string('♥', count)}</color>";

    // 回復するとライフが2以上になるので、その場で元の色に戻る。
    private void Update()
    {
        float red = 0f;
        // 神の目で時間が遅い間も、同じ速さで明滅させる。
        if (lifeManager.Life == 1) red = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 2f * Mathf.PI / BlinkSeconds);
        frame.color = Color.Lerp(Color.white, DangerFrame, red);
    }

    private void OnDestroy()
    {
        if (boost) boost.Changed -= OnBoost;
        if (lifeManager == null) return;
        lifeManager.OnLifeChanged -= OnLifeChanged;
        lifeManager.OnGameOver -= Refresh;
    }
}
