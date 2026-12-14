using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    /// <summary>
    /// 総スコア魂の総獲得量（読み取り専用）
    /// </summary>
    [SerializeField,Header("総スコア")]int _totalScore;
    [SerializeField,Header("なかったら入れて")] SoulManager _soulManager;
    public int TotalScore => _totalScore;
    private void OnEnable()
    {
        _soulManager.OnSoulAcquired += AddScore;
    }
    private void OnDisable()
    {
        _soulManager.OnSoulAcquired -= AddScore;
    }
    private void AddScore(int amount)
    {
        _totalScore = Mathf.Clamp(_totalScore + amount, 0, 9999);
    }
    /// <summary>
    /// スコアを0に初期化
    /// </summary>
    public void Initialize()
    {
        _totalScore = 0;
    }

}
