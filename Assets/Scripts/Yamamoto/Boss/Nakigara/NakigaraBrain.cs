using System;
using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Integration;
using Yamamoto.Player;
using Random = UnityEngine.Random;

namespace Yamamoto.Boss
{
    /// <summary>技の進み具合。休み → 位置取り → 予兆 → 実行 → 後隙 → 休み と回る。腕が壊れると、どこからでも「苦しむ」に入る。</summary>
    public enum NakigaraPhase
    {
        Rest,
        Approach,
        Warning,
        Strike,
        Recovery,
        Pain
    }

    /// <summary>何をさせるか。通常以外は検証用。</summary>
    public enum NakigaraMode
    {
        [InspectorName("通常AI")] Normal,
        [InspectorName("移動追従のみ")] MoveOnly,
        [InspectorName("待機のみ（その場で漂う）")] IdleOnly,
        [InspectorName("指定した技の反復")] Repeat
    }

    /// <summary>
    /// 泣骸の技の順番を決める。技を重みで選び、位置取りから復帰までを1つずつ進める。
    /// 技の中身は NakigaraAttack、体の動きは NakigaraMotion が受け持つ。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraMotion))]
    public sealed class NakigaraBrain : MonoBehaviour
    {
        [SerializeField, Tooltip("本番で使う技。完成した技だけを入れる。空なら漂うだけになる")]
        private NakigaraAttack[] _attacks = Array.Empty<NakigaraAttack>();
        [SerializeField, Tooltip("第1・第2・第3形態の、技の後の追加の待ち時間（秒）")]
        private float[] _restSeconds = { 1.5f, 1f, 0.5f };
        [SerializeField, Min(0f), Tooltip("戦闘が始まってから、最初の技を選ぶまでの秒数")] private float _firstRest = 2f;
        [SerializeField, Min(0f), Tooltip("位置取りをあきらめるまでの秒数")] private float _approachLimit = 2f;
        [SerializeField, Min(0f), Tooltip("画面の端から空ける距離（ユニット）")] private float _viewMargin = 0.4f;
        [SerializeField, Min(1f), Tooltip("神の目で見える広さが、通常視界の何倍か。呼び出した敵が遠くに離れたかを調べるのに使う")] private float _eyeScale = 3f;

        [Header("腕の残り方（重みと連携は第3形態だけ）")]
        [SerializeField, Min(0f), Tooltip("両腕があるとき、腕技の選ばれやすさを何倍にするか")] private float _bothArmsWeight = 2f;
        [SerializeField, Min(0f), Tooltip("片腕のとき、腕技の選ばれやすさを何倍にするか")] private float _oneArmWeight = 1.5f;
        [SerializeField, Min(0f), Tooltip("腕技の後隙が終わってから、続ける頭技の位置取りに入るまでの秒数")] private float _followSeconds = 0.15f;
        [SerializeField, Range(0.1f, 1f), Tooltip("両腕を失ったとき、技の後の待ち時間と後隙を何倍にするか。予兆は変えない")] private float _noArmsRate = 0.8f;
        [Header("腕が壊れたときに、苦しんで攻撃できない秒数")]
        [SerializeField, Min(0f), Tooltip("1本目")] private float _firstPain = 1f;
        [SerializeField, Min(0f), Tooltip("両腕を失ったとき。同時に壊れたときもこちら")] private float _lastPain = 2f;

