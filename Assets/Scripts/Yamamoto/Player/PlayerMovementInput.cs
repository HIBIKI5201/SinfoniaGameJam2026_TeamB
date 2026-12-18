using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>InputObserverの更新後に1回だけ入力を読み、移動・ジャンプ・重力変更を渡す。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InputObserver), typeof(PlayerInputHandler), typeof(PlayerMovement))]
    public sealed class PlayerMovementInput : MonoBehaviour
    {
        private InputObserver _observer;
        private PlayerInputHandler _input;
        private PlayerMovement _movement;
        private GravityController _gravity;

        private PlayerShooter _shooter;
        private DivineEyeController _eye;

        private void Awake()
        {
            _shooter = GetComponent<PlayerShooter>();
            _eye = GetComponent<DivineEyeController>();
            _observer = GetComponent<InputObserver>();
            _input = GetComponent<PlayerInputHandler>();
            _movement = GetComponent<PlayerMovement>();
            _gravity = GetComponent<GravityController>();
        }

        private void LateUpdate()
        {
            if (_eye != null ? !_eye.CanOperate : Time.timeScale == 0f)
            {
                _input.TrackPause();
                return;
            }
            if (!_movement.isActiveAndEnabled || !_observer.isActiveAndEnabled ||
                (_shooter != null && _shooter.Ended))
            {
                _movement.SetHorizontalInput(0f);
                _movement.ClearJumpInput();
                _input.TrackPause();
                _input.RequireRelease();
                return;
            }

            bool grounded = _movement.IsGrounded;
            bool active = _gravity.IsDivineEyeActive;
            var commands = _input.Read(grounded, active, _gravity.IsRotating, _eye != null && _eye.CanActivate);
            if (active || commands.ToggleEye)
            {
                _movement.SetHorizontalInput(0f);
                if (!active) _eye.TrySet(true);
                _eye.ReserveTurn(commands.QuarterTurns);
                if (_eye.IsDivineEyeActive && commands.ScreenDirection != Vector2.zero)
                    _eye.TrySelectMoveDirection(commands.ScreenDirection);
                if (active && commands.ToggleEye) _eye.TrySet(false);
                return;
            }
            if (_movement.IsMovementLocked)
            {
                if (commands.BootsPressed) _movement.TryJump();
                _input.RequireRelease();
                return;
            }
            if (commands.QuarterTurns != 0 && _eye != null)
                _eye.TryStartTurn(commands.QuarterTurns);

            _movement.SetHorizontalInput(commands.Horizontal);
            bool buffered = _movement.TakeBufferedJump();
            bool jumped = buffered || (commands.BootsPressed && _movement.RequestJump());
            // 先行入力を聖靴で打ち消さない。着地時も長押し中なら通常の発射待ちへ。
            if (_movement.WaitingForFloor || buffered)
                commands = commands.WithBootsPress(buffered && commands.BootsHeld);
            if (_shooter != null && _shooter.isActiveAndEnabled)
                _shooter.Submit(commands, grounded, jumped);
        }

        private void OnDisable()
        {
            _movement.SetHorizontalInput(0f);
        }
    }
}
