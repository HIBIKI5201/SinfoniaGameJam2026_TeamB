using UnityEngine;

public class ContractManager : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private SoulManager soulManager;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameTimer gameTimer;

    [Header("契約設定")]
    [SerializeField, Min(0), Tooltip("1回の契約に必要な魂。HUDと共通")]
    private int contractCost = 1000;
    [SerializeField, Range(0f, 1f), Tooltip("契約費を引いた後に残す割合")]
    private float remainingSoulRate = 0.8f;

    private LifeManager _life;
    private SoulSpawner _spawner;
    public int Shortage { get; private set; }
    public int Remaining => gameTimer.RequiredContracts - CompletedContractCount;
    public event System.Action<int> Paid;

    public void Configure(int quota, float carry, LifeManager life, SoulSpawner spawner)
    {
        contractCost = Mathf.Max(1, quota);
        remainingSoulRate = Mathf.Clamp01(carry);
        _life = life;
        _spawner = spawner;
        // 同じシーンでやり直す試練のため、前回の結果を残さない。本編では始めから0。
        CompletedContractCount = 0;
        Shortage = 0;
    }

    public int ContractCost => contractCost;
    public bool CanPayAtSettlement =>
        soulManager.CurrentSoul + (_spawner ? _spawner.PendingAmount : 0) >= contractCost;

    public int CompletedContractCount { get; private set; }

    private void OnEnable()
    {
        gameTimer.OnContractTimeReached += TryUpdateContract;
    }

    private void OnDisable()
    {
        if (gameTimer != null)
        {
            gameTimer.OnContractTimeReached -= TryUpdateContract;
        }
    }

    private void TryUpdateContract(int contractNumber)
    {
        if (gameManager.CurrentState != GameState.Playing) return;

        if (contractNumber != CompletedContractCount + 1) return;

        Debug.Log(contractNumber + "回目の契約更新！");

        // すでに出現した分だけ、通常の回収経路で精算する。
        if (_spawner != null) _spawner.CollectPending();
        // 消費・残存倍率・端数処理・通知は魂管理側でまとめて行う。
        bool success = soulManager.TryPayContract(contractCost, Mathf.Clamp01(remainingSoulRate));

        if (!success)
        {
            Debug.Log($"契約に必要な魂が不足（必要量 {contractCost}）！GAME OVER！");
            Shortage = Mathf.Max(0, contractCost - soulManager.CurrentSoul);
            gameManager.RequestDefeat(DefeatReason.Contract);
            return;
        }

        // 契約成功
        if (_life != null) _life.Recover();
        CompletedContractCount++;
        Paid?.Invoke(CompletedContractCount);

        Debug.Log("契約成功回数：" + CompletedContractCount);
        Debug.Log("契約後の魂：" + soulManager.CurrentSoul);

        // 必要な回数を払い終えたら、ボス戦かゲームクリアへ進む
        if (Remaining == 0)
        {
            Debug.Log("全契約成功！");
            gameManager.FinishContracts();
        }
    }
}