        public BossBattle Battle { get; private set; }
        public NakigaraMotion Motion { get; private set; }
        /// <summary>シスターの体の中心。</summary>
        public Vector2 Sister => _sister.transform.position;
        /// <summary>シスターの体の高さの半分。</summary>
        public float SisterHalfHeight => _sisterBox.size.y * 0.5f;
        /// <summary>やさしい難易度か。2撃目、裏拳、残る瘴気、頭と腕の組み合わせを省く。</summary>
        public bool IsEasy { get; private set; }
        /// <summary>顎や手などの見た目。</summary>
        public NakigaraPose Pose { get; private set; }
        /// <summary>第3形態の腕が残す瘴気。</summary>
        public NakigaraMiasma Miasma { get; private set; }
        /// <summary>神の目で何倍に広がって見えているか。予告の線を太らせるのに使う。</summary>
        public float Zoom => _camera.Zoom;
        /// <summary>1080pの画面で1ピクセルにあたる、ワールドでの長さ。</summary>
        public float Pixel => _camera.CurrentOrthographicSize / 540f;
        /// <summary>骨のトゲ。</summary>
        public NakigaraSpikes Spikes { get; private set; }
        /// <summary>床を走る衝撃波。</summary>
        public NakigaraWaves Waves { get; private set; }
        /// <summary>トゲでの反撃が決まったときの処理。</summary>
        public NakigaraCounter Counter { get; private set; }
        public NakigaraEffects Effects { get; private set; }
        /// <summary>目の短い発光。</summary>
        internal NakigaraCue Cue => _cue;
        /// <summary>慟哭で噴き上がる涙の弾。</summary>
        public NakigaraTears Tears { get; private set; }
        /// <summary>途中で止めることがある音。</summary>
        public NakigaraSound Sound { get; private set; }
        /// <summary>短い画面の振動。</summary>
        public NakigaraQuake Quake { get; private set; }
        /// <summary>呼び出した本物の敵。</summary>
        public NakigaraSummons Summons { get; private set; }
        /// <summary>道をふさぐ子供スケルトンの壁。</summary>
        public NakigaraWalls Walls { get; private set; }
        /// <summary>敵の報酬などの設定。渡されていなければnull。</summary>
        public GameBalanceSettings Balance { get; private set; }
        /// <summary>シスターのコンボ。数えない場面ではnull。</summary>
        public ComboManager Combo => _sister.GetComponent<ComboManager>();
        /// <summary>シスターの当たり判定の層。</summary>
        public int SisterLayer => _sister.gameObject.layer;
        /// <summary>地形の層。</summary>
        public int TerrainLayer => _stage.TerrainLayer;
        /// <summary>灯が進む向き。止まっているときはゼロ。</summary>
        public Vector2 LampWay => _lamp.IsScrolling ? _lamp.MoveDirection : Vector2.zero;
        /// <summary>灯を中心にした通常視界。神の目で広がった分は入らない。</summary>
        public SafeArea View => _camera.NormalArea;
        /// <summary>今の重力の向き。</summary>
        public Vector2 Gravity => _sister.GravityDirection;
        /// <summary>重力の向きを変えている途中か。</summary>
        public bool IsTurning => _sister.IsRotating;
        /// <summary>
        /// ボスの時間で1フレームに進む秒数。ヒットストップの間は0。
        /// ゲーム全体の時間は、神の目や一時停止が使うので止めない。
        /// </summary>
        public float Delta => Time.time < _frozenUntil ? 0f : Mathf.Min(Time.deltaTime, 0.05f); // 処理が一瞬止まっても、大きく飛ばさない
        public NakigaraAttack[] Attacks => _attacks;
        public NakigaraPhase Phase { get; private set; }
        /// <summary>位置取りから後隙までの技。休みの間はnull。</summary>
        public NakigaraAttack Current { get; private set; }
        /// <summary>最後に予兆まで進んだ技。続けては選ばない。</summary>
        public NakigaraAttack Last { get; private set; }
        /// <summary>最後の技が、壁の中で不発になったか。</summary>
        public bool Misfired { get; private set; }
        /// <summary>今の技の強さを決める形態。予兆の始まりで決まり、途中で形態が進んでも復帰まで変わらない。</summary>
        public int SkillForm { get; private set; } = 1;
        /// <summary>次の技を選ぶまでの秒数。</summary>
        public float RestLeft { get; private set; }
        /// <summary>残っている腕の数。</summary>
        public int ArmsLeft => (Motion.LeftArm.Part.IsBroken ? 0 : 1) + (Motion.RightArm.Part.IsBroken ? 0 : 1);
        /// <summary>腕が壊れて苦しむ時間の、全体と残り（秒）。苦しんでいなければ残りは0。</summary>
        public float PainSeconds { get; private set; }
        public float PainLeft { get; private set; }
        /// <summary>腕技から続ける頭技を、選ぶところか行っているところか。</summary>
        public bool IsFollowing { get; private set; }
        /// <summary>最後に位置取りをやめた理由。検証用。</summary>
        public string FailReason { get; private set; } = "";
        public NakigaraMode Mode { get; set; }
        /// <summary>「指定した技の反復」で使う技。</summary>
        public NakigaraAttack Repeated { get; set; }

        public event Action<NakigaraPhase> PhaseChanged;
        /// <summary>位置を取れず、今の技をやめたとき。理由は FailReason。</summary>
        public event Action<NakigaraAttack> ApproachFailed;
        /// <summary>攻撃判定を調べた場所と半径。検証の重ね表示に使う。</summary>
        public event Action<Vector2, float> HitChecked;
        /// <summary>攻撃判定を調べた、ひし形や四角の角。検証の重ね表示に使う。</summary>
        public event Action<IReadOnlyList<Vector2>> ShapeChecked;

