using UnityEngine;

public class Soul : MonoBehaviour
{
    public enum SoulState
    {
        Floating,
        Absorption,
    }
    /// <summary>
    /// 魂一個の獲得量
    /// </summary>
    [SerializeField, Header("魂一個の獲得量")] 
    private int _amount;
    /// <summary>
    /// 獲得量の初期値。
    /// </summary>
    [SerializeField, Header("獲得量初期値")]
    private int _initializeAmount;
    /// <summary>
    /// 魂の移動状態
    /// </summary>
    [SerializeField, Header("魂の状態")]
    private SoulState _soulStateEnum;

    public int Amount => _amount;
    public SoulState SoulStateEnum => _soulStateEnum;

    /// <summary>
    /// 獲得魂量初期化
    /// </summary>
    /// <param name="intitialSoul"></param>
    public void Initialize(int intitialSoul)
    {
        _amount = intitialSoul;
    }
    /// <summary>
    /// 魂吸収時の処理
    /// </summary>
    public void Disabled()
    {
        // 契約直前の回収と到着通知が重なっても先にプールに戻す。
        if (!gameObject.activeSelf || SoulManager.Instance == null) return;
        int amount = _amount;
        _soulStateEnum = SoulState.Floating;
        gameObject.SetActive(false);
        SoulManager.Instance.AddSoul(amount);
    }
    /// <summary>
    /// SoulStateのセッター
    /// </summary>
    /// <param name="state">セットするステート</param>
    public void SetSoulState(SoulState state)
    {
        _soulStateEnum = state;
    }
}
