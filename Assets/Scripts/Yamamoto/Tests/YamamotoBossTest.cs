using UnityEngine;
using UnityEngine.InputSystem;
using Yamamoto.AudioTools;
using Yamamoto.Boss;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>
    /// ボス戦の検証専用。再生するだけで始まり、Rで何度でもやり直せる。本編には置かない。
    /// 操作・重力・神の目・場外復帰・カンテラの移動は本編の部品をそのまま使う。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class YamamotoBossTest : MonoBehaviour
    {
        private const float BeginDelay = 1f;
        private const float TestDamage = 100f;

        [Header("ボス")]
        [SerializeField] private BossRoster _roster;
        [SerializeField, Tooltip("地形と開始位置")] private BossStage _stage;
        [Header("泣骸の検証（再生中に変えてもすぐ効く）")]
        [SerializeField, Tooltip("何をさせるか")] private NakigaraMode _mode;
        [SerializeField, Range(1, 10), Tooltip("「指定した技の反復」で使う技の番号。1 噛みつき、2 瘴気ビーム、3 片腕薙ぎ払い、4 回転薙ぎ払い、5 骨のトゲ、6 咆哮、7 顎落下、8 進路封鎖、9 ちびゲロ、10 慟哭")] private int _repeatNumber = 1;
        [SerializeField, Tooltip("ボスのHP、攻撃の頻度、特殊行動の制限。Rでやり直したときに効く")] private Difficulty _difficulty = Difficulty.Normal;
        [SerializeField, Tooltip("反撃で離れた子供が崩れたとき、コンボに数えるか。オンとオフを比べるための切り替え")] private bool _childrenAddCombo;
        [SerializeField, Tooltip("実際に調べた攻撃判定を緑で重ねる")] private bool _showHits;
        [SerializeField, Range(0, 3), Tooltip("0なら残りHPで決まる。1から3で形態を固定する")] private int _fixedForm;
        [SerializeField, Tooltip("オフにするとその場で壊れる。オンに戻した腕は、Rでやり直すと復活する")] private bool _leftArmAlive = true;
        [SerializeField, Tooltip("オフにするとその場で壊れる。オンに戻した腕は、Rでやり直すと復活する")] private bool _rightArmAlive = true;
        [Header("登場から帰還までの演出（Rでやり直したときに効く）")]
        [SerializeField, Tooltip("オンにすると、登場も撃破の演出も省いてすぐに戦う。Pキーでも切り替わる")] private bool _skipDrama;
        [SerializeField, Tooltip("演出一式のPrefab")] private BossDrama _dramaPrefab;
        [SerializeField, Tooltip("最終契約が成立した瞬間の、シスターの場所の例。左の壁に立っている")] private Vector2 _contractSister = new Vector2(-15.49f, 2f);
        [SerializeField, Tooltip("そのときの重力。0が下、反時計回りに90度ずつ")] private int _contractGravity = 3;
        [SerializeField, Tooltip("そのときの灯の場所")] private Vector2 _contractLamp = new Vector2(-12.5f, 1f);
        [SerializeField, Tooltip("それまで流れていた曲")] private AudioGroup _stageBgm;
        [Header("移動AIだけを確かめる、無害な模擬行動")]
        [SerializeField, Tooltip("オンで再生すると、本物の技の代わりに模擬行動を使う")] private bool _useTestAttacks;
        [SerializeField, Tooltip("模擬行動を反復するときの技。下の一覧から選ぶ")] private NakigaraAttack _repeated;
        [SerializeField, Tooltip("検証シーンの中だけで使う")] private NakigaraAttack[] _testAttacks;
        [Header("プレイヤーと画面")]
        [SerializeField] private PlayerShooter _player;
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [SerializeField, Min(0), Tooltip("開始時のソウル。戦闘中の補充はしない")] private int _startSouls = 2000;
        [Header("進行（時間切れとゲームオーバーは止めて使う）")]
        [SerializeField] private GameManager _game;
        [SerializeField] private LifeManager _life;
        [SerializeField] private GameTimer _timer;
        [SerializeField] private SoulManager _souls;
        [SerializeField] private SoulSpawner _soulSpawner;
        [SerializeField] private GameBalanceSettings _balance;

        private BossBattle _boss;
        private NakigaraBrain _brain;
        private BossDrama _drama;
        private ComboHud _comboHud;
        private string _told = ""; // 演出から届いた通知を、届いた順に並べたもの
        private bool _paused, _hudVisible = true;
        private bool _leftWasAlive, _rightWasAlive;
        private DivineEyeController _eye;
        private MiasmaDetector _miasma;
        private ComboManager _combo;
        private PlayerVineGrab _vine;
        private float _wait;
        private NakigaraHitView _hitView;
        private NakigaraAttackLog _log;
        private int _defeats, _damages, _damagesInAttack;
        private bool _showsText = true;
        private GUIStyle _text;

        private void Start()
        {
            _eye = _player.GetComponent<DivineEyeController>();
            _miasma = _camera.GetComponent<MiasmaDetector>();
            _vine = _player.GetComponent<PlayerVineGrab>();
            _combo = _player.gameObject.AddComponent<ComboManager>();
            _combo.Bind(_balance);
            _comboHud = _player.gameObject.AddComponent<ComboHud>();
            _comboHud.Bind(_combo);
            _lamp.Initialize(_stage.LampStart, _stage.LampDirection);
            _lamp.SetMoveSpeed(_balance.StartSpeed);
            _camera.Bind(_lamp, _player.GetComponent<GravityController>());
            _soulSpawner.Configure(_balance, _lamp.transform);
            _player.Bind(_souls, _camera.GetComponent<Camera>(), _lamp);

            _game.StaysInScene = true;
            _life.Unlimited = true;
            _player.GetComponent<PlayerGameFlowConnector>().Bind(_game, _life, _miasma);
            _game.StartGame();
            _timer.StopTimer();

            _boss = Instantiate(_roster.Pick(), _stage.BossPoint, Quaternion.identity);
            _boss.Defeated += () => _defeats++;
            _brain = _boss.GetComponent<NakigaraBrain>();
            if (_brain != null)
            {
                _brain.Bind(_player.GetComponent<GravityController>(), _camera, _lamp, _stage, _balance);
                if (_useTestAttacks) _brain.SetAttacks(_testAttacks);
                _hitView = gameObject.AddComponent<NakigaraHitView>();
                _hitView.Watch(_brain);
                _log = gameObject.AddComponent<NakigaraAttackLog>();
                _log.Watch(_brain);
                BindDrama();
            }
            _player.GetComponent<PlayerDamageController>().Damaged += _ => _damages++;
            if (_brain != null)
            {
                _brain.PhaseChanged += OnPhaseChanged;
            }
            Restart();
        }

        private void BindDrama()
        {
            _drama = Instantiate(_dramaPrefab);
            _drama.Bind(_brain, _stage, _player, _lamp, _camera);
            _drama.BarrierDeployed += () => _told += "憑依解除 ";
            _drama.StageHidden += () => _told += "マップ交換 ";
            _drama.BattleStarted += () => _told += "戦闘開始 ";
            _drama.BattleWon += () => _told += "勝利 ";
            _drama.ReturnStarted += () => _told += "帰還開始 ";
            _drama.Finished += () => _told += "終了 ";
            _drama.HudVisibleChanged += visible =>
            {
                _hudVisible = visible;
                _comboHud.enabled = visible;
            };
        }

        private bool UsesDrama => _drama != null && !_skipDrama;

        // 最終契約が成立した瞬間を真似て、別の場所と重力から登場を始める。
        private void PlayIntro()
        {
            _player.GetComponent<GravityController>().SetGravity(_contractGravity);
            _player.GetComponent<PlayerMovement>().PlaceAt(_contractSister);
            _lamp.Initialize(_contractLamp, Vector2.up);
            var audio = FindFirstObjectByType<GroupAudioPlayer>();
            if (audio != null) audio.PlayBgm(_stageBgm);
            _drama.PlayIntro();
        }

        private void Restart()
        {
            _paused = false;
            Time.timeScale = 1f;
            _told = "";
            if (_drama != null) _drama.Cancel();
            // 場外復帰の途中（ゲームの時間が停止中）でもやり直せるように、最初に打ち切る。
            _player.GetComponent<PlayerRecovery>().Begin(_game, _life, _miasma);
            // 蔦につかまったままだと、開始位置に置いても蔦へ引き戻される。付け直して手を離す。
            _vine.enabled = false;
            _vine.enabled = true;
            _eye.ResetState();
            _player.GetComponent<GravityController>().ResetGravity();
            _player.GetComponent<PlayerMovement>().PlaceAt(_stage.PlayerStart);
            _player.ResetShooting();
            _souls.Initialize(_startSouls);
            _combo.Initialize();
            _lamp.Initialize(_stage.LampStart, _stage.LampDirection);
            _lamp.SetScrollingEnabled(true);
            if (_brain != null) _brain.ApplyDifficulty(_balance.For(_difficulty));
            _boss.ResetBattle();
            _leftWasAlive = _rightWasAlive = true;
            _wait = BeginDelay;
            _defeats = _damages = _damagesInAttack = 0;
            if (UsesDrama) PlayIntro();
        }

        // 技ごとの被弾回数を見るために、予兆の始まりで数え直す。
        private void OnPhaseChanged(NakigaraPhase phase)
        {
            if (phase == NakigaraPhase.Warning) _damagesInAttack = _damages;
        }

        private void Update()
        {
            if (_boss.State == BossState.Waiting && (_drama == null || _drama.Step == BossDramaStep.None))
            {
                _wait -= Time.deltaTime;
                if (_wait <= 0f) _boss.TryBegin(_eye);
            }

            ApplyOptions();

            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.rKey.wasPressedThisFrame) Restart();
            if (keys.cKey.wasPressedThisFrame) _boss.GetComponent<NakigaraCue>()?.Preview();
            if (keys.jKey.wasPressedThisFrame) _showHits = !_showHits;
            if (keys.digit0Key.wasPressedThisFrame) _mode = NakigaraMode.Normal;
            if (keys.digit1Key.wasPressedThisFrame) Repeat(1);
            if (keys.digit2Key.wasPressedThisFrame) Repeat(2);
            if (keys.digit3Key.wasPressedThisFrame) Repeat(3);
            if (keys.digit4Key.wasPressedThisFrame) Repeat(4);
            if (keys.digit5Key.wasPressedThisFrame) Repeat(5);
            if (keys.digit6Key.wasPressedThisFrame) Repeat(6);
            if (keys.digit7Key.wasPressedThisFrame) Repeat(7);
            if (keys.digit8Key.wasPressedThisFrame) Repeat(8);
            if (keys.digit9Key.wasPressedThisFrame) Repeat(9);
            if (keys.lKey.wasPressedThisFrame) Repeat(10);
            if (keys.bKey.wasPressedThisFrame) _childrenAddCombo = !_childrenAddCombo;
            // 抽選を待たずに、大人になる欠片を1つ飛ばす。
            if (keys.tKey.wasPressedThisFrame && _brain != null && _boss.State == BossState.Fighting)
                _brain.GetComponent<NakigaraAdults>().Drop(_boss.Body);
            if (keys.hKey.wasPressedThisFrame) _showsText = !_showsText;
            if (keys.pKey.wasPressedThisFrame) _skipDrama = !_skipDrama;
            // 腕だけを、弾で壊したときと同じ処理で壊す。
            if (keys.nKey.wasPressedThisFrame && _boss.State == BossState.Fighting) Break(_brain.Motion.LeftArm.Part);
            if (keys.mKey.wasPressedThisFrame && _boss.State == BossState.Fighting) Break(_brain.Motion.RightArm.Part);
            if (keys.escapeKey.wasPressedThisFrame) TogglePause();
            // 弾が当たったときと同じ処理を通す。撃破までを短時間で見るためだけのもの。
            if (keys.kKey.wasPressedThisFrame && _boss.State == BossState.Fighting)
                _boss.Body.Data.TakeDamage(TestDamage, 1f);
        }

        // 本編のポーズの代わり。時間だけを止める。
        private void TogglePause()
        {
            if (!_paused && Time.timeScale <= 0f) return; // 場外復帰などで、すでに止まっている
            _paused = !_paused;
            _eye.Paused = _paused;
            if (_paused) _speedBeforePause = Time.timeScale;
            Time.timeScale = _paused ? 0f : _speedBeforePause;
        }
        private float _speedBeforePause = 1f;

        private void Repeat(int number)
        {
            _mode = NakigaraMode.Repeat;
            _repeatNumber = number;
        }

        // Inspectorの設定をボスへ渡す。腕は、オフにした瞬間に弾で壊したときと同じ処理を1回だけ通す。
        private void ApplyOptions()
        {
            _boss.FixedForm = _fixedForm;
            if (_brain == null) return;
            _brain.Mode = _mode;
            _brain.Counter.ChildrenAddCombo = _childrenAddCombo;
            _hitView.enabled = _showHits;
            _brain.Repeated = _useTestAttacks ? _repeated :
                _repeatNumber <= _brain.Attacks.Length ? _brain.Attacks[_repeatNumber - 1] : null;
            if (_boss.State != BossState.Fighting) return;
            if (_leftWasAlive && !_leftArmAlive) Break(_brain.Motion.LeftArm.Part);
            if (_rightWasAlive && !_rightArmAlive) Break(_brain.Motion.RightArm.Part);
            _leftWasAlive = _leftArmAlive;
            _rightWasAlive = _rightArmAlive;
        }

        private static void Break(BossPart arm)
        {
            if (!arm.IsBroken) arm.Data.TakeDamage(arm.HP, 1f);
        }

        private string DescribeBrain()
        {
            if (_brain == null) return "";
            string phase = _brain.Phase == NakigaraPhase.Rest ? $"休み 残り{_brain.RestLeft:0.0}秒" :
                _brain.Phase == NakigaraPhase.Approach ? "位置取り" :
                _brain.Phase == NakigaraPhase.Warning ? "予兆" :
                _brain.Phase == NakigaraPhase.Strike ? "実行" :
                _brain.Phase == NakigaraPhase.Pain ? $"苦しむ 残り{_brain.PainLeft:0.0}秒" : _brain.Misfired ? "後隙（不発）" : "後隙";
            string attack = _brain.Current != null ? _brain.Current.Label : "なし";
            Vector2 local = _brain.Motion.ToLocal(_brain.Motion.Position);
            string last = _log.All.Count > 0 ? _log.All[_log.All.Count - 1] : "";
            return $" 攻撃 {_log.Attacks}回　攻撃しない時間 {_log.Idle:0.0}秒（最長 {_log.LongestIdle:0.0}秒）　失敗 {_log.Fails}　不発 {_log.Misfires}　{last}\n" +
                $" 技 {attack}{(_brain.IsFollowing ? "（連携）" : "")}　{phase}{(_brain.Motion.IsReturning ? "　復帰中" : "")}\n" +
                $" 頭の位置 横{local.x:0.0} 上{local.y:0.0}　速さ {_brain.Motion.Velocity.magnitude:0.0}/{_brain.Motion.SpeedLimit:0.0}\n" +
                $" 被弾 {_damages}回（この技 {_damages - _damagesInAttack}回）　{_difficulty}　判定の表示 {(_showHits ? "あり" : "なし")}\n" +
                $" トゲ {_brain.Spikes.All.Count}本（通常視界のヒビなし {_brain.Spikes.CountInView()}本）　反撃 {_brain.Counter.Hits}回\n" +
                DescribeSummons();
        }

        private string DescribeSummons()
        {
            NakigaraSummons summons = _brain.Summons;
            var adults = _brain.GetComponent<NakigaraAdults>();
            string walls = "";
            foreach (var wall in _brain.Walls.All)
                walls += wall.IsSolid ? $"　HP{wall.Data.CurrentHP:0}" : "　形成中";
            return $" 大人 {summons.Adults}体＋欠片 {summons.Shards}　子供 {summons.Children}体　離れて消えた {summons.Left}体　壁 {_brain.Walls.All.Count}枚{walls}\n" +
                $" 大人の抽選 {adults.Rolls}回（{adults.Chance:0.#}％）　当たり {adults.Hits}回　上限で見送り {adults.Skipped}回　次まで {5f - adults.Damage:0.#}\n" +
                $" コンボ {_combo.ComboCount}　反撃で離れた子供のコンボ加算 {(_childrenAddCombo ? "あり" : "なし")}\n";
        }

        private void OnGUI()
        {
            if (_paused) GUI.Label(new Rect(Screen.width * 0.5f - 60f, Screen.height * 0.5f, 200f, 30f), "ポーズ中（Escで戻る）");
            // 演出の間はHUDと一緒に隠す。帰還まで終わったら、やり直しの案内として出す。
            bool ended = _drama != null && _drama.Step == BossDramaStep.Finished;
            if (!_showsText || _boss == null || (!_hudVisible && !ended)) return;
            float scale = Mathf.Max(0.5f, _camera.GamePixels.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            _text ??= new GUIStyle(GUI.skin.box)
                { alignment = TextAnchor.MiddleLeft, fontSize = 14, normal = { textColor = Color.white } };

            string state = _boss.State == BossState.Waiting ? "開始待ち" :
                _boss.State == BossState.Fighting ? $"戦闘中・第{_boss.Form}形態" : "撃破　Rで再戦";
            string parts = Describe(_boss.Body);
            foreach (var part in _boss.Parts) parts += "　" + Describe(part);
            float left = _camera.GamePixels.x / scale, top = (Screen.height - _camera.GamePixels.yMax) / scale;
            GUI.Box(new Rect(left + 12, top + 12, 620, _brain != null ? 403 : 128),
                $" 【検証用】{_boss.DisplayName}　{state}　撃破の通知 {_defeats}回\n" +
                $" {parts}\n" +
                DescribeBrain() +
                $" ソウル {_souls.CurrentSoul}（補充なし）　予兆 {(_boss.Warning ? "あり" : "なし")}\n" +
                $" 演出 {(_skipDrama ? "なし" : "あり")}　通知 {_told}　戦闘 {(_drama != null ? _drama.BattleSeconds : 0f):0.0}秒\n" +
                " P：演出のあり・なし（次のRから）　　N・M：左腕・右腕を壊す　　Esc：ポーズ\n" +
                " R：最初からやり直す　　C：目の予告を左・右・両目の順に見る　　H：この表示の切替\n" +
                " 1〜4：噛みつき・ビーム・片腕・回転を反復　　5〜7：骨のトゲ・咆哮・顎落下を反復\n" +
                " 8・9：進路封鎖・ちびゲロ（第3形態）を反復　　L：慟哭を反復\n" +
                " T：大人の欠片を1つ出す　　B：反撃の子供のコンボ加算の切替\n" +
                " 0：通常　　J：攻撃判定の表示\n" +
                $" K：本体に{TestDamage:0}ダメージ（確認用）\n" +
                " 移動・射撃・重力（Q/E）・神の目（右クリック長押し）は本編と同じ", _text);
        }

        private static string Describe(BossPart part) =>
            part.IsBroken ? $"{part.Label} 破壊" : $"{part.Label} {part.HP:0}/{part.MaxHP:0}";

        private void OnDestroy() => ResultData.Reset();
    }
}
