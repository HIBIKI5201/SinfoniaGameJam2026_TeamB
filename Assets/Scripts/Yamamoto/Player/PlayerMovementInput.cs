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

        private void Awake()
        {
            _shooter = GetComponent<PlayerShooter>();
            _observer = GetComponent<InputObserver>();
            _input = GetComponent<PlayerInputHandler>();
            _movement = GetComponent<PlayerMovement>();
            _gravity = GetComponent<GravityController>();
        }

        private void LateUpdate()
        {
            if (Time.timeScale == 0f)
            {
                _input.TrackPause();
                return;
            }
            if (!_movement.isActiveAndEnabled || !_observer.isActiveAndEnabled ||
                (_shooter != null && _shooter.Ended))
            {
                _movement.SetHorizontalInput(0f);
                _input.RequireRelease();
                return;
            }

            bool grounded = _movement.IsGrounded;
            PlayerCommands commands = _input.Read(grounded, _gravity.IsDivineEyeActive, _gravity.IsRotating);
            _movement.SetHorizontalInput(commands.Horizontal);
            bool jumped = commands.Jump && _movement.TryJump();
            if (commands.QuarterTurns != 0 && !_movement.IsMovementLocked)
                _gravity.TryRotateGravity(commands.QuarterTurns);
            if (_shooter != null && _shooter.isActiveAndEnabled)
                _shooter.Submit(commands, grounded, jumped);
        }

        private void OnDisable()
        {
            _movement.SetHorizontalInput(0f);
        }
    }
}
