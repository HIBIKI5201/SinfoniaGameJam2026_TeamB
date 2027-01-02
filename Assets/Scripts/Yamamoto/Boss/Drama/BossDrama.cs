using System;
using System.Collections;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Dialogue;
using Yamamoto.Emotion;
using Yamamoto.Player;

namespace Yamamoto.Boss
{
    /// <summary>今、どの場面か。</summary>
    public enum BossDramaStep
    {
        None,
        Intro,
        Fighting,
        Ending,
        Retreat,
        Return,
        Finished
    }

    /// <summary>
    /// ボス戦の「登場 → 戦闘 → 撃破か撤退 → 帰還」の進行と、本編へつなぐ通知。
    /// 登場の中身は NakigaraIntro、撃破の中身は NakigaraEnding、撤退の中身は BossRetreat が受け持つ。
    /// 使い方：Bind を1回呼び、待機中のボスに対して PlayIntro を呼ぶ。やり直しでは先に Cancel を呼ぶ。
    /// 通知はどれも、PlayIntro 1回につき1回だけ届く。Tabで飛ばしたときも、抜けずに同じ順で届く。
    /// </summary>
    [DefaultExecutionOrder(-40)]
    [DisallowMultipleComponent]
    public sealed class BossDrama : MonoBehaviour
    {
        private const string DuckId = "BossDrama";

        [Header("部品（同じPrefabの中）")]
        [SerializeField] private NakigaraIntro _intro;
        [SerializeField] private NakigaraEnding _ending;
        [SerializeField] private BossRetreat _retreat;
        [SerializeField] private BossDramaCamera _camera;
        [SerializeField] private BossDramaVeil _veil;
        [SerializeField] private BossDramaCrowd _crowd;
        [SerializeField] private BossDramaView _view;
        [SerializeField] private DialoguePlayer _dialogue;
        [SerializeField] private DialogueBubble _bubble;
        [SerializeField] private DialogueSpeaker _god;
        [SerializeField] private DialogueSpeaker _sister;
        [SerializeField, Tooltip("形態ごとの曲")] private BossMusic _music;
        [Header("秒")]
        [SerializeField, Min(0.01f), Tooltip("Tabで飛ばしたときの暗転")] private float _skipDark = 0.2f;
        [SerializeField, Min(0.01f), Tooltip("Tabで登場を飛ばした後の明転")] private float _skipBright = 0.3f;
        [Header("灯とバリア（シスターの中心から上へ、ユニット）")]
        [SerializeField, Min(0f)] private float _lampHeight = 1.6f;
        [SerializeField, Min(0f)] private float _barrierHeight = 0.7f;

        /// <summary>バリアが張られた。幽霊の憑依を解く。</summary>
        public event Action BarrierDeployed;
        /// <summary>瘴気で外が全部隠れた。この通知の中で、マップを双回廊へ替える。</summary>
        public event Action StageHidden;
        /// <summary>操作できるようになった。計時を始める。</summary>
        public event Action BattleStarted;
        /// <summary>本体のHPが0になった。計時を止め、勝ちを確定する。物理更新の途中で届くことがある。</summary>
        public event Action BattleWon;
        /// <summary>撃破の演出が終わって暗転し、帰還の声が始まる。</summary>
        public event Action ReturnStarted;
        /// <summary>帰還の声も終わった。画面は暗いまま残すので、次の画面を読み込む。</summary>
        public event Action Finished;
        /// <summary>通常のHUDを出すか隠すか。</summary>
        public event Action<bool> HudVisibleChanged;

        public BossDramaStep Step { get; private set; }
        /// <summary>この戦いに勝ったか。同時に倒れたときも、これがtrueなら勝ちを優先する。</summary>
        public bool IsWon { get; private set; }
        /// <summary>撤退で終わったか。</summary>
        public bool IsRetreat { get; private set; }
        /// <summary>操作の解禁から撃破までの秒数。ポーズの間は数えない。神の目の間も実際の秒数で数える。</summary>
        public float BattleSeconds { get; private set; }
        /// <summary>今、Tabで飛ばせるか。</summary>
        public bool CanSkip => !_skipping &&
            (Step == BossDramaStep.Intro || Step == BossDramaStep.Ending || Step == BossDramaStep.Retreat);

