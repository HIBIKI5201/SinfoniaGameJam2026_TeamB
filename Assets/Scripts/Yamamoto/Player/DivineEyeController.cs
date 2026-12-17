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
        private bool _ended;

        private void Awake()
        {
            _movement = GetComponent<PlayerMovement>();
            _gravity = GetComponent<GravityController>();
            _input = GetComponent<PlayerInputHandler>();
            _settings = _settings != null ? Instantiate(_settings) : ScriptableObject.CreateInstance<DivineEyeSettings>();
            _settings.directionDelay = _directionDelay;
        }

        public void Bind(CanteraController lamp, CameraController camera)
        {
            _lamp = lamp;
            _camera = camera;
        }

        public bool TryToggleDivineEye() => TrySet(!IsDivineEyeActive);

        internal bool TrySet(bool active)
        {
            if (_ended || Time.timeScale == 0f || !isActiveAndEnabled) return false;
            if (IsDivineEyeActive == active) return true;
            if (active && !CanActivate) return false;
            IsDivineEyeActive = active;
            // 解除時には発動中の自由落下と外力をそのまま渡す。
            if (active) _movement.BeginEye();
            else _nextActivation = Time.timeAsDouble + _settings.reactivationDelay;
            _input.RequireRelease();
            OnDivineEyeStateChanged?.Invoke(active);
            return true;
        }

        public bool TrySelectMoveDirection(Vector2 screenMoveDirection)
        {
            if (_movement.IsMovementLocked || !IsDivineEyeActive || !DirectionReady || Time.timeScale == 0f) return false;
            Vector2 before = _lamp.MoveDirection;
            var axes = _camera != null ? _camera.ScreenAxes : _gravity.Axes;
            if (!_lamp.TrySetScreenDirection(screenMoveDirection, axes)) return false;
            // 比較するのはワールド上の進路。カメラだけが回っても消費しない。
            if (_lamp.MoveDirection != before)
            {
                DirectionChanges++;
                _directionDuration = Mathf.Max(0f, _settings.directionDelay);
                _nextDirection = Time.timeAsDouble + _directionDuration;
            }
            // 同一進路も成功。進路の変更通知とは別に発光させる。
            DirectionConfirmed?.Invoke(_lamp.MoveDirection);
            return TrySet(false);
        }

        // 超強化の発動時、または検証シーンの進路リセットで一度だけ呼ぶ。
        internal void RestoreDirection()
        {
            if (!_ended) _nextDirection = 0;
        }

        public void ResetState(bool ended = false)
        {
            if (ended && !_ended) _endTime = Time.timeAsDouble;
            _ended = ended;
            _nextActivation = 0;
            if (!ended)
            {
                _nextDirection = 0;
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
        private void OnDestroy() => Destroy(_settings);
    }
}
