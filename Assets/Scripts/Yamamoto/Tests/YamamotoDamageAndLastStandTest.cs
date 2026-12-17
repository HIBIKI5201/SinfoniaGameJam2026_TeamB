using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>被弾・残機連携・超強化の試遊専用。F1～F11でコース選択。</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class YamamotoDamageAndLastStandTest : MonoBehaviour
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


        private static readonly string[] Titles = { "", "Life", "Contact", "Volley", "Corner",
            "Gravity", "Overlap", "Recovery", "Presets", "Battle", "Eye & mist", "GameScene" };
        private readonly List<EnemyData> _enemies = new List<EnemyData>();
        private readonly List<Vector2> _bullets = new List<Vector2>();
        private readonly List<Vector2> _velocities = new List<Vector2>();
        private Rigidbody2D _body;
        private GravityController _gravity;
        private PlayerMovement _move;
        private PlayerDamageController _damage;
        private PlayerGameFlowConnector _flow;
        private DivineEyeController _eye;
        private PlayerDamageVfx _effects;
        private MiasmaDetector _area;
        private Tile _floor;
        private Camera _view;
        private SoulManager _balance;
        private LifeManager _life;
        private int _dummyLives, _hits, _spent, _boots, _rosary;
        private string _cause;
        private bool _busy, _slow, _pause, _bright, _boxes, _showEffects = true;
        private float _fps;
        private GUIStyle _label;
        private int _queued;
        private float _initialStrength;
        private Vector2 _impactOrigin, _impactDirection;
        private bool _measuring;
        private static readonly float[] Strengths = { 10.65f, 12.60f, 14.47f, 16.10f };
        internal float Travel { get; private set; }

        private string ImpactPreset
        {
            get
            {
                for (int i = 0; i < Strengths.Length; i++)
                    if (Mathf.Approximately(Strengths[i], _damage.Strength)) return "ABCD"[i].ToString();
                return "Custom";
            }
        }

        internal void SelectImpact(int index) => _damage.Strength = Strengths[index];
        internal void ResetImpact() => _damage.Strength = _initialStrength;

        private void AdjustImpact(Keyboard k)
        {
            if (k.digit4Key.wasPressedThisFrame) SelectImpact(0);
            if (k.digit5Key.wasPressedThisFrame) SelectImpact(1);
            if (k.digit6Key.wasPressedThisFrame) SelectImpact(2);
            if (k.digit7Key.wasPressedThisFrame) SelectImpact(3);
            if (k.digit8Key.wasPressedThisFrame) _damage.Strength -= 0.25f;
            if (k.digit9Key.wasPressedThisFrame) _damage.Strength += 0.25f;
            if (k.backspaceKey.wasPressedThisFrame) ResetImpact();
            if (k.slashKey.wasPressedThisFrame)
                _effects.SelectPalette((ShotPalette)(((int)_effects.Palette + 1) % 3));
        }
        public bool Hud { get; set; } = true;
        public int Course { get; private set; }
        public int Lives => _life != null ? _life.RemainingLives : _dummyLives;
        public int Hits => _hits;
        public int BulletCount => _bullets.Count;
        public int Spent => _spent;
        public PlayerShooter Player => _player;
        public CanteraController Lamp => _lamp;
        public Camera View => _view;
        public SoulManager Souls => _balance;
        public ScoreManager Score => _score;
        public GameManager Game { get; private set; }

        private void Start()
        {
            _view = _camera.GetComponent<Camera>();
            _body = _player.GetComponent<Rigidbody2D>();
            _move = _player.GetComponent<PlayerMovement>();
            _gravity = _player.GetComponent<GravityController>();
            _eye = _player.GetComponent<DivineEyeController>();
            _effects = _player.GetComponent<PlayerDamageVfx>();
            _damage = _player.GetComponent<PlayerDamageController>();
            _initialStrength = _damage.Strength;
            _flow = _player.GetComponent<PlayerGameFlowConnector>();
            _area = _camera.GetComponent<MiasmaDetector>();
            _area.OutOfBoundsRequested += Outside;
            _damage.Damaged += OnDamage;
            _player.Fired += OnFire;
            _floor = Instantiate((Tile)_tile);
            _floor.colliderType = Tile.ColliderType.Grid;
            _camera.Bind(_lamp, _gravity);
            _view.clearFlags = CameraClearFlags.SolidColor;
            ResetCourse(1);
        }

        private void OnFire(SoulShot shot, bool recoil)
        {
            if (shot.Rosary) _rosary++;
            else _boots++;
            _spent += _player.LastPayment;
        }

        private void OnDamage(PlayerDamageInfo info)
        {
            _impactOrigin = _body.position;
            _impactDirection = _damage.LastImpulse.normalized;
            Travel = 0f;
            _measuring = true;
            _cause = info.Source.ToString();
            _hits++;
        }

        private void Outside(MiasmaDetector area)
        {
            if (Course == 10 && _damage.Playing)
            {
                _cause = "Miasma";
                Defeat();
            }
        }

        private void Defeat()
        {
            _damage.Finish(true);
            _move.SetMovementLocked(true);
            _player.EndPlay();
        }

        // 回復APIのない本編の残機を書き換えない。模擬コースだけで回復を試す。
        private void LoseLife()
        {
            if (_dummyLives == 0) Defeat();
            else SetLives(_dummyLives - 1);
        }

        public void SetLives(int value)
        {
            if (Course == 11 || !_damage.Playing) return;
            _dummyLives = Mathf.Clamp(value, 0, 2);
            _damage.LivesChanged(_dummyLives);
        }

        public void ResetCourse(int number)
        {
            if (_busy) return;
            _queued = Mathf.Clamp(number, 1, 11);
            Time.timeScale = 1;
            _pause = _slow = false;
            _flow.Disconnect();
            _damage.Finish(false);
            _effects.ResetView();
            _player.ResetShooting();
            _move.SetMovementLocked(true);
            ClearEnemies();
            _bullets.Clear();
            _velocities.Clear();
            foreach (var soul in FindObjectsByType<Soul>(FindObjectsSortMode.None))
            {
                soul.SetSoulState(Soul.SoulState.Floating);
                soul.gameObject.SetActive(false);
            }
            if (Game != null)
            {
                _busy = true;
                SceneManager.UnloadSceneAsync(Game.gameObject.scene).completed += AfterUnload;
                return;
            }
            Setup();
        }

        private void AfterUnload(AsyncOperation operation)
        {
            if (this == null) return;
            Game = null;
            _life = null;
            _busy = false;
            Setup();
        }

        private void Setup()
        {
            Course = _queued;
            _hits = _spent = _boots = _rosary = 0;
            _measuring = false;
            Travel = 0f;
            _cause = "-";
            _souls.GameStart();
            _score.GameStart();
            _combo.MissCombo();
            _balance = _souls;
            _lamp.Initialize(Vector2.zero, Vector2.right);
            _lamp.SetMoveSpeed(1f);
            _lamp.SetScrollingEnabled(Course == 10);
            _view.backgroundColor = _bright ? new Color(0.84f, 0.83f, 0.73f) : new Color(0.047f, 0.067f, 0.125f);
            _terrain.ClearAllTiles();
            for (int i = -12; i < 30; i++)
            {
                _terrain.SetTile(new Vector3Int(i, -4, 0), _floor);
                if (Course == 4 || Course == 5 || Course == 8 || Course == 9)
                    _terrain.SetTile(new Vector3Int(i, 3, 0), _floor);
            }
            if (Course == 4 || Course == 5)
                for (int y = -3; y <= 2; y++)
                {
                    _terrain.SetTile(new Vector3Int(Course == 4 ? -4 : -6, y, 0), _floor);
                    _terrain.SetTile(new Vector3Int(5, y, 0), _floor);
                }
            _terrain.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();
            _body.position = new Vector2(-2, Course == 5 ? 0 : -2.49f);
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0;
            _gravity.ResetGravity();
            _player.Bind(_souls, _view, _lamp);
            _eye.ResetState();
            Physics2D.SyncTransforms();
            if (Course == 11)
            {
                _busy = true;
                _area.EndPlay();
                SceneManager.LoadSceneAsync("GameScene", LoadSceneMode.Additive).completed += Connect;
                return;
            }
            _move.SetMovementLocked(false);
            _dummyLives = 2;
            _damage.Begin(LoseLife, _dummyLives);
            if (Course == 2 || Course == 6)
                for (int i = 0; i < 4; i++)
                    Spawn(new Vector2((Course == 2 ? -0.5f : -2f) + i * 0.4f, -2.8f));
            if (Course == 3) Volley();
            if (Course == 7) SetLives(1);
            if (Course == 8 || Course == 9) SetLives(0);
            if (Course == 9)
                for (int i = 0; i < 40; i++)
                    Spawn(new Vector2(0.6f + i % 10 * 0.58f, -2.7f + i / 10 * 1.13f), 4);
        }

        private void Connect(AsyncOperation operation)
        {
            if (this == null) return;
            foreach (var root in SceneManager.GetSceneByName("GameScene").GetRootGameObjects())
            {
                if (root.TryGetComponent<Camera>(out var cam)) cam.gameObject.SetActive(false);
                if (root.TryGetComponent<GameManager>(out var game)) Game = game;
                if (root.TryGetComponent<LifeManager>(out var life)) _life = life;
                if (root.TryGetComponent<SoulManager>(out var souls)) _balance = souls;
            }
            _player.Bind(_balance, _view, _lamp);
            _flow.Bind(Game, _life, _area);
            _busy = false;
        }

        public EnemyData Spawn(Vector2 at, int hp = 100, bool original = false)
        {
            var enemy = Instantiate(_enemy, at, Quaternion.identity);
            if (!original)
            {
                enemy.GetComponent<EnemyMovement>().enabled = false;
                enemy.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                enemy.SetCurrentHP(hp);
                enemy.SetSoulAmount(10);
                enemy.SetSoulCount(2);
            }
            _enemies.Add(enemy);
            return enemy;
        }

        public void ClearEnemies()
        {
            foreach (var enemy in _enemies)
                if (enemy != null)
                {
                    enemy.gameObject.SetActive(false);
                    Destroy(enemy.gameObject);
                }
            _enemies.Clear();
        }

        public void Volley()
        {
            Launch(Vector2.right);
            Launch(Vector2.left);
            Launch(Vector2.down);
        }

        private void Launch(Vector2 velocity)
        {
            _bullets.Add(_body.position - velocity * 3f);
            _velocities.Add(velocity * 5f);
        }

        private void FixedUpdate()
        {
            if (!_damage.Playing) return;
            for (int i = _bullets.Count - 1; i >= 0; i--)
            {
                _bullets[i] += _velocities[i] * Time.fixedDeltaTime;
                bool contact = _body.GetComponent<BoxCollider2D>().OverlapPoint(_bullets[i]);
                if (!contact && Vector2.Distance(_bullets[i], _body.position) < 12) continue;
                if (contact) _damage.TryProjectile(_bullets[i], _velocities[i]);
                _bullets.RemoveAt(i);
                _velocities.RemoveAt(i);
            }
        }

        private void Update()
        {
            // 物理更新後の実位置を初速方向に投影する。重力や壁の影響も含む。
            if (_measuring)
            {
                Travel = Vector2.Dot(_body.position - _impactOrigin, _impactDirection);
                if (!_damage.Playing || _move.KnockbackVelocity == Vector2.zero) _measuring = false;
            }
            var k = Keyboard.current;
            if (_busy || k == null) return;
            _fps = Mathf.Lerp(_fps, 1 / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.08f);
            for (int i = 0; i < 11; i++)
                if (k[Key.F1 + i].wasPressedThisFrame) { ResetCourse(i + 1); return; }
            if (k.rKey.wasPressedThisFrame) { ResetCourse(Course); return; }
            AdjustImpact(k);
            if (k.tabKey.wasPressedThisFrame) Hud = !Hud;
            if (k.vKey.wasPressedThisFrame) _boxes = !_boxes;
            if (k.bKey.wasPressedThisFrame)
            {
                _bright = !_bright;
                _view.backgroundColor = _bright ? new Color(0.84f, 0.83f, 0.73f) : new Color(0.047f, 0.067f, 0.125f);
            }
            if (k.xKey.wasPressedThisFrame) _effects.Show(_showEffects = !_showEffects);
            if (k.pKey.wasPressedThisFrame) _pause = !_pause;
            if (k.oKey.wasPressedThisFrame) _slow = !_slow;
            if (k.pKey.wasPressedThisFrame || k.oKey.wasPressedThisFrame)
                Time.timeScale = _pause ? 0f : _slow ? 0.25f : 1f;
            if (_pause || !_damage.Playing) return;
            if (k.digit1Key.wasPressedThisFrame) _damage.Boost.Select(LastStandPreset.A);
            if (k.digit2Key.wasPressedThisFrame) _damage.Boost.Select(LastStandPreset.B);
            if (k.digit3Key.wasPressedThisFrame) _damage.Boost.Select(LastStandPreset.C);
            if (k.digit0Key.wasPressedThisFrame) SetLives(Lives == 0 ? 2 : 0);
            if (k.leftBracketKey.wasPressedThisFrame) LoseOrHit();
            if (k.rightBracketKey.wasPressedThisFrame) SetLives(Lives + 1);
            if (k.kKey.wasPressedThisFrame) _balance.AddSoul(100);
            if (k.lKey.wasPressedThisFrame) _balance.AddSoul(-_balance.CurrentSoul);
            if (k.nKey.wasPressedThisFrame) Spawn(_body.position + _gravity.RightDirection * 2f, 100, true);
            if (k.mKey.wasPressedThisFrame) ClearEnemies();
            if (k.jKey.wasPressedThisFrame) Volley();
            var receiver = _damage.Receiver;
            if (k.tKey.wasPressedThisFrame) receiver.Protected = !receiver.Protected;
            if (k.yKey.wasPressedThisFrame || k.zKey.wasPressedThisFrame)
            {
                receiver.Protected = false;
                receiver.ProtectFor(0);
            }
            Vector2 dir = new Vector2(k.rightArrowKey.isPressed ? 1 : k.leftArrowKey.isPressed ? -1 : 0,
                k.upArrowKey.isPressed ? 1 : k.downArrowKey.isPressed ? -1 : 0);
            if (k.zKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame ||
                k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame ||
                k.downArrowKey.wasPressedThisFrame)
                _damage.TryTrap(_body.position - dir, dir == Vector2.zero ? _gravity.RightDirection : dir);
        }

        private void LoseOrHit()
        {
            if (Course == 11) _damage.TryTrap(_body.position, _gravity.RightDirection);
            else LoseLife();
        }

        private Vector2 Screen(Vector2 point)
        {
            Vector2 pixel = _view.WorldToScreenPoint(point);
            return new Vector2(pixel.x, UnityEngine.Screen.height - pixel.y);
        }

        private void Outline(Collider2D col)
        {
            Vector2 a = Screen(col.bounds.min), b = Screen(col.bounds.max);
            Vector2 c = Screen(new Vector2(col.bounds.min.x, col.bounds.max.y));
            Vector2 d = Screen(new Vector2(col.bounds.max.x, col.bounds.min.y));
            Vector2 lo = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
            Vector2 hi = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
            GUI.color = col.isTrigger ? Color.cyan : Color.yellow;
            GUI.DrawTexture(new Rect(lo.x, lo.y, hi.x - lo.x, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(lo.x, hi.y, hi.x - lo.x, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(hi.x, lo.y, 2, hi.y - lo.y), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(lo.x, lo.y, 2, hi.y - lo.y), Texture2D.whiteTexture);
        }

        private void OnGUI()
        {
            if (_busy || _damage == null || Event.current.type != EventType.Repaint) return;
            GUI.color = new Color(1, 0.22f, 0.26f);
            foreach (var bullet in _bullets)
            {
                Vector2 p = Screen(bullet);
                GUI.DrawTexture(new Rect(p.x - 6, p.y - 6, 12, 12), Texture2D.whiteTexture);
            }
            if (_boxes)
            {
                Outline(_body.GetComponent<BoxCollider2D>());
                foreach (var enemy in _enemies)
                    if (enemy != null && enemy.gameObject.activeSelf)
                        foreach (var col in enemy.GetComponentsInChildren<Collider2D>()) Outline(col);
            }
            GUI.color = Color.white;
            if (!Hud) return;
            float scale = Mathf.Min(UnityEngine.Screen.width / 1600f, UnityEngine.Screen.height / 900f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            _label ??= new GUIStyle(GUI.skin.label) { fontSize = 17, normal = { textColor = Color.white } };
            var rec = _damage.Receiver;
            string state = _damage.Playing ? (_damage.Boost.Active ? "LAST STAND" : "NORMAL") :
                _player.Ended ? "GAME OVER" : "COUNTDOWN";
            GUI.color = new Color(0.015f, 0.025f, 0.07f, 0.88f);
            GUI.DrawTexture(new Rect(12, 12, 550, 286), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(12, 800, 1576, 88), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(27, 20, 530, 266),
                $"F{Course}   {Titles[Course]}    /    {state}    {_damage.Boost.Preset}    Life {Lives}\n" +
                $"Guard {rec.Remaining:F2}   Fixed {rec.Protected}   Lock {_damage.LockRemaining:F2}   Hit? {rec.CanTakeDamage}\n" +
                $"Hits {_hits}   {_cause}   Impulse {_damage.LastImpulse}   v {_move.KnockbackVelocity.magnitude:F2}\n" +
                $"Ground {_move.IsGrounded}   Coyote {_move.CoyoteRemaining:F2}   Buffer {_move.BufferRemaining:F2}\n" +
                $"Gravity {_gravity.GravityDirection}    Route {_eye.DirectionRemaining:F2}s\n" +
                $"Soul {_balance.CurrentSoul}   Spent {_spent}   Next boots {_player.NextBootsCost}\n" +
                $"Boots {_boots}   Rosary {_rosary}   Live {_player.ActiveShots.Count}/{_player.Capacity}\n" +
                $"KB {ImpactPreset}   Speed {_damage.Strength:F2}   Cap {_damage.MaxKnockbackSpeed:F1}   Decay {_damage.Decay:F1}   Lift {_damage.Lift:F2}\n" +
                $"Travel {Travel:F3} u    Lock set {_damage.InputLock:F2}s    Shots {_effects.Palette}\n" +
                $"FPS {_fps:F0}    Time x{Time.timeScale}    FX {_showEffects}", _label);
            GUI.Label(new Rect(26, 808, 1545, 80),
                "F1-11 Course   R Reset   Arrows Hit   Z Force   Y Clear guard   T Pin guard   J Volley   N/M Enemy +/-   [ ] Life -/+   0 Boost   1/2/3 A/B/C   K/L Soul +100/0\n" +
                "4/5/6/7 Knockback A/B/C/D   8/9 Speed -/+   Backspace Initial speed   / Shot palette   Travel = displacement along impact\n" +
                "A/D Move   W/Space Jump & boots   Q/E Gravity   LMB Rosary   F/RMB Eye + WASD   P Pause   O Slow   Tab HUD   V Bounds   B Background   X FX", _label);
            GUI.matrix = old;
        }

        private void OnDestroy()
        {
            if (_area != null) _area.OutOfBoundsRequested -= Outside;
            if (_damage != null) _damage.Damaged -= OnDamage;
            if (_player != null) _player.Fired -= OnFire;
            if (_floor != null) Destroy(_floor);
            Time.timeScale = 1;
        }
    }
}