        // 登場と撃破の演出が使う部品。
        internal NakigaraBrain Boss { get; private set; }
        internal NakigaraLook Look { get; private set; }
        internal BossStage Stage { get; private set; }
        internal CanteraController Lamp { get; private set; }
        internal GroupAudioPlayer Audio { get; private set; }
        internal PlayerMovement Movement { get; private set; }
        internal Rigidbody2D Body { get; private set; }
        internal GravityController Gravity { get; private set; }
        internal BossDramaCamera Camera => _camera;
        internal BossDramaVeil Veil => _veil;
        internal BossDramaCrowd Crowd => _crowd;
        internal BossDramaView View => _view;
        internal BossMusic Music => _music;
        internal bool IsTalking => _dialogue.IsPlaying;
        /// <summary>Tabの暗転の途中か。この後の場面へは、Tabの処理が進める。</summary>
        internal bool IsSkipping => _skipping;
        internal Vector2 Sister => Body.transform.position;
        internal Vector2 AboveSister => Sister + Gravity.UpDirection * _lampHeight;
        internal float BarrierHeight => _barrierHeight;
        internal float NormalSize { get; private set; }

        private NakigaraBoss _bossView;
        private PlayerShooter _shooter;
        private PlayerMovementInput _input;
        private PlayerDamageController _damage;
        private PlayerDamageVfx _damageVfx;
        private PlayerRecovery _recovery;
        private DivineEyeController _eye;
        private MiasmaDetector _miasma;
        private SpriteRenderer _sisterPicture;
        private bool _barrierTold, _hiddenTold, _skipping, _wonNow;

        /// <summary>ボスとステージと操作の部品を渡す。ボスを作った後に1回呼ぶ。</summary>
        public void Bind(NakigaraBrain boss, BossStage stage, PlayerShooter player, CanteraController lamp,
            CameraController camera)
        {
            if (Boss != null) Boss.Battle.Defeated -= OnDefeated;
            Boss = boss;
            Look = boss.GetComponent<NakigaraLook>();
            _bossView = boss.GetComponent<NakigaraBoss>();
            Stage = stage;
            Lamp = lamp;
            _shooter = player;
            _input = player.GetComponent<PlayerMovementInput>();
            _damage = player.GetComponent<PlayerDamageController>();
            _damageVfx = player.GetComponent<PlayerDamageVfx>();
            _recovery = player.GetComponent<PlayerRecovery>();
            _eye = player.GetComponent<DivineEyeController>();
            Movement = player.GetComponent<PlayerMovement>();
            Body = player.GetComponent<Rigidbody2D>();
            Gravity = player.GetComponent<GravityController>();
            _sisterPicture = player.GetComponentInChildren<PlayerAnimationController>().GetComponent<SpriteRenderer>();
            _miasma = camera.GetComponent<MiasmaDetector>();
            Audio = FindFirstObjectByType<GroupAudioPlayer>();
            NormalSize = camera.NormalOrthographicSize;
            _music.Bind(boss.Battle, Audio);

            _camera.Bind(camera, lamp);
            _veil.Bind(lamp.transform, _camera, () => Sister + ScreenUp * _barrierHeight);
            _crowd.Bind(stage, lamp.transform);
            _bubble.SetTarget(_god, lamp.transform);
            _bubble.SetTarget(_sister, player.transform);
            boss.Battle.Defeated += OnDefeated;
        }

        /// <summary>画面の上の向き。演出の途中では、重力の反対とずれることがある。</summary>
        internal Vector2 ScreenUp => _camera.IsTaken ? (Vector2)(Quaternion.Euler(0f, 0f, _camera.Angle) * Vector3.up) : Gravity.UpDirection;

        // ---- 外から呼ぶもの ----

        /// <summary>登場の前に、重力の回転が終わるのを待つ間だけ呼ぶ。操作と神の目を止め、画面は今のまま保つ。</summary>
        public void Hold()
        {
            if (Step != BossDramaStep.None) return;
            _camera.Take();
            TakeControl();
        }

