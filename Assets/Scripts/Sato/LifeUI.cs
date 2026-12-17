using TMPro;
using UnityEngine;

public class LifeUI : MonoBehaviour
{
    [SerializeField] private LifeManager lifeManager;
    [SerializeField] private TMP_Text lifeText;

    private void Start()
    {
        UpdateLifeUI(lifeManager.RemainingLives);
        lifeManager.OnLifeChanged += UpdateLifeUI;
    }

    private void UpdateLifeUI(int lives)
    {
        lifeText.text = "";

        for (int i = 0; i < lives; i++)
        {
            lifeText.text += "♥ ";
        }
    }

    private void OnDestroy()
    {
        if (lifeManager != null)
        {
            lifeManager.OnLifeChanged -= UpdateLifeUI;
        }
    }
}
