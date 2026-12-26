using UnityEngine;
using Yamamoto.Integration;

/// <summary>プレイごとの連続撃破数と、魂の生成時に確定する倍率を管理する。</summary>
public class ComboManager : MonoBehaviour
{
    [SerializeField, Header("コンボ数")] private int _comboCount;
    [SerializeField, Header("倍率の上昇幅")] private float _comboAddPiler = 0.1f;
    [SerializeField, Header("コンボ制限時間")] private float _comboMaxTimer = 5f;
    private GameBalanceSettings _settings;
    private double _lastKill;

    public int ComboCount => _comboCount;
    public float ComboAddPiler => _comboAddPiler;
    public float ComboMaxTimer => _comboMaxTimer;
    public float ComboTimer => _comboCount == 0 ? 0f : Mathf.Max(0f, (float)(Time.timeAsDouble - _lastKill));
    public int HudThreshold => _settings ? Mathf.Clamp(_settings.comboHudThreshold, 1, 9999) : 2;
    private bool Available => !_settings || _settings.comboEnabled;
    public float Multiplier
    {
        get
        {
            // 物理イベントがこのフレームのUpdateより先に届く場合も期限を確認する。
            UpdateComboTimer();
            float max = _settings ? Mathf.Max(1f, _settings.comboMaxMultiplier) : 3f;
            return Mathf.Min(max, 1f + Mathf.Max(0, _comboCount - 1) * _comboAddPiler);
        }
    }

    public void Bind(GameBalanceSettings settings)
    {
        _settings = settings;
        _comboMaxTimer = Mathf.Max(0.1f, settings.comboSeconds);
        _comboAddPiler = Mathf.Max(0f, settings.comboStep);
        Initialize();
    }

    private void Update() => UpdateComboTimer();
    public void Initialize() => MissCombo();
    public void AddComboCount(int comboCountAdd) => SetComboCount(_comboCount + comboCountAdd);
    public void AddComboPiler(float addPiler) => SetComboAddPiler(_comboAddPiler + addPiler);
    public void ComboTimeReset() => _lastKill = Time.timeAsDouble;

    public void SuccesCombo(int comboCountAdd = 1)
    {
        UpdateComboTimer();
        if (!Available) return;
        AddComboCount(comboCountAdd);
        ComboTimeReset();
    }

    public void UpdateComboTimer()
    {
        if (_comboCount > 0 && (!Available || ComboTimer >= _comboMaxTimer)) MissCombo();
    }

    public void MissCombo()
    {
        _comboCount = 0;
        ComboTimeReset();
    }

    public void SetComboCount(int comboCount)
    {
        if (_comboCount == 0) ComboTimeReset();
        _comboCount = Available ? Mathf.Clamp(comboCount, 0, 9999) : 0;
    }

    public void SetComboAddPiler(float comboAddPiler) => _comboAddPiler = Mathf.Max(0f, comboAddPiler);
    public void SetComboTimer(float comboTimer) => _lastKill = Time.timeAsDouble - Mathf.Max(0f, comboTimer);

    // 小数点以下の切り捨てを保ち、倍率が浮動小数点の誤差で僅かに小さくなるのを防ぐ。
    public static int Reward(int total, float multiplier) => (int)(total * (decimal)multiplier);
}
