using TMPro;
using Yamamoto.Player;
using UnityEngine;

public class SoulUI : MonoBehaviour
{
    [SerializeField] private SoulManager soulManager;
    [SerializeField] private TMP_Text soulText;
    [SerializeField] private ContractManager contractManager;
    [SerializeField] private LifeUI lifeUI;

    public void Bind(DivineEyeController eye, PlayerLastStand boost)
    {
        if (lifeUI) lifeUI.Bind(boost);
        Refresh(soulManager.CurrentSoul);
    }

    private void Start()
    {
        soulManager.OnSoulChanged += Refresh;
        Refresh(soulManager.CurrentSoul);
    }

    private void OnDestroy()
    {
        if (soulManager) soulManager.OnSoulChanged -= Refresh;
    }

    private void Refresh(int current)
    {
        soulText.text = $"所持ソウル　{current:#,0}\nソウルノルマ　{contractManager.ContractCost:#,0}";
    }
}
