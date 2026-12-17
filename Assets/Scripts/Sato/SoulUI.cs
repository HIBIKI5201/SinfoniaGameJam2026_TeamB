using TMPro;
using UnityEngine;

public class SoulUI : MonoBehaviour
{
    [SerializeField] private SoulManager soulManager;
    [SerializeField] private TMP_Text soulText;

    [SerializeField] private ContractManager contractManager;

    private void Update()
    {
        if (soulManager == null || soulText == null || contractManager == null) return;

        int required = contractManager.ContractCost;
        int currentSoul = soulManager.CurrentSoul;
        int remainingSoul = Mathf.Max(0, required - currentSoul);

        soulText.text =
            $"SOUL: {currentSoul} / {required}\n" +
            $"契約まであと：{remainingSoul}";
    }
}