        /// <summary>
        /// 戦いを中断して撤退の演出を始める。ボスの傷と形態は残る。勝ちが決まっているときは始めずにfalse。
        /// </summary>
        /// <param name="lost">シスターが瘴気の中で、元の場所に戻せないとき。safePoint に現れる。</param>
        /// <param name="safePoint">最後に安全だった場所。</param>
        public bool PlayRetreat(bool lost, Vector2 safePoint)
        {
            if (Step != BossDramaStep.Fighting || IsWon) return false;
            Step = BossDramaStep.Retreat;
            IsRetreat = true;
            Boss.Battle.Stop();
            Lamp.SetScrollingEnabled(false);
            _recovery.Stop();
            _shooter.ResetShooting();
            if (Movement.Hanging) Movement.Vine.ReleaseForRecovery();
            _camera.Take();
            TakeControl();
            _damageVfx.enabled = !lost; // 被弾の光は、演出の途中まで見せる
            StartCoroutine(FadeOutBgm(1.5f));
            _view.ShowGuide(true);
            _retreat.Play(this, lost, safePoint);
            return true;
        }

        /// <summary>最終契約が成立したときに呼ぶ。シスターと灯は、今いる場所のままでよい。</summary>
        public void PlayIntro()
        {
            Cancel();
            Step = BossDramaStep.Intro;
            _bossView.StaysAfterDefeat = true;
            _camera.Take();
            TakeControl();
            _view.ShowGuide(true);
            _intro.Play(this);
        }

        /// <summary>どの場面でもすぐに打ち切り、画面と操作を元に戻す。シスター、灯、ボスの場所は呼んだ側が置き直す。</summary>
        public void Cancel()
        {
            StopAllCoroutines();
            _intro.Stop();
            _ending.Stop();
            _retreat.Stop();
            ClearStage();
            _view.Clear();
            bool wasRunning = Step != BossDramaStep.None;
            Step = BossDramaStep.None;
            IsWon = IsRetreat = _skipping = _wonNow = _barrierTold = _hiddenTold = false;
            BattleSeconds = 0f;
            if (Boss == null || !wasRunning) return;
            _bossView.StaysAfterDefeat = false;
            _music.Stop();
            if (Audio != null) Audio.StopBgm(); // 小さくしている途中の曲も残さない
            GiveControl();
        }

        // ---- 進行 ----

        private void Update()
        {
            _dialogue.Paused = Time.timeScale <= 0f;
            if (Time.timeScale <= 0f) return;
            if (Step == BossDramaStep.Fighting && !IsWon) BattleSeconds += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            // 場外復帰の途中で倒したときは、復帰が終わってから始める。
            if (_wonNow && !_recovery.Active)
            {
                _wonNow = false;
                BeginEnding();
            }
            else if (CanSkip && DialogueInput.SkipPressed()) StartCoroutine(Skip());
        }

        private IEnumerator Skip()
        {
            _skipping = true;
            if (Step == BossDramaStep.Ending) StartCoroutine(FadeOutBgm(_skipDark));
            yield return _view.FadeBlack(1f, _skipDark);
            if (Step == BossDramaStep.Intro)
            {
                _intro.Stop();
                PrepareBattle();
                yield return null; // 置き直した場所が画面に出るまで、暗いまま待つ
                yield return _view.FadeBlack(0f, _skipBright);
                _skipping = false;
                StartBattle();
            }
            else
            {
                _ending.Stop();
                _retreat.Stop();
                _skipping = false;
                BeginReturn();
            }
        }

        internal void TellBarrier()
        {
            if (_barrierTold) return;
            _barrierTold = true;
            BarrierDeployed?.Invoke();
        }

        internal void TellHidden()
        {
            if (_hiddenTold) return;
            _hiddenTold = true;
            StageHidden?.Invoke();
        }

        /// <summary>登場が最後まで進んだとき。</summary>
        internal void EndIntro()
        {
            if (_skipping) return; // 登場の終わり際のTabで、戦いが2回始まらないようにする
            PrepareBattle();
            StartBattle();
        }

        // 通常の終わりとTabの、どちらもここを通る。必ず同じ状態から戦いを始めるため。
        private void PrepareBattle()
        {
            TellBarrier();
            TellHidden();
            ClearStage();
            Look.ShowAll();
            Look.ShowForm(1);
            Boss.Pose.Relax();
            Body.simulated = true;
            Gravity.ResetGravity();
            Movement.PlaceAt(Stage.PlayerStart);
            _sisterPicture.flipX = false;
            Lamp.Initialize(Stage.LampStart, Stage.LampDirection);
            TakeControl(); // 重力を戻すと監視が始まるので、もう一度止める
            _music.Play(0f);
        }

