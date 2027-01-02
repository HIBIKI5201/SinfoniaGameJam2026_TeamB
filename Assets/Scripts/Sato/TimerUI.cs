using TMPro;
using UnityEngine;
using Yamamoto.Integration;

/// <summary>本編の契約の表示。数値を集めて、試練と共通のContractHudに渡す。</summary>
[DefaultExecutionOrder(550)]
public class TimerUI : MonoBehaviour
{
    [SerializeField] private GameTimer gameTimer;
    [SerializeField, Tooltip("もとの表示。書体の見本にして、自分は隠れる")] private TMP_Text timerText;
    [SerializeField] private ContractManager contractManager;
    private ContractHud _view;

    private void Start()
    {
        if (!timerText) return;
        Transform hud = timerText.transform.parent;
        _view = ContractHud.Create(hud, SoulManager.Instance);
        timerText.gameObject.SetActive(false);
        hud.Find("TimerText Panel").gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!_view || !gameTimer || !contractManager || !SoulManager.Instance) return;
        int have = SoulManager.Instance.CurrentSoul;
        var boss = BossEncounter.Current;
        if (boss && boss.IsActive)
        {
            _view.ShowBoss(have, boss.Seconds);
            return;
        }
        int need = contractManager.ContractCost;
        _view.Show(new ContractHud.Values
        {
            Have = have,
            Need = need,
            Left = contractManager.Remaining,
            Clock = ContractHud.ClockText(gameTimer.UntilNext),
            ClockColor = ContractHud.ClockColor(gameTimer.UntilNext, have >= need),
            HasScore = true
        });
    }
}
