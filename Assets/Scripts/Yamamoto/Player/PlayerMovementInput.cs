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

        private void Awake()
        {
            _observer = GetComponent<InputObserver>();
            _input = GetComponent<PlayerInputHandler>();
            _movement = GetComponent<PlayerMovement>();
            _gravity = GetComponent<GravityController>();
        }

        private void LateUpdate()
        {
            bool blocked = _movement.IsMovementLocked || !_movement.isActiveAndEnabled ||
                !_observer.isActiveAndEnabled;
            // 方向指定中と同じく、停止中の押しっぱなしを通常操作に持ち越さない。
            PlayerCommands commands = _input.Read(_movement.IsGrounded,
                eyeActive: blocked || _gravity.IsDivineEyeActive, rotating: _gravity.IsRotating);
            _movement.SetHorizontalInput(commands.Horizontal);
            if (commands.Jump) _movement.TryJump();
            if (commands.QuarterTurns != 0) _gravity.TryRotateGravity(commands.QuarterTurns);
        }

        private void OnDisable()
        {
            _movement.SetHorizontalInput(0f);
        }
    }
}