        private void StartBattle()
        {
            _view.Clear();
            Step = BossDramaStep.Fighting;
            BattleSeconds = 0f;
            GiveControl();
            Lamp.SetScrollingEnabled(true);
            Boss.Battle.TryBegin(_eye);
            BattleStarted?.Invoke();
        }

        // 弾が当たった物理更新の中で呼ばれる。ここでは記録と通知だけを行い、演出は次の Update から始める。
        private void OnDefeated()
        {
            if (Step != BossDramaStep.Fighting || IsWon) return;
            IsWon = _wonNow = true;
            _damage.Receiver.Protected = true;
            BattleWon?.Invoke();
        }

        private void BeginEnding()
        {
            Step = BossDramaStep.Ending;
            _camera.Take(); // 神の目を閉じる前に、広がった画面を引き継ぐ
            TakeControl();
            Lamp.SetScrollingEnabled(false);
            _view.ShowGuide(true);
            _ending.Play(this);
        }

        /// <summary>撃破か撤退の演出が終わって暗転したとき。Tabでも同じ。</summary>
        internal void BeginReturn()
        {
            if (_skipping) return; // 演出の終わり際のTabで、帰還が2回始まらないようにする
            Step = BossDramaStep.Return;
            _music.Stop(); // 撃破の後も流していた曲
            if (Audio != null) Audio.StopBgm(); // 撤退をTabで飛ばすと、小さくしている途中の曲が残っている
            ClearStage();
            ShowDamageLight(false);
            Look.SetAlpha(0f);
            Lamp.transform.position = AboveSister;
            _view.SetBlack(1f);
            ReturnStarted?.Invoke();
            StartCoroutine(Return());
        }

        private IEnumerator Return()
        {
            yield return _view.ShowReturn(IsRetreat);
            _view.HideReturn();
            _view.ShowGuide(false);
            Step = BossDramaStep.Finished;
            Finished?.Invoke();
        }

        // ---- 演出の部品が使う道具 ----

        internal void ShowDamageLight(bool visible) => _damageVfx.enabled = visible;

        internal SpriteRenderer SisterPicture => _sisterPicture;

        internal void Say(DialogueScript script) => _dialogue.Play(script);

        /// <summary>今の曲を小さくしてから止める。</summary>
        internal IEnumerator FadeOutBgm(float seconds)
        {
            if (Audio == null) yield break;
            Audio.SetDuck(DuckId, 0f, 1f, seconds);
            yield return new WaitForSeconds(seconds);
            Audio.StopBgm();
            Audio.RemoveDuck(DuckId);
        }

        internal void Face(Vector2 point) => _sisterPicture.flipX = Vector2.Dot(point - Sister, Gravity.RightDirection) < 0f;

        // 演出の物を全部片付ける。
        private void ClearStage()
        {
            _dialogue.Cancel();
            _veil.Clear();
            _crowd.Clear();
            _camera.Release();
            _view.SetTitle(0f);
            _view.HideRescue();
            EmotionIcon.ClearAll();
            if (Audio == null) return;
            Audio.RemoveDuck(DuckId);
            _intro.StopLoops(Audio);
            _ending.StopLoops(Audio);
        }

        // 操作、神の目、照準、場外の監視、被弾を止める。重力と物理はそのまま。
        internal void TakeControl()
        {
            _shooter.CancelCharge();
            _shooter.ShowRosary(false);
            _eye.ResetState();
            _miasma.EndPlay();
            _damage.ClearInputLock();
            _damage.Receiver.Protected = true;
            _damageVfx.enabled = false; // 無敵の点滅を出さない
            _input.enabled = false;
            Movement.SetMovementLocked(true);
            HudVisibleChanged?.Invoke(false);
        }

        private void GiveControl()
        {
            Body.simulated = true;
            _damage.Receiver.Protected = false;
            _damageVfx.enabled = true;
            _shooter.ShowRosary(true);
            Movement.SetMovementLocked(false);
            _input.enabled = true;
            _eye.ResetState(); // 場外の監視を始め、押したままのキーは離すまで無視する
            HudVisibleChanged?.Invoke(true);
        }

        private void OnDestroy()
        {
            if (Boss != null) Boss.Battle.Defeated -= OnDefeated;
        }
    }
}
