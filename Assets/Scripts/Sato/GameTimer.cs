
using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameTimer : MonoBehaviour
{
    private const float TimeLimit = 360f;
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

    // テスト用：60秒進める
    public void TestAdvanceOneMinute()
    {
        if (!_isRunning) return;

        ElapsedTimeSeconds += 60f;
        OnTimeChanged?.Invoke(ElapsedTimeSeconds);

        CheckTimeEvents();
    }

    private void Update()
    {
        if (!_isRunning) return;

        ElapsedTimeSeconds += Time.deltaTime;
        OnTimeChanged?.Invoke(ElapsedTimeSeconds);

        CheckTimeEvents();

        // Iキーで1分進める（テスト用）
        if (Keyboard.current != null &&
            Keyboard.current.iKey.wasPressedThisFrame)
        {
            TestAdvanceOneMinute();
        }
    }

    private void CheckTimeEvents()
    {
        while (_nextContractNumber <= 3 &&
               ElapsedTimeSeconds >= ContractInterval * _nextContractNumber)
        {
            OnContractTimeReached?.Invoke(_nextContractNumber);
            _nextContractNumber++;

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
