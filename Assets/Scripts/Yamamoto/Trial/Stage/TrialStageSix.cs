using System.Collections;
using UnityEngine;
using Yamamoto.Dialogue;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第6試練「神の目」の進行。
    /// 分かれ道と曲がり角の2か所でカンテラを止め、進路と重力変更の予約を順に試してもらう。
    /// 誤った進路を選んだときは、カンテラを止めも戻しもしない。自分で選び直すか、場外からの復帰になる。
    /// </summary>
    [DefaultExecutionOrder(460)] // TrialSessionの後
    public sealed class TrialStageSix : TrialStageFlow
    {
        [Header("場所")]
        [SerializeField, Tooltip("分かれ道の中央。カンテラが止まる")] private Transform _fork;
        [SerializeField, Tooltip("左の曲がり角。カンテラが止まる")] private Transform _corner;
        [SerializeField, Tooltip("曲がり角の手前の練習地点。左へ進み始めてから使う")] private TrialZone _checkpoint;

        [SerializeField] private TrialSoulHud _soulHud;

        [Header("台本")]
        [SerializeField, Tooltip("神：この先は道が分かれておる")] private DialogueScript _ask;
        [SerializeField, Tooltip("心：？")] private DialogueScript _question;
        [SerializeField, Tooltip("シスター：ここからでは〜　神：我が視座を貸そう　心：最初から〜")] private DialogueScript _lend;
        [SerializeField, Tooltip("神：次に踏む大地も定めておけるぞ")] private DialogueScript _reserve;
        [SerializeField, Tooltip("初めて誤った進路に入ったときの小言")] private DialogueScript _scolding;
        [SerializeField, Tooltip("心：見るだけじゃ、あの灯りには伝わらないわね")] private DialogueScript _onlyLooking;
        [SerializeField] private DialogueScript _stallHint;

        [Header("案内の文")]
        [SerializeField] private string _lookText = "マウスの右ボタンを長押しして見渡す";
        [SerializeField] private string _chooseText = "W・A・S・D で進路を選び、右ボタンを離して決定";
        [SerializeField] private string _releaseText = "右ボタンを離して決定";
        [SerializeField] private string _reserveText = "まず、右ボタンを押したまま Q・E で重力変更を予約";
        [SerializeField] private string _applyText = "右ボタンを離して回転。進路はその後で選ぶ";
        [SerializeField, Tooltip("重力と進路を同時に選んだとき")]
        private string _bothText = "右ボタンを離すと反映。灯は矢印の向きへ進む";
        [SerializeField, Tooltip("止まっている灯に、今と同じ向きを選んだとき")]
        private string _noWayText = "そちらに道はない。別の進路を選ぼう";
        [SerializeField, Tooltip("動いている灯に、今と同じ向きを選んだとき")]
        private string _sameWayText = "灯はもう、その向きへ進んでいる";
        [SerializeField, Min(0f), Tooltip("上の2つを出しておく時間（秒）")] private float _replySeconds = 2f;
        [SerializeField, Range(0f, 1f), Tooltip("案内の高さ。0で画面の下端")] private float _guideHeight = 0.13f;

        [Header("導入（第8の冒頭と構図を合わせる）")]
        [SerializeField, Tooltip("始めの位置。カンテラからの横の距離")] private float _startOffset = -1.2f;
        [SerializeField, Tooltip("振り返る位置")] private float _turnOffset = 3.5f;
        [SerializeField, Tooltip("戻って立つ位置。操作もここから始まる")] private float _homeOffset = 2.2f;
        [SerializeField, Range(0f, 1f)] private float _walkSpeed = 0.35f;
        [SerializeField, Min(0f), Tooltip("灯が上から下りてきて止まるまで")] private float _arriveSeconds = 0.6f;
        [SerializeField, Min(0f)] private float _arriveHeight = 0.8f;
        [SerializeField, Min(0f), Tooltip("灯が来ないことに気づくまで")] private float _noticeSeconds = 0.35f;
        [SerializeField, Min(0f), Tooltip("左右を見渡すとき、片側を見る時間")] private float _lookSeconds = 0.35f;

        [Header("進行")]
        [SerializeField, Min(0f), Tooltip("誤った進路にこれだけ進んだら小言を出す（秒）")] private float _wrongSeconds = 1.5f;
        [SerializeField, Min(0f), Tooltip("クリア後のカンテラの速さ")] private float _exitLampSpeed = 1.8f;
        [SerializeField, Min(0f)] private float _exitSeconds = 0.5f;

        // 神の目を授かるまで使えない能力。外している間は、進路の輪と矢印も描かれない。
        private const PlayerAbility Gift = PlayerAbility.DivineEye | PlayerAbility.Route | PlayerAbility.ReserveTurn;

        private DivineEyeController _eye;
        private GravityController _gravity;
        private TurnDangerMark _dangerMark;
        private Vector2 _checkpointSize;
        private float _wrongTime;
        private string _shownText, _reply;
        private float _replyLeft;
        private bool _routeChosen; // 神の目を開いている間に進路を選び、まだ結果が出ていない
        private bool _atCorner, _reserveTold, _scolded, _hinted, _lookedOnly;

        private bool Halted => !_lamp.IsScrolling;
        private bool OnFloor => Movement.Axes.UpDirection == Vector2.up;
        private bool Free => Playing && !_session.Talking && !_session.Recovering && !_session.Cleared;

        protected override IEnumerator Start()
        {
            _eye = _shooter.GetComponent<DivineEyeController>();
            _eye.DirectionConfirmed += OnRoute;
            _gravity = _shooter.GetComponent<GravityController>();
            _checkpointSize = _checkpoint.size;
            yield return base.Start();
        }

        protected override void ResetStage()
        {
            base.ResetStage();
            _wrongTime = 0f;
            _shownText = null;
            _replyLeft = 0f;
            _routeChosen = false;
            _atCorner = _reserveTold = _scolded = _hinted = _lookedOnly = false;
            _checkpoint.size = Vector2.zero;
            _soulHud.Show(false);
            if (_dangerMark != null) _dangerMark.enabled = false;
        }

        // ---- 導入 ----

        protected override void PrepareOpening()
        {
            _session.Withhold(Gift);
            PlacePlayerX(_fork.position.x + _startOffset);
            PlaceLamp((Vector2)_fork.position + Vector2.up * _arriveHeight);
        }

        protected override IEnumerator Opening()
        {
            float center = _fork.position.x;
            yield return MoveLamp(_fork.position, _arriveSeconds);
            yield return Say(_ask);
            yield return WalkTo(center + _turnOffset, _walkSpeed);
            yield return new WaitForSeconds(_noticeSeconds);
            yield return Face(-1);
            yield return Say(_question);
            yield return WalkTo(center + _homeOffset, _walkSpeed);
            yield return new WaitForSeconds(_lookSeconds);
            yield return Face(1);
            yield return new WaitForSeconds(_lookSeconds);
            yield return Face(-1);
            yield return Say(_lend);
        }

        protected override IEnumerator FinishOpening()
        {
            PlaceLamp(_fork.position);
            PlacePlayerX(_fork.position.x + _homeOffset);
            yield return Face(-1);
            // 会話を飛ばしたときも、ここで必ず授かる。
            _session.Withhold(PlayerAbility.None);
            if (_dangerMark == null) _dangerMark = _shooter.gameObject.AddComponent<TurnDangerMark>();
            _dangerMark.enabled = true;
            _soulHud.Show(true);
            StartPlay();
        }

        protected override void OnLineStarted(DialogueLine line)
        {
            base.OnLineStarted(line);
            if (line == _lend.lines[1]) // 我が視座を貸そう
            {
                _glow.Flash();
                _session.Withhold(PlayerAbility.None);
            }
            if (line == _scolding.lines[0]) ScoldingHeard = true;
        }

        // ---- 操作中 ----

        protected override void Update()
        {
            base.Update();
            if (!Free)
            {
                _routeChosen = false;
                HideGuide();
                return;
            }
            // 分かれ道で選ぶ前に先へ歩いても、練習地点を更新しない。
            if (_lamp.transform.position.x < _fork.position.x - 3f) _checkpoint.size = _checkpointSize;
            StopAtCorner();
            WatchWrongWay();
            WatchSameWay();
            if (Free) UpdateGuide();
        }

        // 進路が決まったら、止まっていたカンテラを動かす。
        private void OnRoute(Vector2 direction)
        {
            if (!Playing) return;
            _wrongTime = 0f;
            _scolded = _routeChosen = false;
            _session.StartLamp();
        }

        private void StopAtCorner()
        {
            if (!_atCorner && _lamp.IsScrolling && _lamp.MoveDirection == Vector2.left &&
                _lamp.transform.position.x <= _corner.position.x)
            {
                _atCorner = true;
                _session.StopLamp();
                PlaceLamp(_corner.position);
                _eye.RestoreDirection(); // 練習なので、次の進路をすぐ選べるようにする
            }
            if (!_atCorner || !Halted || _reserveTold || _eye.IsDivineEyeActive) return;
            _reserveTold = true;
            SayWhileStopped(_reserve);
        }

        private void WatchWrongWay()
        {
            if (!IsWrongWay())
            {
                _wrongTime = 0f;
                return;
            }
            _wrongTime += Time.deltaTime;
            if (_scolded || _wrongTime < _wrongSeconds || _eye.IsDivineEyeActive) return;
            _scolded = true;
            // 「もう一度見よ」と言われた直後に、選び直せるようにする。
            _eye.RestoreDirection();
            if (!ScoldingHeard) SayWhileStopped(_scolding);
        }

        // 正しい道は「曲がり角まで左、そこから上」。
        private bool IsWrongWay()
        {
            if (Halted) return false;
            Vector2 direction = _lamp.MoveDirection;
            return direction != (_atCorner ? Vector2.up : Vector2.left);
        }

        // 今と同じ向きを選ぶと、進路は決まらず通知も来ない。何も起きなかったように見えないよう、一言返す。
        private void WatchSameWay()
        {
            if (_eye.IsDivineEyeActive)
            {
                _routeChosen = _eye.RoutePreview != Vector2.zero;
                _replyLeft = 0f;
                return;
            }
            // 重力も予約していたら、回り終わったときに進路が決まる。
            if (!_routeChosen || _gravity.IsRotating) return;
            _routeChosen = false;
            _reply = Halted ? _noWayText : _sameWayText;
            _replyLeft = _replySeconds;
        }

        // 今できていないことに合わせて、案内を1つだけ出す。
        private void UpdateGuide()
        {
            if (_gravity.IsRotating) return; // 回り終わるまでは、次の案内を決めない
            if (_replyLeft > 0f)
            {
                _replyLeft -= Time.deltaTime;
                Present(_reply);
                return;
            }
            string text = null;
            bool looking = _eye.IsDivineEyeActive;
            bool chosen = _eye.RoutePreview != Vector2.zero;
            if (_atCorner && OnFloor && !IsWrongWay())
                text = !looking || _eye.PlannedTurns == 0 ? _reserveText : chosen ? _bothText : _applyText;
            else if (Halted || IsWrongWay())
                text = !looking ? _lookText : chosen ? _releaseText : _chooseText;

            Present(text);
        }

        private void Present(string text)
        {
            if (text == _shownText) return;
            _shownText = text;
            if (text != null) ShowGuide(text);
            else CompleteGuide(); // 課題ができた
        }

        private void HideGuide()
        {
            if (_shownText == null) return;
            _shownText = null;
            _guide.Clear();
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            // 視野が広がっても画面が回っても、案内を画面の下中央に置く。
            var view = _camera.GetComponent<Camera>();
            Vector3 point = view.ViewportToWorldPoint(new Vector3(0.5f, _guideHeight, 0f));
            _guidePoint.position = new Vector3(point.x, point.y, _guidePoint.position.z);
        }

        protected override void OnStageNotice(TrialNotice notice)
        {
            if (!Playing) return;
            switch (notice.Kind)
            {
                case TrialNoticeKind.Rewound:
                    ReturnToPractice();
                    break;
                case TrialNoticeKind.EyeUnused:
                    if (Halted && notice.Value >= 2 && !_lookedOnly) _lookedOnly = _dialogue.Play(_onlyLooking);
                    break;
                case TrialNoticeKind.Stalled:
                    if (Halted && !_hinted) _hinted = _dialogue.Play(_stallHint);
                    break;
            }
        }

        // 分かれ道へ戻ったら選ぶところから、曲がり角の手前なら灯が左へ進むところから。
        private void ReturnToPractice()
        {
            _atCorner = _scolded = false;
            _wrongTime = 0f;
            if (_lamp.MoveDirection == Vector2.left) _session.StartLamp();
        }

        // ---- 締め ----

        protected override IEnumerator Ending()
        {
            _dangerMark.enabled = false;
            _soulHud.Show(false);
            _glow.Flash();
            _audio.PlaySe(_clearSe);
            // 壁を歩く演出なので、横歩き専用のWalkToは使わない。入力の受け付けは、暗転後に土台が戻す。
            _shooter.GetComponent<PlayerMovementInput>().enabled = false;
            Movement.SetMovementLocked(false);
            // 壁を床にして、灯と一緒に上へ歩く。
            Movement.SetHorizontalInput(_walkSpeed * Vector2.Dot(Movement.Axes.RightDirection, Vector2.up));
            _lamp.SetMoveSpeed(_exitLampSpeed);
            _lamp.SetScrollingEnabled(true);
            yield return _curtain.Wait(_exitSeconds);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_eye != null) _eye.DirectionConfirmed -= OnRoute;
        }
    }
}
