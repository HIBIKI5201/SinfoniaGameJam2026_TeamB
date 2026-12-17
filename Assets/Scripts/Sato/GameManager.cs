using System;
using UnityEngine;
using Yamamoto.Player;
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

    private PlayerShooter shooter;

    public GameState CurrentState { get; private set; }

    // ゲーム状態が変わったときに通知する
    public event Action<GameState> OnStateChanged;

    private void Awake()
    {
        ResultData.Reset();
        CurrentState = GameState.Title;
        // 魂はSoulManager.Awake、スコアはScoreManager.OnEnableで初期化される。
    }

    private void OnEnable()
    {
        lifeManager.OnGameOver += HandleGameOver;
        gameTimer.OnTimeLimitReached += HandleTimeLimitReached;
        if (shooter != null) shooter.ResolveContracts += ResolveContracts;
    }

    private void OnDisable()
    {
        if (lifeManager != null) lifeManager.OnGameOver -= HandleGameOver;
        if (gameTimer != null) gameTimer.OnTimeLimitReached -= HandleTimeLimitReached;
        if (shooter != null) shooter.ResolveContracts -= ResolveContracts;
    }

    // 本編統合側から、同じSoulManagerを使う射撃担当を開始前に渡す。
    public void BindShooter(PlayerShooter player)
    {
        if (shooter != null) shooter.ResolveContracts -= ResolveContracts;
        shooter = player;
        if (isActiveAndEnabled && shooter != null) shooter.ResolveContracts += ResolveContracts;
    }

    private void ResolveContracts(SoulManager souls)
    {
        if (souls == soulManager) gameTimer.CheckTimeEvents();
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

    // ゲーム開始
    public void StartGame()
    {
        if (CurrentState != GameState.Title) return;

        ChangeState(GameState.Playing);
        if (CurrentState == GameState.Playing) gameTimer.StartTimer();
    }

    // ゲーム終了
    public void EndGame(bool isClear)
    {
        if (CurrentState != GameState.Playing) return;

        gameTimer.StopTimer();
        soulManager.EndPlay();
        if (shooter != null) shooter.EndPlay();

        // リザルト画面に渡すデータ
        ResultData.IsClear = isClear;

        ResultData.RemainingTime =
            Mathf.Max(0f, GameTimer.TimeLimit - gameTimer.ElapsedTimeSeconds);

        ResultData.RemainingLife = lifeManager.RemainingLives;

        ResultData.ContractSuccessCount = contractManager.CompletedContractCount;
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
}
