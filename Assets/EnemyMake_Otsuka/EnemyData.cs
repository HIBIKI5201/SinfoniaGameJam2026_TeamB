using UnityEngine;

public class EnemyData : MonoBehaviour
{
    public enum EnemyState
    {
        DisActive,
        Move,
        PlayerChase
    }
    /// <summary>敵の現在Hp </summary>
    [SerializeField, Header("現在HP")] 
    private float _currentHP;
    /// <summary>敵の初期Hpかつ最大HP </summary>
    [SerializeField, Header("初期HP& 最大HP")]
    private float _initialHP;

    /// <summary>敵の現在攻撃力 </summary>
    [SerializeField, Header("攻撃力")] 
    private float _currentPower;
    /// <summary>敵の初期攻撃力 </summary>
    [SerializeField, Header("初期攻撃力")]
    private float _initialPower;

    /// <summary> 敵の現在速度 </summary>
    [SerializeField, Header("現在速度")]
    private float _currentSpeed;
    /// <summary> 敵の初期速度 </summary>
    [SerializeField, Header("初期速度")]
    private float _initialSpeed; 

    /// <summary>敵の取得魂量 </summary>
    [SerializeField, Header("魂の取得量")]
    private float _soulAmount;
    /// <summary>魂の初期量 </summary>
    [SerializeField, Header("魂の初期量")]
    private float _initialSoulAmount;
    [SerializeField, Header("魂の個数")]
    private int _soulCount;
    /// <summary>魂の初期量 </summary>
    [SerializeField, Header("魂の個数初期量")]
    private int _initialSoulCount;

    /// <summary>敵の状態 </summary>
    [SerializeField, Header("敵の状態")]
    private EnemyState _enemyState;
    /// <summary>敵の状態 </summary>
    [SerializeField, Header("敵の初期状態")]
    private EnemyState _initialState = EnemyState.DisActive;
    /// <summary>敵が撃破済みかどうか </summary>
    [SerializeField, Header("敵の死ぬか生きるか")]
    private bool _isDead = false;

    /// <summary>敵の攻撃力（テスト） </summary>
    [SerializeField, Header("敵攻撃力(テスト)")]
    private float _damageTest;

    public float SoulAmount => _soulAmount;
    public int SoulCount => _soulCount;
    public float CurrentHP => _currentHP;
    public float CurrentPower => _currentPower;
    public float CurrentSpeed => _currentSpeed;
    public EnemyState CurrentEnemyState => _enemyState;
    public bool IsDead => _isDead;
    /// <summary>テスト</summary>
    public float DamageTest => _damageTest;


    /// <summary>
    /// まとめて初期化
    /// </summary>
    public void EnemyInitialized()
    {
        _currentHP = _initialHP;
        _currentPower = _initialPower;
        _currentSpeed = _initialSpeed;
        _enemyState = _initialState;
        _soulAmount = _initialSoulAmount;
    }

    //セッター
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
    public void SetCurrentState(EnemyState currentState)
    {
        _enemyState = currentState;
    }
    public void SetSoulAmount(float soulAmount)
    {
        _soulAmount = soulAmount;
    }
    public void SetSoulCount(int soulCount)
    {
        _soulCount = soulCount;
    }

    /// <summary>
    ///敵のHP変動の汎用メソッド
    /// </summary>
    /// <param name="helthAmount">変動値</param>
    public void ChangeHealth(float helthAmount)
    {
        _currentHP = Mathf.Clamp(_currentHP + helthAmount, 0, _initialHP);
    }

    /// <summary>
    /// 敵がダメージを受けるときのメソッド
    /// </summary>
    /// <param name="damage">ダメージ量</param>
    /// <param name="combo">コンボ数</param>
    public void TakeDamage(float damage, float combo)
    {
        ChangeHealth(-damage);
        Debug.Log($"被ダメージ{damage}敵HP{_currentHP}");
        if (_currentHP <= 0)
        {
            Death(combo);
        }
    }

    /// <summary>
    ///敵死亡処理
    /// </summary>
    /// <param name="combo">コンボ数</param>
    public void Death(float combo)
    {
        if(!_isDead)
        {
            SoulSpawner.Instance.SpawnSoulsObjectPool(transform.position, ReturnSoulAmount(combo), SoulCount);
            _isDead = true;
            gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 元魂量、コンボを基に魂量を算出し、返すメソッド
    /// </summary>
    /// <param name="combo">コンボ量</param>
    public int ReturnSoulAmount(float combo)
    {
        return Mathf.FloorToInt(_soulAmount * combo);
    }
}
