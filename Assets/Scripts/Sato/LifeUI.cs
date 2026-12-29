using TMPro;
using UnityEngine;

public class LifeUI : MonoBehaviour
{
    [SerializeField] private LifeManager lifeManager;
    [SerializeField] private TMP_Text lifeText;

    private Yamamoto.Player.PlayerLastStand boost;

    public void Bind(Yamamoto.Player.PlayerLastStand lastStand)
    {
        if (boost) boost.Changed -= OnBoost;
        boost = lastStand;
        if (boost) boost.Changed += OnBoost;
        UpdateLifeUI(lifeManager.RemainingLives);
    }

    private void OnBoost(bool active) => UpdateLifeUI(lifeManager.RemainingLives);

    private void Start()
    {
        PlaceAtBottomLeft();
        UpdateLifeUI(lifeManager.RemainingLives);
        lifeManager.OnLifeChanged += UpdateLifeUI;
    }

    // 左上はポーズと操作説明のボタンが使うので、左下に出す。
    private void PlaceAtBottomLeft()
    {
        var text = lifeText.rectTransform;
        var panel = text.parent.Find("LifeText Panel") as RectTransform;
        if (!panel) return;
        const float margin = 24f;
        panel.anchorMin = panel.anchorMax = text.anchorMin = text.anchorMax = Vector2.zero;
        panel.anchoredPosition = text.anchoredPosition = panel.sizeDelta * 0.5f + new Vector2(margin, margin);
    }

    private void UpdateLifeUI(int lives)
    {
        lifeText.text = new string('♥', lifeManager.Life);
        lifeText.color = (boost ? boost.Active : lifeManager.Life == 1)
            ? new Color32(255, 210, 95, 255) : new Color32(255, 87, 102, 255);
    }

    private void OnDestroy()
    {
        if (boost) boost.Changed -= OnBoost;
        if (lifeManager != null)
        {
            lifeManager.OnLifeChanged -= UpdateLifeUI;
        }
    }
}
