using UnityEngine;
using UnityEngine.SceneManagement;
using Yamamoto.Player;

namespace Yamamoto.Integration
{
    // 生成・接続が終わるまでゲーム時間と相互作用を開始しない。
    [DefaultExecutionOrder(100)]
    public sealed class MockGameBootstrap : MonoBehaviour
    {
        [Header("難易度・生成")]
        [SerializeField] private GameBalanceSettings _settings;
        [SerializeField] private MapGenerator _map;
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [SerializeField] private SoulSpawner _spawner;
        [Header("ゲーム進行")]
        [SerializeField] private GameManager _game;
        [SerializeField] private CountdownManager _countdown;
        [SerializeField] private LifeManager _life;
        [SerializeField] private GameTimer _timer;
        [SerializeField] private ContractManager _contracts;
        [SerializeField] private SoulManager _souls;
        [SerializeField] private ScoreManager _score;
        [SerializeField] private SoulUI _hud;

        private GameBalanceSettings _session;
        private MapPopulation _population;
        private PlayerShooter _player;
        private ComboManager _combo;
        private PlayerDamageController _damage;
        private BossEncounter _boss;
        public bool Ready { get; private set; }
        public int Excluded => _population?.Excluded ?? 0;
        public int Respawned => _population?.Respawned ?? 0;
        public double GenerationMs { get; private set; }

        private void Start()
        {
            // 被弾検証シーンのF11は進行Managerだけを加算ロードする。
            if (SceneManager.GetActiveScene() != gameObject.scene)
            {
                _lamp.gameObject.SetActive(false);
                _camera.gameObject.SetActive(false);
                _countdown.Begin();
                return;
            }

            if (TitleManager.Selected.HasValue)
            {
                _session = Instantiate(_settings);
                _session.difficulty = TitleManager.Selected.Value;
                _settings = _session;
            }
            _game.SetDifficulty(_settings.difficulty);
            var profile = _settings.Current;
            _souls.Initialize(profile.startSouls);
            _score.Configure(profile.scoreRate);
            _life.Configure(profile.lives, profile.maxLives);
            _timer.Configure(profile.interval, profile.contracts);
            _contracts.Configure(profile.quota, profile.carry, _life, _spawner);
            _map.SetHalfSize((int)_settings.size);
            var start = Time.realtimeSinceStartupAsDouble;
            _map.Generate();
            GenerationMs = (Time.realtimeSinceStartupAsDouble - start) * 1000;

            var players = FindObjectsByType<PlayerShooter>(FindObjectsSortMode.None);
            var station = _map.GetComponentInChildren<PlayerSpawn>();
            int side = 2 * (int)_settings.size + 1;
            if (players.Length != 1 || !station || _map.GetComponentsInChildren<MapPiece>().Length != side * side)
            {
                _map.gameObject.SetActive(false);
                foreach (var player in players) player.gameObject.SetActive(false);
                _countdown.ShowError("生成に失敗しました　クリックで再試行");
                _failed = true;
                return;
            }

            _player = players[0];
            _combo = _player.gameObject.AddComponent<ComboManager>();
            _combo.Bind(_settings);
            _damage = _player.GetComponent<PlayerDamageController>();
            _damage.Damaged += BreakCombo;
            _player.gameObject.AddComponent<ComboHud>().Bind(_combo);
            // 敵と宝箱はMapPopulation、操作と被弾は進行側で停止。物理は着地のため動かす。
            var gravity = _player.GetComponent<GravityController>();
            Vector2 center = station.GetComponentInParent<MapPiece>().transform.position;
            Vector2 spawn = _player.transform.position;
            _lamp.Initialize(center, Vector2.right);
            _lamp.SetMoveSpeed(_settings.StartSpeed);
            _camera.Bind(_lamp, gravity);
            _population = new MapPopulation(_map, spawn, _settings, _player.transform, _game);
            _spawner.gameObject.SetActive(true);
            _spawner.Configure(_settings, _lamp.transform);
            _player.Bind(_souls, _camera.GetComponent<Camera>(), _lamp);
            var miasma = _camera.GetComponent<MiasmaDetector>();
            _damage.HitProtectionRate = profile.hitProtectionRate;
            _player.GetComponent<PlayerRecovery>().ProtectionRate = profile.recoveryProtectionRate;
            miasma.GraceRate = profile.miasmaGraceRate;
            _player.GetComponent<PlayerGameFlowConnector>().Bind(_game, _life, miasma);
            _hud.Bind(_player.GetComponent<DivineEyeController>(), _player.GetComponent<PlayerLastStand>());
            _game.OnStateChanged += SetState;
            _contracts.Paid += OnPaid;
#if UNITY_EDITOR
            _player.Fired += TrackShot;
#endif
            var outer = OuterMap.Build((int)_settings.size); // 見えるだけの外周。本編の配置が全部済んでから作る
            _boss = gameObject.AddComponent<BossEncounter>();
            _boss.Bind(_game, _contracts, _life, _score, _settings, _map, outer, _population, _player, _lamp, _camera);
            SisterVoice.Create(_game, _life, _player, _lamp, _camera);
            Ready = true;
            _countdown.Begin();
        }

