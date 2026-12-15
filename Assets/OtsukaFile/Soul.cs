using UnityEngine;

public class Soul : MonoBehaviour
{
    public enum SoulState
    {
        None,
        Floating,
        Absorption,
    }
    /// <summary>
    /// 魂の速さ
    /// </summary>
    [SerializeField, Header("速さ")]
    private float _speed;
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
    /// <summary>
    /// 吸い込まれる目的地
    /// </summary>
    Transform _absorption;

    public float Speed => _speed;
    public int Amount => _amount;
    public Transform Absorption => _absorption;
    public SoulState SoulStateEnum => _soulStateEnum;
    private void Awake()
    {
        Initialize(_initializeAmount);
    }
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
    public void Disabled(Transform absorption)
    {
        if(_soulStateEnum == SoulState.Floating)
        {
            _soulStateEnum = SoulState.Absorption;
            _absorption = absorption;
        }
        else if(_soulStateEnum == SoulState.Absorption)
        {
            SoulManager.Instance.AddSoul(_amount);
            gameObject.SetActive(false);
        }
    }
}