        private readonly List<NakigaraAttack> _choices = new List<NakigaraAttack>();
        private readonly HashSet<NakigaraAttack> _used = new HashSet<NakigaraAttack>(); // 今の形態で、もう見せた技
        private NakigaraAttack _skipped;
        private NakigaraCue _cue;
        private float _painWanted;
        private GravityController _sister;
        private BoxCollider2D _sisterBox;
        private PlayerDamageController _sisterDamage;
        private CameraController _camera;
        private CanteraController _lamp;
        private BossStage _stage;
        private PlayerShooter _shooter;
        private NakigaraLament _lament;
        private NakigaraSweep _sweep;
        private readonly NakigaraPair _pair = new NakigaraPair();
        private readonly Vector2[] _sisterCorners = new Vector2[4];
        private float _elapsed, _frozenUntil;
        private float _restRate = 1f; // 難易度による、休みの長さの倍率
        private bool _mustLament; // 形態が進んだので、次は必ず慟哭する

        private void Awake()
        {
            Battle = GetComponent<BossBattle>();
            Motion = GetComponent<NakigaraMotion>();
            Pose = GetComponent<NakigaraPose>();
            Miasma = GetComponent<NakigaraMiasma>();
            Spikes = GetComponent<NakigaraSpikes>();
            Waves = GetComponent<NakigaraWaves>();
            Tears = GetComponent<NakigaraTears>();
            Counter = GetComponent<NakigaraCounter>();
            Effects = GetComponent<NakigaraEffects>();
            Quake = GetComponent<NakigaraQuake>();
            Sound = GetComponent<NakigaraSound>();
            Summons = GetComponent<NakigaraSummons>();
            Walls = GetComponent<NakigaraWalls>();
            _lament = GetComponent<NakigaraLament>();
            _sweep = GetComponent<NakigaraSweep>();
            _cue = GetComponent<NakigaraCue>();
            Battle.StateChanged += OnStateChanged;
            Battle.PartBroken += OnPartBroken;
            Battle.FormChanged += OnFormChanged;
        }

        /// <summary>生成した直後に1回呼び、相手と画面と灯と地形を渡す。balance を渡すと、呼び出した敵の魂が本編と同じになる。</summary>
        public void Bind(GravityController sister, CameraController camera, CanteraController lamp, BossStage stage,
            GameBalanceSettings balance = null)
        {
            Balance = balance;
            _sister = sister;
            _sisterBox = sister.GetComponent<BoxCollider2D>();
            _sisterDamage = sister.GetComponent<PlayerDamageController>();
            _shooter = sister.GetComponent<PlayerShooter>();
            _camera = camera;
            _lamp = lamp;
            _stage = stage;
            Motion.Bind(sister);
            Quake.Bind(camera);
            GetComponent<NakigaraHitChildren>().Bind(_shooter);
        }

        /// <summary>難易度ごとのボス共通の設定を反映する。HPを満タンに戻すので、戦闘が始まる前に呼ぶ。</summary>
        public void ApplyDifficulty(DifficultySettings value)
        {
            Battle.SetHealthRate(value.bossHealthRate, value.bossPartHealthRate);
            _restRate = value.bossRestRate;
            IsEasy = value.limitsBossActions;
        }

        /// <summary>使う技を入れ替える。検証用の技を渡すときに使う。</summary>
        public void SetAttacks(NakigaraAttack[] attacks) => _attacks = attacks;

        private void OnStateChanged(BossState state)
        {
            Stop();
            Last = _skipped = null;
            Misfired = _mustLament = IsFollowing = false;
            PainLeft = PainSeconds = _painWanted = 0f;
            FailReason = "";
            _used.Clear();
            RestLeft = state == BossState.Fighting ? Mathf.Max(_firstRest, RestSeconds) : RestSeconds;
            if (state == BossState.Waiting && _sister != null) Motion.Restart();
        }

        private float RestSeconds =>
            _restSeconds[Mathf.Clamp(Battle.Form, 1, _restSeconds.Length) - 1] * (ArmsLeft == 0 ? _noArmsRate : 1f) * _restRate;
        // 慟哭の後の隙は、腕の数に関係なく同じ長さにする。
        private float RecoverySeconds => Current.RecoverySeconds * (ArmsLeft == 0 && Current != _lament ? _noArmsRate : 1f);
        private float RecoveryRate => Mathf.Clamp01(_elapsed / RecoverySeconds);

