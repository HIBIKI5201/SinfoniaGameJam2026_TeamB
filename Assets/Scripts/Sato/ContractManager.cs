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

    public int ContractCost => contractCost;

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

        // 消費・残存倍率・端数処理・通知は魂管理側でまとめて行う。
        bool success = soulManager.TryPayContract(contractCost, Mathf.Clamp01(remainingSoulRate));

        if (!success)
        {
            Debug.Log($"契約に必要な魂が不足（必要量 {contractCost}）！GAME OVER！");
            gameManager.EndGame(false);
            return;
        }

        // 契約成功
        CompletedContractCount++;

        Debug.Log("契約成功回数：" + CompletedContractCount);
        Debug.Log("契約後の魂：" + soulManager.CurrentSoul);

        // 3回成功したらゲームクリア
        if (CompletedContractCount >= 3)
        {
            Debug.Log("契約3回成功！GAME CLEAR！");
            gameManager.EndGame(true);
        }
    }
}
