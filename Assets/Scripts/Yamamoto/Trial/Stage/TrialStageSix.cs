using System.Collections;
using UnityEngine;
using Yamamoto.Dialogue;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第6試練「神の目」の進行。
    /// 上の縦穴の左の壁を歩いて来て、分かれ道の中央に下りる。
    /// 分かれ道と曲がり角の2か所でカンテラを止め、進路と重力変更の予約を順に試してもらう。
    /// 誤った進路を選んでも、カンテラは止めも戻しもしない。小言と案内を出すだけで、操作も止めない。
    /// 自分で選び直すか、置いていかれて場外からの復帰になる。
    /// </summary>
    [DefaultExecutionOrder(460)] // TrialSessionの後
    public sealed class TrialStageSix : TrialStageFlow
    {
        [Header("場所")]
        [SerializeField, Tooltip("分かれ道の中央。カンテラが止まる")] private Transform _fork;
        [SerializeField, Tooltip("左の曲がり角。カンテラが止まる")] private Transform _corner;
        [SerializeField, Tooltip("終点。曲がり角から上へ来たときだけ使う")] private TrialZone _goal;
        [SerializeField, Tooltip("曲がり角の手前の練習地点。左へ進み始めてから使う")] private TrialZone _checkpoint;

        [SerializeField, Tooltip("始めのシスターの位置。縦穴の左の壁に立つ")] private Transform _entry;
        [SerializeField, Tooltip("始めのカンテラの位置")] private Transform _lampEntry;
        [SerializeField, Tooltip("シスターがこの高さまで下りたら、大地の向きが下へ戻る")] private Transform _turnPoint;
        [SerializeField, Tooltip("道の外側。来た道と出口の先もここに入る")] private TrialSurroundings _surroundings;
        [SerializeField, Tooltip("クリアの後、灯と一緒に画面の外へ歩く")] private TrialExitWalk _exitWalk;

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
        [SerializeField, Range(0f, 1f), Tooltip("左の壁を歩いて来る速さ")] private float _entrySpeed = 0.6f;
        [SerializeField, Min(0f), Tooltip("灯が縦穴を下りてくる時間")] private float _entrySeconds = 2.8f;
        [SerializeField, Tooltip("振り返る位置")] private float _turnOffset = 3.5f;
        [SerializeField, Tooltip("戻って立つ位置。操作もここから始まる")] private float _homeOffset = 2.2f;
        [SerializeField, Range(0f, 1f)] private float _walkSpeed = 0.35f;
        [SerializeField, Min(0f), Tooltip("大地の向きが変わってから、灯が分かれ道の中央に着くまで")] private float _arriveSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("灯が来ないことに気づくまで")] private float _noticeSeconds = 0.35f;
        [SerializeField, Min(0f), Tooltip("左右を見渡すとき、片側を見る時間")] private float _lookSeconds = 0.35f;

        [Header("進行")]
        [SerializeField, Min(0f), Tooltip("誤った進路にこれだけ進んだら小言を出す（秒）")] private float _wrongSeconds = 1.5f;

        // 神の目を授かるまで使えない能力。外している間は、進路の輪と矢印も描かれない。
        private const PlayerAbility Gift = PlayerAbility.DivineEye | PlayerAbility.Route | PlayerAbility.ReserveTurn;

        private const int LeftWall = 3; // 左が下の向き

        private DivineEyeController _eye;
        private GravityController _gravity;
        private MiasmaRenderer _effects;
        private TurnDangerMark _dangerMark;
        private Vector2 _checkpointSize, _goalSize;
        private Vector2 _start; // 操作を始める場所
        private float _wrongTime;
        private string _shownText, _reply;
        private float _replyLeft;
        private bool _routeChosen; // 神の目を開いている間に進路を選び、まだ結果が出ていない
        private bool _atCorner, _reserveTold, _scolded, _hinted, _lookedOnly;
        private bool _onExitWay; // 灯が曲がり角から上への道にいる

        private bool Halted => !_lamp.IsScrolling;
        private bool OnFloor => Movement.Axes.UpDirection == Vector2.up;
        private bool Free => Playing && !_session.Talking && !_session.Recovering && !_session.Cleared;

        protected override IEnumerator Start()
        {
            _eye = _shooter.GetComponent<DivineEyeController>();
            _eye.DirectionConfirmed += OnRoute;
            _gravity = _shooter.GetComponent<GravityController>();
            _effects = _camera.GetComponent<MiasmaRenderer>();
            _checkpointSize = _checkpoint.size;
            _goalSize = _goal.size;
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
            _checkpoint.size = _goal.size = Vector2.zero;
            _onExitWay = false;
            _soulHud.Show(false);
            _surroundings.Open();
            _exitWalk.Stop();
            if (_dangerMark != null) _dangerMark.enabled = false;
        }

        // ---- 導入 ----

        protected override void PrepareOpening()
        {
            _session.Withhold(Gift);
            _start = Movement.transform.position;
            _gravity.SetGravity(LeftWall);
            Movement.PlaceAt(_entry.position);
            PlaceLamp(_lampEntry.position);
        }

        protected override IEnumerator Opening()
        {
            float center = _fork.position.x;
            yield return ComeDown();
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

        // 左の壁を床にして縦穴を下り、分かれ道の手前で大地の向きが戻って、中央に下りる。
        private IEnumerator ComeDown()
        {
            StartCoroutine(MoveLamp(new Vector2(_fork.position.x, _turnPoint.position.y - 1.6f), _entrySeconds));
            // 壁を歩く演出なので、横歩き専用のWalkToは使わない。
            _shooter.GetComponent<PlayerMovementInput>().enabled = false;
            Movement.SetMovementLocked(false);
            for (float t = 0f; t < 6f && Movement.transform.position.y > _turnPoint.position.y; t += Time.deltaTime)
            {
                Movement.SetHorizontalInput(_entrySpeed * Vector2.Dot(Movement.Axes.RightDirection, Vector2.down));
                yield return null;
            }
            Movement.SetHorizontalInput(0f);
            StartCoroutine(MoveLamp(_fork.position, _arriveSeconds));
            if (!_gravity.TryRotateGravity(1)) _gravity.SetGravity(0);
            for (float t = 0f; t < 3f && (_gravity.IsRotating || !Movement.IsGrounded); t += Time.deltaTime) yield return null;
            LockPlayer(true);
            yield return new WaitForSeconds(_noticeSeconds);
        }

        protected override IEnumerator FinishOpening()
        {
            // 壁を歩いている途中や、回っている途中で飛ばされても、同じ床に立たせる。
            if (_gravity.IsRotating || Movement.Axes.GravityDirection != Vector2.down) _gravity.SetGravity(0);
            PlaceLamp(_fork.position);
            Movement.PlaceAt(_start);
            _surroundings.Close();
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
            // 進路を練習している間は、設定がOFFでもWASDを見せる。
            _effects.ForceRouteKeys = Playing;
            // 曲がり角に着いてからは予約の練習なので、設定がOFFでも予約できる。
            _eye.ForceReserveTurn = Playing && _atCorner;
            if (!Free)
            {
                _routeChosen = false;
                HideGuide();
                return;
            }
            // 分かれ道で選ぶ前に先へ歩いても、練習地点を更新しない。
            if (_lamp.transform.position.x < _fork.position.x - 3f) _checkpoint.size = _checkpointSize;
            StopAtCorner();
            WatchGoal();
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
            Vector2 at = _lamp.transform.position;
            // 右へ戻ったら、次に来たときにもう一度止める。
            if (at.x > _corner.position.x + 0.5f) _atCorner = false;
            if (!_atCorner && _lamp.IsScrolling && _lamp.MoveDirection == Vector2.left &&
                at.x <= _corner.position.x && Mathf.Abs(at.y - _corner.position.y) < 1f)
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
            // 時間も灯も止めない短い発話。ほかの会話の途中なら、終わってから出す。
            if (!ScoldingHeard && !_dialogue.Play(_scolding)) return;
            _scolded = true;
            // 「もう一度見よ」と言われた直後に、選び直せるようにする。
            _eye.RestoreDirection();
        }

        // 正しい道は「曲がり角まで左、そこから上」。道から外れていれば、そこへ戻る向きも正しい。
        private bool IsWrongWay()
        {
            if (Halted) return false;
            Vector2 offset = _lamp.transform.position - _corner.position, right;
            if (Mathf.Abs(offset.x) < 0.5f) right = Vector2.up;
            else if (Mathf.Abs(offset.y) >= 1f) right = offset.y > 0f ? Vector2.down : Vector2.up;
            else right = offset.x > 0f ? Vector2.left : Vector2.right;
            return _lamp.MoveDirection != right;
        }

        // 灯は壁の中も進めるので、来た道などから横切って終点に入っても、クリアにしない。
        private void WatchGoal()
        {
            Vector2 offset = _lamp.transform.position - _corner.position;
            if (Mathf.Abs(offset.x) > 0.5f) _onExitWay = false;
            else if (_atCorner && Mathf.Abs(offset.y) < 1f) _onExitWay = true;
            _goal.size = _onExitWay ? _goalSize : Vector2.zero;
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
            _surroundings.Open();
            _glow.Flash();
            _audio.PlaySe(_clearSe);
            // 着地の途中なら少し待つ。横穴や空中など、歩いて出られない所にいれば TrialExitWalk が左の壁へ移す。
            LockPlayer(true);
            for (float t = 0f; t < 1f && (_gravity.IsRotating || !Movement.IsGrounded); t += Time.deltaTime) yield return null;
            yield return _exitWalk.Play();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_eye != null) _eye.DirectionConfirmed -= OnRoute;
        }
    }
}
