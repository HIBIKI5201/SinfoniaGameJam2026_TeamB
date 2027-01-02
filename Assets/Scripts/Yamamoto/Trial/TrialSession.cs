using System;
using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練1ステージ分の進行。UI側が呼ぶのはこのクラスだけでよい。
    /// 地形・遷移・保存・会話・HUDは持たない。本編のシーンには置かない。
    /// 操作や失敗の見張りは TrialSession.Watch.cs に分けている。
    /// </summary>
    [DefaultExecutionOrder(450), DisallowMultipleComponent]
    public sealed partial class TrialSession : MonoBehaviour
    {
        [SerializeField] private PlayerShooter _shooter;
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [SerializeField] private SoulSpawner _spawner;
        [SerializeField] private GameManager _game;
        [SerializeField] private LifeManager _life;
        [SerializeField] private GameTimer _timer;
        [SerializeField] private ContractManager _contracts;
        [SerializeField] private SoulManager _souls;
        [SerializeField] private ScoreManager _score;
        [SerializeField] private GameBalanceSettings _balance;

        /// <summary>出来事の通知。必ずフレームの終わりに順番どおり届くので、中からBeginなどを呼んでよい。</summary>
        public event Action<TrialNotice> Noticed;

        public TrialStage Stage { get; private set; }
        public int Attempt { get; private set; }
        public bool Talking { get; private set; }
        public bool Cleared { get; private set; }
        public bool Recovering => _recovery != null && _recovery.Active;
        public bool HasLamp { get; private set; }
        /// <summary>撃つための補充の最中か。カンテラが魂を吸収したときと区別するために使う。</summary>
        internal bool Refilling { get; private set; }
        public PlayerAbility Abilities => Stage != null ? Stage.abilities : PlayerAbility.None;
        public TurnDangerNotifier Danger { get; private set; }
        public TrialContract Contract { get; private set; }

        private const float ViewSmoothSeconds = 0.12f; // 転移（0.5秒）の間に復帰先へ着く速さ

        // 練習地点に着いたときの状態。ここへ全部まとめて戻す。
        private sealed class Snapshot
        {
            public TrialZone zone;
            public bool lampMoving;
            public int souls;
            public bool[] dead, opened;
        }

        private readonly Queue<TrialNotice> _notices = new Queue<TrialNotice>();
        private readonly List<TrialZone> _passed = new List<TrialZone>();
        private PlayerMovement _movement;
        private GravityController _gravity;
        private DivineEyeController _eye;
        private PlayerInputHandler _input;
        private PlayerRecovery _recovery;
        private PlayerAbilityGate _gate;
        private BoxCollider2D _box;
        private MiasmaDetector _area;
        private ComboManager _combo;
        private TrialWorld _world;
        private Snapshot _snapshot;
        private bool _ready, _stopped, _pedestal;
        private int _talkEndFrame;
        private Vector2 _viewVelocity; // カンテラを授かる前の、カメラの目印の速さ

        private bool Playing => Stage != null && !Cleared && _game.CurrentState == GameState.Playing;
        private Vector2 Body => _box.bounds.center;

        /// <summary>ステージを始める。前のステージの状態は残さない。</summary>
        /// <param name="root">敵・宝箱・TrialZoneを子に持つ地形の親。表示した状態で渡す。</param>
        public void Begin(TrialStage stage, Transform root)
        {
            if (stage == null || root == null) throw new ArgumentNullException(stage == null ? nameof(stage) : nameof(root));
            Setup();
            // 前のステージで倒した敵を戻してから手放す。同じ地形を後でもう一度使えるようにする。
            if (_world != null && _world.Root != null) CloseWorld();
            var world = new TrialWorld(root, _balance);
            if (world.Find(TrialZoneKind.Start) == null)
                throw new InvalidOperationException($"{root.name} に TrialZone の Start がありません。");
            _world = world;
            Stage = stage;
            Attempt = 0;
            Load();
        }

        /// <summary>同じステージを冒頭からやり直す。</summary>
        public void Restart()
        {
            if (Stage == null) throw new InvalidOperationException("先に Begin を呼んでください。");
            Load();
        }

        /// <summary>試練を終え、時間・操作・能力の制限を元へ戻す。</summary>
        public void End()
        {
            if (!_ready) return;
            _ready = false;
            StopPlay();
            Unwatch();
            _notices.Clear();
            if (_world != null && _world.Root != null) CloseWorld();
            _world = null;
            Stage = null;
            _recovery.Rewind = null;
            _recovery.Avoid = null;
            _life.Unlimited = false;
            _game.StaysInScene = false;
            _gate.Allowed = PlayerAbility.All;
            Danger.Watching = false;
            ShowLamp(true);
            ResultData.Reset();
        }

        /// <summary>会話などのために時間と操作を止める。falseで再開し、押したままのキーは離すまで効かせない。</summary>
        public void SetTalking(bool talking)
        {
            if (Talking == talking) return;
            Talking = talking;
            _talkEndFrame = Time.frameCount;
            UpdateStop();
        }

        /// <summary>第1の会話が終わったら呼ぶ。スキップしたときも呼ぶ。</summary>
        public void GiveLamp()
        {
            if (!Playing || HasLamp) return;
            SetLamp(true);
            Notify(TrialNoticeKind.LampGiven);
            if (Stage.task == TrialTask.ReceiveLamp) Clear();
        }

        public void StartLamp()
        {
            if (!Playing || !HasLamp || _lamp.IsScrolling) return;
            _lamp.SetScrollingEnabled(true);
            Notify(TrialNoticeKind.LampStarted);
        }

        /// <summary>導入の間、これから授ける能力の輪や矢印を隠す。Noneを渡すと、この試練の能力が全部戻る。</summary>
        public void Withhold(PlayerAbility ability) => _gate.Allowed = Abilities & ~ability;

        public void StopLamp() => _lamp.SetScrollingEnabled(false);

        /// <summary>進展がないと数えた時間を0に戻す。長い導入の後、操作が始まるときに呼ぶ。</summary>
        public void ResetStall() => _idle = 0f;

        // 最初の1回だけ、本編の開始処理と同じ順で部品をつなぐ。
        private void Setup()
        {
            if (_ready) return;
            _ready = true;
            var player = _shooter.gameObject;
            _movement = player.GetComponent<PlayerMovement>();
            _gravity = player.GetComponent<GravityController>();
            _eye = player.GetComponent<DivineEyeController>();
            _input = player.GetComponent<PlayerInputHandler>();
            _recovery = player.GetComponent<PlayerRecovery>();
            _box = player.GetComponent<BoxCollider2D>();
            _area = _camera.GetComponent<MiasmaDetector>();
            // この2つは終了後も外さず、効かない状態にするだけ。すぐBeginし直しても使い回せる。
            if (!player.TryGetComponent(out _gate)) _gate = player.AddComponent<PlayerAbilityGate>();
            if (!player.TryGetComponent(out TurnDangerNotifier danger)) danger = player.AddComponent<TurnDangerNotifier>();
            Danger = danger;
            if (!player.TryGetComponent(out _combo)) _combo = player.AddComponent<ComboManager>();
            _combo.Bind(_balance);
            Contract = new TrialContract(_souls);
            _game.StaysInScene = true;
            _lamp.Initialize(Body, Vector2.right);
            _camera.Bind(_lamp, _gravity);
            _spawner.gameObject.SetActive(true);
            _spawner.Configure(_balance, _lamp.transform);
            _shooter.Bind(_souls, _camera.GetComponent<Camera>(), _lamp);
            Watch();
        }

        private void Load()
        {
            StopPlay();
            _notices.Clear();
            _passed.Clear();
            Attempt++;
            Cleared = _pedestal = false;
            ResetWatch();

            // 数値の初期化。
            bool practice = Stage.IsPractice;
            _life.Unlimited = practice;
            _life.Configure(_balance.Current.lives, _balance.Current.maxLives);
            _score.Configure(_balance.Current.scoreRate);
            _timer.Configure(Stage.contractSeconds, 1);
            _contracts.Configure(Stage.quota, _balance.Current.carry, _life, _spawner);
            Contract.Begin(Stage.quota, Stage.contractSeconds, practice ? null : _timer);
            _combo.MissCombo();
            _shooter.ResetShooting();
            _gate.Allowed = Stage.abilities;
            Danger.Watching = Stage.warnsTurnDanger;
            _lamp.SetMoveSpeed(Stage.lampSpeed);
            _recovery.Rewind = practice ? RewindInRecovery : null;
            // 着地が課題のときは、復帰しただけでクリアにならないように、ゴールにも戻さない。
            _recovery.Avoid = point => _world.Inside(TrialZoneKind.Fall, point) ||
                (Stage.task == TrialTask.LandAtGoal && _world.Inside(TrialZoneKind.Goal, point));

            _snapshot = new Snapshot { zone = _world.Find(TrialZoneKind.Start), souls = Stage.startSouls };
            HasLamp = Stage.startsWithLamp;
            _movement.PlaceAt(RestoreSnapshot());

            _shooter.GetComponent<PlayerGameFlowConnector>().Bind(_game, _life, _area);
            _game.StartGame();
            if (practice) _timer.StopTimer();
            _world.SetPlaying(true);
            SetLamp(HasLamp); // 開始処理が場外判定を動かすので、その後でもう一度合わせる
            if (!practice) _lamp.SetScrollingEnabled(true);
            Notify(TrialNoticeKind.StageStarted, Attempt > 1 ? 1 : 0);
        }

        // 進行中の操作と停止を全部終わらせ、タイトル（開始前）と同じ状態にする。
        private void StopPlay()
        {
            Talking = _stopped = false;
            Emotion.EmotionIcon.ClearAll();
            _eye.Paused = false;
            CloseEye();
            _game.ReturnToTitle();
            Time.timeScale = 1f;
            if (_world != null && _world.Root != null) _world.SetPlaying(false);
            _lamp.SetScrollingEnabled(false);
        }

        private void CloseWorld()
        {
            _world.Restore(null, null, null);
            _world.SetPlaying(false);
        }

        private void Clear()
        {
            if (Cleared) return;
            Cleared = true;
            CloseEye();
            // 第8は本編の終了処理が済んでいる。練習では敗北も勝利も確定させず、開始前の状態で止める。
            if (_game.CurrentState == GameState.Playing) _game.ReturnToTitle();
            _world.SetPlaying(false);
            _lamp.SetScrollingEnabled(false);
            Notify(TrialNoticeKind.StageCleared);
        }

        // ---- 練習地点 ----

        private void SaveSnapshot(TrialZone zone)
        {
            var (dead, opened) = _world.Save();
            _snapshot = new Snapshot
            {
                zone = zone,
                lampMoving = _lamp.IsScrolling,
                // 飛んでいる途中の魂も、もう手に入れたものとして数える。
                souls = _souls.CurrentSoul + _spawner.PendingAmount,
                dead = dead,
                opened = opened
            };
        }

        /// <summary>シスター以外をまとめて練習地点の状態に戻し、シスターを置く位置（体の中心）を返す。</summary>
        private Vector2 RestoreSnapshot()
        {
            var zone = _snapshot.zone;
            _shooter.ResetShooting();
            _world.Restore(_snapshot.dead, _snapshot.opened, Stage.IsPractice ? null : _combo);
            _souls.Initialize(_snapshot.souls);
            // 動き出す前へ戻ったら、LampStartに入り直したときにもう一度動かす。
            if (!_snapshot.lampMoving) _once.Remove(TrialNoticeKind.LampStarted);
            Contract.Rewind(Stage.contractSeconds);
            _lamp.Initialize(zone.LampPosition, zone.lampDirection);
            _gravity.SetGravity(zone.Quarter);
            SetLamp(HasLamp);
            _lamp.SetScrollingEnabled(_snapshot.lampMoving);
            _lamp.PauseScroll();
            float half = Mathf.Abs(_box.transform.lossyScale.y) * _box.size.y * 0.5f + _box.edgeRadius;
            return zone.transform.position + zone.transform.up * (half + 0.03f);
        }

        // カンテラを授かる前は、カメラの目印を落ちた場所に残す。復帰先へは転移の間に滑らせる。
        private Vector2 RewindInRecovery()
        {
            Vector3 view = _lamp.transform.position;
            Vector2 point = RestoreSnapshot();
            if (!HasLamp) _lamp.transform.position = view;
            return point;
        }

        // ---- カンテラ ----

        // 授かる前は絵と活動範囲を隠し、カメラの目印としてシスターに付いて行かせる。
        private void SetLamp(bool given)
        {
            HasLamp = given;
            ShowLamp(given);
            if (given)
            {
                if (_pedestal) _lamp.Initialize(_world.Find(TrialZoneKind.Pedestal).LampPosition, Vector2.right);
                if (!_area.Running) _area.BeginPlay(_box, _lamp);
            }
            else _area.EndPlay();
        }

        private void ShowLamp(bool visible)
        {
            foreach (var part in _lamp.GetComponentsInChildren<Renderer>(true)) part.enabled = visible;
        }

        private void FollowWithoutLamp()
        {
            Vector2 now = _lamp.transform.position;
            Vector2 next;
            if (_recovery.Active)
            {
                if (_eye.Paused) return;
                // 転移中の体はまだ落ちた場所にあるので、復帰先を追う。落下を追っていた速さから滑らかにつなぐ。
                Vector2 goal = _recovery.Destination + _movement.Axes.UpDirection;
                next = Vector2.SmoothDamp(now, goal, ref _viewVelocity, ViewSmoothSeconds, float.PositiveInfinity,
                    Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.1f));
            }
            else
            {
                Vector2 target = _pedestal ? _world.Find(TrialZoneKind.Pedestal).LampPosition : Body + _movement.Axes.UpDirection;
                // 会話中も台座へ寄せられるように、実際の時間で動かす。
                next = Vector2.Lerp(now, target, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
                _viewVelocity = (next - now) / Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            }
            _lamp.transform.position = new Vector3(next.x, next.y, _lamp.transform.position.z);
        }

        // ---- 停止 ----

        // 転移中とポーズ中は時間の速さをその処理が持っているので、終わってから切り替える。
        private void UpdateStop()
        {
            if (Stage == null || _eye.Paused || _recovery.Active) return;
            if (Talking && !_stopped)
            {
                CloseEye();
                _stopped = true;
                Time.timeScale = 0f;
            }
            // 会話を閉じた入力がそのまま操作にならないよう、次のフレームから再開する。
            else if (!Talking && _stopped && Time.frameCount > _talkEndFrame)
            {
                _stopped = false;
                Time.timeScale = 1f;
                _input.RequireRelease();
            }
        }

        private void CloseEye()
        {
            _closingEye = true;
            _eye.CancelForRecovery();
            _closingEye = false;
        }

        private void Notify(TrialNoticeKind kind, int value = 0) =>
            _notices.Enqueue(new TrialNotice(kind, Stage.number, Attempt, value, Body));

        private void Update()
        {
            if (Stage == null) return;
            UpdateStop();
            if (!HasLamp) FollowWithoutLamp();
        }

        private void LateUpdate()
        {
            if (Playing && Time.timeScale > 0f && !_recovery.Active) Observe();
            while (_notices.Count > 0) Noticed?.Invoke(_notices.Dequeue());
        }

        private void OnDestroy()
        {
            if (!_ready) return;
            Unwatch();
            if (_stopped) Time.timeScale = 1f;
            ResultData.Reset();
        }
    }
}