        private void Update()
        {
            float dt = Delta;
            if (dt <= 0f || _sister == null || Battle.State != BossState.Fighting) return;
            Motion.FollowsSister = Mode != NakigaraMode.IdleOnly;
            bool attacks = Mode == NakigaraMode.Normal || Mode == NakigaraMode.Repeat;
            if (!attacks && Current != null) Stop();
            if (_painWanted > 0f) BeginPain();
            // 予兆から後隙までの技は最後まで行い、休みか位置取りに入っていれば、すぐ慟哭に替える。
            if (_mustLament && attacks && Current != _lament && (Phase == NakigaraPhase.Rest || Phase == NakigaraPhase.Approach))
            {
                Current = _lament;
                IsFollowing = false;
                ChangePhase(NakigaraPhase.Approach);
            }

            _elapsed += dt;
            switch (Phase)
            {
                case NakigaraPhase.Rest:
                    RestLeft = Mathf.Max(0f, RestLeft - dt);
                    if (Mode != NakigaraMode.IdleOnly) Wait();
                    if (attacks && RestLeft <= 0f) ChooseNext();
                    break;
                case NakigaraPhase.Approach: StepApproach(); break;
                case NakigaraPhase.Warning: StepWarning(); break;
                case NakigaraPhase.Strike:
                    // 顎や拳でトゲを叩いた反撃で、撃破や腕の破壊になり、この中で技が終わることがある。
                    if (Current.Strike(this, _elapsed) && Phase == NakigaraPhase.Strike) BeginRecovery();
                    if (Battle.State != BossState.Fighting) return;
                    if (_painWanted > 0f) BeginPain();
                    break;
                case NakigaraPhase.Recovery:
                    // 重ねた腕がまだ動いていれば、それが終わるまで待つ。
                    if (_elapsed >= RecoverySeconds && !_pair.IsBusy) End();
                    else Current.Recover(this, RecoveryRate);
                    break;
                case NakigaraPhase.Pain: StepPain(dt); break;
            }
            _pair.Step(this, dt); // 頭の技が決めた腕の形を、重ねた腕の分だけ上書きする
            Motion.Step(dt);
        }

        // 頭上に余裕がなければ、画面の外で漂わず、シスターの斜め横へ回り込んで待つ。
        private void Wait()
        {
            if (HasRoomAbove(LowestWait, 0.5f))
            {
                Motion.StopGoing();
                return;
            }
            Motion.GoTo(WaitPoint() + Motion.Up * (0.3f * Mathf.Sin(Time.time * 2.6f)));
        }

        // シスターの斜め横で待つ場所。
        private Vector2 WaitPoint()
        {
            float side = Motion.ToLocal(Motion.Position).x >= 0f ? 1f : -1f;
            Vector2 near = PointBeside(side), far = PointBeside(-side);
            // 今の側では画面の端に押されて近くなりすぎるときだけ、反対側へ移る。
            bool crowded = Vector2.Distance(near, Sister) < 3f && Vector2.Distance(far, Sister) > Vector2.Distance(near, Sister);
            return crowded ? far : near;
        }

        /// <summary>漂わずにシスターについていくとき、頭が目指す場所。慟哭で使う。</summary>
        internal Vector2 FollowPoint()
        {
            if (!HasRoomAbove(LowestWait, 0.5f)) return WaitPoint();
            // 真上へ寄せず、左右の少しのずれはそのままにする。
            float side = Mathf.Clamp(Motion.ToLocal(Motion.Position).x, -1.5f, 1.5f);
            return ClampToView(Motion.ToWorld(new Vector2(side, 4.2f)), NakigaraParts.Head, 0.5f);
        }

        private const float LowestWait = 3.2f; // 頭上がこれより狭ければ、斜め横で待つ

        private Vector2 PointBeside(float side) =>
            ClampToView(Motion.ToWorld(BesideSister(side, 0.5f)), NakigaraParts.Head, 0.5f);

        private void ChooseNext()
        {
            // 連携は、今の場所からすぐ始められる頭技を先に探す。
            Current = IsFollowing ? Pick(true) : null;
            if (Current == null) Current = Pick(false);
            // 第3形態で両腕があれば、腕の振り下ろしは頭の技と同時に出す。
            if (Current == _sweep && Mode == NakigaraMode.Normal && CanCombine && ArmsLeft == 2)
            {
                NakigaraAttack head = PickPartner();
                if (head != null) Current = head;
            }
            _skipped = null;
            // 連携できる頭技がなければ、ふつうの待ち時間を置いてから選び直す。
            if (Current == null && IsFollowing)
            {
                StopFollowing();
                return;
            }
            ChangePhase(NakigaraPhase.Approach); // 使える技がなければ、動きながら探す
        }

        private void StopFollowing()
        {
            IsFollowing = false;
            RestLeft = RestSeconds;
            if (Phase != NakigaraPhase.Rest) ChangePhase(NakigaraPhase.Rest);
        }

