using System.Collections;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Dialogue;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第4試練「天を駆ける」の進行。
    /// 先に上がった灯に呼ばれ、普通のジャンプでは届かないことを見せてから、靴に加護を授けて操作を渡す。
    /// 上段に着地したかどうかは TrialSession が調べる。
    /// </summary>
    [DefaultExecutionOrder(460)] // TrialSessionの後
    public sealed class TrialStageFour : TrialStageFlow
    {
        [Header("第4試練の場所")]
        [SerializeField, Tooltip("幕が開いたときのシスターの位置")] private Transform _entry;
        [SerializeField, Tooltip("幕が開いたときのカンテラの位置")] private Transform _lampEntry;
        [SerializeField, Tooltip("シスターを待つカンテラの位置")] private Transform _lampWait;
        [SerializeField, Tooltip("右上の足場で待つカンテラの位置")] private Transform _lampLedge;

        [SerializeField, Tooltip("クリアの後、灯と一緒に画面の外へ歩く")] private TrialExitWalk _exitWalk;

        [Header("加護")]
        [SerializeField] private BlessingLight _blessing;
        [SerializeField, Tooltip("シスターの足元。Playerの子に置く")] private Transform _feet;
        [SerializeField] private TrialSoulHud _soulHud;
        [SerializeField] private AudioGroup _blessSe;

        [Header("台本")]
        [SerializeField, Tooltip("神：我がもとへ来るがよい")] private DialogueScript _come;
        [SerializeField, Tooltip("心：？　届かずに着地した後")] private DialogueScript _puzzled;
        [SerializeField, Tooltip("神：その靴にも、我が加護を授けよう")] private DialogueScript _gift;
        [SerializeField, Tooltip("心：……靴にまで？")] private DialogueScript _doubt;
        [SerializeField, Tooltip("神：さあ、聖靴で我がもとまで駆け上がれ")] private DialogueScript _call;
        [SerializeField, Tooltip("初めて上段に届かず戻ったときの小言")] private DialogueScript _scolding;
        [SerializeField, Tooltip("神：ふむ、足りなくなったか。……　初めて補充したときだけ。時間で消える")] private DialogueScript _refill;
        [SerializeField, Tooltip("重力を先に変えたときの一言。時間で消える")] private DialogueScript _tooEarly;
        [SerializeField, Tooltip("進展がないときの心の声。時間で消える")] private DialogueScript _stallHint;
        [SerializeField] private string _guideText = "空中で W または Space を長押し";

        [Header("演出（秒）")]
        [SerializeField, Range(0.1f, 1f), Tooltip("歩いて入る速さ。1で走る速さ")] private float _walkSpeed = 0.6f;
        [SerializeField, Min(0f), Tooltip("灯が右上へ上がる時間")] private float _riseSeconds = 1f;
        [SerializeField, Min(0f), Tooltip("届かずに着地した後の、無言の間")] private float _silenceSeconds = 0.7f;
        [SerializeField, Min(0f), Tooltip("上段の灯を明るく見せる時間")] private float _shineSeconds = 0.4f;
        [SerializeField, Min(0f), Tooltip("飛ばしたときに、灯が最後の位置へ移る時間")] private float _settleSeconds = 0.35f;
        [SerializeField, Min(0f), Tooltip("上段に着地してから、灯と歩き出すまで")] private float _clearSeconds = 0.4f;

        private Vector2 _start; // 操作を始める場所
        private bool _turned, _finished;
        private bool _refillTold; // 補充の一言を聞いたか。初回失敗の小言（ScoldingHeard）とは別に数え、やり直しても戻さない
        private bool _refillWaiting; // 補充の一言を、これから出す

        protected override void ResetStage()
        {
            base.ResetStage();
            _blessing.Clear();
            _exitWalk.Stop();
            _soulHud.Show(false);
            // クリアして次へ進むときだけ渡す。やり直しとタイトルへの退出では消える。
            TrialHandover.GravityTurned = _finished && _turned;
            _turned = _finished = _refillWaiting = false;
        }

        // ---- 導入 ----

        protected override void PrepareOpening()
        {
            // 加護を授かるまでは、灯のまわりの紫の輪（重力）を見せない。
            _session.Withhold(PlayerAbility.Boots | PlayerAbility.Gravity);
            _start = Movement.transform.position;
            Movement.PlaceAt(new Vector2(_entry.position.x, _start.y));
            PlaceLamp(_lampEntry.position);
        }

        protected override IEnumerator Opening()
        {
            StartCoroutine(MoveLamp(_lampWait.position, 0.8f));
            yield return WalkTo(_start.x, _walkSpeed);
            yield return MoveLamp(_lampLedge.position, _riseSeconds);
            yield return Say(_come);
            yield return JumpInVain();
            yield return new WaitForSeconds(_silenceSeconds);
            yield return Say(_puzzled);

            yield return Say(_gift);
            _audio.PlaySe(_blessSe);
            _glow.Flash();
            yield return _blessing.Play(_lamp.transform, _feet);
            _session.Withhold(PlayerAbility.None);
            yield return Say(_doubt);
            _glow.Flash();
            yield return new WaitForSeconds(_shineSeconds);
            yield return Say(_call);
        }

        // 入力は受け付けていないので、押したままのキーで聖靴を撃つことはない。
        private IEnumerator JumpInVain()
        {
            Movement.SetMovementLocked(false);
            Movement.TryJump();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            while (!Movement.IsGrounded) yield return null;
            LockPlayer(true);
        }

        protected override IEnumerator FinishOpening()
        {
            _blessing.Clear();
            _session.Withhold(PlayerAbility.None);
            // ジャンプや移動の途中で飛ばされても、同じ足場に立たせる。
            if (Vector2.Distance(Movement.transform.position, _start) > 0.1f) Movement.PlaceAt(_start);
            yield return Face(1);
            if (Vector2.Distance(_lamp.transform.position, _lampLedge.position) > 0.05f)
                yield return MoveLamp(_lampLedge.position, _settleSeconds);
            _soulHud.Show(true);
            StartPlay();
            ShowGuide(_guideText);
        }

        // ---- 操作中 ----

        protected override void OnStageNotice(TrialNotice notice)
        {
            if (!Playing) return;
            switch (notice.Kind)
            {
                case TrialNoticeKind.ActionDone:
                    var action = (TrialAction)notice.Value;
                    if (action == TrialAction.Turn90 || action == TrialAction.Turn180) _turned = true;
                    break;
                case TrialNoticeKind.BootsMissed:
                    // 補充の一言の途中なら打ち切らず、次に届かなかったときに言う。
                    if (!ScoldingHeard && !TellingRefill && !_refillWaiting && OnLowerFloor()) SayWhileStopped(_scolding);
                    break;
                case TrialNoticeKind.SoulsRefilled:
                    // 補充は何度でも行われる。言うのは初めの1回だけ。
                    if (!_refillTold) _refillWaiting = true;
                    break;
                case TrialNoticeKind.EarlyTurn:
                    if (!TellingRefill && !_refillWaiting) _dialogue.Play(_tooEarly);
                    break;
                case TrialNoticeKind.Stalled:
                    if (!_dialogue.IsPlaying && !_refillWaiting) _dialogue.Play(_stallHint);
                    break;
            }
        }

        // 着地の小言と同じフレームに補充されても失わないように、入力で送る会話が閉じるまで待って出す。
        protected override void Update()
        {
            base.Update();
            if (!_refillWaiting || !Playing || _session.Talking || _dialogue.IsManual || _menu.IsOpen) return;
            _refillWaiting = false;
            _dialogue.Play(_refill);
        }

        private bool TellingRefill => _dialogue.Current == _refill.lines[0];

        // 重力を変えて壁に降りたときは、届かなかったことにしない。
        private bool OnLowerFloor() =>
            Movement.Axes.GravityDirection == Vector2.down && Movement.transform.position.y < _lampLedge.position.y;

        protected override void OnLineStarted(DialogueLine line)
        {
            base.OnLineStarted(line);
            if (line == _scolding.lines[0]) ScoldingHeard = true;
            if (line == _refill.lines[0]) _refillTold = true;
        }

        // ---- 締め ----

        protected override IEnumerator Ending()
        {
            _soulHud.Show(false);
            _glow.Flash();
            _audio.PlaySe(_clearSe);
            yield return new WaitForSeconds(_clearSeconds);
            yield return _exitWalk.Play();
        }

        protected override IEnumerator FinishEnding()
        {
            _finished = true;
            return CloseStage();
        }
    }
}
