using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements.Experimental;

public class SoulManager : MonoBehaviour
{
    static SoulManager Instance;
    /// <summary>
    /// 現在スコア（残弾数）
    /// </summary>
   [SerializeField, Header("現在魂（残弾数）")] int _currentSoul;
    public int CurrentSoul => _currentSoul;

    [SerializeField, Header("現在スコアUI（テスト用）")] TextMeshProUGUI _text;
    /// <summary>
    /// スコア超過時の割引き倍率
    /// </summary>
    [SerializeField,Header("スコア割引倍率")]float _scorePile;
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
        Initialize();
    }
    /// <summary>
    /// 魂を追加する際に呼び出すメソッド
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
    public void MultiPilerSoul(float multiPiler)
    {
        _currentSoul = Mathf.Clamp(_currentSoul * (int)multiPiler, 0, 9999);
    }
    public bool TryConsumeSoul(int cost)
    {
        //指定の値魂を渡せればtrue、渡せなければfalse
        if(_currentSoul + cost >= 1)
            return true;
        else
            return false;
    }
    public bool TryPayContract(int cost, float remainingRate)
    {
        //保持量を判定し、成功時のみ必要量の消費と残存倍率の適用をまとめて行う
        if (_currentSoul + cost >= 1)
        {
            AddSoul(-cost);
            MultiPilerSoul(remainingRate);
            return true;
        }
        else
            return false;
    }
    public void Initialize(int initialSoul = 100)
    {
        //保持量初期化
        _currentSoul = initialSoul;
    }
}