        // 条件に合う技から、重みに応じて1つ選ぶ。なければnull。
        // startsHere がtrueなら今の場所からすぐ始められる技、falseなら始められる場所が画面の中にある技から選ぶ。
        private NakigaraAttack Pick(bool startsHere)
        {
            _choices.Clear();
            foreach (var attack in _attacks)
            {
                if (Mode == NakigaraMode.Repeat ? attack != Repeated : attack == Last || attack == _skipped) continue;
                if (IsFollowing && attack.UsesArms) continue;
                if (CanUse(attack, startsHere)) _choices.Add(attack);
            }
            // ほかに何もできないときだけ、同じ技を続けてもよい。
            if (_choices.Count == 0 && Mode == NakigaraMode.Normal && !IsFollowing)
                foreach (var attack in _attacks)
                    if (CanUse(attack, startsHere)) _choices.Add(attack);

            // その形態で新しい技や強くなった技、まだ見せていない技の順に優先する。
            if (!Prefer(attack => !_used.Contains(attack) && attack.IsFresh(this)))
                Prefer(attack => !_used.Contains(attack));

            float total = 0f;
            foreach (var attack in _choices) total += WeightOf(attack);
            float point = Random.value * total;
            foreach (var attack in _choices)
            {
                point -= WeightOf(attack);
                if (point <= 0f) return attack;
            }
            return _choices.Count > 0 ? _choices[_choices.Count - 1] : null;
        }

        // 腕の振り下ろしを重ねる頭の技を、ランダムに1つ選ぶ。使えるものがなければnull。
        private NakigaraAttack PickPartner()
        {
            _choices.Clear();
            foreach (var attack in _attacks)
                if (attack.AllowsPair && attack != Last && CanUse(attack, false)) _choices.Add(attack);
            return _choices.Count > 0 ? _choices[Random.Range(0, _choices.Count)] : null;
        }

        private bool CanUse(NakigaraAttack attack, bool startsHere) =>
            attack.IsUsable(this) && (startsHere ? attack.CanStartHere(this) : attack.FindStance(this, out _));

        // 条件に合う技が1つでもあれば、それだけを残す。
        private bool Prefer(Predicate<NakigaraAttack> match)
        {
            if (!_choices.Exists(match)) return false;
            _choices.RemoveAll(attack => !match(attack));
            return true;
        }

        private float WeightOf(NakigaraAttack attack)
        {
            if (Battle.Form < 3 || !attack.UsesArms) return attack.Weight;
            return attack.Weight * (ArmsLeft == 2 ? _bothArmsWeight : _oneArmWeight);
        }

        // 灯は進み続けるので、頭が遅れて画面の端に残らないように、少し先の画面に合わせて動かす。
        private const float LeadSeconds = 0.6f;

        private void StepApproach()
        {
            if (Current == null)
            {
                Search();
                return;
            }
            bool laments = _mustLament && Current == _lament;
            bool usable = Current.IsUsable(this);
            // 形態が進んだときの慟哭は場所を選ばないので、画面に収まっていればその場で行う。
            if (laments)
            {
                if (StaysVisible(NakigaraParts.Head, Current.WarningSeconds) || _elapsed >= _approachLimit) BeginWarning();
                else Motion.GoTo(ClampToView(Motion.Position, NakigaraParts.Head, Current.WarningSeconds + LeadSeconds));
                return;
            }
            if (usable && Current.CanStartHere(this))
            {
                BeginWarning();
                return;
            }
            bool found = Current.FindStance(this, out Vector2 point);
            if (usable && found && _elapsed < _approachLimit)
            {
                Motion.GoTo(point);
                return;
            }

            // 位置を取れなかったので、別の技に替える。この形態では、もう優先して選ばない。
            FailReason = !usable ? "使う条件が変わった" : !found ? "画面に収まる場所がなくなった" : "時間内に着けなかった";
            _skipped = Current;
            _used.Add(Current);
            ApproachFailed?.Invoke(Current);
            Current = null;
            if (IsFollowing) StopFollowing();
            else ChangePhase(NakigaraPhase.Approach);
        }

        // 休まずに撃てる場所へ動きながら、始められる技が見つかった瞬間に始める。
        private void Search()
        {
            Current = Pick(true);
            if (Current != null) BeginWarning();
            else Wait();
        }

        // 腕が壊れた。技も連携もやめ、頭を画面の中に置いたまま苦しむ。
        private void BeginPain()
        {
            float seconds = _painWanted;
            Stop();
            IsFollowing = false;
            PainSeconds = PainLeft = seconds;
            ChangePhase(NakigaraPhase.Pain);
        }

