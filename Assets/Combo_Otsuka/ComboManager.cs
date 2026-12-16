using UnityEngine;
using static EnemyData;

public class ComboManager : MonoBehaviour
{
    /// <summary>
    /// コンボ数を保持します。
    /// </summary>
    [SerializeField, Header("コンボ数")]
    private int _comboCount = 0;
    /// <summary>
    /// コンボ加算倍率。   
    /// </summary>
    [SerializeField, Header("コンボ加算倍率")]
    private float _comboAddPiler = 0f;
    /// <summary>
    /// コンボタイマーを保持します。
    /// </summary>
    [SerializeField, Header("コンボタイマー")]
    private float _comboTimer = 0f;
    /// <summary>
    /// コンボが継続可能な最大時間。
    /// </summary>
    [SerializeField, Header("コンボ制限時間")]
    private float _comboMaxTimer;

    private bool _isComboActive = false;

    public int ComboCount => _comboCount;
    public float ComboAddPiler => _comboAddPiler;
    public float ComboTimer => _comboTimer;
    public float ComboMaxTimer => _comboMaxTimer;

    private void Update()
    {
        UpdateComboTimer();
    }

    /// <summary>
    /// コンボ数を加算するメソッド
    /// </summary>
    /// <param name="comboCountAdd"></param>
    public void AddComboCount(int comboCountAdd)
    {
        if(!_isComboActive)
        {
            _isComboActive = true;
        }
        _comboCount = Mathf.Clamp(_comboCount + comboCountAdd, 0, 9999);
    }

    /// <summary>
    /// 初期化
    /// </summary>
    public void Initialize()
    {
        _comboCount = 0;
    }

    /// <summary>
    /// コンボ倍率追加
    /// </summary>
    /// <param name="addPiler"></param>
    public void AddComboPiler(float addPiler)
    {
        _comboAddPiler += addPiler;
    }

    /// <summary>
    /// コンボ制限時間のリセット
    /// </summary>
    public void ComboTimeReset()
    {
        _comboTimer = 0f;
    }

    /// <summary>
    /// コンボ成功時の処理
    /// </summary>
    /// <param name="comboCountAdd">追加コンボ数(基本１)</param>
    public void SuccesCombo(int comboCountAdd = 1)
    {
        AddComboCount(comboCountAdd);
        ComboTimeReset();
        Debug.Log($"コンボ数：{_comboCount}");
    }

    /// <summary>
    ///コンボ制限時間の更新
    /// </summary>
    public void UpdateComboTimer()
    {
        Debug.Log($"タイマー: {_comboTimer}");
        if (_comboTimer < _comboMaxTimer && _isComboActive)
        {
            _comboTimer += Time.deltaTime;
            Debug.Log($"{_comboTimer}");
        }
    }

    /// <summary>
    /// コンボのタイムアウト時の処理
    /// </summary>
    public void MissCombo()
    {
        _isComboActive = false;
        _comboCount = 0;
    }

    //セッター
    public void SetComboCount(int comboCount)
    {
        _comboCount = comboCount;
    }
    public void SetComboAddPiler(float comboAddPiler)
    {
        _comboAddPiler = comboAddPiler;
    }
    public void SetComboTimer(float comboTimer)
    {
        _comboTimer = comboTimer;
    }
}
