using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>移動確認用シーンだけの計器表示、画角補正、復帰処理。</summary>
    [DefaultExecutionOrder(100)]
    public sealed class YamamotoPlayerMovementTest : MonoBehaviour
    {
        [SerializeField] private PlayerMovement _player;
        [SerializeField] private Camera _camera;
        [SerializeField] private Text _input;
        [SerializeField] private Text _state;
        [SerializeField] private Text _velocity;
        [SerializeField] private Text _gravity;
        [SerializeField] private Text _jump;

        private Rigidbody2D _body;
        private PlayerAnimationController _animation;
        private Vector2 _spawn;

        private void Awake()
        {
            _body = _player.GetComponent<Rigidbody2D>();
            _animation = _player.GetComponentInChildren<PlayerAnimationController>();
            _spawn = _body.position;
        }

        private void Update()
        {
            if (_body.position.y < -6f || Keyboard.current?.rKey.wasPressedThisFrame == true)
            {
                _body.linearVelocity = Vector2.zero;
                _body.position = _spawn;
                _player.GetComponent<GravityController>().ResetGravity();
                if (_animation != null) _animation.ResetSpawnPose();
            }
        }

        private void LateUpdate()
        {
            // 縦長のGameビューでも左右の壁を収める。
            _camera.orthographicSize = Mathf.Max(6f, 10.5f / _camera.aspect);
            bool grounded = _player.IsGrounded;
            _input.text = _player.HorizontalInput.ToString("+0;-0;0");
            _state.text = grounded ? "Grounded" : "Airborne";
            _velocity.text = _body.linearVelocity.ToString("F2");
            _gravity.text = _player.Axes.GravityDirection.ToString("F1");
            // Wは表示だけに使用する。実際の押下判定はPlayerInputHandlerに任せる。
            bool held = Keyboard.current?.wKey.isPressed == true;
            if (!grounded || _player.IsMovementLocked) _jump.text = "Locked";
            else _jump.text = held ? "Release W" : "Ready";
        }
    }
}
