using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>InputObserverの更新後に1回だけ入力を読み、移動と地上ジャンプを渡す。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InputObserver), typeof(PlayerInputHandler), typeof(PlayerMovement))]
    public sealed class PlayerMovementInput : MonoBehaviour
    {
        private InputObserver _observer;
        private PlayerInputHandler _input;
        private PlayerMovement _movement;

        private void Awake()
        {
            _observer = GetComponent<InputObserver>();
            _input = GetComponent<PlayerInputHandler>();
            _movement = GetComponent<PlayerMovement>();
        }

        private void LateUpdate()
        {
            bool blocked = _movement.IsMovementLocked || !_movement.isActiveAndEnabled ||
                !_observer.isActiveAndEnabled;
            // 方向指定中と同じく、停止中の押しっぱなしを通常操作に持ち越さない。
            // この工程では方向指定などの要求は使わない。
            PlayerCommands commands = _input.Read(_movement.IsGrounded, eyeActive: blocked, rotating: false);
            _movement.SetHorizontalInput(commands.Horizontal);
            if (commands.Jump) _movement.TryJump();
        }

        private void OnDisable()
        {
            _movement.SetHorizontalInput(0f);
        }
    }
}
