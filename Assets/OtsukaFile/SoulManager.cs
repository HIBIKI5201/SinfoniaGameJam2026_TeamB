
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class SoulManager : MonoBehaviour
{
    private bool canTestAddSoul = false;

    public static SoulManager Instance;

    [SerializeField, Header("現在魂（残弾数）")]
    private int _currentSoul;

    public int CurrentSoul => _currentSoul;

    [SerializeField, Header("スコア割引倍率")]
    private float _scoreMultiPiler;

    [SerializeField, Header("契約必要コスト")]
    private int _cost;

    public int Cost => _cost;

    // 魂獲得通知
    public event System.Action<int> OnSoulAcquired;

    // 魂変更通知
    public event System.Action<int> OnSoulChanged;

    // ゲーム開始時の初期化
    public void GameStart()
    {
        Instance = this;
        Initialize();
    }

    private void Awake()
    {
        GameStart();
    }

    // 魂の加算・減算
    public void AddSoul(int amount)
    {
        _currentSoul = Mathf.Clamp(_currentSoul + amount, 0, 9999);

        if (amount >= 1)
        {
            OnSoulAcquired?.Invoke(amount);
            OnSoulChanged?.Invoke(_currentSoul);

            Debug.Log("現在魂：" + CurrentSoul);
        }
    }

    // 契約コスト変更
    public void ChangeCost(int amount)
    {
        _cost = amount;
    }

    // 契約後の残存魂倍率計算
    public void MultiPilerSoul(float multiPiler)
    {
        _currentSoul = Mathf.Clamp(
            Mathf.FloorToInt(_currentSoul * multiPiler),
            0,
            9999
        );
    }

    // 魂を消費できるか判定
    public bool TryConsumeSoul(int cost)
    {
        if (_currentSoul - cost >= 0)
        {
            AddSoul(-cost);
            OnSoulChanged?.Invoke(_currentSoul);

            Debug.Log(CurrentSoul);
            return true;
        }

        return false;
    }

    // 契約の支払い
    public bool TryPayContract(int cost, float remainingSoulRate)
    {
        if (_currentSoul - cost >= 0)
        {
            AddSoul(-cost);
            MultiPilerSoul(remainingSoulRate);

            OnSoulChanged?.Invoke(_currentSoul);

            Debug.Log(CurrentSoul);
            return true;
        }

        return false;
    }

    // 魂の初期化
    public void Initialize(int initialSoulAmount = 100)
    {
        _currentSoul = initialSoulAmount;
    }
    // 魂を0にリセット
    public void ResetSoul()
    {
        _currentSoul = 0;
        OnSoulChanged?.Invoke(_currentSoul);

        Debug.Log("契約更新完了！魂を0にリセット");
    }
    // テスト用：魂消費
    public void TestTryConsumeSoul()
    {
        TryConsumeSoul(_cost);
    }

    // テスト用：契約支払い
    public void TestTryPayContract()
    {
        TryPayContract(_cost, 0.8f);
    }

    // カウントダウン終了後に呼び出す
    public void EnableSoulTest()
    {
        canTestAddSoul = true;
        Debug.Log("魂獲得テストが有効になりました");
    }

    // Uキーで魂+100
    private void Update()
    {
        if (!canTestAddSoul) return;
        if (Keyboard.current == null) return;

        if (Keyboard.current.uKey.wasPressedThisFrame)
        {
            AddSoul(100);
            Debug.Log("魂獲得テスト：+100");
        }
    }
}
