using UnityEngine;

public class ContractManager : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private SoulManager soulManager;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameTimer gameTimer;

    [Header("契約設定")]
    [SerializeField] private int contractCost = 1000;

    public int CompletedContractCount { get; private set; }

    private void Start()
    {
        gameTimer.OnContractTimeReached += TryUpdateContract;
    }

    private void OnDestroy()
    {
        if (gameTimer != null)
        {
            gameTimer.OnContractTimeReached -= TryUpdateContract;
        }
    }

    private void TryUpdateContract(int contractNumber)
    {
        if (gameManager.CurrentState != GameState.Playing) return;

        Debug.Log(contractNumber + "回目の契約更新！");

        // 魂1000を支払えるか確認
        bool success = soulManager.TryConsumeSoul(contractCost);

        if (!success)
        {
            Debug.Log("魂が1000未満！GAME OVER！");
            gameManager.EndGame(false);
            return;
        }

        // 契約成功
        CompletedContractCount++;

        // 魂を0にリセット
        soulManager.ResetSoul();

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