        private void StepPain(float dt)
        {
            Motion.GoTo(ClampToView(Motion.Position, NakigaraParts.Head, LeadSeconds));
            PainLeft = Mathf.Max(0f, PainLeft - dt);
            if (PainLeft > 0f) return;
            RestLeft = RestSeconds;
            ChangePhase(NakigaraPhase.Rest);
        }

        private void BeginWarning()
        {
            Last = Current;
            SkillForm = Battle.Form;
            Misfired = false;
            _used.Add(Current);
            if (Current == _lament) _mustLament = false;
            Motion.Hold(Current.Parts);
            Current.Aim(this);
            _cue.Begin(Current);
            // 両腕があれば、頭の技と同時に腕を振り下ろす。
            if (CanPair && ArmsLeft == 2 && _pair.TryBegin(this, _sweep, Current, Current.WarningSeconds)) _cue.Add(_sweep, Current.WarningSeconds);
            Battle.SetWarning(true);
            ChangePhase(NakigaraPhase.Warning);
        }

        private void StepWarning()
        {
            float seconds = Current.WarningSeconds;
            Current.Warn(this, seconds > 0f ? Mathf.Clamp01(_elapsed / seconds) : 1f);
            _cue.Step(_elapsed);
            if (_elapsed < seconds) return;
            _cue.End();
            Battle.SetWarning(false);
            Misfired = Current.IsBlocked(this);
            if (Misfired) BeginRecovery();
            else ChangePhase(NakigaraPhase.Strike);
        }

        // 頭と腕を組み合わせて攻撃してよいか。やさしい難易度では、技を1つずつ単独で出す。
        private bool CanCombine => Battle.Form >= 3 && !IsEasy;

        // 今の頭の技に、腕の振り下ろしを足してよいか。
        private bool CanPair => CanCombine && SkillForm >= 3 && Current.AllowsPair;

        private void BeginRecovery()
        {
            Battle.SetWarning(false);
            Current.Finish();
            // 片腕なら、頭の技が終わってから時間差で振り下ろす。
            // 腕技から続けた頭技は、それがもう時間差の追撃なので、さらに足さない。
            if (CanPair && !IsFollowing && !Misfired && ArmsLeft == 1 && _pair.TryBegin(this, _sweep, null, _sweep.WarningSeconds))
                _cue.Flash(_sweep, _sweep.WarningSeconds);
            ChangePhase(NakigaraPhase.Recovery);
        }

        // 後隙の終わり。復帰と追加の待ち時間を同時に始め、復帰が終わっても待ち時間は足さない。
        private void End()
        {
            // 第3形態で腕が残っていれば、腕技の後に頭技を1回続ける。
            IsFollowing = Mode == NakigaraMode.Normal && CanCombine && ArmsLeft > 0 && Current.UsesArms && !Misfired;
            _pair.Stop();
            Current = null;
            Motion.Release(true);
            RestLeft = IsFollowing ? _followSeconds : RestSeconds;
            Pose.Relax();
            ChangePhase(NakigaraPhase.Rest);
        }

        // 撃破、やり直し、モードの切り替えで、技を途中でやめる。
        private void Stop()
        {
            if (Current != null) Current.Finish();
            _pair.Stop();
            Current = null;
            Sound.StopAttack();
            PainLeft = _painWanted = 0f;
            _cue.End();
            Battle.SetWarning(false);
            Motion.Release(false);
            Pose.Relax();
            ChangePhase(NakigaraPhase.Rest);
        }

        // 検証用に形態を固定している間は、見かけの形態が変わらないので慟哭しない。
        private void OnFormChanged(int form)
        {
            _used.Clear();
            _mustLament = Battle.FixedForm == 0 && Array.IndexOf(_attacks, _lament) >= 0;
        }

        // 壊れた腕の判定をすぐに止め、次に動くときから苦しむ。撃破と同時なら、技はもう終わっている。
        private void OnPartBroken(BossPart part)
        {
            if (Battle.State != BossState.Fighting) return;
            NakigaraParts arm = part == Motion.LeftArm.Part ? NakigaraParts.LeftArm : NakigaraParts.RightArm;
            if (Current != null) Current.StopParts(arm);
            // 慟哭は、壊れた腕の攻撃だけをやめて最後まで続ける。位置取りの間なら、苦しんでから始める。
            if (Current != null && Current.KeepsGoing && Phase != NakigaraPhase.Approach) return;
            _painWanted = ArmsLeft == 0 ? _lastPain : _firstPain;
        }

