using System;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>進路選択中の状態を一か所で管理する。表示倍率とは独立。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMovement), typeof(PlayerInputHandler))]
    public sealed class DivineEyeController : MonoBehaviour
    {
        [SerializeField] private DivineEyeSettings _settings;
        [SerializeField, Min(0f), Tooltip("進路確定後の待ち時間（秒）。神の目の再発動時間は別設定")]
        private float _directionDelay = 5f;
        public DivineEyeSettings Settings => _settings;
        internal float DirectionDelay => _directionDelay;
        public bool IsDivineEyeActive { get; private set; }
        public float Remaining => Mathf.Max(0f, (float)(_nextActivation - Time.timeAsDouble));
        public bool CanActivate => isActiveAndEnabled && !_ended && Time.timeScale > 0f &&
            !IsDivineEyeActive && Remaining <= 0.00001f && !_gravity.IsRotating && !_movement.IsMovementLocked;
        /// <summary>次に進路を選べるまでのゲーム内秒数。終了時の値を保持する。</summary>
        public float DirectionRemaining
        {
            get
            {
                double time = _ended ? _endTime : Time.timeAsDouble;
                float left = (float)(_nextDirection - time);
                return left > 0.00001f ? left : 0f;
            }
        }

        /// <summary>回復済みで1。ポーズ中も表示はその時点のまま。</summary>
        public float DirectionProgress => _directionDuration <= 0 ? 1 :
            Mathf.Clamp01(1 - DirectionRemaining / _directionDuration);
        public bool DirectionReady => !_ended && _lamp != null && _lamp.IsInitialized && DirectionRemaining <= 0f;
        public int DirectionChanges { get; private set; }

        public event Action<bool> OnDivineEyeStateChanged;
        public event Action<Vector2> DirectionConfirmed;

        private PlayerMovement _movement;
        private GravityController _gravity;
        private PlayerInputHandler _input;
        private CanteraController _lamp;
        private CameraController _camera;
        private double _nextActivation, _nextDirection, _endTime;
        private float _directionDuration;
        private bool _ended, _turning, _insideAtStart, _adjustAfterPhysics;
        private double _nextGravity;
        private float _priorSpeed;
        private Vector2 _pendingRoute;
        private SafeArea _before;
        private BoxCollider2D _box;
        public bool Paused { get; set; }
        public Vector2 RoutePreview { get; private set; }
        public int PlannedTurns { get; private set; }
        public bool GravityReady => !_ended && !_turning && GravityRemaining <= 0f;
        public float GravityRemaining => Mathf.Max(0, (float)(_nextGravity - (_ended ? _endTime : Time.timeAsDouble)));
        /// <summary>場外復帰の転移中。ゲーム時間が止まっていても、画面の拡大だけは元へ戻す。</summary>
        internal bool InRecovery { get; set; }
        internal bool ShowsRecovery => InRecovery && !Paused;
        internal bool ViewMoves => CanOperate || ShowsRecovery;
        public bool CanOperate => !Paused && (Time.timeScale > 0 || IsDivineEyeActive);

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            _gravity = GetComponent<GravityController>();
            _input = GetComponent<PlayerInputHandler>();
            _settings = _settings != null ? Instantiate(_settings) : ScriptableObject.CreateInstance<DivineEyeSettings>();
            _settings.directionDelay = _directionDelay;
            _box = GetComponent<BoxCollider2D>();
            _gravity.TurnStarted += BeginTurn;
            _gravity.TurnFinished += FinishTurn;
        }

        public void Bind(CanteraController lamp, CameraController camera)
        {
            _lamp = lamp;
            _camera = camera;
        }

        public bool TryToggleDivineEye() => TrySet(!IsDivineEyeActive);

        internal bool TrySet(bool active)
        {
            if (_ended || !CanOperate || !isActiveAndEnabled) return false;
            if (IsDivineEyeActive == active) return true;
            if (active && !CanActivate) return false;
            IsDivineEyeActive = active;
            if (active)
            {
                _movement.BeginEye();
                _priorSpeed = Time.timeScale;
                Time.timeScale = _priorSpeed * _settings.Speed;
            }
            else
            {
                Time.timeScale = _priorSpeed;
                _nextActivation = Time.timeAsDouble + _settings.reactivationDelay;
                _pendingRoute = RoutePreview;
                int turns = PlannedTurns;
                RoutePreview = default;
                PlannedTurns = 0;
                // 拒否時も、進路だけは回転前の座標系で処理する。
                if (!TryStartTurn(turns))
                    CommitRoute();
            }
            OnDivineEyeStateChanged?.Invoke(active);
            return true;
        }

        // 通常入力と予約の確定で同じ判定を通す。待ち時間と位置補正は回転成功時だけ適用する。
        internal bool TryStartTurn(int turns)
        {
            return turns != 0 && isActiveAndEnabled && CanOperate && GravityReady &&
                _gravity.TryRotateGravity(turns);
        }

        internal void ReserveTurn(int step)
        {
            if (IsDivineEyeActive && GravityReady && !Paused && !_movement.IsMovementLocked)
                PlannedTurns = (PlannedTurns + step) % 4;
        }

        public bool TrySelectMoveDirection(Vector2 screenMoveDirection)
        {
            if (_movement.IsMovementLocked || !IsDivineEyeActive || !DirectionReady || Paused) return false;
            if (screenMoveDirection != Vector2.left && screenMoveDirection != Vector2.right &&
                screenMoveDirection != Vector2.up && screenMoveDirection != Vector2.down) return false;
            RoutePreview = screenMoveDirection;
            return true;
        }

        private PlayerAxes Screen => _camera != null ? _camera.ScreenAxes : _gravity.Axes;

        private void BeginTurn(int step)
        {
            if (step == 0 || _ended) return;
            _turning = true;
            _insideAtStart = false;
            if (_lamp == null || !_lamp.IsInitialized) return;
            if (_camera != null)
            {
                _before = _camera.NormalArea;
                _insideAtStart = _before.Overlaps(_box);
            }
        }

        private void FinishTurn(bool success)
        {
            if (!_turning) return;
            _turning = false;
            if (success)
            {
                _nextGravity = Time.timeAsDouble + _settings.gravityDelay;
                _adjustAfterPhysics = _insideAtStart;
            }
            CommitRoute();
        }

        // 回転を確定したFixedUpdateの後にも物理移動がある。カメラ追従直前に一度だけ補正する。
        private void LateUpdate()
        {
            if (!_adjustAfterPhysics) return;
            _adjustAfterPhysics = false;
            if (_lamp != null && _camera != null) _lamp.CorrectTurn(_box, _before, Screen);
        }

        // 重力だけの変更ではワールド進路を保ち、明示された進路だけを確定後の画面軸で変換する。
        private void CommitRoute()
        {
            Vector2 route = _pendingRoute;
            _pendingRoute = default;
            if (route == Vector2.zero || !DirectionReady) return;
            Vector2 before = _lamp.MoveDirection;
            if (!_lamp.TrySetScreenDirection(route, Screen) || _lamp.MoveDirection == before) return;
            DirectionChanges++;
            _lamp.PauseScroll();
            _directionDuration = Mathf.Max(0f, _settings.directionDelay);
            _nextDirection = Time.timeAsDouble + _directionDuration;
            DirectionConfirmed?.Invoke(_lamp.MoveDirection);
        }

        /// <summary>場外復帰で神の目を終える。予約は実行せずに捨て、重力と進路の待ち時間は変えない。</summary>
        internal void CancelForRecovery()
        {
            _pendingRoute = RoutePreview = default;
            PlannedTurns = 0;
            if (!IsDivineEyeActive) return;
            IsDivineEyeActive = false;
            Time.timeScale = _priorSpeed;
            _nextActivation = Time.timeAsDouble + _settings.reactivationDelay;
            OnDivineEyeStateChanged?.Invoke(false);
        }

        internal void RestoreDirection()
        {
            if (!_ended) _nextDirection = _nextGravity = 0;
        }

        public void ResetState(bool ended = false)
        {
            if (ended && !_ended) _endTime = Time.timeAsDouble;
            _ended = ended;
            _nextActivation = 0;
            _turning = _adjustAfterPhysics = false;
            _pendingRoute = RoutePreview = default;
            PlannedTurns = 0;
            if (IsDivineEyeActive && !Paused) Time.timeScale = _priorSpeed;
            if (!ended)
            {
                _nextDirection = _nextGravity = 0;
                _directionDuration = 0;
                DirectionChanges = 0;
            }
            bool wasActive = IsDivineEyeActive;
            IsDivineEyeActive = false;
            if (wasActive) OnDivineEyeStateChanged?.Invoke(false);
            if (_input != null) _input.RequireRelease();
            if (_camera != null)
            {
                _camera.ResetView();
                if (_camera.TryGetComponent<MiasmaDetector>(out var detector))
                {
                    if (ended) detector.EndPlay();
                    else detector.BeginPlay(GetComponent<BoxCollider2D>(), _lamp);
                }
            }
            if (_movement != null) _movement.ResetKnockback();
        }

        private void OnDisable() => ResetState(_ended);
        private void OnDestroy()
        {
            if (_gravity != null)
            {
                _gravity.TurnStarted -= BeginTurn;
                _gravity.TurnFinished -= FinishTurn;
            }
            Destroy(_settings);
        }
    }
}
