using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>検証専用の固定マップ。範囲外通知の受け取りと停止はここだけで行う。</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class YamamotoDivineEyeTest : MonoBehaviour
    {
        [SerializeField] private PlayerShooter _player;
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [SerializeField] private SoulManager _souls;
        [SerializeField] private ScoreManager _score;
        [SerializeField] private ComboManager _combo;
        [SerializeField] private EnemyData _enemy;
        [SerializeField] private Tilemap _terrain;
        [SerializeField] private TileBase _tile;

        public PlayerShooter Player => _player;
        public SoulManager Souls => _souls;
        public ScoreManager Score => _score;
        public ComboManager Combo => _combo;
        public CanteraController Lamp => _lamp;
        public Camera View { get; private set; }
        public int Zone { get; private set; }
        [SerializeField] private SpriteRenderer _chestReference;
        public float Seconds { get; private set; }
        public bool ShowPanel { get; set; } = true;
        public bool Lethal { get; private set; } = true;
        public int Kills { get; private set; }
        public int FiredCount { get; private set; }
        public string Death { get; private set; }

        private readonly List<EnemyData> _targets = new List<EnemyData>();
        private readonly string[] _names = { "Integration", "Basic", "Zoom", "Direction", "Gravity",
            "Activity Area", "Shooting", "Miasma", "Route", "Stress", "Forks" };
        private Rigidbody2D _body;
        private PlayerMovement _move;
        private GravityController _gravity;
        private PlayerDamageReceiver _damageReceiver;
        private DivineEyeController _eye;
        private MiasmaDetector _detector;
        private MiasmaRenderer _effects;
        private PlayerShootingVFX _casting;
        private SpriteRenderer _chest;
        private Tile _floor, _decoration;
        private Tilemap _course, _slot;
        private string _initialEye, _initialMist;
        private float _unlock, _fps;
        private bool _paused, _bright;
        public int RejectedInputs { get; private set; }
        private string _lastInput;
        private bool _waitingAtFork;

        private void Start()
        {
            _body = _player.GetComponent<Rigidbody2D>();
            _move = _player.GetComponent<PlayerMovement>();
            _gravity = _player.GetComponent<GravityController>();
            _damageReceiver = _player.GetComponent<PlayerDamageReceiver>();
            _eye = _player.GetComponent<DivineEyeController>();
            _casting = _player.GetComponent<PlayerShootingVFX>();
            _detector = _camera.GetComponent<MiasmaDetector>();
            _effects = _camera.GetComponent<MiasmaRenderer>();
            _initialEye = JsonUtility.ToJson(_eye.Settings);
            _initialMist = JsonUtility.ToJson(_effects.Mist);
            _eye.DirectionConfirmed += StartForks;
            _detector.OutOfBoundsRequested += OnOutside;
            _chest = new GameObject("Chest | visibility reference").AddComponent<SpriteRenderer>();
            _chest.sprite = _chestReference.sprite;
            _chest.color = _chestReference.color;
            _chest.sortingOrder = 1;
            _floor = Instantiate((Tile)_tile);
            _floor.colliderType = Tile.ColliderType.Grid;
            _decoration = Instantiate(_floor);
            _decoration.colliderType = Tile.ColliderType.None;
            var strip = new GameObject("Ground", typeof(Tilemap), typeof(TilemapCollider2D));
            strip.transform.SetParent(_terrain.transform.parent, false);
            _course = strip.GetComponent<Tilemap>();
            var slot = new GameObject("Turn sideways", typeof(Tilemap), typeof(TilemapRenderer), typeof(TilemapCollider2D));
            slot.transform.SetParent(_terrain.transform.parent, false);
            slot.transform.localPosition = new Vector3(15, -1.3f, 0);
            slot.transform.localScale = new Vector3(1, 0.3f, 1);
            _slot = slot.GetComponent<Tilemap>();
            View = _camera.GetComponent<Camera>();
            _camera.Bind(_lamp, _gravity);
            _player.Bind(_souls, View, _lamp);
            _player.Damaged += OnDamage;
            _player.Fired += OnFire;
            ResetZone(1);
        }

        private void OnFire(SoulShot shot, bool recoil) => FiredCount++;

        private void OnDamage(EnemyData enemy, float damage, bool killed, bool first)
        {
            if (!killed) return;
            Kills++;
            _combo.SuccesCombo();
        }

        public void ResetZone(int zone)
        {
            Pause(false);
            Zone = zone;
            Death = "";
            Lethal = true;
            Seconds = _unlock = 0;
            Kills = FiredCount = RejectedInputs = 0;
            _lastInput = "-";
            _waitingAtFork = zone == 10;
            _player.ResetShooting();
            _move.SetMovementLocked(false);
            JsonUtility.FromJsonOverwrite(_initialEye, _eye.Settings);
            JsonUtility.FromJsonOverwrite(_initialMist, _effects.Mist);
            _move.EyeGravityMultiplier = 1f;
            _effects.DebugLines = Vector3.zero;
            _lamp.Initialize(Vector2.zero, zone == 10 ? Vector2.up : Vector2.right);
            _lamp.SetMoveSpeed(1);
            _lamp.SetScrollingEnabled(zone != 10);
            View.clearFlags = CameraClearFlags.SolidColor;
            Background(false);
            ClearEnemies();
            foreach (var soul in FindObjectsByType<Soul>(FindObjectsSortMode.None))
            {
                soul.SetSoulState(Soul.SoulState.Floating);
                soul.gameObject.SetActive(false);
            }
            _souls.GameStart();
            _score.Initialize();
            _combo.MissCombo();
            _damageReceiver.BeginPlay(ReceiveHit, 0.5f);
            _terrain.ClearAllTiles();
            _chest.enabled = zone == 0 || zone == 7 || zone == 8;
            _chest.transform.position = new Vector3(9.5f, -2.5f, 0);
            bool route = zone == 8 || zone == 0;
            int last = route ? 4 : zone == 9 ? 190 : 32;
            _course.transform.localPosition = new Vector3(-16, 0, 0);
            _course.transform.localScale = new Vector3(last + 16, 1, 1);
            _course.SetTile(new Vector3Int(0, -4, 0), _floor);
            for (int x = -16; x < last; x++) _terrain.SetTile(new Vector3Int(x, -4, 0), _decoration);
            _slot.gameObject.SetActive(false);
            if (route) Routes();
            if (zone == 10) Forks();
            if (zone == 4)
            {
                Row(-8, 8, 3);
                Wall(-6, -3, 3);
                Wall(5, -3, 3);
            }
            if (zone == 2 || zone == 7)
            {
                Row(-12, -6, 1);
                Row(6, 12, 3);
                Row(-5, 3, 5);
                Spawn(new Vector2(8, 4.7f), 3);
                Spawn(new Vector2(-8, 2.7f), 3);
                Spawn(new Vector2(4, -2.26f), 2);
            }
            if (zone == 6 || zone == 9)
                for (int i = 0; i < (zone == 6 ? 5 : 30); i++)
                    Spawn(new Vector2(1 + (i % 10) * 1.1f, -2.27f + (i / 10) * 1.9f), 2);
            _course.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();
            _terrain.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();
            Place(new Vector2(zone == 5 ? -5.35f : zone == 3 ? 0 : -2, -2.49f));
            Physics2D.SyncTransforms();
        }

        private void Row(int left, int right, int y)
        {
            for (int x = left; x <= right; x++) _terrain.SetTile(new Vector3Int(x, y, 0), _floor);
        }

        private void Wall(int x, int bottom, int top)
        {
            for (int y = bottom; y <= top; y++) Row(x, x, y);
        }

        // 最初の進路を決めるまでカンテラを止め、分岐の距離を原点から測れるようにする。
        private void StartForks(Vector2 direction)
        {
            if (!_waitingAtFork || _eye.DirectionChanges == 0) return;
            _waitingAtFork = false;
            _lamp.SetScrollingEnabled(true);
        }

        private void Forks()
        {
            // F → D で出発。5、12、18ユニット先で上に開いた縦道と横道を比較する。
            Row(-13, -8, 0);
            Row(-6, -3, 2);
            Row(1, 3, 0);
            Row(6, 10, 0);
            Row(13, 16, 0);
            Row(19, 23, 0);
            foreach (int x in new[] { 5, 12, 18 })
            {
                Row(x - 4, x - 2, 4);
                Row(x + 1, x + 3, 6);
                Spawn(new Vector2(x + 1.6f, 1.7f), 2);
            }
            foreach (int x in new[] { -7, 4, 8, 10, 11, 15, 19, 21 })
                Spawn(new Vector2(x, -2.26f), 2);
            _chest.enabled = true;
            _chest.transform.position = new Vector3(14, 1.5f, 0);
        }

        private void Routes()
        {
            // 左は袋小路。中央の穴を飛び越えると敵の少ない道、降りると魂の多い道。
            Wall(-9, -3, 2);
            Row(-9, -4, 2);
            Row(7, 18, -4);
            Row(-3, 18, -9);
            Wall(-3, -8, -5);
            Wall(18, -8, -5);
            for (int i = 0; i < 7; i++) Spawn(new Vector2(2 + 2 * i, -7.3f), 2);
            Spawn(new Vector2(13, -2.3f), 3);
            // 上段は通常ジャンプの届かない足場。聖靴で滞空して右へ。
            Row(3, 7, 0);
            Row(9, 13, 2);
            Spawn(new Vector2(6, 1.7f), 3);
            Spawn(new Vector2(10, 3.7f), 2);
            // 縦穴の奥は横重力で壁に立ち、天井へ回り込む。
            // 下段のミニ通路は高さ0.7。縦向きの身体では進入できない。
            _slot.SetTile(Vector3Int.zero, _floor);
            _slot.gameObject.SetActive(true);
            Wall(15, -3, -3);
            Wall(15, -1, 10);
            Wall(19, 1, 13);
            Row(10, 19, 13);
            Row(5, 10, 9);
            Row(17, 18, 0);
            Spawn(new Vector2(17, 7), 2);
            if (Zone == 0)
            {
                Spawn(new Vector2(1, -2.26f), 2);
                Spawn(new Vector2(3, -2.26f), 2);
            }
        }

        public void Place(Vector2 point)
        {
            _body.simulated = true;
            _body.position = point;
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0;
            _gravity.ResetGravity();
            _move.SetHorizontalInput(0);
            _player.GetComponent<PlayerInputHandler>().RequireRelease();
        }

        public EnemyData Spawn(Vector2 point, int hp, bool untouched = false)
        {
            var enemy = Instantiate(_enemy, point, Quaternion.identity);
            if (!untouched)
            {
                enemy.SetCurrentHP(hp);
                enemy.SetSoulAmount(10);
                enemy.SetSoulCount(5);
                enemy.transform.localScale = Vector3.one * 0.5f;
                enemy.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                foreach (var c in enemy.GetComponentsInChildren<Collider2D>())
                    Physics2D.IgnoreCollision(_player.GetComponent<BoxCollider2D>(), c);
            }
            _targets.Add(enemy);
            return enemy;
        }

        public void ClearEnemies()
        {
            foreach (var e in _targets)
                if (e != null) { e.gameObject.SetActive(false); Destroy(e.gameObject); }
            _targets.Clear();
        }

        private void ReceiveHit(PlayerDamageInfo hit)
        {
            if (!hit.EnableKnockback) return;
            _unlock = Seconds + 0.5f;
            _move.SetMovementLocked(true);
            Vector2 away = (_body.position - hit.SourceWorldPosition).normalized;
            _move.ApplyKnockback(away * hit.KnockbackPower);
        }

        public void Pause(bool pause)
        {
            _paused = pause;
            Time.timeScale = pause ? 0f : 1f;
        }

        public void Finish()
        {
            _player.EndPlay();
            _damageReceiver.EndPlay();
            _lamp.SetScrollingEnabled(false);
            _body.linearVelocity = Vector2.zero;
            _body.simulated = false;
            Pause(true);
        }

        private void Background(bool bright)
        {
            _bright = bright;
            View.backgroundColor = bright ? new Color32(227, 237, 244, 255) : new Color32(24, 31, 50, 255);
        }


        private void OnOutside(MiasmaDetector d)
        {
            if (!Lethal || _player.Ended) return;
            Vector4 m = d.Distances;
            float dx = Mathf.Min(0, m.x, m.y), dy = Mathf.Min(0, m.z, m.w);
            string side = (m.x < 0 ? "Left " : m.y < 0 ? "Right " : "") +
                (m.z < 0 ? "Bottom" : m.w < 0 ? "Top" : "");
            Death = $"OUT OF BOUNDS    {side}    {new Vector2(dx, dy).magnitude:F4} u\n" +
                $"Player {d.PlayerCenter:F3}    Lamp {d.Frame.Current.CenterPosition:F3}\n" +
                $"Eye {_eye.IsDivineEyeActive}   Turning {d.Frame.Turning}   Knockback {_move.IsMovementLocked}";
            Finish();
        }

        public void SetLethal(bool enabled)
        {
            Lethal = enabled;
            if (enabled && !_player.Ended) _detector.BeginPlay(_body.GetComponent<BoxCollider2D>(), _lamp);
        }

        private static float Cycle(float value, params float[] values)
        {
            for (int i = 0; i < values.Length; i++)
                if (Mathf.Approximately(value, values[i])) return values[(i + 1) % values.Length];
            return values[0];
        }

        private void Update()
        {
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.tabKey.wasPressedThisFrame) { ResetZone(10); return; }
                if (k.digit0Key.wasPressedThisFrame) { ResetZone(0); return; }
                for (int i = 0; i < 9; i++)
                    if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { ResetZone(i + 1); return; }
                if (k.rKey.wasPressedThisFrame) { ResetZone(Zone); return; }
                if (k.f8Key.wasPressedThisFrame)
                {
                    var visuals = _effects.Indicator;
                    bool enabled = !(visuals.turn.enabled || visuals.route.enabled);
                    visuals.turn.enabled = visuals.route.enabled = enabled;
                }
                if (k.hKey.wasPressedThisFrame) ShowPanel = !ShowPanel;
                if (k.pKey.wasPressedThisFrame && !_player.Ended) Pause(!_paused);
            }
            if (_paused || _player.Ended) return;
            Seconds += Time.deltaTime;
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.08f);
            if (_move.IsMovementLocked && Seconds >= _unlock) _move.SetMovementLocked(false);
            if (k == null) return;
            if (k.tKey.wasPressedThisFrame) _lamp.SetScrollingEnabled(!_lamp.IsScrolling);
            if (k.vKey.wasPressedThisFrame) SetLethal(!Lethal);
            if (k.bKey.wasPressedThisFrame) Background(!_bright);
            if (k.mKey.wasPressedThisFrame) _damageReceiver.TryTakeDamage(new PlayerDamageInfo(_body.position, false, 0));
            if (k.nKey.wasPressedThisFrame) _damageReceiver.TryTakeDamage(new PlayerDamageInfo(
                _body.position - _gravity.RightDirection, true, 6));
            if (k.xKey.wasPressedThisFrame) { Finish(); return; }
            if (k.gKey.wasPressedThisFrame) _souls.AddSoul(100);

            if (k.minusKey.wasPressedThisFrame)
                _eye.Settings.directionDelay = Cycle(_eye.Settings.directionDelay, 0, 5, 10, 15);
            if (k.backspaceKey.wasPressedThisFrame) _eye.RestoreDirection();
            if (_eye.IsDivineEyeActive && !_eye.DirectionReady)
            {
                string key = k.wKey.wasPressedThisFrame ? "W" : k.aKey.wasPressedThisFrame ? "A" :
                    k.sKey.wasPressedThisFrame ? "S" : k.dKey.wasPressedThisFrame ? "D" : null;
                if (key != null)
                {
                    RejectedInputs++;
                    _lastInput = key;
                }
            }

            var lines = _effects.DebugLines;
            if (k.jKey.wasPressedThisFrame) lines.x = 1 - lines.x;
            if (k.kKey.wasPressedThisFrame) lines.y = 1 - lines.y;
            if (k.lKey.wasPressedThisFrame) lines.z = 1 - lines.z;
            _effects.DebugLines = lines;
            var eye = _eye.Settings;
            var mist = _effects.Mist;
            if (k.zKey.wasPressedThisFrame)
            {
                eye.zoomFactor = Cycle(eye.zoomFactor, 1.5f, 2, 2.5f, 3);
                if (_eye.IsDivineEyeActive) _camera.SetDivineEyeZoom(true);
            }
            if (k.oKey.wasPressedThisFrame) eye.zoomOutSeconds = Cycle(eye.zoomOutSeconds, .1f, .2f, .3f, .5f);
            if (k.iKey.wasPressedThisFrame) eye.zoomInSeconds = Cycle(eye.zoomInSeconds, .05f, .1f, .2f);
            if (k.cKey.wasPressedThisFrame) mist.darkness = Cycle(mist.darkness, .2f, .35f, .5f, .7f);
            if (k.yKey.wasPressedThisFrame) mist.warningFraction = Cycle(mist.warningFraction, .05f, .1f, .15f, .2f);
            if (k.uKey.wasPressedThisFrame) _lamp.SetMoveSpeed(Cycle(_lamp.MoveSpeed, .5f, 1, 1.5f, 2));
            if (k.commaKey.wasPressedThisFrame) eye.reactivationDelay = Cycle(eye.reactivationDelay, 0, .2f, .5f);
            if (k.periodKey.wasPressedThisFrame)
                _move.EyeGravityMultiplier = Cycle(_move.EyeGravityMultiplier, 1, .5f, .2f, 0);
        }

        private GUIStyle _style;
        private void Panel(Rect rect, string message)
        {
            GUI.color = new Color(0.04f, 0.07f, 0.15f, 0.91f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 12, rect.y + 7, rect.width - 24, rect.height - 10), message, _style);
        }

        private void OnGUI()
        {
            if (_body == null || (!ShowPanel && !_player.Ended) || Event.current.type != EventType.Repaint) return;
            Rect area = _camera.GamePixels;
            float scale = area.width / 1600f;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(area.x, area.y, 0), Quaternion.identity, Vector3.one * scale);
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };
            if (_player.Ended)
            {
                Panel(new Rect(508, 386, 584, 128), Death + "\nEND    R  Retry");
                GUI.matrix = old;
                return;
            }
            Vector4 m = _detector.Distances;
            var s = _eye.Settings;
            var fog = _effects.Mist;
            string input = _move.IsMovementLocked ? "Locked" : _eye.IsDivineEyeActive ? "Choose" : "Move";
            Vector2 velocity = _lamp.IsScrolling ? _lamp.MoveDirection * _lamp.MoveSpeed : Vector2.zero;
            Panel(new Rect(14, 14, 472, 244),
                $"{Zone}  {_names[Zone]}   {Seconds:F2}s    {_fps:F0} FPS   {(_paused ? "PAUSED" : input)}\n" +
                $"Eye {_eye.IsDivineEyeActive}  Ready {_eye.CanActivate}  Wait {_eye.Remaining:F2}s\n" +
                $"Zoom {_camera.Zoom:F2}x    Angle {_camera.ScreenAxes.RotationAngle:F1}    G {_gravity.GravityDirection:F2}\n" +
                $"Player {_body.position:F2}    V {_body.linearVelocity:F2}\n" +
                $"Lamp {(Vector2)_lamp.transform.position:F2}    V {velocity:F2}\n" +
                $"Heading {_lamp.MoveDirection:F1}   Speed {_lamp.MoveSpeed:F1}   Scroll {_lamp.IsScrolling}\n" +
                $"L {m.x:F2}   R {m.y:F2}   B {m.z:F2}   T {m.w:F2}\n" +
                $"Inside {_detector.IsInside}   Danger {_detector.DangerAfterTurn}   Death {Lethal}\n" +
                $"Focus {_player.Charge:P0}   Boots {(_casting.Opacity > 0 ? "Flash" : "Idle")}   Shots {FiredCount}\n" +
                $"Souls {_souls.CurrentSoul}   Kills {Kills}   Score {_score.TotalScore}");
            Panel(new Rect(1100, 14, 486, 198),
                $"Z Zoom {s.zoomFactor:F1}x     O Out {s.zoomOutSeconds:F2}    I In {s.zoomInSeconds:F2}\n" +
                $"C Mist {fog.darkness:P0}   Y Warn {fog.warningFraction:P0}   U Speed {_lamp.MoveSpeed:F1}\n" +
                $", Delay {s.reactivationDelay:F1}s    . Eye gravity {_move.EyeGravityMultiplier:P0}\n" +
                "J Before (cyan)    K Now (green)    L Final (pink)\n" +
                $"Route {(_eye.DirectionReady ? "READY" : "WAIT")}    {_eye.DirectionRemaining:F2}s    {_eye.DirectionProgress:P0}   Turns {_eye.DirectionChanges}\n" +
                $"Blocked {RejectedInputs}  Last {_lastInput}    - Next {s.directionDelay:F0}s    Backspace Ready\n" +
                "Tab Forks    F + D to start    X = 5 / 12 / 18");
            GUI.color = new Color(1, .8f, .32f);
            GUI.DrawTexture(new Rect(1112, 195, 458 * _eye.DirectionProgress, 4), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Panel(new Rect(14, 804, 1572, 82),
                "1 Basic     2 Zoom     3 Direction     4 Gravity     5 Area     6 Shooting     7 Miasma     8 Route     9 Stress     0 Integration\n" +
                "F / RMB Eye   WASD Choose   Q / E Rotate    A / D Move    W / Space Jump + Boots   LMB Focus    G +100 souls\n" +
                "H HUD    P Pause    R Reset    T Scroll    V Death    B Light    M Hit    N Knockback    X End    F8 VFX " + (_effects.Indicator.turn.enabled || _effects.Indicator.route.enabled ? "ON" : "OFF"));
            GUI.matrix = old;
        }

        private void OnDestroy()
        {
            if (_paused) Time.timeScale = 1;
            if (_floor != null) Destroy(_floor);
            if (_decoration != null) Destroy(_decoration);
            if (_eye != null) _eye.DirectionConfirmed -= StartForks;
            if (_detector != null) _detector.OutOfBoundsRequested -= OnOutside;
            if (_player == null) return;
            _player.Fired -= OnFire;
            _player.Damaged -= OnDamage;
        }
    }
}
