using TMPro;
using Yamamoto.Player;
using UnityEngine;

/// <summary>もとの所持ソウルとノルマの表示。今はTimerUIのContractHudが上中央に出すので、ここでは隠す。</summary>
public class SoulUI : MonoBehaviour
{
    [SerializeField] private TMP_Text soulText;
    [SerializeField] private LifeUI lifeUI;

    public void Bind(DivineEyeController eye, PlayerLastStand boost)
    {
        if (lifeUI) lifeUI.Bind(boost);
    }

    private void Awake()
    {
        if (!soulText) return;
        soulText.gameObject.SetActive(false);
        var panel = soulText.transform.parent.Find("Soul Text Panel");
        if (panel) panel.gameObject.SetActive(false);
    }
}
