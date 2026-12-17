using TMPro;
using UnityEngine;

public class SoulUI : MonoBehaviour
{
    [SerializeField] private SoulManager soulManager;
    [SerializeField] private TMP_Text soulText;

    private const int ContractCost = 1000;

    private void Update()
    {
        if (soulManager == null || soulText == null) return;

        int currentSoul = soulManager.CurrentSoul;
        int remainingSoul = Mathf.Max(0, ContractCost - currentSoul);

        soulText.text =
            $"SOUL: {currentSoul} / {ContractCost}\n" +
            $"契約まであと：{remainingSoul}";
    }
}
