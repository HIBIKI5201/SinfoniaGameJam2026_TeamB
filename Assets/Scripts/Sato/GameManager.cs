using System;
using UnityEngine;
using Yamamoto.Player;
using Yamamoto.Integration;
using UnityEngine.SceneManagement;

public enum GameState
{
    Title,
    Playing,
    Clear,
    GameOver
}

[DefaultExecutionOrder(500)]
public class GameManager : MonoBehaviour
{
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private SoulManager soulManager;
    [SerializeField] private ContractManager contractManager;
    [SerializeField] private LifeManager lifeManager;
    [SerializeField] private GameTimer gameTimer;

    private PlayerShooter shooter;
    public Difficulty Difficulty { get; private set; } = Difficulty.Normal;
    public void SetDifficulty(Difficulty difficulty) => Difficulty = difficulty;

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
        if (souls != soulManager) return;
        gameTimer.CheckTimeEvents();
        // ボス戦では、同じフレームの撃破を優先するため、フレームの終わりまで待つ。
        if (_pending != DefeatReason.None && !InBossBattle) EndGame(false);
    }

    private DefeatReason _pending;
    /// <summary>敗北が予約され、このフレームの終わりに確定する状態。</summary>
    public bool DefeatPending => _pending != DefeatReason.None;

    // 物理更新の被弾と最終契約が同フレームなら、射撃前の契約精算まで敗北を保留。
    public void RequestDefeat(DefeatReason reason)
    {
        if (CurrentState != GameState.Playing || _pending != DefeatReason.None) return;
        _pending = reason;
    }

    private void LateUpdate()
    {
        if (_pending == DefeatReason.None) return;
        if (!InBossBattle)
        {
            EndGame(false);
            return;
        }
        // 契約はもう果たしているので、ゲームオーバーにはせず撤退する。
        var reason = _pending;
        _pending = DefeatReason.None;
        BossBattleLost?.Invoke(reason);
    }

    /// <summary>最後の契約の後、ボス戦をしている間か。状態は Playing のまま続く。</summary>
    public bool InBossBattle { get; private set; }
    /// <summary>最後の契約が成立したときに呼ぶ。ボス戦を始められたらtrueを返す。試練では入れない。</summary>
    internal Func<bool> BeginBossBattle { get; set; }
    /// <summary>ボス戦の途中で、ライフ切れか復帰不能になったとき。</summary>
    internal event Action<DefeatReason> BossBattleLost;
    private bool _contractsFinished;

    /// <summary>最後の契約が成立したときの、ただ1つの入口。ContractManagerと時間切れの両方がここを通る。</summary>
    internal void FinishContracts()
    {
        if (CurrentState != GameState.Playing || _contractsFinished) return;
        _contractsFinished = true;
        if (BeginBossBattle == null || !BeginBossBattle())
        {
            EndGame(true);
            return;
        }
        InBossBattle = true;
        gameTimer.StopTimer();
        // 致死の被弾と同時に払えていたら、契約を優先してライフ1で始める。
        _pending = DefeatReason.None;
        if (lifeManager.IsDead) lifeManager.Configure(1, lifeManager.MaxLife);
    }

    private void HandleGameOver()
    {
        RequestDefeat(DefeatReason.Life);
    }

    private void HandleTimeLimitReached()
    {
        if (contractManager.CompletedContractCount >= gameTimer.RequiredContracts)
        {
            FinishContracts();
        }
        else
        {
            RequestDefeat(DefeatReason.Contract);
        }
    }

    // ゲーム開始
    public void StartGame()
    {
        if (CurrentState != GameState.Title) return;

        _contractsFinished = InBossBattle = false;
        ChangeState(GameState.Playing);
        if (CurrentState == GameState.Playing) gameTimer.StartTimer();
    }

    /// <summary>試練用。trueの間は終了してもリザルト画面へ移らない。</summary>
    internal bool StaysInScene { get; set; }

    /// <summary>試練用。勝敗を付けずに止め、もう一度StartGameできる状態に戻す。</summary>
    internal void ReturnToTitle()
    {
        gameTimer.StopTimer();
        _pending = DefeatReason.None;
        ResultData.Reset();
        if (CurrentState != GameState.Title) ChangeState(GameState.Title);
    }

    /// <summary>画面がもう暗いか。trueなら、帰還の声を出さずにリザルトへ移る。</summary>
    internal bool IsScreenBlack { get; set; }

    // ゲーム終了
    public void EndGame(bool isClear)
    {
        if (CurrentState != GameState.Playing) return;

        gameTimer.StopTimer();
        soulManager.EndPlay();
        if (shooter != null) shooter.EndPlay();

        // リザルト画面に渡すデータ
        ResultData.Reason = isClear ? DefeatReason.None :
            (_pending == DefeatReason.None ? DefeatReason.Life : _pending);
        ResultData.Shortage = isClear ? 0 : contractManager.Shortage;
        ResultData.IsClear = isClear;

        ResultData.RemainingTime =
            Mathf.Max(0f, gameTimer.Duration - gameTimer.ElapsedTimeSeconds);

        ResultData.RemainingLife = lifeManager.RemainingLives;

        ResultData.ContractSuccessCount = contractManager.CompletedContractCount;
        ResultData.TotalScore = scoreManager.TotalScore;
        ResultData.Difficulty = Difficulty;
        ResultData.ElapsedTime = gameTimer.ElapsedTimeSeconds;
        ResultData.RequiredContracts = gameTimer.RequiredContracts;

        ChangeState(isClear ? GameState.Clear : GameState.GameOver);

        if (StaysInScene) return;
        // クリアのときだけ、帰還の演出をはさんでから移る。
        if (isClear) ReturnInterlude.Play("ResultScene", IsScreenBlack);
        else SceneManager.LoadScene("ResultScene");
    }

    // 状態変更
    private void ChangeState(GameState newState)
    {
        CurrentState = newState;
        OnStateChanged?.Invoke(CurrentState);

        Debug.Log("Game State: " + CurrentState);
    }
}
