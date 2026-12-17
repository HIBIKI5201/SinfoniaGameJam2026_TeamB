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

    // ダメージを受けたとき
    public void TakeDamage()
    {
        if (RemainingLives <= 0)
        {
            OnGameOver?.Invoke();
            return;
        }

        RemainingLives--;

        OnLifeChanged?.Invoke(RemainingLives);

        Debug.Log("残機：" + RemainingLives);
    }
}
