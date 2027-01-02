using TMPro;
using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    public const int MaxScore = 99_999;
    public static ScoreManager Instance;
    /// <summary>
    /// 総スコア魂の総獲得量（読み取り専用）
    /// </summary>
    [SerializeField,Header("総スコア")]int _totalScore;
    [SerializeField,Header("なかったら入れて")] SoulManager _soulManager;
    private float _multiplier = 1f;
    private int _earned;
    public int Earned => _earned;
    public float Multiplier => _multiplier;
    private int _bonus; // ボス戦の得点。難易度の倍率はもう掛かっている

    /// <summary>魂の回収を得点に数えるか。ボス戦の間はfalseにして、所持ソウルだけを増やす。</summary>
    internal bool CountsSouls { get; set; } = true;

    /// <summary>魂とは別の得点を足す。</summary>
    internal void AddBonus(int amount)
    {
        _bonus += Mathf.Max(0, amount);
        UpdateTotal();
    }

    private void UpdateTotal() =>
        _totalScore = Mathf.Clamp(Mathf.FloorToInt(_earned * _multiplier) + _bonus, 0, MaxScore);

    public void Configure(float multiplier)
    {
        _multiplier = Mathf.Max(0, multiplier);
        Initialize();
    }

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
        if (_soulManager != null) _soulManager.OnSoulAcquired -= AddScore;
        if (Instance == this) Instance = null;
    }
    /// <summary>
    /// 総スコアの方を加算する処理
    /// </summary>
    /// <param name="amount"></param>
    private void AddScore(int amount)
    {
        if (!CountsSouls) return;
        // 端数は個々の魂でなく合計に対して処理する。
        _earned += amount;
        UpdateTotal();
    }
    /// <summary>
    /// スコアを0に初期化
    /// </summary>
    public void Initialize()
    {
        _earned = 0;
        _bonus = 0;
        CountsSouls = true;
        _totalScore = 0;
    }

}
