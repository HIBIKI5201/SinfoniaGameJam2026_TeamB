using System.Collections;
using UnityEngine;
using Yamamoto.Dialogue;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第7試練「神との契約」の進行。暗転や会話などの共通の流れは TrialStageFlow にある。
    /// 契約の判定は TrialSession、数字の表示は TrialContractHud が行い、ここでは見せる順番を決める。
    /// </summary>
    [DefaultExecutionOrder(460)] // TrialSessionの後
    public sealed class TrialStageSeven : TrialStageFlow
    {
        [Header("第7：場所")]
        [SerializeField, Tooltip("シスターが立ち止まる場所。Startの目印と同じX")] private Transform _standPoint;
        [SerializeField, Tooltip("カンテラが止まる場所。Startの目印のlampPointと同じ")] private Transform _lampPoint;
        [SerializeField, Tooltip("宝箱を見せるときのカメラの中心")] private Transform _chestView;
        [SerializeField] private Chest _chest;
        [SerializeField, Tooltip("震わせるシスターの絵")] private Transform _body;

        [Header("第7：部品")]
        [SerializeField] private TrialContractHud _hudContract;
        [SerializeField, Tooltip("上中央の試練名。契約の表示を出す間は刻限と横に並べる")] private GameObject _stageName;
        [SerializeField] private OfferingEffect _offering;
        [SerializeField] private TrialNoteCard _card;
        [SerializeField, Tooltip("クリアの後、灯と一緒に画面の外へ歩く")] private TrialExitWalk _exitWalk;
        [SerializeField, Tooltip("道の外側。操作している間は、出口の先を見えない壁でふさぐ")] private TrialSurroundings _surroundings;

        [Header("第7：台本")]
        [SerializeField, Tooltip("灯に集めた魂を〜無論だ")] private DialogueScript _contractTalk;
        [SerializeField, Tooltip("心：正気？")] private DialogueScript _sane;
        [SerializeField, Tooltip("心：あの箱、何かしら？")] private DialogueScript _box;
        [SerializeField, Tooltip("神：よく果たした。〜")] private DialogueScript _praise;
        [SerializeField, Tooltip("余りがあるときの心の声")] private DialogueScript _decreased;
        [SerializeField, Tooltip("余りがないときの心の声")] private DialogueScript _whereGone;
        [SerializeField] private DialogueScript _scolding, _chestHint, _enemyHint;

        [Header("第7：文章")]
        [SerializeField, TextArea] private string _ruleText = "射撃と奉納には同じソウルを使う。\n必要数を確認しよう";
        [SerializeField, TextArea] private string _resultText =
            "契約を果たすと、ライフが1回復します（上限まで）。\n奉納後に残ったソウルから一定割合が差し引かれ、\n残りは次の契約に繰り越されます。";
        [SerializeField] private string _chestGuide = "地面を歩いて宝箱に触れよう";
        [SerializeField] private string _countGuide = "練習のため、奉納の刻限を早めます";
        [SerializeField, Min(0f)] private float _countGuideSeconds = 4f;

        [Header("第7：演出")]
        [SerializeField, Min(0f)] private float _walkIn = 2.4f;
        [SerializeField, Range(0f, 1f)] private float _walkSpeed = 0.35f;
        [SerializeField, Min(0f), Tooltip("震える幅（ユニット）")] private float _trembleWidth = 0.05f;
        [SerializeField, Min(0f)] private float _trembleSeconds = 0.9f;
        [SerializeField, Min(0.1f), Tooltip("奉納で寄る倍率。小さいほど近い")] private float _offeringZoom = 0.7f;

        [SerializeField, Range(0f, 1f), Tooltip("案内を出す高さ。0が画面の下、1が上")] private float _guideHeight = 0.125f;

        private TurnDangerMark _dangerMark;
        private MiasmaRenderer _lampView; // 灯のまわりの輪、矢印、円
        private Collider2D _chestArea, _bodyBox;
        private Vector3 _bodyHome;
        private bool _chestDone, _countShown, _hinted;

        protected override IEnumerator Start()
        {
            _bodyHome = _body.localPosition;
            _chestArea = _chest.GetComponent<Collider2D>();
            _bodyBox = _shooter.GetComponent<BoxCollider2D>();
            _lampView = _camera.GetComponent<MiasmaRenderer>();
            return base.Start();
        }

        protected override void ResetStage()
        {
            base.ResetStage();
            _chestDone = _countShown = _hinted = false;
            _body.localPosition = _bodyHome;
            _lampView.KeepLamp = false;
            _offering.Clear();
            _card.Close();
            _exitWalk.Stop();
            _surroundings.Open();
            if (_dangerMark != null) _dangerMark.enabled = false;
            ShowContract(false);
        }

        private void ShowContract(bool visible) =>
            _hudContract.Show(visible, (RectTransform)_stageName.transform);

        // ---- 導入 ----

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
            yield return new WaitForSeconds(0.7f);
            ShowContract(true);
            yield return Say(_contractTalk);
            yield return Tremble();
            yield return new WaitForSeconds(0.6f);
            yield return Say(_sane);
            yield return _card.Show(_ruleText);
            yield return LookAtChest();
        }

        // 心の声を読み終わるまで、カメラを宝箱に留める。
        private IEnumerator LookAtChest()
        {
            // 輪と矢印は画面の中央に出るので、カメラが灯から離れる間は隠す。後ろの円も一緒に隠れる。
            _session.Withhold(PlayerAbility.All);
            _pan.Holding = true;
            var look = StartCoroutine(ShowPoint(_chestView));
            while (!_pan.Arrived) yield return null;
            yield return Say(_box);
            _pan.Holding = false;
            yield return look;
            _session.Withhold(PlayerAbility.None);
        }

        private IEnumerator Tremble()
        {
            for (float t = 0f; t < _trembleSeconds; t += Time.deltaTime)
            {
                float side = Mathf.Sin(t * 55f) * _trembleWidth * (1f - t / _trembleSeconds);
                _body.localPosition = _bodyHome + Vector3.right * side;
                yield return null;
            }
            _body.localPosition = _bodyHome;
        }

        protected override IEnumerator FinishOpening()
        {
            _body.localPosition = _bodyHome;
            _card.Close();
            _session.Withhold(PlayerAbility.None);
            if (Mathf.Abs(PlayerX - _standPoint.position.x) > 0.1f) PlacePlayerX(_standPoint.position.x);
            PlaceLamp(_lampPoint.position);
            _surroundings.Close();
            ShowContract(true);
            if (_dangerMark == null) _dangerMark = _shooter.gameObject.AddComponent<TurnDangerMark>();
            _dangerMark.enabled = true;
            StartPlay();
            ShowGuide(_chestGuide);
            yield break;
        }

        // ---- 操作中 ----

        protected override void OnStageNotice(TrialNotice notice)
        {
            if (!Playing) return;
            switch (notice.Kind)
            {
                case TrialNoticeKind.CountdownStarted:
                    // 刻限の説明は最初の1回だけ。再開はゲージの表示で分かる。
                    if (_countShown) break;
                    _countShown = true;
                    ShowGuide(_countGuide, _countGuideSeconds);
                    break;
                case TrialNoticeKind.CountdownStopped:
                    // 空中で撃っていることが多いので、止めずに出す短い発話にする。
                    if (!ScoldingHeard) _dialogue.Play(_scolding);
                    break;
                case TrialNoticeKind.Rewound:
                    _chestDone = _countShown = false;
                    ShowGuide(_chestGuide);
                    break;
                case TrialNoticeKind.Stalled:
                    if (_hinted || _dialogue.IsPlaying) break;
                    _hinted = _dialogue.Play(_chest.IsOpened ? _enemyHint : _chestHint);
                    break;
            }
        }

        protected override void OnLineStarted(DialogueLine line)
        {
            base.OnLineStarted(line);
            if (line == _scolding.lines[0]) ScoldingHeard = true;
        }

        protected override void Update()
        {
            base.Update();
            // 宝箱は歩いて触れたときだけ開く。空中で重なってから着地した場合も、ここで開ける。
            if (Playing && !_chest.IsOpened && Movement.IsGrounded && _chestArea.IsTouching(_bodyBox)) _chest.OpenChest(1f);
            if (!Playing || _chestDone || !_chest.IsOpened) return;
            _chestDone = true;
            if (!_countShown) CompleteGuide();
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            // 重力を変えて画面が回っても、案内を画面の下中央に置く。
            Vector3 point = _camera.GetComponent<Camera>().ViewportToWorldPoint(new Vector3(0.5f, _guideHeight, 0f));
            _guidePoint.position = new Vector3(point.x, point.y, _guidePoint.position.z);
        }

        // ---- 締め ----

        // 敵と刻限は、クリアした時点で止まっている。
        protected override IEnumerator Ending()
        {
            StopPlay();
            // ソウルが減る様子を見せるため、昇り終わるまで灯のまわりの表示だけを残す。
            _lampView.KeepLamp = true;
            _dangerMark.enabled = false;
            for (float t = 0f; t < 2f && !Movement.IsGrounded; t += Time.deltaTime) yield return null;
            yield return ZoomTo(NormalView * _offeringZoom, 0.7f);
            _offering.Play();
            yield return _hudContract.ShowPayment();
            while (_offering.Playing) yield return null;
            _lampView.KeepLamp = false;
            yield return ZoomTo(NormalView, 0.6f);
            yield return Say(_praise);
            if (_hudContract.Surplus > 0) yield return Say(_decreased);
        }

        // 回復と繰り越しの決まりは第8と本編で必要なので、会話を飛ばしても必ず見せる。
        protected override IEnumerator FinishEnding()
        {
            StopPlay();
            _lampView.KeepLamp = false; // 奉納の途中で飛ばしたとき
            _offering.Clear();
            StartCoroutine(ZoomTo(NormalView, 0.3f));
            yield return _card.Show(_resultText);
            if (_hudContract.Surplus == 0) yield return Say(_whereGone);
            _audio.PlaySe(_clearSe);
            _surroundings.Open();
            // 退場もTabで飛ばせる。飛ばしたらすぐ暗転して次へ進む。
            PlayScene(_exitWalk.Play(), CloseStage);
        }
    }
}
