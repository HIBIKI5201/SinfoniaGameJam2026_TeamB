
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum GameState
{
    Title,
    Playing,
    Clear,
    GameOver
}

public class GameManager : MonoBehaviour
{
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private SoulManager soulManager;
    [SerializeField] private ContractManager contractManager;
    [SerializeField] private LifeManager lifeManager;
    [SerializeField] private GameTimer gameTimer;

    public GameState CurrentState { get; private set; }

    // ゲーム状態が変わったときに通知する
    public event Action<GameState> OnStateChanged;

    private void Awake()
    {
        CurrentState = GameState.Title;

        lifeManager.OnGameOver += HandleGameOver;
        gameTimer.OnTimeLimitReached += HandleTimeLimitReached;

        // Soulとスコアを初期化
        soulManager.GameStart();
        scoreManager.GameStart();
    }

    private void HandleGameOver()
    {
        EndGame(false);
    }

    private void HandleTimeLimitReached()
    {
        if (contractManager.CompletedContractCount >= 3)
        {
            EndGame(true);
        }
        else
        {
            EndGame(false);
        }
    }

    // 魂獲得テストを有効化
    public void EnableSoulTest()
    {
        soulManager.EnableSoulTest();
    }

    // ゲーム開始
    public void StartGame()
    {
        if (CurrentState != GameState.Title) return;

        ChangeState(GameState.Playing);
        gameTimer.StartTimer();
    }

    // ゲーム終了
    public void EndGame(bool isClear)
    {
        if (CurrentState != GameState.Playing) return;

        gameTimer.StopTimer();

        // リザルト画面に渡すデータ
        ResultData.IsClear = isClear;

        ResultData.RemainingTime =
            Mathf.Max(0f, 360f - gameTimer.ElapsedTimeSeconds);

        ResultData.RemainingLife = lifeManager.RemainingLives;

        ResultData.TotalScore = scoreManager.TotalScore;

        ChangeState(isClear ? GameState.Clear : GameState.GameOver);

        SceneManager.LoadScene("ResultScene");
    }

    // 状態変更
    private void ChangeState(GameState newState)
    {
        CurrentState = newState;
        OnStateChanged?.Invoke(CurrentState);

        Debug.Log("Game State: " + CurrentState);
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        // Cキー：クリア（テスト用）
        if (Keyboard.current.cKey.wasPressedThisFrame)
        {
            EndGame(true);
        }

        // Gキー：ゲームオーバー（テスト用）
        if (Keyboard.current.gKey.wasPressedThisFrame)
        {
            EndGame(false);
        }
    }
}
