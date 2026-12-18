using System;
using UnityEngine;

// 射撃側（230）の契約精算後、プレイヤーのいないシーンでも同じフレームで判定する。
[DefaultExecutionOrder(240)]
public class GameTimer : MonoBehaviour
{
    public const float TimeLimit = 180f;
    public float Interval { get; private set; } = 60f;
    public int RequiredContracts { get; private set; } = 3;
    public float Duration => Interval * RequiredContracts;
    public float UntilNext => Mathf.Max(0, Interval * _nextContractNumber - ElapsedTimeSeconds);
    private double _elapsed;

    public void Configure(int seconds, int count)
    {
        Interval = Mathf.Max(1, seconds);
        RequiredContracts = Mathf.Max(1, count);
    }

    public float ElapsedTimeSeconds { get; private set; }

    public event Action<float> OnTimeChanged;
    public event Action OnTimeLimitReached;
    public event Action<int> OnContractTimeReached;

    private bool _isRunning;
    private bool _hasReachedTimeLimit;
    private int _nextContractNumber = 1;

    public void StartTimer()
    {
        _elapsed = 0;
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

        // 契約までの小さなフレーム誤差を積み重ねない。
        _elapsed = Math.Min(Duration, _elapsed + seconds);
        ElapsedTimeSeconds = (float)_elapsed;
        OnTimeChanged?.Invoke(ElapsedTimeSeconds);
    }

    private void LateUpdate()
    {
        CheckTimeEvents();
    }

    internal void CheckTimeEvents()
    {
        if (!_isRunning || Time.timeScale == 0f) return;

        while (_nextContractNumber <= RequiredContracts &&
               ElapsedTimeSeconds >= Interval * _nextContractNumber)
        {
            int number = _nextContractNumber++;
            OnContractTimeReached?.Invoke(number);

            if (!_isRunning) return;
        }

        if (!_hasReachedTimeLimit &&
            ElapsedTimeSeconds >= Duration)
        {
            _hasReachedTimeLimit = true;
            _isRunning = false;
            OnTimeLimitReached?.Invoke();
        }
    }
}
