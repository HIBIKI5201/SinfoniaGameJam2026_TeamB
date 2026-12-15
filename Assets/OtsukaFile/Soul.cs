using UnityEngine;

public class Soul : MonoBehaviour
{
    [SerializeField, Header("魂一個の獲得量")] int _amount;
    public int Amount => _amount;
    [SerializeField, Header("獲得量初期値")] int _initializeAmount;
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
    public void Disabled()
    {
        SoulManager.Instance.AddSoul(_amount);
        gameObject.SetActive(false);
    }
}
