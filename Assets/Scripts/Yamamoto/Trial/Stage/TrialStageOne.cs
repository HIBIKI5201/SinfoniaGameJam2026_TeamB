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
    /// 第1試練「はじめの一歩」の進行。
    /// 操作・復帰・クリア判定は TrialSession、台詞の再生は DialoguePlayer に任せ、ここでは順番だけを決める。
    /// </summary>
    [DefaultExecutionOrder(460)] // TrialSessionの後
    public sealed class TrialStageOne : MonoBehaviour, ITrialScolding
    {
        /// <summary>台本の「条件」に書く名前。穴に落ちてから神と会ったときだけ出す台詞。</summary>
        public const string FellCondition = "fell";

        [Header("試練")]
        [SerializeField] private TrialSession _session;
        [SerializeField] private TrialStage _stage;
        [SerializeField] private Transform _root;
        [SerializeField] private PlayerShooter _shooter;
        [SerializeField] private CameraController _camera;

        [Header("画面")]
        [SerializeField] private DialoguePlayer _dialogue;
        [SerializeField] private OperationGuide _guide;
        [SerializeField] private StageCurtain _curtain;
        [SerializeField] private TrialPauseMenu _menu;
        [SerializeField] private PedestalLantern _pedestal;
        [SerializeField] private DistantLight _distantLight;
        [SerializeField] private CameraPan _pan;
        [SerializeField, Tooltip("導入の後にカメラで見せる場所（画面の中心）")] private Transform _panPoint;
        [SerializeField] private TalkIdlePose _idlePose;
        [SerializeField, Tooltip("ステージ名など、ポーズ中に隠すもの")] private GameObject _hud;
        [SerializeField, Tooltip("第2試練のSceneがないときに出す画面")] private GameObject _endCard;
        [SerializeField] private Button _endRetry, _endTitle;
        [SerializeField] private MenuNavigation _navigation;

        [Header("台本")]
        [SerializeField] private DialogueScript _opening;
        [SerializeField] private DialogueScript _meeting;
        [SerializeField] private DialogueScript _stallHint;
        [SerializeField, Tooltip("この話者の台詞の間、カンテラを強く光らせる")] private DialogueSpeaker _god;

        [Header("案内の場所")]
        [SerializeField] private Transform _moveGuide;
        [SerializeField] private Transform _jumpGuide;
        [SerializeField, Tooltip("シスターがここより右へ来たら、ジャンプの案内を出す")] private Transform _stairs;
        [SerializeField, Tooltip("シスターがここより右にいれば、穴を渡り終えている")] private Transform _hole;

        [Header("演出（実際の秒数）")]
        [SerializeField, Min(0f)] private float _fadeInSeconds = 1.2f;
        [SerializeField, Min(0f)] private float _titleSeconds = 1.4f;
        [SerializeField, Min(0f), Tooltip("導入の会話が終わってから、夢の枠が消えるまで")] private float _dreamFadeSeconds = 1.2f;
        [SerializeField, Min(0f), Tooltip("台座に着いてから神が話すまで")] private float _pedestalSeconds = 0.9f;
        [SerializeField, Min(0f), Tooltip("授与してから暗転を始めるまで")] private float _clearSeconds = 1f;
        [SerializeField, Min(0f)] private float _fadeOutSeconds = 1f;
        [SerializeField, Min(0.1f), Tooltip("神との会話中の視野の高さの半分。通常は6")] private float _talkViewSize = 3.4f;
        [SerializeField, Min(0.1f), Tooltip("視野が変わる速さ（1秒あたり）")] private float _zoomSpeed = 1.2f;

        [Header("音")]
        [SerializeField] private GroupAudioPlayer _audio;
        [SerializeField] private AudioGroup _guideSe, _clearSe, _pedestalSe;

        [Header("次のステージ")]
        [SerializeField, Tooltip("第2試練のScene名。読み込めなければ終了画面を出す")] private string _nextScene = "YamamotoTrialStage2";
        [SerializeField] private string _titleScene = "TitleScene";

        /// <summary>
        /// 小言を既に聞いたか。小言の最後の台詞が出たときにtrueになり、やり直しても残る。保存する側は、開始前に読み込んだ値を入れ、クリア時に読み取る。
        /// このクラスは保存しない。
        /// </summary>
        public bool ScoldingHeard { get; set; }

        /// <summary>
        /// クリアの暗転が終わった。trueを返すと、次へ進む処理を受け取った側に任せ、Sceneの読み込みをしない。
        /// </summary>
        public Func<bool> NextStageRequested { get; set; }

        private PlayerMovement _movement;
        private const int FallsForHint = 2; // 穴の手前でこの回数続けて落ちたら、助走のヒントを早めに出す

        private int _falls; // 穴を渡るまでに落ちた回数
        private bool _fallHintShown;
        private bool _fell, _checkpoint, _jumpGuideShown, _jumped, _talkView;
        private float _normalSize;

        private IEnumerator Start()
        {
            _movement = _shooter.GetComponent<PlayerMovement>();
            _normalSize = _camera.NormalOrthographicSize;
            _session.Noticed += OnNotice;
            _movement.Jumped += OnJumped;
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
                case TrialNoticeKind.ActionDone:
                    if (notice.Value == (int)TrialAction.Move && !_jumpGuideShown) CompleteGuide();
                    break;
                case TrialNoticeKind.CheckpointReached:
                    _checkpoint = true;
                    break;
                case TrialNoticeKind.Recovered:
                case TrialNoticeKind.Rewound:
                    // ここでは何も言わせず、神と会ったときのために覚えておく。
                    if (notice.Value != (int)TrialFailure.Fall) break;
                    _fell = true;
                    // 復帰のたびに停滞の時間が0に戻るので、落ち続ける人には回数で助走のヒントを出す。1度だけ。
                    if (BeforeHole) _falls++;
                    if (_falls >= FallsForHint && !_fallHintShown) _fallHintShown = PlayRunUpHint();
                    break;
                case TrialNoticeKind.Stalled:
                    // 助走のヒントは、まだ穴を渡っていない人にだけ出す。
                    if (_checkpoint) PlayRunUpHint();
                    break;
                case TrialNoticeKind.PedestalReached:
                    StartCoroutine(Meeting());
                    break;
                case TrialNoticeKind.StageCleared:
                    StartCoroutine(Ending());
                    break;
            }
        }

        private bool BeforeHole => _movement.transform.position.x < _hole.position.x;

        /// <summary>助走のヒントを出す。穴を渡った後や、ほかの台詞の途中なら出さずにfalseを返す。</summary>
        private bool PlayRunUpHint() => BeforeHole && !_session.Talking && !_dialogue.IsPlaying && _dialogue.Play(_stallHint);

        // 前の挑戦の表示・ズーム・発光・台詞を残さない。
        private void ResetStage()
        {
            StopAllCoroutines();
            _dialogue.Cancel();
            _guide.Clear();
            _pedestal.Rest();
            _pan.Stop();
            _idlePose.End();
            _distantLight.Bind(_shooter.GetComponent<PlayerRecovery>());
            _endCard.SetActive(false);
            _curtain.Close();
            _fell = _checkpoint = _jumpGuideShown = _jumped = _fallHintShown = false;
            _falls = 0;
            SetTalkView(false, true);
            _menu.CanOpen = true;
        }

        // ---- 夢の導入 ----

        private IEnumerator Opening()
        {
            StartTalk();
            yield return _curtain.FadeTitle(1f, 0.5f);
            yield return _curtain.Wait(_titleSeconds);
            StartCoroutine(_curtain.FadeTitle(0f, _fadeInSeconds));
            yield return _curtain.FadeBlack(0f, _fadeInSeconds);
            _dialogue.Play(_opening, OnOpeningEnded);
        }

        private void OnOpeningEnded(DialogueEnd end)
        {
            if (end == DialogueEnd.Cancelled) return;
            StartCoroutine(_curtain.FadeDream(_dreamFadeSeconds));
            // 会話全体を飛ばした人には、カメラの移動も見せずに始める。
            if (end == DialogueEnd.Skipped) StartWalking();
            else StartCoroutine(ShowHole());
        }

        // カメラだけで先の穴と対岸を見せる。戻り終わるまで操作は始めない。
        private IEnumerator ShowHole()
        {
            yield return _pan.Show(_panPoint.position);
            StartWalking();
        }

        private void StartWalking()
        {
            EndTalk();
            _guide.Show(_moveGuide, "A", "・", "D", "で移動");
        }

        // ---- 会話の停止 ----

        private void StartTalk()
        {
            _session.SetTalking(true);
            _idlePose.Begin();
        }

        private void EndTalk()
        {
            _session.SetTalking(false);
            _idlePose.End();
        }

        // ---- 操作案内 ----

        private void OnJumped(bool grounded)
        {
            _jumped = true;
            if (_jumpGuideShown) CompleteGuide();
        }

        private void CompleteGuide()
        {
            if (_guide.Complete()) _audio.PlaySe(_guideSe);
        }

        private void Update()
        {
            float target = _talkView ? _talkViewSize : _normalSize;
            float size = Mathf.MoveTowards(_camera.NormalOrthographicSize, target, _zoomSpeed * Time.unscaledDeltaTime);
            if (!_menu.IsOpen && size != _camera.NormalOrthographicSize) _camera.SetNormalOrthographicSize(size);

            if (_session.Stage == null || _session.Talking || _session.Cleared || _jumpGuideShown) return;
            if (_movement.transform.position.x < _stairs.position.x) return;
            _jumpGuideShown = true;
            // 階段の途中から始まるほど先へ跳んでいたら、もう案内はいらない。
            if (_checkpoint && _jumped) _guide.Clear();
            else _guide.Show(_jumpGuide, "W", "または", "Space", "でジャンプ");
        }

        private void LateUpdate()
        {
            // まだロザリオを使えないので照準は出さない。スキップなどを押せるように、普通のカーソルを使う。
            if (_shooter.Crosshair != null) _shooter.Crosshair.Hide();
        }

        // ---- 神との対面 ----

        private IEnumerator Meeting()
        {
            StartTalk();
            // 歩いていた勢いで、会話の後に滑らないようにする。
            _movement.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
            // 台座を飛び越して着地したときは、灯の方へ振り向く。
            if (_movement.transform.position.x > _pedestal.transform.position.x)
                _shooter.GetComponentInChildren<SpriteRenderer>().flipX = true;
            _dialogue.Cancel(); // 停滞ヒントが出ていたら消す
            _guide.Clear();
            SetTalkView(true, false);
            _pedestal.SetSpeaking(true);
            _pedestal.Flash();
            _audio.PlaySe(_pedestalSe);
            yield return _curtain.Wait(_pedestalSeconds);
            _dialogue.Play(_meeting, OnMeetingEnded, CanSay);
        }

        private bool CanSay(string condition) => condition == FellCondition && _fell && !ScoldingHeard;

        private void OnLineStarted(DialogueLine line)
        {
            if (_talkView) _pedestal.SetSpeaking(line.speaker == _god);
            // 小言は2つで一組。途中で飛ばしたら、まだ聞いていないことにする。
            if (line == Array.FindLast(_meeting.lines, l => l.condition == FellCondition)) ScoldingHeard = true;
        }

        // 最後まで読んでもスキップしても、ここを通って授かる。中断したときは授からない。
        private void OnMeetingEnded(DialogueEnd end)
        {
            if (end == DialogueEnd.Cancelled) return;
            _session.GiveLamp();
            EndTalk();
            // 押したままのキーで、灯に背を向けて歩き出さないようにする。
            _shooter.GetComponent<PlayerInputHandler>().RequireRelease();
        }

        // ---- クリア ----

        private IEnumerator Ending()
        {
            _menu.CanOpen = false;
            _pedestal.Give();
            _audio.PlaySe(_clearSe);
            yield return _curtain.Wait(_clearSeconds);
            yield return _curtain.FadeBlack(1f, _fadeOutSeconds);
            SetTalkView(false, true);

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
            _pan.Paused = open;
            _distantLight.Paused = open;
            _idlePose.SetPaused(open);
            _curtain.ShowTitle(!open);
            _hud.SetActive(!open);
            if (open) _audio.SetDuck("Pause", 0.4f, 1f, 0.2f);
            else _audio.RemoveDuck("Pause", 0.2f);
        }

        /// <summary>第1試練を冒頭からやり直す。</summary>
        public void Retry()
        {
            // 会話を先に打ち切る。授与は起こらない。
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
            _pan.Stop();
            _idlePose.End();
            SetTalkView(false, true);
            _session.End();
            TrialSceneLoader.Load(scene);
        }

        private void SetTalkView(bool talking, bool immediately)
        {
            _talkView = talking;
            if (immediately) _camera.SetNormalOrthographicSize(talking ? _talkViewSize : _normalSize);
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Noticed -= OnNotice;
            if (_movement != null) _movement.Jumped -= OnJumped;
            if (_dialogue != null) _dialogue.LineStarted -= OnLineStarted;
        }
    }
}
