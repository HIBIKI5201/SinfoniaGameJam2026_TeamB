using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>地形・ジャンプ比較専用。再生中の複製だけに設定を適用する。</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class YamamotoTerrainCollisionTest : MonoBehaviour
    {
        [SerializeField] private PlayerShooter _player;
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [SerializeField] private SoulManager _souls;
        [SerializeField] private Tilemap _terrain;
        [SerializeField] private TileBase _tile;
        [SerializeField] private MapPiece[] _pieces;
        [Header("試遊開始時の表示")]
        [SerializeField] private bool _hud = true;
        [SerializeField] private bool _showBox = true;
        [SerializeField, Range(1, 12)] private int _course = 1;

        private static readonly string[] Names = { "Flat", "Low lip", "Stairs R / L", "L bends",
            "Straight / Cross", "Ledge", "Jump chain", "Clearance 1.10", "Gravity",
            "Recoil", "Knockback", "Stage" };
        private static readonly float[] Grace = { 0, .05f, .1f, .15f, .2f, .3f };
        private static readonly float[] Buffer = { 0, .05f, .1f, .1f, .15f, .2f };
        private readonly List<GameObject> _layout = new List<GameObject>();
        private PlayerMovement _move;
        private Rigidbody2D _body;
        private GravityController _gravity;
        private PlayerDamageReceiver _damage;
        private BoxCollider2D _box;
        private Camera _view;
        private Tile _floor;
        private PlayerMovement.TerrainMode _mode = PlayerMovement.TerrainMode.Improved;
        private int _preset = 3;
        private float _grace = .15f, _buffer = .1f;
        private bool _step = true, _follow = true, _slow, _paused, _fast, _mirror;
        private float _air, _maxAir, _lock, _immune, _fps, _lift, _flash;
        private float _interval, _charge, _bootsLife, _rosaryLife;
        private Vector2 _origin;

        private void Start()
        {
            _move = _player.GetComponent<PlayerMovement>();
            _body = _player.GetComponent<Rigidbody2D>();
            _box = _player.GetComponent<BoxCollider2D>();
            _gravity = _player.GetComponent<GravityController>();
            _damage = _player.GetComponent<PlayerDamageReceiver>();
            _view = _camera.GetComponent<Camera>();
            _terrain.ClearAllTiles();
            _floor = Instantiate((Tile)_tile);
            _floor.colliderType = Tile.ColliderType.Grid;
            _camera.Bind(_lamp, _gravity);
            _player.Bind(_souls, _view, _lamp);
            _interval = _player.Boots.interval;
            _charge = _player.Rosary.chargeSeconds;
            _bootsLife = _player.Boots.lifetime;
            _rosaryLife = _player.Rosary.lifetime;
            LoadCourse(_course);
        }

        private void Piece(int index, int rotation = 0, float x = 0, float y = 0)
        {
            var piece = Instantiate(_pieces[index], new Vector3(x, y, 0), Quaternion.identity);
            piece.Initialize(false);
            piece.RotTo((Direction)rotation);
            _layout.Add(piece.gameObject);
        }

        private void Slab(float left, float top, float width)
        {
            var obj = new GameObject("Test floor", typeof(Tilemap), typeof(TilemapRenderer), typeof(TilemapCollider2D));
            obj.transform.SetParent(_terrain.transform.parent, false);
            obj.transform.position = new Vector3(left, top - 1, 0);
            obj.transform.localScale = new Vector3(width, 1, 1);
            obj.GetComponent<Tilemap>().SetTile(Vector3Int.zero, _floor);
            _layout.Add(obj);
        }

        internal void LoadCourse(int course)
        {
            foreach (var obj in _layout)
            {
                obj.SetActive(false);
                Destroy(obj);
            }
            _layout.Clear();
            _course = course;
            _origin = new Vector2(-3, -1.37f);
            // 0 Straight / 1 Cross / 2 T_UR_RL / 3 L / 4,5 Stair R,L / 6 End
            switch (course)
            {
                case 1:
                    Piece(2, 1);
                    _origin = new Vector2(1.5f, 2.63f);
                    break;
                case 2:
                    Piece(1);
                    Piece(0, 0, 14.1f);
                    _origin.x = 6.36f;
                    break;
                case 3:
                    Piece(_mirror ? 5 : 4);
                    _origin = new Vector2(_mirror ? 2.9f : -2.9f, 1);
                    break;
                case 4:
                    Piece(3, 3);
                    _origin.x = -6.5f;
                    break;
                case 5:
                    Piece(0);
                    Piece(1, 0, 14.1f);
                    _origin.x = 9;
                    break;
                case 6:
                    Slab(-7, -1, 7);
                    Slab(.95f, -2.5f, 7);
                    _origin = new Vector2(-1.4f, -.4f);
                    break;
                case 7:
                    Slab(-10, -2, 20);
                    break;
                case 8:
                    Piece(0);
                    Piece(0, 0, 0, -2.9f);
                    _origin.y = -1.436f;
                    break;
                case 9:
                    Piece(6);
                    _origin.x = 1.5f;
                    break;
                case 10:
                case 11:
                    Piece(0);
                    break;
                case 12:
                    Piece(1, 0, -14.1f);
                    Piece(0);
                    Piece(1, 0, 14.1f);
                    Piece(6, 0, 28.2f);
                    _origin.x = -10;
                    break;
            }
            foreach (var obj in _layout)
                foreach (var col in obj.GetComponentsInChildren<TilemapCollider2D>())
                    col.ProcessTilemapChanges();
            SetFast(course == 10);
            Restart();
        }

        private void SetFast(bool fast)
        {
            _fast = fast;
            _player.Boots.interval = fast ? .04f : _interval;
            _player.Rosary.chargeSeconds = fast ? .12f : _charge;
            _player.Boots.lifetime = fast ? 4 : _bootsLife;
            _player.Rosary.lifetime = fast ? 4 : _rosaryLife;
        }

        internal void Compare(int mode, int preset)
        {
            _mode = (PlayerMovement.TerrainMode)mode;
            _preset = preset;
            _grace = Grace[preset];
            _buffer = Buffer[preset];
            Restart();
        }

        private void Restart()
        {
            _air = _maxAir = _lock = _immune = _flash = _lift = 0;
            _paused = false;
            Time.timeScale = _slow ? .25f : 1;
            _player.ResetShooting();
            _souls.GameStart();
            _damage.BeginPlay(Knockback, 1.5f);
            _move.SetMovementLocked(false);
            _move.SetHorizontalInput(0);
            _body.position = _origin;
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0;
            _gravity.ResetGravity();
            _move.ConfigureTerrain(_mode, _grace, _buffer, _step, _follow);
            _lamp.Initialize(_origin + Vector2.up, Vector2.right);
            _lamp.SetMoveSpeed(1);
            _lamp.SetScrollingEnabled(_course == 12);
            _camera.ResetView();
            _player.GetComponent<PlayerInputHandler>().RequireRelease();
            Physics2D.SyncTransforms();
        }

        private void Knockback(PlayerDamageInfo hit)
        {
            _lock = .2f;
            _immune = 1.5f;
            _move.SetMovementLocked(true);
            _move.ApplyKnockback((_body.position - hit.SourceWorldPosition).normalized * hit.KnockbackPower);
        }

        private void FixedUpdate()
        {
            _air = _move.IsGrounded ? 0 : _air + Time.fixedDeltaTime;
            _maxAir = Mathf.Max(_maxAir, _air);
            _immune = Mathf.Max(0, _immune - Time.fixedDeltaTime);
            if (_lock > 0 && (_lock -= Time.fixedDeltaTime) <= .00001f)
            {
                _lock = 0;
                _move.SetMovementLocked(false);
            }
            if (_move.LastStepHeight <= 0) return;
            _flash = .22f;
            _lift = _move.LastStepHeight;
        }

        private void Update()
        {
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(Time.unscaledDeltaTime, .0001f), .1f);
            _flash -= Time.deltaTime;
            var k = Keyboard.current;
            if (k == null) return;
            if (k.hKey.wasPressedThisFrame) _hud = !_hud;
            if (k.gKey.wasPressedThisFrame) _showBox = !_showBox;
            if (k.pKey.wasPressedThisFrame) _paused = !_paused;
            if (k.lKey.wasPressedThisFrame) _slow = !_slow;
            Time.timeScale = _paused ? 0 : _slow ? .25f : 1;
            if (k.rKey.wasPressedThisFrame) Restart();
            for (int n = 0; n < Names.Length; n++)
                if (k[Key.F1 + n].wasPressedThisFrame) { LoadCourse(n + 1); return; }
            if (k.leftBracketKey.wasPressedThisFrame) LoadCourse((_course + 10) % 12 + 1);
            if (k.rightBracketKey.wasPressedThisFrame) LoadCourse(_course % 12 + 1);
            if (k.mKey.wasPressedThisFrame)
            {
                _mode = (PlayerMovement.TerrainMode)(((int)_mode + 1) % 3);
                Restart();
            }
            for (int n = 0; n < 6; n++)
                if (k[Key.Digit1 + n].wasPressedThisFrame) Compare((int)_mode, n);
            if (k.tKey.wasPressedThisFrame && _course == 3) { _mirror = !_mirror; LoadCourse(3); }
            if (k.bKey.wasPressedThisFrame) SetFast(!_fast);
            if (k.jKey.wasPressedThisFrame || k.kKey.wasPressedThisFrame ||
                k.commaKey.wasPressedThisFrame || k.periodKey.wasPressedThisFrame ||
                k.yKey.wasPressedThisFrame || k.uKey.wasPressedThisFrame)
            {
                if (k.yKey.wasPressedThisFrame) _step = !_step;
                if (k.uKey.wasPressedThisFrame) _follow = !_follow;
                if (k.jKey.wasPressedThisFrame) _grace = Mathf.Max(0, _grace - .01f);
                if (k.kKey.wasPressedThisFrame) _grace = Mathf.Min(.3f, _grace + .01f);
                if (k.commaKey.wasPressedThisFrame) _buffer = Mathf.Max(0, _buffer - .01f);
                if (k.periodKey.wasPressedThisFrame) _buffer = Mathf.Min(.2f, _buffer + .01f);
                Restart();
            }
            if (_paused) return;
            Vector2 dir = (k.rightArrowKey.wasPressedThisFrame ? _gravity.RightDirection : Vector2.zero)
                - (k.leftArrowKey.wasPressedThisFrame ? _gravity.RightDirection : Vector2.zero)
                + (k.upArrowKey.wasPressedThisFrame ? _gravity.UpDirection : Vector2.zero)
                - (k.downArrowKey.wasPressedThisFrame ? _gravity.UpDirection : Vector2.zero);
            if (dir != Vector2.zero)
                _damage.TryTakeDamage(new PlayerDamageInfo(_body.position - dir, true, 10.65f));
        }

        private void LateUpdate()
        {
            if (_course == 12 || _paused) return;
            // 速度比較中は上下の小さな凹凸をカメラに伝えない。
            var pos = _lamp.transform.position;
            pos.x = _player.transform.position.x;
            _lamp.transform.position = pos;
        }

        private void OnDestroy()
        {
            if (_floor != null) Destroy(_floor);
            Time.timeScale = 1;
        }

        private void OnGUI()
        {
            if (!_move || !_view) return;
            if (_showBox)
            {
                Vector2 p = _view.WorldToScreenPoint(_body.position);
                p.y = Screen.height - p.y;
                float scale = _view.pixelHeight / (2 * _view.orthographicSize);
                Vector2 size = (_box.size + Vector2.one * (2 * _box.edgeRadius)) * scale;
                var saved = GUI.matrix;
                GUIUtility.RotateAroundPivot(_view.transform.eulerAngles.z - _body.rotation, p);
                var a = p - size * .5f;
                GUI.color = _move.IsGrounded ? Color.green : Color.yellow;
                Line(a, size.x, 2);
                Line(a, 2, size.y);
                Line(a + Vector2.right * size.x, 2, size.y);
                Line(a + Vector2.up * size.y, size.x, 2);
                GUI.color = Color.cyan;
                for (int n = -1; n <= 1; n++)
                    Line(p + new Vector2(n * size.x * .43f, size.y * .5f), 2, _move.SeamDistance * scale);
                GUI.color = Color.white;
                GUI.matrix = saved;
            }
            if (!_hud) return;
            float s = Mathf.Min(Screen.width / 1152f, Screen.height / 648f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            bool custom = !Mathf.Approximately(_grace, Grace[_preset]) || !Mathf.Approximately(_buffer, Buffer[_preset]);
            GUI.Box(new Rect(12, 12, 412, 166), "");
            GUI.Label(new Rect(23, 20, 402, 156),
                $"F{_course}  {Names[_course - 1]}    {_mode}    {_fps:F0} FPS   {(_paused ? "PAUSE" : _slow ? "x0.25" : "x1")}\n" +
                $"Preset {_preset+1}{(custom ? "*" : "")}    Coyote {_move.CoyoteRemaining:F2} / {_grace:F2}    Buffer {_move.BufferRemaining:F2} / {_buffer:F2}\n" +
                $"Gravity {_gravity.GravityDirection}   Floor {_move.IsGrounded}   Jump {_move.CanJump}\n" +
                $"Air {_air:F2}s   Max {_maxAir:F2}s    Velocity {_body.linearVelocity}\n" +
                $"Step {_step && _mode != PlayerMovement.TerrainMode.Original}   Lift {(_flash > 0 ? _lift : 0):F3}   Follow {_follow && _mode == PlayerMovement.TerrainMode.Improved}\n" +
                $"Recoil {_move.Recoiling}    Rapid {_fast}    Souls {_souls.CurrentSoul}\n" +
                $"Knockback {_move.KnockbackVelocity}    Lock {_lock:F2}   Immune {_immune:F2}");
            GUI.Box(new Rect(12, 556, 1128, 84), "");
            GUI.Label(new Rect(23, 564, 1100, 72),
                "A/D Move   W/Space Jump / Boots   LMB Rosary   Q/E Gravity   F Eye   Arrows Knockback   B Rapid   T Mirror stairs   R Reset\n" +
                "F1-F12 or [ ] Course    M Mode    1-6 Preset    J/K Grace    ,/. Buffer    Y Step    U Follow    P Pause    L Slow    H HUD    G Bounds\n" +
                "Green = supported   Yellow = in air   Cyan = foot probes    |    Try walking left on F1, F5 and right on F2, F4, F6");
        }

        private static void Line(Vector2 point, float width, float height)
        {
            GUI.DrawTexture(new Rect(point.x, point.y, width, height), Texture2D.whiteTexture);
        }
    }
}
