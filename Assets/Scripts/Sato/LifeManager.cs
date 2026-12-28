using System;
using UnityEngine;

public class LifeManager : MonoBehaviour
{
    private const int InitialLives = 2;

    public int RemainingLives { get; private set; }

    public event Action<int> OnLifeChanged;
    public event Action OnGameOver;

    private void Awake()
    {
        RemainingLives = InitialLives;
    }

    // 既存の残機は「今の1ライフを除いた数」。残機0での超強化を維持する。
    public int MaxLife { get; private set; } = InitialLives + 1;
    public bool IsDead { get; private set; }
    /// <summary>試練の練習用。trueの間はダメージを受けても減らない。</summary>
    internal bool Unlimited { get; set; }
    public int Life => IsDead ? 0 : RemainingLives + 1;

    public void Configure(int life, int maximum)
    {
        MaxLife = Mathf.Max(1, maximum);
        IsDead = false;
        RemainingLives = Mathf.Clamp(life, 1, MaxLife) - 1;
        OnLifeChanged?.Invoke(RemainingLives);
    }

    public void Recover()
    {
        if (IsDead || Life >= MaxLife) return;
        RemainingLives++;
        OnLifeChanged?.Invoke(RemainingLives);
    }

    // ダメージを受けたとき
    public void TakeDamage()
    {
        if (IsDead || Unlimited) return;
        if (RemainingLives <= 0)
        {
            IsDead = true;
            OnGameOver?.Invoke();
            return;
        }

        RemainingLives--;

        OnLifeChanged?.Invoke(RemainingLives);

        Debug.Log("残機：" + RemainingLives);
    }
}
