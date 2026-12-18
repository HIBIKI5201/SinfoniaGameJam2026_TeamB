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
        UpdateLifeUI(lifeManager.RemainingLives);
        lifeManager.OnLifeChanged += UpdateLifeUI;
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
