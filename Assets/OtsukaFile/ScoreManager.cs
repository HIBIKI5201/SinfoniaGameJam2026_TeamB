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
    [SerializeField, Header("現在スコアUI（テスト用）")] TextMeshProUGUI _text;
    [SerializeField, Header("初期化メソッド（テスト用）")]public System.Action _initializeTest;
    public int TotalScore => _totalScore;
    private void OnEnable()
    {
        Instance = this;
        _soulManager.OnSoulAcquired += AddScore;
        _initializeTest += InitializeTest;
    }
    private void OnDisable()
    {
        _soulManager.OnSoulAcquired -= AddScore;
        _initializeTest -= InitializeTest;
    }
    /// <summary>
    /// 総スコアの方を加算する処理
    /// </summary>
    /// <param name="amount"></param>
    private void AddScore(int amount)
    {
        _totalScore = Mathf.Clamp(_totalScore + amount, 0, 9999);
        _text.text = _totalScore.ToString("0000");
    }
    /// <summary>
    /// スコアを0に初期化
    /// </summary>
    public void Initialize()
    {
        _totalScore = 0;
        _text.text = _totalScore.ToString("0000");
    }
    //以下テスト
    public void InitializeTest()
    {
        Initialize();
    }
    public void TestInitializeTest()
    {
        _initializeTest?.Invoke();
    }

}
