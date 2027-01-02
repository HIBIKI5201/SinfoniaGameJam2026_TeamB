using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>入力はPlayerMovementInputから受け取り、カメラの姿勢確定後に同じ残高で精算する。</summary>
    [DefaultExecutionOrder(230)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMovement), typeof(PlayerShootingVFX))]
    public sealed class PlayerShooter : MonoBehaviour
    {
        [SerializeField] private RosarySettings _rosary;
        [SerializeField] private HolyBootsSettings _boots;
        [SerializeField] private RosaryCrosshair _cursor;
        [SerializeField] private Transform _chest;
        [SerializeField] private Transform _sole;
        [SerializeField] private SpriteRenderer _visual;
        [SerializeField, Min(0.01f)] private float _diameter = 0.18f;

        public RosarySettings Rosary => _rosary;
        public HolyBootsSettings Boots => _boots;
        public float Charge => _focus.Progress;
        public bool Charging => _focus.Charging;
        /// <summary>初弾成立後、聖靴の射撃を継続している間だけ有効。</summary>
        internal bool FiringBoots => _feet.Repeating && _input.BootsHeld && !_grounded;
        public bool Ended { get; private set; }
        public int Capacity => _pool.Count;
        public IReadOnlyList<SoulShot> ActiveShots => _active;
        public Vector2 Chest => _chest.position;
        public Vector2 Sole => _sole.position;
        public float RewardMultiplier { get; set; } = 1f;
        public RosaryCrosshair Crosshair => _reticle;

        // 進行側はこの同期処理内で契約を精算する。射撃とは別のUpdateで競合させない。
        public event Action<SoulManager> ResolveContracts;
        public event Action<SoulShot, bool> Fired;
        /// <summary>撃とうとしたのに魂が足りないとき。引数は必要な量。試練の補充だけが使う。</summary>
        internal event Action<int> SoulsShort;
        public event Action<EnemyData, float, bool, bool> Damaged;
        /// <summary>弾が敵に当たったとき。当たった場所は弾の Position。最後の引数は、その一撃で倒したか。</summary>
        internal event Action<SoulShot, EnemyData, bool> Struck;

        private readonly RosaryShooter _focus = new RosaryShooter();
        private readonly HolyBootsShooter _feet = new HolyBootsShooter();
        private readonly List<SoulShot> _pool = new List<SoulShot>(16);
        private readonly List<SoulShot> _active = new List<SoulShot>(16);
        private PlayerMovement _movement;
        private GravityController _gravity;
        private DivineEyeController _eye;
        private Camera _camera;
        private CameraController _follow;
        internal MiasmaDetector Area => _follow != null ? _follow.GetComponent<MiasmaDetector>() : null;
        private SoulManager _souls;
        private RosaryCrosshair _reticle;
        private PlayerShootingVFX _effects;
        private PlayerCommands _input;
        private bool _grounded;
        private bool _jumped;
        private int _commandFrame = -1;
        private float _chestX;
        private const int MaxPool = 192;
        private int _credit;
        private LastStandProfile _profile;
        private PlayerDamageVfx _damageVfx;
        private (int power, float interval, float lifetime) _normalBoots;
        private (int power, float charge, float lifetime, int cost) _normalRosary;

        public int NextBootsCost => _profile == null ? _boots.cost : _credit > 0 ? 0 : _profile.bootsCost;
        /// <summary>空中で聖靴を撃ち続けているか。撃つ操作をやめるとロザリオに戻る。</summary>
        public bool BootsSelected { get; private set; }
        /// <summary>今使っている武器で、次の1発に実際に払う魂。</summary>
        public int NextCost => BootsSelected ? NextBootsCost : _rosary.cost;
        public int LastPayment { get; private set; }

        // Awakeで複製した設定だけを更新。既に飛んでいる弾の威力と寿命は発射時に確定済み。
        internal void SetProfile(LastStandProfile profile)
        {
            CancelCharge();
            _credit = 0;
            if (_profile == null)
            {
                _normalBoots = (_boots.power, _boots.interval, _boots.lifetime);
                _normalRosary = (_rosary.power, _rosary.chargeSeconds, _rosary.lifetime, _rosary.cost);
            }
            _profile = profile;
            int multiplier = profile?.powerMultiplier ?? 1;
            _boots.power = _normalBoots.power * multiplier;
            _boots.interval = profile?.bootsInterval ?? _normalBoots.interval;
            _boots.lifetime = profile?.lifetime ?? _normalBoots.lifetime;
            _rosary.power = _normalRosary.power * multiplier;
            _rosary.chargeSeconds = profile?.rosaryCharge ?? _normalRosary.charge;
            _rosary.lifetime = profile?.lifetime ?? _normalRosary.lifetime;
            _rosary.cost = profile?.rosaryCost ?? _normalRosary.cost;
        }

        internal void RefreshTint()
        {
            foreach (var shot in _active) Tint(shot);
        }

        private void Tint(SoulShot shot)
        {
            if (_damageVfx != null)
                shot.Tint(_damageVfx);
        }

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            _gravity = GetComponent<GravityController>();
            _effects = GetComponent<PlayerShootingVFX>();
            _damageVfx = GetComponent<PlayerDamageVfx>();
            _eye = GetComponent<DivineEyeController>();
            if (_eye != null) _eye.OnDivineEyeStateChanged += OnEyeChanged;
            _chestX = _chest.parent.localPosition.x;
            // Inspector資産は読み取り専用。試遊中の調整は各プレイヤー専用の複製へ。
            _rosary = Instantiate(_rosary);
            _boots = Instantiate(_boots);
        }

        private void Start()
        {
            if (_souls == null && SoulManager.Instance != null)
                Bind(SoulManager.Instance, Camera.main, FindFirstObjectByType<CanteraController>());
        }

        public void Bind(SoulManager souls, Camera camera, CanteraController lamp)
        {
            _souls = souls;
            _camera = camera;
            _follow = camera != null ? camera.GetComponent<CameraController>() : null;
            if (_eye != null) _eye.Bind(lamp, _follow);
            if (_reticle == null && _cursor != null) _reticle = Instantiate(_cursor);
            if (_pool.Count == 0)
                for (int i = 0; i < 16; i++) CreateShot(i % 2 == 0);
            ResetShooting();
        }

        private SoulShot CreateShot(bool rosary)
        {
            GameObject prefab = rosary ? _rosary.projectile : _boots.projectile;
            if (prefab == null) return null;
            var shot = new SoulShot(Instantiate(prefab), rosary, this);
            _pool.Add(shot);
            return shot;
        }

        private SoulShot Prepare(bool rosary)
        {
            foreach (var shot in _pool)
                if (!shot.Active && shot.Rosary == rosary) return shot;
            return _pool.Count < MaxPool ? CreateShot(rosary) : null;
        }

        internal void Submit(PlayerCommands input, bool grounded, bool jumped)
        {
            if (_souls == null || Ended) return;
            _input = input;
            _jumped = jumped;
            _grounded = grounded;
            _commandFrame = Time.frameCount;
        }

        private void OnEyeChanged(bool active)
        {
            if (!active) return;
            _commandFrame = -1;
            if (_reticle != null) _reticle.Hide();
            _effects.StopCasting();
        }

        private void LateUpdate()
        {
            if (_souls == null || Ended) return;
            if (Time.timeScale == 0f)
            {
                // ゲージは停止位置に保ち、ポーズメニューはOSのカーソルで操作する。
                // 場外復帰の0.5秒は照準の絵だけを隠し、OSのカーソルは出さない。
                if (_reticle != null && !_eye.ShowsRecovery) _reticle.RestorePointer();
                return;
            }
            ResolveContracts?.Invoke(_souls);
            if (Ended) return;
            // 神の目中は聖靴の連射状態を保存し、復帰時の実際の押下で継続を決める。
            if (_gravity.IsDivineEyeActive || _commandFrame != Time.frameCount)
            {
                if (_movement.IsGrounded)
                {
                    _feet.Cancel();
                    BootsSelected = false;
                }
                return;
            }
            if (_movement.IsMovementLocked)
            {
                CancelCharge();
                _effects.Tick(0f, false, _boots.circleWidth);
                return;
            }

            Vector3 offset = _chest.parent.localPosition;
            offset.x = _visual.flipX ? -_chestX : _chestX;
            _chest.parent.localPosition = offset;
            var axes = _gravity.Axes;
            double now = Time.timeAsDouble;
            Vector2 pointer = _follow != null ? _follow.ClampAim(_input.Pointer) : _input.Pointer;
            Vector2 aim = _focus.Aim(_camera, pointer, Chest,
                _visual.flipX ? -axes.RightDirection : axes.RightDirection);

            if (_feet.Sustained && !_input.BootsHeld) _movement.EndHover();
            bool firing = _feet.Ready(_input, _grounded, _jumped, now, _boots);
            BootsSelected = firing || (BootsSelected && _input.BootsHeld && !_grounded);
            if (firing) FireBoots(now, axes);
            if (Ended) return;
            if (_souls.CurrentSoul < _rosary.cost && (_input.RosaryPressed || _input.RosaryHeld))
                SoulsShort?.Invoke(_rosary.cost);
            if (_focus.Ready(_input, now, _souls.CurrentSoul >= _rosary.cost, _rosary.chargeSeconds))
            {
                bool success = _souls.CurrentSoul >= _rosary.cost && Launch(true, Chest, aim);
                if (Ended) return;
                _focus.Complete(now, success, _rosary.chargeSeconds);
            }
            _effects.Tick(Charging ? Charge : 0f, FiringBoots, _boots.circleWidth);
            if (_reticle != null)
                _reticle.Show(pointer, _rosary.cursorPixels, Charge, _souls.CurrentSoul < _rosary.cost);
        }

        private void FireBoots(double now, PlayerAxes axes)
        {
            if (_souls.CurrentSoul < NextBootsCost) SoulsShort?.Invoke(NextBootsCost);
            if (_souls.CurrentSoul < NextBootsCost)
            {
                _feet.Insufficient(now);
                return;
            }
            float angle = UnityEngine.Random.Range(-_boots.spreadDegrees, _boots.spreadDegrees);
            Vector2 direction = Quaternion.Euler(0, 0, angle) * axes.GravityDirection;
            if (Launch(false, Sole, direction)) _feet.Fired(now, _boots.interval);
        }

        private bool Launch(bool rosary, Vector2 origin, Vector2 direction)
        {
            var shot = Prepare(rosary);
            int cost = rosary ? _rosary.cost : NextBootsCost;
            var profile = _profile;
            if (shot == null || !shot.Launch(_souls, cost, origin, direction,
                rosary ? _rosary.speed : _boots.speed, rosary ? _rosary.lifetime : _boots.lifetime,
                rosary ? _rosary.power : _boots.power, _diameter, rosary ? _rosary.scale : 1f,
                !rosary && profile != null && cost == 0))
                return false;

            // 初弾の支払い成功後だけ残りの発射権を付与する。無料設定では権利を作らない。
            if (!rosary && profile != null && profile == _profile && profile.bootsCost > 0)
                _credit = cost > 0 ? profile.shotsPerPayment - 1 : _credit - 1;
            LastPayment = cost;
            Tint(shot);
            _active.Add(shot);
            bool recoil = false;
            if (!rosary)
            {
                float strength = _feet.Strength(Time.timeAsDouble, _boots.rampSeconds);
                recoil = _movement.ApplyRecoil(_gravity.UpDirection,
                    _feet.Repeating ? _boots.repeatImpulse : _boots.firstImpulse,
                    Mathf.Lerp(_boots.firstMinimumUp, _boots.minimumUp, strength),
                    Mathf.Lerp(_boots.firstMaximumUp, _boots.maximumUp, strength));
            }
            _effects.Flash(rosary);
            Fired?.Invoke(shot, recoil);
            return true;
        }

        private void FixedUpdate()
        {
            // 発射順に処理する。画面外、重力回転中、神の目でも既発射弾は世界座標で直進。
            for (int i = 0; i < _active.Count;)
            {
                var shot = _active[i];
                shot.Step(Time.fixedDeltaTime);
                if (Ended) return;
                if (!shot.Active) _active.RemoveAt(i);
                else i++;
            }
        }

        /// <summary>敵の射撃とプレイヤー弾の命中で共用。神の目の間も通常視野で判定する。</summary>
        public bool IsEnemyOnScreen(EnemyData enemy, Collider2D hit = null)
        {
            if (!enemy) return false;
            if (_follow == null) return true;
            // 親子の当たり判定は同じ本体の絵で判定。絵がない敵は当たり判定を使う。
            Bounds bounds;
            if (enemy.TryGetComponent<SpriteRenderer>(out var sprite) && sprite.sprite != null)
                bounds = sprite.bounds;
            else
            {
                if (!hit) hit = enemy.GetComponentInChildren<Collider2D>();
                if (!hit) return _follow.NormalArea.ContainsPoint(enemy.transform.position);
                bounds = hit.bounds;
            }
            return _follow.NormalArea.Overlaps(bounds.center, Vector2.right * bounds.extents.x,
                Vector2.up * bounds.extents.y);
        }

        internal void OnImpact(SoulShot shot, EnemyData enemy, float damage, bool killed, bool first = false)
        {
            _effects.Impact(shot.Position, enemy != null);
            if (enemy == null) return;
            Struck?.Invoke(shot, enemy, killed);
            Damaged?.Invoke(enemy, damage, killed, first);
        }

        /// <summary>蔦につかまったとき、聖靴の連射だけを止める。</summary>
        internal void StopBoots()
        {
            _feet.Cancel();
            BootsSelected = false;
        }

        /// <summary>場外復帰で聖靴の連射とロザリオの構えを止める。飛んでいる弾は残す。</summary>
        internal void StopForRecovery()
        {
            _focus.Cancel();
            StopBoots();
            _commandFrame = -1;
            _effects.StopCasting();
        }

        /// <summary>場外復帰の間、体に付けたロザリオと照準を隠す。照準は、操作が戻ったときにいつもの条件で出る。</summary>
        internal void ShowRosary(bool visible)
        {
            _effects.ShowRosary(visible);
            if (!visible && _reticle != null) _reticle.Conceal();
        }

        public void CancelCharge()
        {
            _focus.Cancel();
            StopBoots();
            _commandFrame = -1;
            if (_reticle != null) _reticle.Hide();
        }

        public void ResetShooting()
        {
            CancelCharge();
            _credit = LastPayment = 0;
            _focus.Cancel(true);
            _feet.Reset();
            foreach (var shot in _active) shot.Stop();
            _active.Clear();
            _effects.Clear();
            Ended = false;
        }

        public void EndPlay()
        {
            ResetShooting();
            Ended = true;
            if (_souls != null) _souls.EndPlay();
            if (_eye != null) _eye.ResetState(true);
        }

        private void OnDisable()
        {
            _credit = 0;
            if (_effects == null) return;
            CancelCharge();
            foreach (var shot in _active) shot.Stop();
            _active.Clear();
            _effects.Clear();
        }

        private void OnDestroy()
        {
            if (_eye != null) _eye.OnDivineEyeStateChanged -= OnEyeChanged;
            foreach (var shot in _pool) shot.Dispose();
            if (_reticle != null) Destroy(_reticle.gameObject);
            Destroy(_rosary);
            Destroy(_boots);
        }
    }
}