        private void ChangePhase(NakigaraPhase phase)
        {
            Phase = phase;
            // 顎を少し上げるのは、漂っている間だけ。技の間の顎の位置は変えない。
            Pose.IsIdle = Battle.State != BossState.Defeated && (phase == NakigaraPhase.Rest || phase == NakigaraPhase.Approach);
            _elapsed = 0f;
            PhaseChanged?.Invoke(phase);
        }

        /// <summary>指定した場所のうち、壊れていないもの。</summary>
        public NakigaraParts Working(NakigaraParts parts)
        {
            if (Motion.LeftArm.Part.IsBroken) parts &= ~NakigaraParts.LeftArm;
            if (Motion.RightArm.Part.IsBroken) parts &= ~NakigaraParts.RightArm;
            return parts;
        }

        /// <summary>その点が石壁の中か。</summary>
        public bool IsWall(Vector2 point) => _stage.IsWall(point);

        /// <summary>その点に置いた、半径 radius の円が石壁に重なるか。太さのある弾の発射口に使う。</summary>
        public bool IsCovered(Vector2 point, float radius) => _stage.IsCovered(point, radius);

        /// <summary>その点から石壁に当たるまでの長さ。</summary>
        public float ClearLength(Vector2 from, Vector2 direction, float radius, float max = 60f, bool stoneOnly = false) =>
            _stage.ClearLength(from, direction, radius, max, stoneOnly);

        /// <summary>その点から石壁に当たる場所と、壁の表面の向き。当たらなければfalse。</summary>
        public bool FindWall(Vector2 from, Vector2 direction, float length, out Vector2 point, out Vector2 normal,
            bool stoneOnly = false) =>
            _stage.FindWall(from, direction, length, out point, out normal, stoneOnly);

        /// <summary>ボスとトゲと衝撃波だけを、少しの間止める。重なったときは長いほうに合わせる。</summary>
        public void Freeze(float seconds) => _frozenUntil = Mathf.Max(_frozenUntil, Time.time + seconds);

        /// <summary>そのダメージがロザリオの弾か。聖靴の弾より強ければロザリオとみなす。</summary>
        public bool IsRosary(float power) => power > _shooter.Boots.power;

        /// <summary>
        /// ひし形や四角の形でシスターを攻撃する。shape は角を順に並べたもの、push は飛ばされる向き。
        /// </summary>
        public void HitShape(NakigaraBlow blow, IReadOnlyList<Vector2> shape, Vector2 center, Vector2 push)
        {
            ShapeChecked?.Invoke(shape);
            if (blow.Used || !_sisterBox.enabled) return;
            // 無敵の間は受け付けられずfalseが返る。その間は使ったことにしない。
            if (NakigaraShape.Overlaps(shape, SisterCorners())) blow.Used = _sisterDamage.TryTrap(center, push);
        }

        /// <summary>シスターの体の、今の四隅。</summary>
        public IReadOnlyList<Vector2> SisterCorners()
        {
            Vector2 half = _sisterBox.size * 0.5f, middle = _sisterBox.offset;
            Transform body = _sisterBox.transform;
            _sisterCorners[0] = body.TransformPoint(middle + new Vector2(half.x, half.y));
            _sisterCorners[1] = body.TransformPoint(middle + new Vector2(-half.x, half.y));
            _sisterCorners[2] = body.TransformPoint(middle - half);
            _sisterCorners[3] = body.TransformPoint(middle + new Vector2(half.x, -half.y));
            return _sisterCorners;
        }

