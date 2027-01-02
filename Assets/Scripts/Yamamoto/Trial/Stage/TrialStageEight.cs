using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Yamamoto.AudioTools;
using Yamamoto.Dialogue;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第8試練「導姫の試練」の進行。暗転や会話などの共通の流れは TrialStageFlow にある。
    /// ここでは、灯より先に歩き出す導入、60秒の開始、敗北と再挑戦、任命、目覚めの順番を決める。
    /// </summary>
    [DefaultExecutionOrder(460)] // TrialSessionの後
    public sealed class TrialStageEight : TrialStageFlow
    {
        [Header("第8：場所")]
        [SerializeField, Tooltip("操作を始めるときのシスター。Startの目印と同じX")] private Transform _standPoint;
        [SerializeField, Tooltip("操作を始めるときのカンテラ。Startの目印のlampPointと同じ")] private Transform _lampPoint;

        [Header("第8：部品")]
        [SerializeField] private GameTimer _timer;
        [SerializeField] private TrialMainHud _mainHud;
        [SerializeField] private OfferingEffect _offering;
        [SerializeField] private AppointmentLight _light;
        [SerializeField, Tooltip("敗北の理由")] private TMP_Text _reason;
        [SerializeField, Tooltip("画面の縁の夢の枠")] private Image _dreamFrame;
        [SerializeField, Tooltip("遺跡をセピア色にするVolume。始めは重み0")] private Volume _sepia;
        [SerializeField] private DreamAwakening _awakening;

        [Header("第8：台本")]
        [SerializeField, Tooltip("神：最後の試練だ。…")] private DialogueScript _lastTrial;
        [SerializeField, Tooltip("シスター：はい。……あの方々を、お迎えに行ってまいります")] private DialogueScript _answer;
        [SerializeField, Tooltip("神：汝の祈りは、彼らにも届いておる。")] private DialogueScript _reached;
        [SerializeField, Tooltip("神：ここに汝を、導姫と認めよう／シスター：……この灯に誓って。…")] private DialogueScript _appoint;
        [SerializeField, Tooltip("神：我が教えたのは基礎にすぎぬ。…")] private DialogueScript _basics;
        [SerializeField, Tooltip("心：（まずは、あの消えた魂の行き先からね）")] private DialogueScript _thought;
        [SerializeField, Tooltip("初回敗北後の再挑戦で1回だけ")] private DialogueScript _scolding;
        [SerializeField] private DialogueScript _stallHint;
        [SerializeField] private DialogueScript _vine;

        [Header("第8：案内")]
        [SerializeField] private string _startText = "制限時間は60秒。契約を1回果たそう。ここからはライフに限りがあります";
        [SerializeField, Min(0f)] private float _guideSeconds = 6f;
        [SerializeField, Range(0f, 1f), Tooltip("案内を出す高さ。0が画面の下、1が上")] private float _guideHeight = 0.125f;

        [Header("第8：導入（秒・ユニット）")]
        [SerializeField, Min(0f), Tooltip("始めの静寂")] private float _silence = 1.5f;
        [SerializeField, Min(0f), Tooltip("歩き出す前に、操作の開始位置よりどれだけ左にいるか")] private float _walkIn = 3.5f;
        [SerializeField, Range(0f, 1f)] private float _walkSpeed = 0.4f;
        [SerializeField, Min(0f), Tooltip("シスターが歩き出してから灯が追い始めるまで")] private float _lampDelay = 0.7f;
        [SerializeField, Min(0.1f)] private float _lampSeconds = 1.6f;

        [Header("第8：任命と目覚め（秒・ユニット）")]
        [SerializeField, Min(0.1f), Tooltip("二人に寄ったときの視野の高さの半分")] private float _closeView = 2.6f;
        [SerializeField, Min(0f)] private float _closeSeconds = 1.2f;
        [SerializeField, Tooltip("任命のときの、シスターから見た灯の位置")] private Vector2 _lampBeside = new Vector2(1.4f, 0.6f);
        [SerializeField, Min(0f), Tooltip("台詞の間のひと呼吸")] private float _breath = 0.9f;
        [SerializeField, Min(0f)] private float _lightFadeSeconds = 1.8f;
        [SerializeField, Range(0f, 1f)] private float _dreamAlpha = 0.4f;
        [SerializeField, Min(0.1f)] private float _sepiaSeconds = 2.4f;
        [SerializeField, Min(0f)] private float _darkenSeconds = 1f;
        [SerializeField, Min(0f), Tooltip("敗北の理由を見せる時間")] private float _reasonSeconds = 2.2f;

        [Header("第8：音")]
        [SerializeField] private AudioGroup _defeatSe;

        private bool _defeated; // この試練で一度でも敗北したか。やり直しても残す
        private bool _hinted;
        private TurnDangerMark _dangerMark;
        private SisterVoice _voice; // ライフが残り1になったときの台詞

        protected override void ResetStage()
        {
            base.ResetStage();
            _hinted = false;
            _reason.gameObject.SetActive(false);
            _mainHud.Bind(_shooter);
            _mainHud.Show(false);
            _offering.Clear();
            _light.Clear();
            ShowDream(0f);
            _sepia.weight = 0f;
            if (_dangerMark != null) _dangerMark.enabled = false;
        }

        // ---- 導入 ----

        // TrialSessionは始まると同時に時間と灯を動かすので、操作の開始まで止めておく。
        protected override void PrepareOpening()
        {
            _timer.StopTimer();
            _session.StopLamp();
            // 会話の間は、灯のまわりの輪と矢印を出さない。
            _session.Withhold(PlayerAbility.All);
            MoveEnemies(false);
            PlacePlayerX(_standPoint.position.x - _walkIn);
            PlaceLamp((Vector2)_lampPoint.position + Vector2.left * _walkIn);
        }

        protected override IEnumerator Opening()
        {
            yield return Face(-1); // 灯のほうを見ている
            yield return new WaitForSeconds(_silence);
            if (_defeated && !ScoldingHeard) yield return Say(_scolding);
            yield return Say(_lastTrial);
            yield return new WaitForSeconds(0.4f);
            yield return Face(1);
            yield return Say(_answer);
            // 第6と違い、振り返らずに先へ歩く。灯が後から追いつく。
            var lamp = StartCoroutine(FollowSister());
            yield return WalkTo(_standPoint.position.x, _walkSpeed);
            yield return lamp;
        }

        private IEnumerator FollowSister()
        {
            yield return new WaitForSeconds(_lampDelay);
            yield return MoveLamp(_lampPoint.position, _lampSeconds);
        }

        protected override IEnumerator FinishOpening()
        {
            if (Mathf.Abs(PlayerX - _standPoint.position.x) > 0.1f) PlacePlayerX(_standPoint.position.x);
            PlaceLamp(_lampPoint.position);
            _session.Withhold(PlayerAbility.None);
            MoveEnemies(true);
            _mainHud.Show(true);
            if (_dangerMark == null) _dangerMark = _shooter.gameObject.AddComponent<TurnDangerMark>();
            _dangerMark.enabled = true;
            if (_voice == null)
                _voice = SisterVoice.Create(FindFirstObjectByType<GameManager>(), FindFirstObjectByType<LifeManager>(),
                    _shooter, _lamp, _camera, _dialogue);
            // 操作、灯、60秒の計測を同じ瞬間に始める。
            _timer.StartTimer();
            _session.StartLamp();
            StartPlay();
            ShowGuide(_startText, _guideSeconds);
            yield break;
        }

        private void MoveEnemies(bool moving)
        {
            foreach (var enemy in _root.GetComponentsInChildren<EnemyMovement>()) enemy.enabled = moving;
        }

        // ---- 操作中 ----

        protected override void OnStageNotice(TrialNotice notice)
        {
            if (!Playing) return;
            switch (notice.Kind)
            {
                case TrialNoticeKind.VineCaught:
                    if (!_voice.IsTalking) _dialogue.Play(_vine); // ライフ残り1の台詞を優先する
                    break;
                case TrialNoticeKind.Stalled:
                    if (!_hinted && !_dialogue.IsPlaying && !_voice.IsTalking) _hinted = _dialogue.Play(_stallHint);
                    break;
                case TrialNoticeKind.StageFailed:
                    StartCoroutine(ShowDefeat((DefeatReason)notice.Value));
                    break;
            }
        }

        protected override void OnLineStarted(DialogueLine line)
        {
            base.OnLineStarted(line);
            if (line == _scolding.lines[0]) ScoldingHeard = true;
        }

        // 理由を短く見せ、暗転してから試練名と冒頭へ自動で戻る。
        private IEnumerator ShowDefeat(DefeatReason reason)
        {
            _defeated = true;
            _dialogue.Cancel();
            StopPlay();
            _audio.PlaySe(_defeatSe);
            _reason.text = ReasonText(reason);
            _reason.gameObject.SetActive(true);
            yield return new WaitForSeconds(_reasonSeconds);
            yield return _curtain.FadeBlack(1f, 0.5f);
            Retry();
        }

        private static string ReasonText(DefeatReason reason)
        {
            switch (reason)
            {
                case DefeatReason.Contract: return $"契約に必要なソウルが {ResultData.Shortage:#,0} 足りませんでした。";
                case DefeatReason.Miasma: return "瘴気に飲み込まれました。";
                default: return "ライフがなくなりました。";
            }
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            // 重力を変えて画面が回っても、案内を画面の下中央に置く。
            Vector3 point = _camera.GetComponent<Camera>().ViewportToWorldPoint(new Vector3(0.5f, _guideHeight, 0f));
            _guidePoint.position = new Vector3(point.x, point.y, _guidePoint.position.z);
        }

        // ---- 任命 ----

        protected override IEnumerator Ending()
        {
            HidePlayView();
            _offering.Play();
            for (float t = 0f; t < 2f && !Movement.IsGrounded; t += Time.deltaTime) yield return null;

            int side = LampSide();
            StartCoroutine(ZoomTo(_closeView, _closeSeconds));
            StartCoroutine(MoveLamp(BesideSister(side), _closeSeconds));
            yield return Face(side);
            while (_offering.Playing) yield return null;

            // 最後のひとすじが消えてから、光が降りる。
            yield return _light.Descend(Movement.transform);
            yield return Say(_reached);
            yield return new WaitForSeconds(_breath);
            yield return Say(_appoint);
            yield return _light.Fade(_lightFadeSeconds);
            yield return Say(_basics);
            yield return new WaitForSeconds(_breath);
            yield return Say(_thought);
        }

        // 操作中の表示を全部消す。輪と矢印は能力ごとに描かれるので、能力を預かって消す。
        private void HidePlayView()
        {
            StopPlay();
            _mainHud.Hide();
            if (_dangerMark != null) _dangerMark.enabled = false;
            _session.Withhold(PlayerAbility.All);
        }

        // シスターの吹き出しは右へ伸びるので、灯は左に置く。左がすぐ壁なら右にする。
        private int LampSide()
        {
            Vector2 right = Movement.Axes.RightDirection;
            Vector2 body = Movement.transform.position;
            return HasWall(body, -right) && !HasWall(body, right) ? 1 : -1;
        }

        private bool HasWall(Vector2 from, Vector2 direction)
        {
            foreach (var hit in Physics2D.RaycastAll(from, direction, _lampBeside.x + 0.4f))
                if (!hit.collider.isTrigger && hit.collider.GetComponent<UnityEngine.Tilemaps.TilemapCollider2D>()) return true;
            return false;
        }

        private Vector2 BesideSister(int side) => (Vector2)Movement.transform.position +
            Movement.Axes.RightDirection * (_lampBeside.x * side) + Movement.Axes.UpDirection * _lampBeside.y;

        // ---- 目覚め ----

        // 任命を飛ばしても、目覚めは必ず通る。目覚めもTabで飛ばせる。
        protected override IEnumerator FinishEnding()
        {
            _menu.CanOpen = false;
            HidePlayView();
            _offering.Clear();
            _light.Clear();
            PlayScene(TurnSepia(), WakeUp);
            yield break;
        }

        private IEnumerator TurnSepia()
        {
            _camera.GetComponent<Camera>().GetUniversalAdditionalCameraData().renderPostProcessing = true;
            for (float t = 0f; t < _sepiaSeconds; t += Time.deltaTime)
            {
                float amount = Mathf.SmoothStep(0f, 1f, t / _sepiaSeconds);
                ShowDream(_dreamAlpha * amount);
                _sepia.weight = amount;
                yield return null;
            }
            _sepia.weight = 1f;
            yield return new WaitForSeconds(0.6f);
        }

        private IEnumerator WakeUp()
        {
            yield return _curtain.FadeBlack(1f, _darkenSeconds);
            _awakening.Begin(LeaveToTitle);
        }

        private void ShowDream(float alpha)
        {
            _dreamFrame.color = new Color(1f, 1f, 1f, alpha);
            _dreamFrame.enabled = alpha > 0f;
        }
    }
}
