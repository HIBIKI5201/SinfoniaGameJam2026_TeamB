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
    /// 第3〜8試練の進行の土台。暗転、題名、会話、スキップ、ポーズ、やり直し、退出をまとめる。
    /// 試練ごとのクラスは、これを継承して「導入」「操作の開始」「締め」だけを書く。
    /// 流れ：暗転が明ける → Opening → FinishOpening → 操作 → クリア → Ending → FinishEnding
    /// </summary>
    public abstract class TrialStageFlow : MonoBehaviour, ITrialScolding
    {
        [Header("試練")]
        [SerializeField] protected TrialSession _session;
        [SerializeField] protected TrialStage _stage;
        [SerializeField] protected Transform _root;
        [SerializeField] protected PlayerShooter _shooter;
        [SerializeField] protected CanteraController _lamp;
        [SerializeField] protected CameraController _camera;

        [Header("画面")]
        [SerializeField] protected DialoguePlayer _dialogue;
        [SerializeField] protected OperationGuide _guide;
        [SerializeField, Tooltip("案内を出す場所。カンテラの子に置く")] protected Transform _guidePoint;
        [SerializeField] protected StageCurtain _curtain;
        [SerializeField] protected TrialPauseMenu _menu;
        [SerializeField] protected PedestalLantern _glow;
        [SerializeField] protected TalkIdlePose _idlePose;
        [SerializeField] protected CameraPan _pan;
        [SerializeField, Tooltip("台詞と台詞の間だけ出すスキップボタン。CameraPanと同じもの")] protected Button _skipButton;
        [SerializeField, Tooltip("ステージ名など、ポーズ中に隠すもの")] protected GameObject _hud;
        [SerializeField, Tooltip("次の試練のSceneがないときに出す画面")] private GameObject _endCard;
        [SerializeField] private Button _endRetry, _endTitle;
        [SerializeField] private MenuNavigation _navigation;
        [SerializeField, Tooltip("この話者の台詞の間、カンテラを強く光らせる")] protected DialogueSpeaker _god;

        [Header("暗転（秒）")]
        [SerializeField, Min(0f)] private float _titleFadeSeconds = 0.3f;
        [SerializeField, Min(0f)] private float _titleSeconds = 0.6f;
        [SerializeField, Min(0f)] private float _fadeInSeconds = 0.6f;
        [SerializeField, Min(0f)] private float _fadeOutSeconds = 0.6f;

        [Header("音")]
        [SerializeField] protected GroupAudioPlayer _audio;
        [SerializeField] protected AudioGroup _guideSe, _clearSe;

        [Header("次のステージ")]
        [SerializeField, Tooltip("読み込めなければ終了画面を出す")] private string _nextScene;
        [SerializeField] private string _titleScene = "TitleScene";

        public bool ScoldingHeard { get; set; }
        /// <summary>クリアの暗転が終わったときに呼ぶ。trueを返すと、Sceneの読み込みを受け取った側に任せる。</summary>
        public Func<bool> NextStageRequested { get; set; }

        /// <summary>プレイヤーが操作できる区間か。導入と締めの間はfalse。</summary>
        protected bool Playing { get; private set; }
        protected PlayerMovement Movement { get; private set; }
        protected float PlayerX => Movement.transform.position.x;

        private PlayerMovementInput _controls;
        private bool _canSkip;
        private Func<IEnumerator> _finish; // 飛ばしたときに行う、場面の仕上げ
        private float _guideLeft, _view;

        // ---- 試練ごとに書くところ ----

        /// <summary>幕が開く前の配置。まだ真っ暗で見えない。</summary>
        protected virtual void PrepareOpening() { }
        /// <summary>導入。途中でスキップされたら、ここは打ち切られる。</summary>
        protected abstract IEnumerator Opening();
        /// <summary>導入の仕上げ。最後まで見ても飛ばしても必ず通る。同じ位置と状態に揃え、最後にStartPlayを呼ぶ。</summary>
        protected abstract IEnumerator FinishOpening();
        /// <summary>締めの会話と演出。途中でスキップされたら打ち切られる。</summary>
        protected abstract IEnumerator Ending();
        /// <summary>締めの仕上げ。必ず通る。既定では暗転して次へ進む。</summary>
        protected virtual IEnumerator FinishEnding() => CloseStage();
        /// <summary>開始とクリア以外の通知。</summary>
        protected virtual void OnStageNotice(TrialNotice notice) { }
        /// <summary>前の挑戦の表示や演出を消す。やり直しと退出で呼ぶ。上書きするときはbaseも呼ぶ。</summary>
        protected virtual void ResetStage()
        {
            StopAllCoroutines();
            _dialogue.Cancel();
            _guide.Clear();
            _glow.Rest();
            _pan.StopAllCoroutines(); // 途中の移動が、やり直した後に続かないようにする
            _pan.Stop();
            _idlePose.End();
            _endCard.SetActive(false);
            _curtain.Close();
            _camera.SetNormalOrthographicSize(_view);
            _controls.enabled = true;
            _canSkip = Playing = false;
            _finish = null;
            _guideLeft = 0f;
            _menu.CanOpen = true;
        }
        /// <summary>台詞が出た瞬間。上書きするときはbaseも呼ぶ。</summary>
        protected virtual void OnLineStarted(DialogueLine line) => _glow.SetSpeaking(line.speaker == _god);
        protected virtual void OnMenu(bool open)
        {
            _dialogue.Paused = open;
            _guide.Hidden = open;
            _curtain.Paused = open;
            _pan.Paused = open;
            _idlePose.SetPaused(open);
            _curtain.ShowTitle(!open);
            _hud.SetActive(!open);
            if (open) _audio.SetDuck("Pause", 0.4f, 1f, 0.2f);
            else _audio.RemoveDuck("Pause", 0.2f);
        }

        // ---- 開始 ----

        protected virtual IEnumerator Start()
        {
            Movement = _shooter.GetComponent<PlayerMovement>();
            _controls = _shooter.GetComponent<PlayerMovementInput>();
            _view = _camera.NormalOrthographicSize;
            // 進路と重力を同時に選べる試練だけ、金の矢印を結果に合わせる。
            const PlayerAbility both = PlayerAbility.Route | PlayerAbility.ReserveTurn;
            if ((_stage.abilities & both) == both) _shooter.gameObject.AddComponent<PlannedRouteArrow>().Bind(_camera);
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

        private void OnNotice(TrialNotice notice)
        {
            if (notice.Kind == TrialNoticeKind.StageStarted)
            {
                ResetStage();
                StartCoroutine(OpenCurtain());
            }
            else if (notice.Kind == TrialNoticeKind.StageCleared)
            {
                Playing = false;
                _dialogue.Cancel();
                _session.SetTalking(false);
                _idlePose.End();
                _guide.Clear();
                PlayScene(Ending(), FinishEnding);
            }
            else OnStageNotice(notice);
        }

        // 時間は止めずに操作だけを止める。敵や魂や霧を動かすため。
        private IEnumerator OpenCurtain()
        {
            LockPlayer(true);
            PrepareOpening();
            yield return _curtain.FadeTitle(1f, _titleFadeSeconds);
            yield return _curtain.Wait(_titleSeconds);
            StartCoroutine(_curtain.FadeTitle(0f, _fadeInSeconds));
            yield return _curtain.FadeBlack(0f, _fadeInSeconds);
            PlayScene(Opening(), FinishOpening);
        }

        /// <summary>操作を始める。FinishOpeningの最後に呼ぶ。</summary>
        protected void StartPlay()
        {
            _controls.enabled = true;
            LockPlayer(false);
            _session.ResetStall();
            Playing = true;
        }

        /// <summary>課題が済み、締めの前に見送る間など。操作、照準、案内を先に止める。</summary>
        protected void StopPlay()
        {
            Playing = false;
            _guideLeft = 0f;
            _guide.Clear();
            LockPlayer(true);
        }

        // ---- 飛ばせる場面 ----

        /// <summary>場面を流す。最後まで流れても、Tabやボタンで飛ばされても、finishを1回だけ行う。</summary>
        protected void PlayScene(IEnumerator scene, Func<IEnumerator> finish) => StartCoroutine(RunScene(scene, finish));

        private IEnumerator RunScene(IEnumerator scene, Func<IEnumerator> finish)
        {
            _finish = finish;
            _canSkip = true;
            yield return scene;
            _canSkip = false;
            yield return finish();
        }

        private void SkipScene()
        {
            if (!_canSkip || _menu.IsOpen) return;
            StopAllCoroutines();
            _canSkip = false;
            LockPlayer(true); // 自動で歩いている途中なら止める
            _dialogue.Cancel();
            _glow.SetSpeaking(false);
            StartCoroutine(FinishSkipped());
        }

        private IEnumerator FinishSkipped()
        {
            // カメラが離れていたら、短く戻してから仕上げる。
            _pan.Skip();
            while (_pan.Playing) yield return null;
            yield return _finish();
        }

        /// <summary>台詞が終わるまで待つ。会話を飛ばしたら、その場面の残りも全部飛ばす。</summary>
        protected IEnumerator Say(DialogueScript script, Predicate<string> condition = null)
        {
            bool ended = false;
            _dialogue.Play(script, end =>
            {
                ended = true;
                if (end == DialogueEnd.Skipped) SkipScene();
            }, condition);
            while (!ended) yield return null;
        }

        /// <summary>操作中の会話。時間を止めて読ませ、閉じたら操作に戻す。</summary>
        protected void SayWhileStopped(DialogueScript script, Action closed = null)
        {
            _session.SetTalking(true);
            _idlePose.Begin();
            _dialogue.Play(script, end =>
            {
                if (end == DialogueEnd.Cancelled) return;
                _glow.SetSpeaking(false);
                _session.SetTalking(false);
                _idlePose.End();
                closed?.Invoke();
            });
        }

        /// <summary>カメラだけを見せたい場所へ動かし、戻り終わるまで待つ。</summary>
        protected IEnumerator ShowPoint(Transform point)
        {
            // 飛ばされてもカメラが戻り切るように、CameraPan自身に動かしてもらう。
            _pan.StartCoroutine(_pan.Show(point.position));
            while (_pan.Playing) yield return null;
        }

        // ---- 演出で動かす ----

        protected void LockPlayer(bool locked)
        {
            Movement.SetMovementLocked(locked);
            // 会話を閉じたキーが、そのまま操作にならないようにする。
            _shooter.GetComponent<PlayerInputHandler>().RequireRelease();
        }

        /// <summary>シスターを自動で歩かせ、着いたら止める。重力が下向きのときだけ使う。</summary>
        /// <param name="speed">1で走る速さ。</param>
        protected IEnumerator WalkTo(float x, float speed, float limitSeconds = 5f)
        {
            BeginActing();
            float direction = Mathf.Sign(x - PlayerX);
            for (float t = 0f; t < limitSeconds && (x - PlayerX) * direction > 0.05f; t += Time.deltaTime)
            {
                Movement.SetHorizontalInput(direction * speed);
                yield return null;
            }
            LockPlayer(true);
        }

        /// <summary>その場で向きだけを変える。-1で左、1で右。</summary>
        protected IEnumerator Face(int direction)
        {
            BeginActing();
            Movement.SetHorizontalInput(direction * 0.02f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            LockPlayer(true);
        }

        // 入力ではなく、演出がシスターを動かす。
        private void BeginActing()
        {
            _controls.enabled = false;
            Movement.SetMovementLocked(false);
        }

        /// <summary>高さを変えずに、横の位置だけをすぐ合わせる。</summary>
        protected void PlacePlayerX(float x) => Movement.PlaceAt(new Vector2(x, Movement.transform.position.y));

        protected void PlaceLamp(Vector2 point) =>
            _lamp.transform.position = new Vector3(point.x, point.y, _lamp.transform.position.z);

        protected IEnumerator MoveLamp(Vector2 point, float seconds)
        {
            Vector2 from = _lamp.transform.position;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                PlaceLamp(Vector2.Lerp(from, point, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }
            PlaceLamp(point);
        }

        /// <summary>視野の広さを変える。やり直しと退出では、いつもの広さへ自動で戻る。</summary>
        protected IEnumerator ZoomTo(float size, float seconds)
        {
            float from = _camera.NormalOrthographicSize;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _camera.SetNormalOrthographicSize(Mathf.SmoothStep(from, size, t / seconds));
                yield return null;
            }
            _camera.SetNormalOrthographicSize(size);
        }

        /// <summary>いつもの視野の広さ。</summary>
        protected float NormalView => _view;

        // ---- 操作案内 ----

        /// <summary>画面下中央に1行で出す。secondsが0なら、次の案内かCompleteGuideまで残す。</summary>
        protected void ShowGuide(string text, float seconds = 0f)
        {
            _guide.ShowText(_guidePoint, text);
            _guideLeft = seconds;
        }

        /// <summary>課題ができた。初めてのときだけ音を鳴らし、案内を消す。</summary>
        protected void CompleteGuide()
        {
            _guideLeft = 0f;
            if (_guide.Complete()) _audio.PlaySe(_guideSe);
        }

        // ---- 毎フレーム ----

        protected virtual void Update()
        {
            _skipButton.gameObject.SetActive(_canSkip && !_dialogue.IsManual && !_menu.IsOpen);
            // 台詞の間は短いので、ボタンも押した瞬間に飛ばす。
            if (_canSkip && !_dialogue.IsManual &&
                (DialogueInput.SkipPressed() || DialogueInput.PressedOn(_skipButton))) SkipScene();
            if (_guideLeft <= 0f) return;
            _guideLeft -= Time.deltaTime;
            if (_guideLeft <= 0f) _guide.Clear();
        }

        protected virtual void LateUpdate()
        {
            // 照準は、ロザリオを使える操作中だけ出す。ポーズ中は隠す。
            bool aiming = Playing && !_menu.IsOpen && (_session.Abilities & PlayerAbility.Rosary) != 0;
            if (!aiming && _shooter.Crosshair != null) _shooter.Crosshair.Hide();
        }

        // ---- 終了・やり直し・退出 ----

        /// <summary>暗転して次の試練へ進む。次のSceneがなければ終了画面を出す。</summary>
        protected IEnumerator CloseStage()
        {
            _menu.CanOpen = false;
            yield return _curtain.FadeBlack(1f, _fadeOutSeconds);
            _lamp.SetScrollingEnabled(false);
            StopAllMotion();
            if (NextStageRequested != null && NextStageRequested()) yield break;
            if (TrialSceneLoader.CanLoad(_nextScene)) Leave(_nextScene);
            else
            {
                _endCard.SetActive(true);
                _navigation.Show(0, _endRetry, _endTitle);
            }
        }

        private void StopAllMotion()
        {
            Movement.SetMovementLocked(true);
            _controls.enabled = true;
        }

        private void CloseEndCard(Action next)
        {
            _navigation.Hide();
            next();
        }

        /// <summary>この試練を冒頭からやり直す。</summary>
        public void Retry()
        {
            ResetStage();
            _session.Restart();
            _shooter.GetComponent<PlayerInputHandler>().RequireRelease();
        }

        public void LeaveToTitle() => Leave(_titleScene);

        protected void Leave(string scene)
        {
            ResetStage();
            _menu.CanOpen = false;
            _session.End();
            TrialSceneLoader.Load(scene);
        }

        protected virtual void OnDestroy()
        {
            if (_session != null) _session.Noticed -= OnNotice;
            if (_dialogue != null) _dialogue.LineStarted -= OnLineStarted;
        }
    }
}
