using System;
using System.Collections;
using UnityEngine;
using Yamamoto.Boss;
using Yamamoto.Player;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 本編の最後の契約から、ボス戦、リザルトまでをつなぐ。
    /// 流れ：最後の契約期間に用意 → 契約の成立 → 登場 → 戦い → 撃破か撤退 → 得点の精算。
    /// 用意に失敗したときは、ボス戦なしで今まで通りクリアになる。
    /// </summary>
    [DefaultExecutionOrder(650)]
    public sealed class BossEncounter : MonoBehaviour
    {
        private const float PrepareDelay = 0.5f; // 契約の演出と重ならないように、少し待ってから用意する
        private const float EyeScale = 3f; // 神の目で見える広さの倍率

        /// <summary>今の本編のボス戦。本編でなければnull。</summary>
        public static BossEncounter Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCurrent() => Current = null;

        /// <summary>最後の契約が成立してから、リザルトへ移るまで。</summary>
        public bool IsActive { get; private set; }
        /// <summary>操作できる戦いの間か。撤退できるのはこの間だけ。</summary>
        public bool IsFighting => IsActive && _drama.Step == BossDramaStep.Fighting && !_drama.IsWon;
        /// <summary>登場、撃破、撤退の演出の間か。</summary>
        public bool InDrama => IsActive && !IsFighting;
        /// <summary>戦いの経過時間（秒）。</summary>
        public float Seconds => _drama != null ? _drama.BattleSeconds : 0f;

        internal BossDrama Drama => _drama;
        internal BossBattle Boss => _boss;
        internal BossGround Ground => _ground;

        private GameManager _game;
        private ContractManager _contracts;
        private LifeManager _life;
        private ScoreManager _score;
        private GameBalanceSettings _balance;
        private MapGenerator _map;
        private OuterMap _outer;
        private MapPopulation _population;
        private PlayerShooter _player;
        private CanteraController _lamp;
        private CameraController _camera;

        private PlayerMovement _movement;
        private GravityController _gravity;
        private PlayerRecovery _recovery;
        private MiasmaDetector _area;
        private PauseMenu _pause;
        private ComboHud _comboHud;

        private BossEncounterSettings _settings;
        private GameObject _holder; // 用意したボスと部屋を、出番まで止めておく入れ物
        private BossBattle _boss;
        private BossStage _stage;
        private BossDrama _drama;
        private BossGround _ground;
        private bool _tried;
        private Vector2 _safePoint; // 最後に安全だった場所

        /// <summary>本編の組み立てが終わったときに1回呼ぶ。</summary>
        internal void Bind(GameManager game, ContractManager contracts, LifeManager life, ScoreManager score,
            GameBalanceSettings balance, MapGenerator map, OuterMap outer, MapPopulation population,
            PlayerShooter player, CanteraController lamp, CameraController camera)
        {
            Current = this;
            _game = game;
            _contracts = contracts;
            _life = life;
            _score = score;
            _balance = balance;
            _map = map;
            _outer = outer;
            _population = population;
            _player = player;
            _lamp = lamp;
            _camera = camera;
            _movement = player.GetComponent<PlayerMovement>();
            _gravity = player.GetComponent<GravityController>();
            _recovery = player.GetComponent<PlayerRecovery>();
            _comboHud = player.GetComponent<ComboHud>();
            _area = camera.GetComponent<MiasmaDetector>();
            _pause = FindFirstObjectByType<PauseMenu>();
            _settings = Resources.Load<BossEncounterSettings>("BossEncounter");

            _contracts.Paid += OnPaid;
            _game.BeginBossBattle = TryBegin;
            _game.BossBattleLost += OnLost;
        }

        // ---- 用意 ----

        private void OnPaid(int count)
        {
            if (_contracts.Remaining == 1) StartCoroutine(PrepareSoon());
        }

        private IEnumerator PrepareSoon()
        {
            yield return new WaitForSeconds(PrepareDelay);
            Prepare();
        }

        // ボスを1体選び、部屋と演出と一緒に作っておく。まだ用意していなければここで作る。
        private bool Prepare()
        {
            if (_tried) return _drama != null;
            _tried = true;
            try
            {
                var prefab = _settings != null && _settings.roster != null ? _settings.roster.Pick() : null;
                if (prefab == null || _settings.stage == null || _settings.drama == null)
                    throw new InvalidOperationException("ボスか、部屋か、演出が設定されていません。");
                _holder = new GameObject("BossHolder");
                _holder.SetActive(false);
                _stage = Instantiate(_settings.stage, _holder.transform);
                _boss = Instantiate(prefab, _holder.transform);
                if (_boss.GetComponent<NakigaraBrain>() == null)
                    throw new InvalidOperationException($"{prefab.name} に NakigaraBrain がありません。");
                _drama = Instantiate(_settings.drama);
                return true;
            }
            catch (Exception error)
            {
                Fail(error);
                return false;
            }
        }

        // ボス戦を行わずに、契約の完了として終わらせる。
        private void Fail(Exception error)
        {
            Debug.LogError($"ボス戦を用意できませんでした。契約の完了としてクリアにします。\n{error}", this);
            if (_drama != null) Destroy(_drama.gameObject);
            if (_boss != null) Destroy(_boss.gameObject);
            if (_holder != null) Destroy(_holder);
            _drama = null;
        }

        // ---- 契約の成立から登場まで ----

        // GameManagerが、最後の契約の成立で1回だけ呼ぶ。falseなら、すぐにクリアになる。
        private bool TryBegin()
        {
            if (IsActive || !Prepare()) return false;
            try
            {
                float size = _camera.NormalOrthographicSize * EyeScale;
                float reach = size * new Vector2(CameraController.GameAspect, 1f).magnitude;
                _ground = new BossGround(_map, _outer, _player.transform.position, reach);
                // 部屋を置く場所が決まったので、ボスを登場位置に置いて動かす。部屋はまだ出さない。
                _holder.transform.position = _ground.Center;
                _boss.transform.SetPositionAndRotation(_stage.BossPoint, Quaternion.identity);
                _boss.transform.SetParent(null, true);
                var brain = _boss.GetComponent<NakigaraBrain>();
                brain.Bind(_gravity, _camera, _lamp, _stage, _balance);
                brain.ApplyDifficulty(_balance.Current);
                _drama.Bind(brain, _stage, _player, _lamp, _camera);
                // 頭と腕の座標を登場位置にそろえ、合体の場面まで姿を隠す。
                _boss.ResetBattle();
                _boss.GetComponent<NakigaraLook>().HideAll();
            }
            catch (Exception error)
            {
                Fail(error);
                return false;
            }
            _drama.BarrierDeployed += _population.ExpelGhosts;
            _drama.StageHidden += SwapGround;
            _drama.HudVisibleChanged += ShowHud;
            _drama.BattleStarted += BossDiscovery.MarkMet; // 登場をTabで飛ばしても、操作できる時に1回届く
            _drama.Finished += Finish;

            _score.CountsSouls = false; // 出ていた魂は、契約の精算の前に回収してある
            _population.Halt();
            _player.ResetShooting();
            // 同じフレームに場外が決まっても、ライフを減らさずに復帰だけさせる。
            _player.GetComponent<PlayerDamageReceiver>().Protected = true;
            _player.GetComponent<PlayerMovementInput>().enabled = false;
            _movement.SetMovementLocked(true);
            _lamp.SetScrollingEnabled(false);
            IsActive = true;
            StartCoroutine(Begin());
            return true;
        }

        private IEnumerator Begin()
        {
            yield return null; // 契約と同じフレームに決まった場外の処理を済ませる
            while (_recovery.Active) yield return null;
            // 復帰先が空くのを待っていたときは、灯のもとへ連れてくる。
            if (_recovery.Waiting) _movement.PlaceAt(_lamp.transform.position);
            _recovery.Stop();
            _player.ResetShooting();
            _drama.Hold();
            while (_gravity.IsRotating) yield return null;

            if (_movement.Hanging) _movement.Vine.ReleaseForRecovery();
            _player.GetComponent<ComboManager>().MissCombo();
            var body = _player.GetComponent<Rigidbody2D>();
            body.linearVelocity = Vector2.zero;
            if (!_movement.IsGrounded) body.simulated = false; // 空中なら、バリアに包まれるまでその場で止める
            _drama.PlayIntro();
        }

        // 瘴気で外が見えない間に1回だけ呼ばれる。Tabで飛ばしたときも同じ。
        private void SwapGround()
        {
            _population.Clear();
            _ground.Swap(_stage);
            Destroy(_holder);
            _ground.ShowNear(_stage.LampStart);
            BossRoomMist.Create(_ground.Room); // 試作：部屋の外を覆う瘴気
            _lamp.SetMoveSpeed(_balance.StartSpeed);
            _recovery.Room = _ground.Room;
            _recovery.Begin(_game, _life, _area);
            _safePoint = _stage.PlayerStart;
        }

        private void ShowHud(bool visible)
        {
            if (_pause != null) _pause.SetHudVisible(visible);
            _comboHud.enabled = visible;
        }

        // ---- 戦い ----

        private void LateUpdate()
        {
            if (!IsActive) return;
            _ground.ShowNear(_lamp.transform.position);
            if (IsFighting && _movement.IsGrounded && _area.IsInside && !_recovery.Active) _safePoint = _player.transform.position;
        }

        // ライフ切れか、部屋の中に戻せる場所がないとき。同じフレームに倒していれば、撃破を優先する。
        private void OnLost(DefeatReason reason)
        {
            if (IsFighting) _drama.PlayRetreat(reason == DefeatReason.Miasma, _safePoint);
        }

        /// <summary>ポーズ画面から、自分で撤退する。</summary>
        internal void Retreat()
        {
            if (IsFighting) _drama.PlayRetreat(false, _safePoint);
        }

        // ---- 精算 ----

        private void Finish()
        {
            bool slain = _drama.IsWon;
            int broken = 0;
            foreach (var part in _boss.Parts)
                if (part.IsBroken) broken++;
            float rate = slain ? _settings.TimeRate(_drama.BattleSeconds) : 0f;
            var record = new BossRecord
            {
                Name = _boss.DisplayName,
                IsSlain = slain,
                Seconds = _drama.BattleSeconds,
                BrokenParts = broken,
                PartCount = _boss.Parts.Length,
                TimeRate = rate,
                RoadScore = _score.TotalScore,
                PartScore = Mathf.RoundToInt(_settings.partScore * broken * _score.Multiplier),
                KillScore = Mathf.RoundToInt(_settings.killScore * rate * _score.Multiplier)
            };
            _score.AddBonus(record.PartScore + record.KillScore);
            ResultData.Boss = record;
            _game.IsScreenBlack = true;
            _game.EndGame(true);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_contracts != null) _contracts.Paid -= OnPaid;
            if (_game == null) return;
            _game.BeginBossBattle = null;
            _game.BossBattleLost -= OnLost;
        }
    }
}
