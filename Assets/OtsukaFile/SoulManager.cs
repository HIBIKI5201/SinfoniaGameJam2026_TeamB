using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;


public class SoulManager : MonoBehaviour
{
    public static SoulManager Instance;
    /// <summary>
    /// 現在スコア（残弾数）
    /// </summary>
   [SerializeField, Header("現在魂（残弾数）")] int _currentSoul;
    public int CurrentSoul => _currentSoul;

    [SerializeField, Header("現在スコアUI（テスト用）")] TextMeshProUGUI _text;
    /// <summary>
    /// スコア超過時の割引き倍率
    /// </summary>
    [SerializeField,Header("スコア割引倍率")]float _scoreMultiPiler;
    /// <summary>
    /// 契約に必要なコストを取得または設定します。
    /// </summary>
    [SerializeField,Header("契約必要コスト ")]int _cost;
    public int Cost => _cost;
    /// <summary>
    /// 総合スコア
    /// </summary>
    [SerializeField, Header("総合スコア")] int _totalScore;
    public int TotalScore => _totalScore;
    /// <summary>
    /// 獲得魂量通知
    /// </summary>
    public event System.Action<int> OnSoulAcquired;
    /// <summary>
    /// 契約更新時通知
    /// </summary>
    public event System.Action<int> OnSoulChanged;
    private void Awake()
    {
        Instance = this;
        Initialize();
    }
    /// <summary>
    /// 魂を加算、減算する際に呼び出すメソッド
    /// </summary>
    /// <param name="amount">獲得魂量</param>
    public void AddSoul(int amount)
    {
        if(TryConsumeSoul(amount))
        {
            _currentSoul = Mathf.Clamp(_currentSoul + amount, 0, 9999);
            if (amount >= 1)
            {
                //獲得時
                OnSoulAcquired?.Invoke(amount);
                OnSoulChanged?.Invoke(_currentSoul);
            }
            else
            {
                //消費時
                OnSoulChanged?.Invoke(_currentSoul);
            }
        }
        //テスト
        _text.text = _currentSoul.ToString("0000");
    }
    /// <summary>
    /// 契約にかかるコストを変更するためのメソッド
    /// </summary>
    /// <param name="amount">獲得魂量</param>
    public void ChangeCost(int amount)
    {
        _cost = amount;
    }
    /// <summary>
    /// 契約時の残存倍率計算
    /// </summary>
    /// <param name="multiPiler">残存倍率</param>
    public void MultiPilerSoul(float multiPiler)
    {
        _currentSoul = Mathf.Clamp(Mathf.FloorToInt(((float)_currentSoul * multiPiler)), 0, 9999);
    }
    /// <summary>
    ///指定の値魂を渡せればtrue、渡せなければfalse
    /// </summary>
    /// <param name="cost">契約にかかるコスト</param>
    /// <returns></returns>
    public bool TryConsumeSoul(int cost)
    {
        if(_currentSoul + cost >= 0)
            return true;
        else
            return false;
    }
    /// <summary>
    /// 契約を支払うかどうかを判定し、支払える場合は必要量の消費と残存倍率の適用をまとめて行う
    /// </summary>
    /// <param name="cost">契約にかかるコスト</param>
    /// <param name="remainingSoulRate">残存倍率</param>
    /// <returns></returns>
    public bool TryPayContract(int cost, float remainingSoulRate)
    {
        if (_currentSoul + cost >= 0)
        {
            AddSoul(cost);
            MultiPilerSoul(remainingSoulRate);
            //テスト
            _text.text = _currentSoul.ToString("0000");
            return true;
        }
        else
            return false;
    }
    /// <summary>
    /// 保持量初期化
    /// </summary>
    /// <param name="initialSoulAmount">保持魂初期値</param>
    public void Initialize(int initialSoulAmount = 100)
    {
        _currentSoul = initialSoulAmount;
        _text.text = _currentSoul.ToString("0000");
    }
    //以下テスト
    public void ContractTest()
    {
        TryPayContract(_cost, _scoreMultiPiler);
    }
    private void OnEnable()
    {
        ScoreManager.Instance._initializeTest += InitializeTest;
    }
    private void OnDisable()
    {
        ScoreManager.Instance._initializeTest -= InitializeTest;
    }
    public void InitializeTest()
    {
        Initialize();
    }

}