        /// <summary>
        /// 前のフレームの場所 from から今の場所 to まで動いた、半径 radius の円でシスターを攻撃する。
        /// 速い技がすり抜けないように、間も細かく調べる。壁の中の点では当たらない。
        /// </summary>
        public void Hit(NakigaraBlow blow, Vector2 from, Vector2 to, float radius)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / (radius * 0.5f)));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 point = Vector2.Lerp(from, to, i / (float)steps);
                if (IsWall(point)) continue;
                HitChecked?.Invoke(point, radius);
                if (blow.Used || !_sisterBox.enabled) continue;
                if (Vector2.Distance(_sisterBox.ClosestPoint(point), point) > radius) continue;
                // 無敵の間は受け付けられずfalseが返る。その間は使ったことにしない。
                blow.Used = _sisterDamage.TryTrap(point, Sister - point);
            }
        }

        /// <summary>その点が通常視界に入っているか。神の目で広がった分は数えない。</summary>
        public bool IsInNormalView(Vector2 point) => _camera.NormalArea.ContainsPoint(point);

        /// <summary>灯が進んでも、今から seconds 秒後までその点が通常視界に入っているか。</summary>
        public bool StaysInView(Vector2 point, float seconds) =>
            View.ContainsPoint(point) && View.ContainsPoint(point - LampMove(seconds));

        /// <summary>その点が、神の目で見える広さの範囲に入っているか。実際に神の目を使っているかどうかは関係ない。</summary>
        public bool IsInEyeView(Vector2 point)
        {
            SafeArea view = _camera.NormalArea;
            // 中心からの距離を縮めて、通常視界の広さで調べる。
            return view.ContainsPoint(view.CenterPosition + (point - view.CenterPosition) / _eyeScale);
        }

        /// <summary>指定した場所の絵が、灯を中心にした通常視界に全部入っているか。神の目で広がった分は数えない。</summary>
        public bool IsVisible(NakigaraParts parts)
        {
            foreach (var part in Each)
                if ((parts & part) != 0 && !IsInView(part, Vector2.zero, 0f)) return false;
            return true;
        }

        /// <summary>今から指定の秒数がたつまで、灯が進んでも、余白を残して画面に収まり続けるか。予兆を始める条件に使う。</summary>
        public bool StaysVisible(NakigaraParts parts, float seconds)
        {
            Vector2 move = LampMove(seconds);
            foreach (var part in Each)
                if ((parts & part) != 0 &&
                    !(IsInView(part, Vector2.zero, _viewMargin) && IsInView(part, move, _viewMargin))) return false;
            return true;
        }

        private static readonly NakigaraParts[] Each =
            { NakigaraParts.Head, NakigaraParts.LeftArm, NakigaraParts.RightArm };

        /// <summary>灯と画面が seconds 秒で動く分。</summary>
        internal Vector2 LampMove(float seconds) =>
            _lamp.IsScrolling ? _lamp.MoveDirection * (_lamp.MoveSpeed * seconds) : Vector2.zero;

        private bool IsInView(NakigaraParts part, Vector2 lampMove, float margin)
        {
            Vector2 center = Motion.PositionOf(part) - lampMove, half = Motion.HalfSizeOf(part) + Vector2.one * margin;
            Vector2 x = Motion.Right * half.x, y = Motion.Up * half.y;
            SafeArea view = _camera.NormalArea;
            return view.ContainsPoint(center + x + y) && view.ContainsPoint(center + x - y) &&
                view.ContainsPoint(center - x + y) && view.ContainsPoint(center - x - y);
        }

        /// <summary>シスターの真上の、高さ height に頭を置いても、通常視界に収まり続けるか。</summary>
        public bool HasRoomAbove(float height, float seconds) => RoomAbove(seconds) >= height - 0.15f;

        // シスターから見て、頭を通常視界に収められる一番上の高さ。
        private float RoomAbove(float seconds) =>
            Motion.ToLocal(ClampToView(Motion.ToWorld(Vector2.up * 30f), NakigaraParts.Head, seconds)).y;

        /// <summary>シスターの斜め横で、頭が待つ場所。シスターから見た位置で返す。side は右が1、左が-1。</summary>
        public Vector2 BesideSister(float side, float seconds)
        {
            float height = Mathf.Min(RoomAbove(seconds), 3f);
            // 高く取れるほど、内側へ寄る。
            return new Vector2(side * Mathf.Sqrt(Mathf.Max(9f, 17.6f - Mathf.Max(0f, height) * height)), height);
        }

        /// <summary>頭をそこに置いたとき、使う場所が通常視界に収まり続けるように、点を画面の内側へずらす。</summary>
        public Vector2 ClampToView(Vector2 point, NakigaraParts parts, float seconds)
        {
            // 向かう間も灯が進むので、位置取りの余裕を少し足しておく。
            Vector2 center = _camera.NormalArea.CenterPosition, move = LampMove(seconds);
            point = ClampToView(point, parts, center);
            return ClampToView(point, parts, center + move);
        }

        private Vector2 ClampToView(Vector2 point, NakigaraParts parts, Vector2 center)
        {
            SafeArea view = _camera.NormalArea;
            Rect reach = Motion.ReachOf(parts);
            float margin = _viewMargin + 0.2f;
            Vector2 offset = point - center;
            float x = Mathf.Clamp(Vector2.Dot(offset, Motion.Right),
                -view.Width * 0.5f + margin - reach.xMin, view.Width * 0.5f - margin - reach.xMax);
            float y = Mathf.Clamp(Vector2.Dot(offset, Motion.Up),
                -view.Height * 0.5f + margin - reach.yMin, view.Height * 0.5f - margin - reach.yMax);
            return center + Motion.Right * x + Motion.Up * y;
        }
    }
}
