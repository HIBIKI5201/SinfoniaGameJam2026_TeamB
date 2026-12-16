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
        public event Action<EnemyData, float, bool, bool> Damaged;

        private readonly RosaryShooter _focus = new RosaryShooter();
        private readonly HolyBootsShooter _feet = new HolyBootsShooter();
        private readonly List<SoulShot> _pool = new List<SoulShot>(16);
        private readonly List<SoulShot> _active = new List<SoulShot>(16);
        private PlayerMovement _movement;
        private GravityController _gravity;
        private CameraController _follow;
        private CanteraController _lamp;
        private Camera _camera;
        private SoulManager _souls;
        private RosaryCrosshair _reticle;
        private PlayerShootingVFX _effects;
        private PlayerCommands _input;
        private bool _grounded;
        private bool _jumped;
        private int _commandFrame = -1;
        private float _chestX;

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            _gravity = GetComponent<GravityController>();
            _effects = GetComponent<PlayerShootingVFX>();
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
            _lamp = lamp;
            _follow = camera != null ? camera.GetComponent<CameraController>() : null;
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
            return CreateShot(rosary);
        }

        internal void Submit(PlayerCommands input, bool grounded, bool jumped)
        {
            if (_souls == null || Ended) return;
            if (input.ToggleEye)
            {
                SetEye(!_gravity.IsDivineEyeActive);
                return;
            }
            if (_gravity.IsDivineEyeActive)
            {
                if (input.ScreenDirection != Vector2.zero && _lamp != null &&
                    _lamp.TrySetScreenDirection(input.ScreenDirection, _follow != null ? _follow.ScreenAxes : _gravity.Axes))
                    SetEye(false);
                return;
            }
            _input = input;
            _jumped = jumped;
            _grounded = grounded;
            _commandFrame = Time.frameCount;
        }

        private void SetEye(bool active)
        {
            if (!_gravity.TrySetDivineEyeActive(active)) return;
            if (_follow != null) _follow.SetDivineEyeZoom(active);
            GetComponent<PlayerInputHandler>().RequireRelease();
            CancelCharge();
        }

        private void LateUpdate()
        {
            if (_souls == null || Ended) return;
            if (Time.timeScale == 0f)
            {
                // ゲージは停止位置に保ち、ポーズメニューはOSのカーソルで操作する。
                if (_reticle != null) _reticle.RestorePointer();
                return;
            }
            ResolveContracts?.Invoke(_souls);
            if (Ended) return;
            if (_gravity.IsDivineEyeActive || _commandFrame != Time.frameCount)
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
            Vector2 aim = _focus.Aim(_camera, _input.Pointer, Chest,
                _visual.flipX ? -axes.RightDirection : axes.RightDirection);

            if (_feet.Ready(_input, _grounded, _jumped, now, _boots)) FireBoots(now, axes);
            if (Ended) return;
            if (_focus.Ready(_input, now, _souls.CurrentSoul >= _rosary.cost, _rosary.chargeSeconds))
            {
                bool success = _souls.CurrentSoul >= _rosary.cost && Launch(true, Chest, aim);
                if (Ended) return;
                _focus.Complete(now, success && _input.RosaryHeld && _souls.CurrentSoul >= _rosary.cost,
                    _rosary.chargeSeconds);
            }
            _effects.Tick(Charge, _feet.Repeating && _input.BootsHeld && !_grounded, _boots.circleWidth);
            if (_reticle != null)
                _reticle.Show(_input.Pointer, _rosary.cursorPixels, Charge, _souls.CurrentSoul < _rosary.cost);
        }

        private void FireBoots(double now, PlayerAxes axes)
        {
            if (_souls.CurrentSoul < _boots.cost)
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
            if (shot == null || !shot.Launch(_souls, rosary ? _rosary.cost : _boots.cost, origin, direction,
                rosary ? _rosary.speed : _boots.speed, rosary ? _rosary.lifetime : _boots.lifetime,
                rosary ? _rosary.power : _boots.power, _diameter, rosary ? _rosary.scale : 1f))
                return false;

            _active.Add(shot);
            bool recoil = !rosary && _movement.ApplyRecoil(_gravity.UpDirection,
                _feet.Repeating ? _boots.repeatImpulse : _boots.firstImpulse, _boots.minimumUp, _boots.maximumUp);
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

        internal void OnImpact(SoulShot shot, EnemyData enemy, float damage, bool killed, bool first = false)
        {
            _effects.Impact(shot.Position, enemy != null);
            if (enemy != null) Damaged?.Invoke(enemy, damage, killed, first);
        }

        public void CancelCharge()
        {
            _focus.Cancel();
            _feet.Cancel();
            _commandFrame = -1;
            if (_reticle != null) _reticle.Hide();
        }

        public void ResetShooting()
        {
            CancelCharge();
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
            if (_gravity.IsDivineEyeActive) SetEye(false);
        }

        private void OnDisable()
        {
            if (_effects == null) return;
            CancelCharge();
            foreach (var shot in _active) shot.Stop();
            _active.Clear();
            _effects.Clear();
        }

        private void OnDestroy()
        {
            foreach (var shot in _pool) shot.Dispose();
            if (_reticle != null) Destroy(_reticle.gameObject);
            Destroy(_rosary);
            Destroy(_boots);
        }
    }
}
