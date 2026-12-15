using UnityEngine;

public class EnemyData : MonoBehaviour
{
    /// <summary>
    /// 敵の現在Hp
    /// </summary>
    [SerializeField, Header("現在HP")] private float _currentHP;
    public float CurrentHP => _currentHP;
    [SerializeField, Header("初期HP")] private float _initialHP;
    /// <summary>
    /// 敵の現在攻撃力
    /// </summary>
    [SerializeField, Header("攻撃力")] private float _currentPower;
    public float CurrentPower => _currentPower;
    [SerializeField, Header("初期攻撃力")] private float _initialPower;
    /// <summary>
    /// 敵の現在速度
    /// </summary>
    [SerializeField, Header("現在速度")] private float _currentSpeed;
    public float CurrentSpeed => _currentSpeed;
    [SerializeField, Header("初期速度")] private float _initialSpeed;

    public void EnemyInitialized()
    {
        _currentHP = _initialHP;
        _currentPower = _initialPower;
        _currentSpeed = _initialSpeed;
    }
    public void SetCurrentHP(float currentHP)
    {
        _currentHP = currentHP;
    }
    public void SetCurrentPower(float currentPower)
    {
        _currentPower = currentPower;
    }
    public void SetCurrentSpeed(float currentSpeed)
    {
        _currentSpeed = currentSpeed;
    }
}
