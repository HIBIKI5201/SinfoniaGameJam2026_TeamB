using TMPro;
using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;
    /// <summary>
    /// 総スコア魂の総獲得量（読み取り専用）
    /// </summary>
    [SerializeField,Header("総スコア")]int _totalScore;
    [SerializeField,Header("なかったら入れて")] SoulManager _soulManager;
    public int TotalScore => _totalScore;
    //↓ゲーム開始管理側から呼び出す
    public void GameStart()
    {
        Instance = this;
        Initialize();
    }

    private void OnEnable()
    {
        GameStart();
        _soulManager.OnSoulAcquired += AddScore;
    }
    private void OnDisable()
    {
        _soulManager.OnSoulAcquired -= AddScore;
    }
    /// <summary>
    /// 総スコアの方を加算する処理
    /// </summary>
    /// <param name="amount"></param>
    private void AddScore(int amount)
    {
        _totalScore = Mathf.Clamp(_totalScore + amount, 0, 9999);
        Debug.Log("総スコア" + _totalScore);
    }
    /// <summary>
    /// スコアを0に初期化
    /// </summary>
    public void Initialize()
    {
        _totalScore = 0;
    }

}
