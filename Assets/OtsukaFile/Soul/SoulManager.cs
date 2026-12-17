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
    [SerializeField, Header("ゲーム開始時の保持量"), Range(0, 9999)] int _initialSoul = 1000;
    private bool _ended;
    public int CurrentSoul => _currentSoul;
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
    /// 獲得魂量通知
    /// </summary>
    public event System.Action<int> OnSoulAcquired;
    /// <summary>
    /// 契約更新時通知
    /// </summary>
    public event System.Action<int> OnSoulChanged;

    //↓ゲーム開始管理側から呼び出す
    public void GameStart()
    {
        Instance = this;
        Initialize(_initialSoul);
    }
    private void Awake()
    {
        GameStart();
    }

    /// <summary>
    /// 魂を加算、減算する際に呼び出すメソッド
    /// </summary>
    /// <param name="amount">獲得魂量</param>
    public void AddSoul(int amount)
    {
        if (_ended) return;
        _currentSoul = Mathf.Clamp(_currentSoul + amount, 0, 9999);
        if (amount >= 1)
        {
            //獲得時
            OnSoulAcquired?.Invoke(amount);
            OnSoulChanged?.Invoke(_currentSoul);
            Debug.Log("現在魂" + CurrentSoul);
        }
        else
        {
            //消費時
        }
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
    /// <param name="cost">消費にかかるコスト</param>
    /// <returns></returns>
    public bool TryConsumeSoul(int cost)
    {
        if(!_ended && cost >= 0 && _currentSoul >= cost)
        {
            AddSoul(-cost);

            OnSoulChanged?.Invoke(_currentSoul);
            Debug.Log(CurrentSoul);
            return true;
        }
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
        if (!_ended && cost >= 0 && _currentSoul >= cost)
        {
            AddSoul(-cost);
            MultiPilerSoul(remainingSoulRate);
            OnSoulChanged?.Invoke(_currentSoul);
            Debug.Log(CurrentSoul);
            return true;
        }
        else
            return false;
    }
    /// <summary>
    /// 保持量初期化
    /// </summary>
    /// <param name="initialSoulAmount">保持魂初期値</param>
    public void Initialize(int initialSoulAmount = 1000)
    {
        _ended = false;
        _currentSoul = initialSoulAmount;
    }
    /// <summary>終了直前に発生した魂が後から到着しても獲得・得点を通知しない。</summary>
    public void EndPlay()
    {
        _ended = true;
    }
    //テスト用
    public void TestTryConsumeSoul()
    {
        TryConsumeSoul(_cost);
    }
    public void TestTryPayContract()
    {
        TryPayContract(_cost, 0.8f);
    }

}