        private bool _failed;

        private void Update()
        {
            if (_failed && UnityEngine.InputSystem.Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                _failed = false;
                SceneManager.LoadScene(gameObject.scene.name);
                return;
            }
            if (!Ready || _game.CurrentState != GameState.Playing || Time.deltaTime <= 0) return;
            if (_boss.InDrama) return; // 演出の間は、自然回復も止める
            _souls.Recover(Time.deltaTime, _settings.recoveryLimit, _settings.recoveryPeriod);
            if (_settings.scrollAcceleration > 0)
                _lamp.SetMoveSpeed(Mathf.Min(_settings.scrollLimit, _lamp.MoveSpeed + _settings.scrollAcceleration * Time.deltaTime));
        }

        private void BreakCombo(PlayerDamageInfo hit) => _combo.MissCombo();

        private void SetState(GameState state)
        {
            if (state == GameState.Clear || state == GameState.GameOver)
            {
                _combo.MissCombo();
                ResultData.RegisterScore();
            }
            bool playing = state == GameState.Playing;
            _player.GetComponent<Rigidbody2D>().simulated = playing;
            _population.SetPlaying(playing);
            _lamp.SetScrollingEnabled(playing);
            // 範囲の開始と停止、無敵開始はPlayerGameFlowConnectorが担当。
            if (!playing) _spawner.gameObject.SetActive(false);
        }

        private void OnPaid(int count)
        {
            if (_contracts.Remaining > 0) _population.Respawn(_player.transform, _camera.GetComponent<Camera>());
        }

#if UNITY_EDITOR
        // 検証操作はEditorのInspectorだけで呼ぶ。ビルドでは集計も含めて除外する。
        private int _spent;
        private void TrackShot(SoulShot shot, bool recoil) => _spent += _player.LastPayment;

        public bool CanTest => Ready && _game.CurrentState == GameState.Playing;
        public void SkipToContract() => _timer.Advance(_timer.UntilNext + 0.001f);
        public void Hit() => _life.TakeDamage();
        public void ToggleProtection()
        {
            var receiver = _player.GetComponent<PlayerDamageReceiver>();
            receiver.Protected = !receiver.Protected;
        }

        public string ReadStats()
        {
            int side = 2 * (int)_settings.size + 1;
            var receiver = _player.GetComponent<PlayerDamageReceiver>();
            return $"{_settings.difficulty}　{side}×{side}　{1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime):F0} FPS\n" +
                $"ライフ {_life.Life}　超強化 {_player.GetComponent<PlayerLastStand>().Active}　無敵固定 {receiver.Protected}\n" +
                $"所持 {_souls.CurrentSoul}　契約まで {_timer.UntilNext:F1} 秒　成立 {_contracts.CompletedContractCount} 回\n" +
                $"獲得 {_score.Earned}　回復 {_souls.Recovered}　射撃消費 {_spent}　飛行中 {_spawner.InFlight}\n" +
                $"撃破 {_population.Kills}　開封 {_population.Opened}　再出現 {Respawned}　速度 {_lamp.MoveSpeed:F2}";
        }
#endif

        private void OnDestroy()
        {
#if UNITY_EDITOR
            if (_player != null) _player.Fired -= TrackShot;
#endif
            if (_session) Destroy(_session);
            if (_damage) _damage.Damaged -= BreakCombo;
            if (_game != null) _game.OnStateChanged -= SetState;
            if (_contracts != null) _contracts.Paid -= OnPaid;
        }
    }
}
