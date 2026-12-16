using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>重力の手動確認専用。生成結果の代わりに開始地点を渡し、操作と状態を表示する。</summary>
    [DefaultExecutionOrder(300)]
    public sealed class YamamotoGravityTest : MonoBehaviour
    {
        /// <summary>指定の検証エリアに再配置し、表示と操作の初期値を復元する。</summary>
        /// <param name="zone">0から順に周回部屋、段差、狭い通路、薄い壁。</param>
        public void ResetCourse(int zone)
        {
            if (zone < 0 || zone >= _spawns.Length) return;
            _zone = zone;
            _body.position = _spawns[zone];
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0f;
            _gravity.ResetGravity();
            _player.SetHorizontalInput(0f);
            _animation.ResetSpawnPose();
            _visual.flipX = false;
            _lamp.SetMoveSpeed(_startSpeed);
            _lamp.InitializeAbove(_body.position, _player.Axes);
            _lamp.SetScrollingEnabled(zone == 0);
            _rotate = true;
            _wide = false;
            _camera.SetRotationEnabled(true);
            _camera.SetDivineEyeZoom(false);
            _camera.SetNormalOrthographicSize(_startSize);
        }

        [SerializeField] private PlayerMovement _player;
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [SerializeField] private Vector2[] _spawns;
        [SerializeField] private Text _axes;
        [SerializeField] private Text _motion;
        [SerializeField] private Text _turn;
        [SerializeField] private Text _info;
        [SerializeField] private GameObject _panel;
        [SerializeField] private RectTransform _areaFrame;

        private GravityController _gravity;
        private Rigidbody2D _body;
        private PlayerAnimationController _animation;
        private SpriteRenderer _visual;
        private Animator _animator;
        private SafeAreaProvider _area;
        private int _zone;
        private bool _rotate;
        private bool _wide;
        private float _startSpeed;
        private float _startSize;

        private void Start()
        {
            _gravity = _player.GetComponent<GravityController>();
            _body = _player.GetComponent<Rigidbody2D>();
            _animation = _player.GetComponentInChildren<PlayerAnimationController>();
            _visual = _player.GetComponentInChildren<SpriteRenderer>();
            _animator = _visual.GetComponent<Animator>();
            _area = _camera.GetComponent<SafeAreaProvider>();
            _startSpeed = _lamp.MoveSpeed;
            _startSize = _camera.NormalOrthographicSize;
            _camera.Bind(_lamp, _gravity);
            ResetCourse(0);
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.rKey.wasPressedThisFrame || keys.digit1Key.wasPressedThisFrame) ResetCourse(0);
            if (keys.digit2Key.wasPressedThisFrame) ResetCourse(1);
            if (keys.digit3Key.wasPressedThisFrame) ResetCourse(2);
            if (keys.digit4Key.wasPressedThisFrame) ResetCourse(3);

            if (keys.spaceKey.wasPressedThisFrame) _lamp.SetScrollingEnabled(!_lamp.IsScrolling);
            if (keys.cKey.wasPressedThisFrame) _camera.SetRotationEnabled(_rotate = !_rotate);
            if (keys.zKey.wasPressedThisFrame) _camera.SetDivineEyeZoom(_wide = !_wide);
            if (keys.hKey.wasPressedThisFrame) _panel.SetActive(!_panel.activeSelf);
            if (keys.bKey.wasPressedThisFrame) _areaFrame.gameObject.SetActive(!_areaFrame.gameObject.activeSelf);

            if (keys.commaKey.wasPressedThisFrame) _camera.SetNormalOrthographicSize(
                Mathf.Max(1f, _camera.NormalOrthographicSize - 0.5f));
            if (keys.periodKey.wasPressedThisFrame) _camera.SetNormalOrthographicSize(
                _camera.NormalOrthographicSize + 0.5f);
            if (keys.kKey.wasPressedThisFrame) _lamp.SetMoveSpeed(Mathf.Max(0f, _lamp.MoveSpeed - 0.5f));
            if (keys.lKey.wasPressedThisFrame) _lamp.SetMoveSpeed(_lamp.MoveSpeed + 0.5f);

            Vector2 direction = Vector2.zero;
            if (keys.upArrowKey.wasPressedThisFrame) direction += Vector2.up;
            if (keys.downArrowKey.wasPressedThisFrame) direction += Vector2.down;
            if (keys.leftArrowKey.wasPressedThisFrame) direction += Vector2.left;
            if (keys.rightArrowKey.wasPressedThisFrame) direction += Vector2.right;
            if (direction != Vector2.zero) _lamp.TrySetScreenDirection(direction, _camera.ScreenAxes);
        }

        private void LateUpdate()
        {
            float ratio = _camera.NormalOrthographicSize / _camera.CurrentOrthographicSize;
            _areaFrame.anchorMin = Vector2.one * (0.5f - ratio * 0.5f);
            _areaFrame.anchorMax = Vector2.one * (0.5f + ratio * 0.5f);
            if (!_panel.activeSelf) return;

            _axes.text = $"G  {_gravity.GravityDirection:F2}    U  {_gravity.UpDirection:F2}    R  {_gravity.RightDirection:F2}";
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            string clip = state.IsName("Idle") ? "Idle" : state.IsName("Walk") ? "Walk" :
                state.IsName("Jump") ? "Jump" : "Fall";
            _motion.text = $"V  {_body.linearVelocity:F2}    {(_player.IsGrounded ? "Ground" : "Air")}   /   {clip}";
            _turn.text = $"{(_gravity.IsRotating ? "TURN" : "G")}  {_player.Axes.RotationAngle:F0}°    {_gravity.Progress:P0}    {_gravity.LastResult}    +{_gravity.CorrectionDistance:F3}";
            _info.text = $"0{_zone + 1}    LAMP  {_lamp.MoveDirection:F2}   {_lamp.MoveSpeed:F1} u/s   {(_lamp.IsScrolling ? "ON" : "PAUSED")}       " +
                $"CAM  {_area.RotationAngle:F0}°   {(_rotate ? "SYNC" : "FIXED")}    SIZE  {_camera.CurrentOrthographicSize:F1} / {_camera.NormalOrthographicSize:F1}       " +
                $"AREA  {_area.Width:F2} x {_area.Height:F2}    {(_area.ContainsPoint(_body.position) ? "IN" : "OUT")}";
        }
    }
}
