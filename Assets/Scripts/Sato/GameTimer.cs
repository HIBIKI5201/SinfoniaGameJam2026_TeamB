using System;
using UnityEngine;

// 射撃側（230）の契約精算後、プレイヤーのいないシーンでも同じフレームで判定する。
[DefaultExecutionOrder(240)]
public class GameTimer : MonoBehaviour
{
    public const float TimeLimit = 360f;
    private const float ContractInterval = 120f;

    public float ElapsedTimeSeconds { get; private set; }

    public event Action<float> OnTimeChanged;
    public event Action OnTimeLimitReached;
    public event Action<int> OnContractTimeReached;

    private bool _isRunning;
    private bool _hasReachedTimeLimit;
    private int _nextContractNumber = 1;

    public void StartTimer()
    {
        ElapsedTimeSeconds = 0f;
        _isRunning = true;
        _hasReachedTimeLimit = false;
        _nextContractNumber = 1;

        OnTimeChanged?.Invoke(ElapsedTimeSeconds);
    }

    public void StopTimer()
    {
        _isRunning = false;
    }

    private void Update()
    {
        Advance(Time.deltaTime);
    }

    internal void Advance(float seconds)
    {
        if (!_isRunning || Time.timeScale == 0f || seconds <= 0f) return;

        ElapsedTimeSeconds = Mathf.Min(TimeLimit, ElapsedTimeSeconds + seconds);
        OnTimeChanged?.Invoke(ElapsedTimeSeconds);
    }

    private void LateUpdate()
    {
        CheckTimeEvents();
    }

    internal void CheckTimeEvents()
    {
        if (!_isRunning || Time.timeScale == 0f) return;

        while (_nextContractNumber <= 3 &&
               ElapsedTimeSeconds >= ContractInterval * _nextContractNumber)
        {
            int number = _nextContractNumber++;
            OnContractTimeReached?.Invoke(number);

            if (!_isRunning) return;
        }

        if (!_hasReachedTimeLimit &&
            ElapsedTimeSeconds >= TimeLimit)
        {
            _hasReachedTimeLimit = true;
            _isRunning = false;
            OnTimeLimitReached?.Invoke();
        }
    }
}
