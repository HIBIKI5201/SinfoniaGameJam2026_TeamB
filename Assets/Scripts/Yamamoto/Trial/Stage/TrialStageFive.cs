using System.Collections;
using UnityEngine;
using Yamamoto.Dialogue;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第5試練「世界の理」の進行。
    /// 右の壁を歩いて上り、床の切れ目で向かいの壁へ移る。灯はシスターの少し先を進み、離れると待つ。
    /// 上の区間に着地したかどうかは TrialSession が調べる。
    /// </summary>
    [DefaultExecutionOrder(460)] // TrialSessionの後
    public sealed class TrialStageFive : TrialStageFlow
    {
        // 台本の条件の名前。前の第4で重力を変えたかどうかで、シスターの一言が変わる。
        private const string TurnedCondition = "TurnedBefore", FirstCondition = "FirstTurn";

        [Header("第5試練の場所")]
        [SerializeField, Tooltip("幕が開いたときのシスターの位置")] private Transform _entry;
        [SerializeField, Tooltip("幕が開いたときのカンテラの位置")] private Transform _lampEntry;
        [SerializeField, Tooltip("操作を始めるときのカンテラの位置")] private Transform _lampStart;
        [SerializeField, Tooltip("壁の前で神と話すときのシスターの位置")] private Transform _talkPoint;
        [SerializeField, Min(0f), Tooltip("壁から後ずさる長さ。Startの目印は、壁に触れた位置からこれだけ左に置く")] private float _backDistance = 1f;
        [SerializeField, Tooltip("この高さから180度の案内を出す")] private Transform _reversePoint;
        [SerializeField, Tooltip("右の壁の床が切れる高さ。ここを越えた壁に立つまで、灯は先へ行かない")] private Transform _gapPoint;
        [SerializeField, Min(0f), Tooltip("床の切れ目から、その先の突起の中央までの高さ。長押しせずに進む人にも、ここを通るまで180度の案内を出す")]
        private float _reverseGuideLength = 5f;
        [SerializeField, Tooltip("灯が止まる一番上の位置")] private Transform _lampGoal;
        [SerializeField, Tooltip("クリアの後、灯と一緒に画面の外へ歩く")] private TrialExitWalk _exitWalk;
        [SerializeField, Min(0f), Tooltip("灯がシスターより先を行く距離")] private float _lead = 2.5f;

        [Header("画面")]
        [SerializeField] private PlayerAnimationController _animation;
        [SerializeField] private TrialSoulHud _soulHud;

        [Header("台本")]
        [SerializeField, Tooltip("神：聖靴にはもう一つ…… から 神：左様。…… まで")] private DialogueScript _explain;
        [SerializeField, Tooltip("心：？　→　心：どうやって？")] private DialogueScript _puzzled;
        [SerializeField, Tooltip("心：あちらを下にしたら……。時間で消える")] private DialogueScript _danger;
        [SerializeField, Tooltip("初めて重力を変えて場外へ落ちたときの小言")] private DialogueScript _scolding;
        [SerializeField, Tooltip("続けて回して元の向きに戻ったときの一言。時間で消える")] private DialogueScript _fullCircle;
        [SerializeField, Tooltip("進展がないときの心の声。時間で消える")] private DialogueScript _stallHint;
        [SerializeField] private string _turnText = "Q・E を短く押して左右に90度回転";
        [SerializeField] private string _dangerText = "赤い矢印が出たら、回転先の足場を確かめよう";
        [SerializeField] private string _reverseText = "Q または E を長押しして180度反転";

        [Header("演出（秒）")]
        [SerializeField, Range(0.1f, 1f), Tooltip("壁まで歩く速さ。1で走る速さ")] private float _walkSpeed = 0.5f;
        [SerializeField, Range(0.1f, 1f), Tooltip("後ろ歩きの速さ")] private float _backSpeed = 0.35f;
        [SerializeField, Range(0.1f, 2f), Tooltip("後ろ歩きの足の動き。遅いと、足を動かさずに滑って見える")] private float _backStepRate = 1f;
        [SerializeField, Min(0f), Tooltip("壁に当たったまま足を動かす時間")] private float _pushSeconds = 0.25f;
        [SerializeField, Min(0f), Tooltip("飛ばしたときに、灯が最後の位置へ移る時間")] private float _settleSeconds = 0.35f;
        [SerializeField, Min(0f), Tooltip("危険予告の案内を出しておく時間")] private float _dangerSeconds = 3.5f;
        [SerializeField, Min(0f), Tooltip("達成した案内が消えるまで、次の案内を待つ時間")] private float _guideGap = 0.8f;
        [SerializeField, Min(0f), Tooltip("上の壁に着いてから、灯と歩き出すまで")] private float _clearSeconds = 0.4f;

        private static readonly int MotionId = Animator.StringToHash("Motion");
        private static readonly int WalkRateId = Animator.StringToHash("WalkRate");
        private const int WalkMotion = 1; // Player.controllerの「歩く」

        private Vector2 _start; // 操作を始める場所
        private Vector3 _guideOffset; // 灯から見た案内の位置（画面の向き）
        private TurnDangerMark _marks;
        private SpriteRenderer _picture;
        private Animator _animator;
        private bool _turnedBefore, _facingWall;
        private bool _turned, _dangerSeen, _crossed, _circled;
        private bool _reversed; // 180度の案内が済んだか。長押しできたか、突起を通り過ぎたらtrue
        private Vector2 _lastDown; // 前に回り終えていたときの下の向き
        private GravityController _gravity;
        private bool _backOnFloor; // 一度回した後に、床が下の向きへ戻って立っている
        private float _dangerLeft, _guideWait;
        private string _shownGuide;

        private Vector2 Down => Movement.Axes.GravityDirection;
        // 右の壁の切れ目より上で、向かいの壁を下にしているか。高さだけでは、切れ目の棚と区別できない。
        private bool OnFarWall => Down == Vector2.left && Movement.transform.position.y > _gapPoint.position.y;

        protected override IEnumerator Start()
        {
            _turnedBefore = TrialHandover.TakeGravityTurned();
            _gravity = _shooter.GetComponent<GravityController>();
            _guideOffset = _guidePoint.position - _lamp.transform.position;
            _picture = _animation.GetComponent<SpriteRenderer>();
            _animator = _animation.GetComponent<Animator>();
            return base.Start();
        }

        protected override void ResetStage()
        {
            base.ResetStage();
            StopActing();
            _exitWalk.Stop();
            _soulHud.Show(false);
            if (_marks != null) _marks.enabled = false;
            _turned = _dangerSeen = _crossed = _circled = _backOnFloor = _reversed = false;
            _lastDown = Vector2.down;
            _dangerLeft = _guideWait = 0f;
            _shownGuide = null;
        }

        // ---- 導入 ----

        protected override void PrepareOpening()
        {
            if (_marks == null)
            {
                _marks = _session.Danger.gameObject.AddComponent<TurnDangerMark>();
                _marks.enabled = false;
            }
            _start = Movement.transform.position;
            Movement.PlaceAt(new Vector2(_entry.position.x, _start.y));
            PlaceLamp(_lampEntry.position);
        }

        protected override IEnumerator Opening()
        {
            StartCoroutine(MoveLamp(_lampStart.position, 0.8f));
            yield return WalkTo(_talkPoint.position.x, 0.8f);
            yield return new WaitForSeconds(0.3f);
            yield return Say(_explain, IsTrue);

            yield return WalkTo(_start.x + _backDistance + 0.03f, _walkSpeed);
            yield return PushWall();
            yield return BackAway();
            yield return Say(_puzzled);
        }

        private bool IsTrue(string condition) => condition == (_turnedBefore ? TurnedCondition : FirstCondition);

        // 進めないので速さは0。いつもの絵の選び方を休ませて、歩く絵だけを流す。
        private IEnumerator PushWall()
        {
            PlayWalk(_walkSpeed);
            yield return new WaitForSeconds(_pushSeconds);
        }

        // 歩く絵を逆から流し、壁を向いたまま下がる。向きは、会話が終わって操作を始めるまで変えない。
        private IEnumerator BackAway()
        {
            _facingWall = true;
            PlayWalk(-_backStepRate);
            // 壁の前で止まった場所から測る。WalkToは0.05手前で止まるので、その分だけ先を指す。
            yield return WalkTo(PlayerX - _backDistance - 0.05f, _backSpeed);
            _animation.enabled = true;
        }

        private void PlayWalk(float rate)
        {
            _animation.enabled = false;
            _animator.SetFloat(WalkRateId, rate);
            _animator.SetInteger(MotionId, WalkMotion);
        }

        private void StopActing()
        {
            _animation.enabled = true;
            _facingWall = false;
        }

        protected override IEnumerator FinishOpening()
        {
            StopActing();
            if (Vector2.Distance(Movement.transform.position, _start) > 0.1f) Movement.PlaceAt(_start);
            yield return Face(1);
            if (Vector2.Distance(_lamp.transform.position, _lampStart.position) > 0.05f)
                yield return MoveLamp(_lampStart.position, _settleSeconds);
            _soulHud.Show(true);
            StartPlay();
        }

        // ---- 操作中 ----

        protected override void Update()
        {
            base.Update();
            if (!Playing || _session.Talking || _session.Recovering || _menu.IsOpen) return;
            float height = Movement.transform.position.y;
            if (OnFarWall && Movement.IsGrounded) _crossed = true;
            if (Down != Vector2.down) _backOnFloor = false;
            else if (_turned && Movement.IsGrounded) _backOnFloor = true;
            WatchReverse(height);
            LeadLamp(height);
            WatchDanger();
            UpdateGuide(height);
        }

        // Q・Eのどちらでも、反転の設定でも同じになるように、押したキーではなく向きの変化で調べる。
        private void WatchReverse(float height)
        {
            if (!_gravity.IsRotating)
            {
                if (Down == -_lastDown && _shownGuide == _reverseText)
                {
                    _crossed = true;
                    FinishGuide(ref _reversed);
                }
                _lastDown = Down;
            }
            // 短押しだけで進む人には、突起を通り過ぎるまで案内を残す。
            if (height > _gapPoint.position.y + _reverseGuideLength) _reversed = true;
        }

        // 灯は先を行くが、離れすぎたら止まって待つ。後ろへは戻らない。
        private void LeadLamp(float height)
        {
            float lamp = _lamp.transform.position.y;
            float limit = _crossed ? _lampGoal.position.y : _gapPoint.position.y - _lead * 0.5f;
            bool move = (_turned || height > lamp) && lamp < limit && lamp - height < _lead;
            if (!move)
            {
                _session.StopLamp();
                return;
            }
            _session.StartLamp();
            // 始めは会話の邪魔にならない左寄りにいるので、上りながら道の中央へ寄る。
            Vector2 lampPoint = _lamp.transform.position;
            PlaceLamp(new Vector2(Mathf.MoveTowards(lampPoint.x, _gapPoint.position.x, Time.deltaTime), lampPoint.y));
        }

        // 最初の回転ができるまでは、教えることを1つに絞る。
        private void WatchDanger()
        {
            if (_dangerLeft > 0f) _dangerLeft -= Time.deltaTime;
            if (!TrialDisplay.TurnDanger || !_turned || _dangerSeen || _guideWait > 0f || _dialogue.IsPlaying) return;
            _marks.enabled = true;
            var danger = _session.Danger;
            if ((danger.Get(-1) | danger.Get(1) | danger.Get(2)) == TurnDanger.None) return;
            _dangerSeen = true;
            _dangerLeft = _dangerSeconds;
            _dialogue.Play(_danger);
        }

        private void UpdateGuide(float height)
        {
            if (_guideWait > 0f)
            {
                _guideWait -= Time.deltaTime;
                return;
            }
            string text = null;
            // 切れ目の棚などへ床向きで戻ったときも、回すところからもう一度案内する。
            if (!_turned || _backOnFloor) text = _turnText;
            // 切れ目の前では、急いで来た人にも180度の案内を先に見せる。
            else if (!_reversed && height > _reversePoint.position.y) text = _reverseText;
            else if (_dangerLeft > 0f) text = _dangerText;
            if (text == _shownGuide) return;
            _shownGuide = text;
            if (text == null) _guide.Clear();
            else ShowGuide(text);
        }

        protected override void OnStageNotice(TrialNotice notice)
        {
            if (!Playing) return;
            switch (notice.Kind)
            {
                case TrialNoticeKind.ActionDone:
                    if (notice.Value == (int)TrialAction.Turn90) FinishGuide(ref _turned);
                    break;
                case TrialNoticeKind.Recovered:
                case TrialNoticeKind.Rewound:
                    OnReturned(notice);
                    break;
                case TrialNoticeKind.FullCircle:
                    if (_circled || _dialogue.IsPlaying) break;
                    _circled = true;
                    _dialogue.Play(_fullCircle);
                    break;
                case TrialNoticeKind.Stalled:
                    if ((!_turned || _backOnFloor) && !_dialogue.IsPlaying) _dialogue.Play(_stallHint);
                    break;
            }
        }

        private void FinishGuide(ref bool done)
        {
            done = true;
            CompleteGuide();
            _shownGuide = null;
            _guideWait = _guideGap;
        }

        private void OnReturned(TrialNotice notice)
        {
            // 戻された場所が向かいの壁の上でなければ、もう一度渡る。
            _crossed = OnFarWall;
            _reversed &= OnFarWall;
            _lastDown = Down;
            if (notice.Value == (int)TrialFailure.AfterTurn && !ScoldingHeard) StartCoroutine(Scold());
        }

        private IEnumerator Scold()
        {
            // 時間を止めると画面の縁の警告も止まるので、戻った後の画面を描かせてから止める。
            yield return null;
            yield return null;
            if (Playing) SayWhileStopped(_scolding);
        }

        protected override void OnLineStarted(DialogueLine line)
        {
            base.OnLineStarted(line);
            if (line == _scolding.lines[0]) ScoldingHeard = true;
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            // 画面が回っても、案内はいつも画面の下に出す。
            _guidePoint.position = _lamp.transform.position + Camera.main.transform.rotation * _guideOffset;
            // 後ろ歩きからは、進む向きではなく壁の方を向かせる。
            if (_facingWall) _picture.flipX = false;
        }

        // ---- 締め ----

        protected override IEnumerator Ending()
        {
            _soulHud.Show(false);
            _marks.enabled = false;
            _glow.Flash();
            _audio.PlaySe(_clearSe);
            yield return new WaitForSeconds(_clearSeconds);
            yield return _exitWalk.Play();
        }
    }
}
