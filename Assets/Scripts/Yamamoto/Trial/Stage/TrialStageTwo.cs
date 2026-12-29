using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Yamamoto.AudioTools;
using Yamamoto.Dialogue;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第2試練「導きの灯」の進行。
    /// 操作・復帰・クリア判定は TrialSession、台詞は DialoguePlayer、カンテラの動きは LampDeparture に任せ、
    /// ここでは順番だけを決める。
    /// </summary>
    [DefaultExecutionOrder(460)] // TrialSessionの後
    public sealed class TrialStageTwo : MonoBehaviour, ITrialScolding
    {
        [Header("試練")]
        [SerializeField] private TrialSession _session;
        [SerializeField] private TrialStage _stage;
        [SerializeField] private Transform _root;
        [SerializeField] private PlayerShooter _shooter;
        [SerializeField] private CanteraController _lamp;
        [SerializeField, Tooltip("操作できるようになったときのカンテラの位置")] private Transform _lampStart;
        [SerializeField, Tooltip("カンテラが止まる場所")] private Transform _lampGoal;
        [SerializeField, Tooltip("二人が揃うとクリアになる安全な区間")] private TrialZone _goal;

        [Header("画面")]
        [SerializeField] private DialoguePlayer _dialogue;
        [SerializeField] private OperationGuide _guide;
        [SerializeField, Tooltip("案内を出す場所。カンテラの子に置く")] private Transform _guidePoint;
        [SerializeField] private StageCurtain _curtain;
        [SerializeField] private TrialPauseMenu _menu;
        [SerializeField] private PedestalLantern _glow;
        [SerializeField] private LampDeparture _departure;
        [SerializeField] private TalkIdlePose _idlePose;
        [SerializeField, Tooltip("台詞と台詞の間だけ出すスキップボタン")] private Button _skipButton;
        [SerializeField, Tooltip("ステージ名など、ポーズ中に隠すもの")] private GameObject _hud;
        [SerializeField, Tooltip("第3試練のSceneがないときに出す画面")] private GameObject _endCard;
        [SerializeField] private Button _endRetry, _endTitle;
        [SerializeField] private MenuNavigation _navigation;

        [Header("台本")]
        [SerializeField, Tooltip("神：灯の届く限り、瘴気は退く")] private DialogueScript _light;
        [SerializeField, Tooltip("シスター：では、私が大切にお持ちしま……")] private DialogueScript _offer;
        [SerializeField, Tooltip("神：ついて参れ")] private DialogueScript _follow;
        [SerializeField, Tooltip("シスター：お、お待ちください！")] private DialogueScript _wait;
        [SerializeField, Tooltip("初めて場外から戻ったときの小言")] private DialogueScript _scolding;
        [SerializeField] private DialogueScript _stallHint;
        [SerializeField, Tooltip("この話者の台詞の間、カンテラを強く光らせる")] private DialogueSpeaker _god;

        [Header("案内の文")]
        [SerializeField] private string _followText = "灯りの範囲から離れずに進もう";
        [SerializeField] private string _recoveryText = "灯りの範囲を出ると、灯りのそばへ戻される";
        [SerializeField, Min(0f)] private float _guideSeconds = 6f;

        [Header("演出（秒）")]
        [SerializeField, Min(0f)] private float _fadeInSeconds = 0.6f;
        [SerializeField, Min(0f)] private float _titleSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("暗い画面にステージ名が浮かぶまで")] private float _titleFadeSeconds = 0.3f;
        [SerializeField, Min(0f), Tooltip("「お持ちしま……」が始まってから、灯が手を離れるまで")] private float _leaveDelay = 0.4f;
        [SerializeField, Min(0f), Tooltip("灯が離れてから「ついて参れ」までの間")] private float _pauseSeconds = 0.3f;
        [SerializeField, Min(0f), Tooltip("「お待ちください」で跳ねる速さ（ユニット/秒）")] private float _hopSpeed = 5f;
        [SerializeField, Min(0f), Tooltip("クリア後に二人が歩いてから暗転を始めるまで")] private float _clearSeconds = 0.5f;
        [SerializeField, Min(0f)] private float _fadeOutSeconds = 0.6f;
        [SerializeField, Range(0f, 1f), Tooltip("クリア後に歩く速さ。1で走る速さ")] private float _exitWalk = 0.35f;
        [SerializeField, Min(0f), Tooltip("クリア後のカンテラの速さ（ユニット/秒）")] private float _exitLampSpeed = 1.8f;

        [Header("クリアの条件")]
        [SerializeField, Min(0f), Tooltip("始めと復帰の後、自分でこれだけ歩くまでクリアにしない（ユニット）")] private float _walkToClear = 0.3f;

        [Header("音")]
        [SerializeField] private GroupAudioPlayer _audio;
        [SerializeField] private AudioGroup _leaveSe, _clearSe;

        [Header("次のステージ")]
        [SerializeField, Tooltip("第3試練のScene名。読み込めなければ終了画面を出す")] private string _nextScene = "YamamotoTrialStage3";
        [SerializeField] private string _titleScene = "TitleScene";

        /// <summary>第2の小言を既に聞いたか。やり直しても残る。第1の分とは別。このクラスは保存しない。</summary>
        public bool ScoldingHeard { get; set; }

        /// <summary>
        /// クリアの暗転が終わった。trueを返すと、次へ進む処理を受け取った側に任せ、Sceneの読み込みをしない。
        /// </summary>
        public Func<bool> NextStageRequested { get; set; }

        private PlayerMovement _movement;
        private PlayerMovementInput _controls;
        private Rigidbody2D _body;
        private bool _canSkip, _walking, _hinted;
        private int _recoveries;
        private float _guideLeft;
        private Vector2 _goalSize;
        private bool _goalOpen, _returning;
        private float _restX; // 最後に置かれた場所

        private IEnumerator Start()
        {
            _movement = _shooter.GetComponent<PlayerMovement>();
            _controls = _shooter.GetComponent<PlayerMovementInput>();
            _body = _shooter.GetComponent<Rigidbody2D>();
            _goalSize = _goal.size;
            _departure.Setup();
            _session.Noticed += OnNotice;
            _dialogue.LineStarted += OnLineStarted;
            _menu.OpenChanged += OnMenu;
            _menu.RetryRequested += Retry;
            _menu.TitleRequested += LeaveToTitle;
            _endRetry.onClick.AddListener(() => CloseEndCard(Retry));
            _endTitle.onClick.AddListener(() => CloseEndCard(LeaveToTitle));
            // 他の部品のStartが終わってから始める。
            yield return null;
            _session.Begin(_stage, _root);
        }

        // ---- 通知 ----

        private void OnNotice(TrialNotice notice)
        {
            switch (notice.Kind)
            {
                case TrialNoticeKind.StageStarted:
                    ResetStage();
                    StartCoroutine(Opening());
                    break;
                case TrialNoticeKind.Recovered:
                case TrialNoticeKind.Rewound:
                    OnReturned();
                    break;
                case TrialNoticeKind.Stalled:
                    // 普通について来ている人には言わせない。灯が終点で待っているときだけ出す。
                    if (_walking && !_lamp.IsScrolling) ShowHint();
                    break;
                case TrialNoticeKind.StageCleared:
                    StartCoroutine(Ending());
                    break;
            }
        }

        // 前の挑戦の表示・視野・霧・台詞・自動の歩きを残さない。
        private void ResetStage()
        {
            StopAllCoroutines();
            _dialogue.Cancel();
            _guide.Clear();
            _glow.Rest();
            _idlePose.End();
            _departure.Restore();
            _endCard.SetActive(false);
            _curtain.Close();
            _controls.enabled = true;
            _canSkip = _walking = _hinted = _returning = false;
            _recoveries = 0;
            _guideLeft = 0f;
            CloseGoal();
            _menu.CanOpen = true;
        }

        // ---- 導入 ----

        // 瘴気の霧を動かすため、時間は止めずに操作だけを止める。
        private IEnumerator Opening()
        {
            LockPlayer(true);
            _departure.HoldInHand();
            yield return _curtain.FadeTitle(1f, _titleFadeSeconds);
            yield return _curtain.Wait(_titleSeconds);
            StartCoroutine(_curtain.FadeTitle(0f, _fadeInSeconds));
            yield return _curtain.FadeBlack(0f, _fadeInSeconds);

            _canSkip = true;
            yield return Say(_light);
            yield return _departure.Reveal();
            // 台詞の途中で、灯が手を離れる。
            var leaving = StartCoroutine(LeaveHand());
            yield return Say(_offer);
            yield return leaving;
            yield return new WaitForSeconds(_pauseSeconds);
            yield return Say(_follow);
            yield return _departure.GoAhead(_lampStart.position);
            yield return Say(_wait);
            StartWalking();
        }

        private IEnumerator LeaveHand()
        {
            yield return new WaitForSeconds(_leaveDelay);
            _audio.PlaySe(_leaveSe);
            yield return _departure.Leave();
        }

        // 台詞が終わるまで待つ。会話を飛ばしたら、導入の残りも全部飛ばす。
        private IEnumerator Say(DialogueScript script)
        {
            bool ended = false;
            _dialogue.Play(script, end =>
            {
                ended = true;
                if (end == DialogueEnd.Skipped) SkipOpening();
            });
            while (!ended) yield return null;
        }

        private void SkipOpening()
        {
            if (!_canSkip || _menu.IsOpen) return;
            StopAllCoroutines();
            _canSkip = false;
            _dialogue.Cancel();
            StartCoroutine(FinishOpening());
        }

        private IEnumerator FinishOpening()
        {
            _glow.SetSpeaking(false);
            yield return _departure.Settle(_lampStart.position);
            StartWalking();
        }

        // 最後まで見ても飛ばしても、必ずここを通って灯が動き出す。
        private void StartWalking()
        {
            _canSkip = false;
            _walking = true;
            _departure.Restore();
            LockPlayer(false);
            CloseGoal();
            _session.StartLamp();
            ShowGuide(_followText);
        }

        private void LockPlayer(bool locked)
        {
            _movement.SetMovementLocked(locked);
            // 会話を閉じたキーが、そのまま操作にならないようにする。
            _shooter.GetComponent<PlayerInputHandler>().RequireRelease();
        }

        private void OnLineStarted(DialogueLine line)
        {
            bool god = line.speaker == _god;
            _glow.SetSpeaking(god);
            if (line == _light.lines[0]) _glow.Flash();
            if (line == _wait.lines[0]) _body.linearVelocity = _movement.Axes.UpDirection * _hopSpeed;
            if (line == _scolding.lines[0]) ScoldingHeard = true;
        }

        // ---- 道中 ----

        private void Update()
        {
            _skipButton.gameObject.SetActive(_canSkip && !_dialogue.IsManual && !_menu.IsOpen);
            // 台詞の間は短く、離すまで待つと会話用のボタンに替わってしまうので、押した瞬間に飛ばす。
            if (_canSkip && !_dialogue.IsManual &&
                (DialogueInput.SkipPressed() || DialogueInput.PressedOn(_skipButton))) SkipOpening();
            if (!_walking) return;

            UpdateGoal();
            if (_lamp.IsScrolling && _lamp.transform.position.x >= _lampGoal.position.x) _session.StopLamp();
            if (_guideLeft <= 0f) return;
            _guideLeft -= Time.deltaTime;
            if (_guideLeft <= 0f) _guide.Clear();
        }

        // 場外からの復帰で終点に運ばれただけではクリアにしない。自分で少し歩いたら判定を始める。
        private void UpdateGoal()
        {
            if (_session.Recovering)
            {
                CloseGoal();
                _returning = true;
            }
            else if (_returning)
            {
                _returning = false;
                CloseGoal();
            }
            else if (!_goalOpen && Mathf.Abs(_movement.transform.position.x - _restX) > _walkToClear)
            {
                _goalOpen = true;
                _goal.size = _goalSize;
            }
        }

        private void CloseGoal()
        {
            _goalOpen = false;
            _goal.size = Vector2.zero;
            _restX = _movement.transform.position.x;
        }

        private void LateUpdate()
        {
            // まだロザリオを使えないので照準は出さない。スキップなどを押せるように、普通のカーソルを使う。
            if (_shooter.Crosshair != null) _shooter.Crosshair.Hide();
        }

        private void ShowGuide(string text)
        {
            _guide.ShowText(_guidePoint, text);
            _guideLeft = _guideSeconds;
        }

        private void ShowHint()
        {
            if (!_hinted) _hinted = _dialogue.Play(_stallHint);
        }

        // 場外から戻った。初回は神の小言と説明、何度も遅れる人には心の声でヒントを出す。
        private void OnReturned()
        {
            if (!_walking) return;
            // 始めの地点まで巻き戻ると灯も止まっているので、もう一度動かす。
            if (_lamp.transform.position.x < _lampGoal.position.x) _session.StartLamp();
            _recoveries++;
            if (!ScoldingHeard)
            {
                _guide.Clear();
                _guideLeft = 0f;
                StartCoroutine(Scold());
            }
            else if (_recoveries == 1) ShowGuide(_recoveryText);
            else ShowHint();
        }

        private IEnumerator Scold()
        {
            // 時間を止めると画面の縁の警告も止まるので、戻った後の画面を描かせてから止める。
            yield return null;
            yield return null;
            if (_session.Cleared) yield break;
            _session.SetTalking(true);
            _idlePose.Begin();
            _dialogue.Play(_scolding, OnScoldingEnded);
        }

        private void OnScoldingEnded(DialogueEnd end)
        {
            if (end == DialogueEnd.Cancelled) return;
            _glow.SetSpeaking(false);
            _session.SetTalking(false);
            _idlePose.End();
            ShowGuide(_recoveryText);
        }

        // ---- クリア ----

        private IEnumerator Ending()
        {
            _walking = false;
            _menu.CanOpen = false;
            _dialogue.Cancel();
            _session.SetTalking(false);
            _idlePose.End();
            _guide.Clear();
            _glow.Flash();
            _audio.PlaySe(_clearSe);

            // ここからは入力ではなく演出が二人を右へ動かす。
            _controls.enabled = false;
            _movement.SetMovementLocked(false);
            _movement.SetHorizontalInput(_exitWalk);
            _lamp.SetMoveSpeed(_exitLampSpeed);
            _lamp.SetScrollingEnabled(true);
            yield return _curtain.Wait(_clearSeconds);
            yield return _curtain.FadeBlack(1f, _fadeOutSeconds);
            _lamp.SetScrollingEnabled(false);
            _movement.SetMovementLocked(true);
            _controls.enabled = true;

            if (NextStageRequested != null && NextStageRequested()) yield break;
            if (TrialSceneLoader.CanLoad(_nextScene)) Leave(_nextScene);
            else
            {
                _endCard.SetActive(true);
                _navigation.Show(0, _endRetry, _endTitle);
            }
        }

        private void CloseEndCard(Action next)
        {
            _navigation.Hide();
            next();
        }

        // ---- ポーズ・再挑戦・退出 ----

        private void OnMenu(bool open)
        {
            _dialogue.Paused = open;
            _guide.Hidden = open;
            _curtain.Paused = open;
            _idlePose.SetPaused(open);
            _curtain.ShowTitle(!open);
            _hud.SetActive(!open);
            if (open) _audio.SetDuck("Pause", 0.4f, 1f, 0.2f);
            else _audio.RemoveDuck("Pause", 0.2f);
        }

        /// <summary>第2試練を冒頭からやり直す。</summary>
        public void Retry()
        {
            ResetStage();
            _session.Restart();
            _shooter.GetComponent<PlayerInputHandler>().RequireRelease();
        }

        public void LeaveToTitle() => Leave(_titleScene);

        private void Leave(string scene)
        {
            StopAllCoroutines();
            _dialogue.Cancel();
            _menu.CanOpen = false;
            _canSkip = _walking = false;
            _idlePose.End();
            _departure.Restore();
            _session.End();
            TrialSceneLoader.Load(scene);
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Noticed -= OnNotice;
            if (_dialogue != null) _dialogue.LineStarted -= OnLineStarted;
        }
    }
}
