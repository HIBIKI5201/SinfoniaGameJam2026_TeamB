using System.Collections;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Dialogue;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第3試練「魂の救済」の進行。暗転や会話などの共通の流れは TrialStageFlow にある。
    /// ここでは、敵の登場、ロザリオへの加護、最後の魂の見送りと祈りの順番を決める。
    /// </summary>
    [DefaultExecutionOrder(460)] // TrialSessionの後
    public sealed class TrialStageThree : TrialStageFlow
    {
        [Header("第3：場所")]
        [SerializeField, Tooltip("シスターが立ち止まる場所。Startの目印と同じX")] private Transform _standPoint;
        [SerializeField, Tooltip("カンテラが止まる場所。Startの目印のlampPointと同じ")] private Transform _lampPoint;
        [SerializeField, Tooltip("カメラで見せる段差の下")] private Transform _lowerPoint;
        [SerializeField, Tooltip("加護の光が集まる場所。シスターの子に置く")] private Transform _chest;

        [Header("第3：部品")]
        [SerializeField] private SkeletonEntrance _skeletons;
        [SerializeField] private BlessingLight _blessing;
        [SerializeField] private TrialSoulHud _soulHud;
        [SerializeField] private AudioGroup _blessSe;

        [Header("第3：台本")]
        [SerializeField, Tooltip("神：遺跡を彷徨う彼らの魂に安息はない。")] private DialogueScript _wandering;
        [SerializeField, Tooltip("シスター：あの方々にも届くのでしょうか？／神：祈りを込めて撃ち、彼らの魂を解き放て")] private DialogueScript _bless;
        [SerializeField, Tooltip("シスター：……どうか、神様のもとで安息を得られますように。")] private DialogueScript _prayer;
        [SerializeField, Tooltip("神：さあ、往くのだ。哀れな子羊たちのもとへ")] private DialogueScript _go;
        [SerializeField, Tooltip("一度も当てずに撃てなくなったときの小言")] private DialogueScript _scolding;
        [SerializeField] private DialogueScript _stallHint;

        [Header("第3：案内")]
        [SerializeField] private string _aimText = "マウスで狙い、左クリックで射撃";
        [SerializeField] private string _holdText = "長押しで連射。1発10ソウル";
        [SerializeField, Min(0f)] private float _holdGuideSeconds = 6f;

        [Header("第3：演出")]
        [SerializeField, Min(0f), Tooltip("幕が開いたとき、立ち止まる場所よりどれだけ左にいるか")] private float _walkIn = 2.4f;
        [SerializeField, Range(0f, 1f)] private float _walkSpeed = 0.35f;
        [SerializeField, Min(0f), Tooltip("カメラが動き始めてから、最初の1体が歩き出すまで（秒）")] private float _enterDelay = 0.8f;
        [SerializeField, Min(0f), Tooltip("祈りの前に、光を見送る間（秒）")] private float _farewellSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("祈りの後の間（秒）")] private float _afterPrayerSeconds = 0.9f;
        [SerializeField, Min(0f), Tooltip("灯が先に進んでから、シスターが気づくまで（秒）")] private float _noticeSeconds = 0.5f;
        [SerializeField, Range(0f, 1f), Tooltip("慌てて追いかける速さ")] private float _chaseSpeed = 0.8f;
        [SerializeField, Min(0f)] private float _exitLampSpeed = 1.8f;

        private bool _hinted;

        protected override void ResetStage()
        {
            base.ResetStage();
            _hinted = false;
            _soulHud.Show(false);
            _blessing.Clear();
            _skeletons.Hold();
        }

        // ---- 導入 ----

        // 第2の終わりから続けて、二人が右へ歩いてくるところから見せる。
        protected override void PrepareOpening()
        {
            PlacePlayerX(_standPoint.position.x - _walkIn);
            PlaceLamp((Vector2)_lampPoint.position + Vector2.left * _walkIn);
        }

        protected override IEnumerator Opening()
        {
            var lamp = StartCoroutine(MoveLamp(_lampPoint.position, 1.4f));
            yield return WalkTo(_standPoint.position.x, _walkSpeed);
            yield return lamp;
            yield return Say(_wandering);
            StartCoroutine(EnterSkeletons());
            yield return ShowPoint(_lowerPoint);
            yield return Say(_bless);
            _audio.PlaySe(_blessSe);
            _glow.Flash();
            yield return _blessing.Play(_lamp.transform, _chest);
        }

        private IEnumerator EnterSkeletons()
        {
            yield return new WaitForSeconds(_enterDelay);
            _skeletons.Enter();
        }

        protected override IEnumerator FinishOpening()
        {
            _blessing.Clear();
            _skeletons.EnterAll();
            if (Mathf.Abs(PlayerX - _standPoint.position.x) > 0.1f) PlacePlayerX(_standPoint.position.x);
            PlaceLamp(_lampPoint.position);
            StartPlay();
            _soulHud.Show(true);
            ShowGuide(_aimText);
            yield break;
        }

        // ---- 操作中 ----

        protected override void OnStageNotice(TrialNotice notice)
        {
            if (!Playing) return;
            switch (notice.Kind)
            {
                case TrialNoticeKind.ActionDone:
                    if (notice.Value == (int)TrialAction.Rosary) StartCoroutine(ExplainHolding());
                    break;
                case TrialNoticeKind.SoulsRefilled:
                    // 負の値は、まだ一度も敵に当てていない印。
                    if (notice.Value < 0 && !ScoldingHeard) _dialogue.Play(_scolding);
                    break;
                case TrialNoticeKind.Stalled:
                    if (!_hinted && !_dialogue.IsPlaying) _hinted = _dialogue.Play(_stallHint);
                    break;
            }
        }

        // 最初の1発が撃てたら、達成を見せてから次の説明に替える。
        private IEnumerator ExplainHolding()
        {
            CompleteGuide();
            while (_guide.Showing) yield return null;
            if (Playing) ShowGuide(_holdText, _holdGuideSeconds);
        }

        protected override void OnLineStarted(DialogueLine line)
        {
            base.OnLineStarted(line);
            if (line == _scolding.lines[0]) ScoldingHeard = true;
        }

        protected override void Update()
        {
            base.Update();
            if (!Playing || !_skeletons.AllDefeated) return;
            // 最後の魂の行方を、照準や案内で遮らない。
            _dialogue.Cancel();
            StopPlay();
            _soulHud.Show(false);
        }

        // ---- 締め ----

        protected override IEnumerator Ending()
        {
            _glow.Flash();
            _audio.PlaySe(_clearSe);
            for (float t = 0f; t < 2f && !Movement.IsGrounded; t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(_farewellSeconds);
            yield return Face(-1);
            yield return Say(_prayer);
            yield return new WaitForSeconds(_afterPrayerSeconds);
            yield return Say(_go);
            _lamp.SetMoveSpeed(_exitLampSpeed);
            _lamp.SetScrollingEnabled(true);
            yield return new WaitForSeconds(_noticeSeconds);
            // 暗転の間も走り続けるので、終わりを待たない。
            StartCoroutine(WalkTo(PlayerX + 8f, _chaseSpeed));
            yield return new WaitForSeconds(0.4f);
        }
    }
}
