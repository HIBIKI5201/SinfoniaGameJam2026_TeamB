using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>射撃の試遊専用。敵の試験データ、仮の契約・コンボ、強制進行は本編に持ち込まない。</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class YamamotoShootingTest : MonoBehaviour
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
        public bool Unlimited { get; set; }
        public bool ShowPanel { get; set; } = true;
        public int ContractCost { get; set; }
        public int FiredCount { get; private set; }
        public int Recoils { get; private set; }
        public int Hits { get; private set; }
        public int Kills { get; private set; }
        public float Damage { get; private set; }
        public float Seconds { get; private set; }

        private readonly List<EnemyData> _targets = new List<EnemyData>();
        private readonly Queue<Vector3> _path = new Queue<Vector3>();
        private Rigidbody2D _body;
        private PlayerMovement _move;
        private GravityController _gravity;
        private PlayerDamageReceiver _damageReceiver;
        private HolyBootsSettings _defaults;
        private RosarySettings _rosaryDefaults;
        private Tile _floor, _decoration;
        private Tilemap _course;
        private EnemyData _moving;
        private int _single = 1, _repeat = 1, _phase = -1;
        private float _unlock, _fps, _originY, _nextWave;
        private readonly float[] _last = new float[2], _interval = new float[2];
        private readonly int[] _tapPercent = {10, 25, 50, 75};
        private readonly int[] _holdPercent = {50, 100, 150, 200};
        private readonly string[] _names = { "BASIC", "ALTITUDE", "PIERCE", "GRAVITY", "SOUL", "SCROLL", "VIEW", "STRESS" };
        private readonly string[] _phases = { "Front", "Below", "Line", "Turn Q/E", "Dual", "Mixed" };
        private bool _bright, _held, _paused;
        private string _message = "";

        private void Start()
        {
            _body = _player.GetComponent<Rigidbody2D>();
            _move = _player.GetComponent<PlayerMovement>();
            _gravity = _player.GetComponent<GravityController>();
            _damageReceiver = _player.GetComponent<PlayerDamageReceiver>();
            _defaults = Instantiate(_player.Boots);
            _rosaryDefaults = Instantiate(_player.Rosary);
            // 飾りの輪郭で足が止まらないよう、試験台だけはセル全体を接地面にする。
            _floor = Instantiate((Tile)_tile);
            _floor.colliderType = Tile.ColliderType.Grid;

            // 床の絵は繰り返し、低速移動時にも継ぎ目の側面に当たらないよう判定は連続させる。
            _decoration = Instantiate(_floor);
            _decoration.colliderType = Tile.ColliderType.None;
            var strip = new GameObject("Course contacts", typeof(Tilemap), typeof(TilemapCollider2D));
            strip.transform.SetParent(_terrain.transform.parent, false);
            strip.transform.localPosition = new Vector3(-9, 0, 0);
            strip.transform.localScale = new Vector3(86, 1, 1);
            _course = strip.GetComponent<Tilemap>();
            _course.SetTile(new Vector3Int(0, -4, 0), _floor);

            View = _camera.GetComponent<Camera>();
            _camera.Bind(_lamp, _gravity);
            _player.Bind(_souls, View, _lamp);
            _player.ResolveContracts += Pay;
            _player.Fired += OnFire;
            _player.Damaged += OnDamage;
            ResetZone(1);
        }

        private void Pay(SoulManager souls)
        {
            if (Unlimited && souls.CurrentSoul < 100) souls.Initialize(1000);
            if (ContractCost <= 0) return;
            _message = souls.TryPayContract(ContractCost, 1f) ? "Contract paid" : "Contract denied";
            ContractCost = 0;
        }

        private void OnFire(SoulShot shot, bool recoil)
        {
            FiredCount++;
            int id = shot.Rosary ? 0 : 1;
            if (_last[id] >= 0f) _interval[id] = Seconds - _last[id];
            _last[id] = Seconds;
            if (recoil) Recoils++;
            if (!shot.Rosary) _held = true;
        }

        private void OnDamage(EnemyData target, float amount, bool killed, bool first)
        {
            Damage += amount;
            if (first) Hits++;
            if (!killed) return;
            Kills++;
            _combo.SuccesCombo();
        }

        public void ResetZone(int zone)
        {
            if (_paused) Pause(false);
            Zone = zone;
            if (zone != 2) _single = _repeat = 1;
            _player.ResetShooting();
            _move.SetMovementLocked(false);
            _unlock = 0;
            _phase = -1;
            _message = "";
            _nextWave = 0;
            _held = false;
            _bright = false;
            Unlimited = zone == 2 || zone == 4 || zone == 7 || zone == 8;
            Seconds = Damage = 0;
            ContractCost = FiredCount = Recoils = Hits = Kills = 0;
            _last[0] = _last[1] = -1;
            _interval[0] = _interval[1] = 0;
            _path.Clear();
            _camera.SetDivineEyeZoom(false);
            _lamp.Initialize(Vector2.zero, Vector2.right);
            _lamp.SetMoveSpeed(1f);
            _lamp.SetScrollingEnabled(zone == 6);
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
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(_defaults), _player.Boots);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(_rosaryDefaults), _player.Rosary);
            _terrain.ClearAllTiles();
            int right = zone == 6 ? 76 : 9;
            for (int x = -9; x <= right; x++)
            {
                _terrain.SetTile(new Vector3Int(x, -4, 0), _decoration);
                if (zone != 2) Block(x, 4);
            }
            if (zone != 6)
                for (int y = -3; y < (zone == 2 ? 70 : 4); y++) { Block(-9, y); Block(9, y); }

            Place(new Vector2(zone == 2 ? 0 : -2, -2.49f));
            _originY = _body.position.y;
            if (zone == 2) Tune(false);
            if (zone == 1 || zone == 5 || zone == 7)
            {
                Spawn(new Vector2(1, -2.26f), 2);
                Spawn(new Vector2(2.6f, -2.26f), 2);
                Spawn(new Vector2(4, 0), 3);
            }
            if (zone == 3)
            {
                Spawn(new Vector2(0, -2.26f), 1);
                Spawn(new Vector2(1.5f, -2.26f), 1);
                Spawn(new Vector2(1, -0.9f), 2);
                Spawn(new Vector2(1, 0.5f), 3);
                _moving = Spawn(new Vector2(3, 1.8f), 1);
                Block(2, -3);
                // 上段は1体目の後に縮むと外れる列。
                Spawn(new Vector2(-0.6f, 2.4f), 1);
                Spawn(new Vector2(0.8f, 2.9f), 1);
            }
            if (zone == 4) for (int x = -4; x < 3; x++) Block(x, 2);
            if (zone == 8) Stress();
            _course.transform.localScale = new Vector3(right + 10, 1, 1);
            _course.SetTile(new Vector3Int(0, 4, 0), zone == 6 ? _floor : null);
            _course.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();
            var contacts = _terrain.GetComponent<TilemapCollider2D>();
            contacts.enabled = zone != 6;
            if (contacts.enabled) contacts.ProcessTilemapChanges();
            Physics2D.SyncTransforms();
        }

        private void Block(int x, int y) => _terrain.SetTile(new Vector3Int(x, y, 0), _floor);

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
            _moving = null;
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
            _message = "END   R to retry";
        }

        private void Background(bool bright)
        {
            _bright = bright;
            View.backgroundColor = bright ? new Color32(227, 237, 244, 255) : new Color32(24, 31, 50, 255);
        }

        private void Stress()
        {
            _player.Boots.interval = 0.04f;
            _player.Rosary.chargeSeconds = 0.12f;
            _player.Boots.lifetime = _player.Rosary.lifetime = 4f;
            for (int i = 0; i < 8; i++) Spawn(new Vector2(0.6f + i * 0.65f, -2.26f), 2);
        }

        private void Wave()
        {
            int phase = Mathf.Min((int)(Seconds / 10), 5);
            if (_phase != phase) { _phase = phase; _nextWave = 0; }
            if (Seconds < _nextWave) return;
            _nextWave = Seconds + 2.5f;
            Vector2 ahead = (Vector2)_lamp.transform.position + new Vector2(4, -1.2f);
            if (phase == 1 || phase >= 4)
                Spawn(_body.position + _gravity.GravityDirection * 0.8f, 2);
            if (phase != 1) Spawn(phase == 3 ? _body.position + _gravity.Axes.RightDirection * 3 : ahead, 2);
            if (phase == 2 || phase == 5) Spawn(ahead + Vector2.right * 1.1f, 2);
        }

        // 高度から固定時間刻みでの必要初速を逆算。単発と連射の選択を独立させる。
        public void SetStrength(int tap, int hold)
        {
            _single = tap;
            _repeat = hold;
            Tune(false);
        }

        private void Tune(bool repeat)
        {
            const float jump = 1.768884f;
            float height = jump * _tapPercent[_single] * 0.01f;
            float h = Time.fixedDeltaTime;
            int n = 1;
            while (29.43f * h * h * n * (n + 1) * 0.5f < height) n++;
            float first = height / (n * h) + 29.43f * h * (n + 1) * 0.5f;
            // 連射100%は現在の標準速度。次弾までの各物理刻みに失う上向き速度の平均を戻す。
            float steps = _defaults.interval / h;
            float whole = Mathf.Floor(steps);
            float fraction = steps - whole;
            float loss = 29.43f * h * (whole + 1f) * (whole + 2f * fraction) / (2f * steps);
            float steady = _defaults.maximumUp - loss;
            float top = loss + steady * _holdPercent[_repeat] * 0.01f;
            var settings = _player.Boots;
            if (_single == 1 && _repeat == 1)
            {
                settings.firstImpulse = _defaults.firstImpulse;
                settings.repeatImpulse = _defaults.repeatImpulse;
                settings.minimumUp = _defaults.minimumUp;
                settings.maximumUp = _defaults.maximumUp;
                settings.firstMinimumUp = _defaults.firstMinimumUp;
                settings.firstMaximumUp = _defaults.firstMaximumUp;
                settings.rampSeconds = _defaults.rampSeconds;
                return;
            }
            settings.firstImpulse = first;
            settings.repeatImpulse = Mathf.Max(_defaults.repeatImpulse, top - first + 29.43f * h * Mathf.Ceil(steps));
            settings.minimumUp = repeat ? Mathf.Min(first, top) : first;
            settings.maximumUp = repeat ? top : Mathf.Max(first, top);
            // 比較用の強さは、初弾の抑制を入れる前の計算のまま試す。
            settings.firstMinimumUp = first;
            settings.firstMaximumUp = Mathf.Max(first, top);
            settings.rampSeconds = 0f;
        }

        private void Update()
        {
            var k = Keyboard.current;
            if (k != null)
            {
                for (int i = 0; i < 8; i++)
                    if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { ResetZone(i + 1); return; }
                if (k.rKey.wasPressedThisFrame) { ResetZone(Zone); return; }
                if (k.hKey.wasPressedThisFrame) ShowPanel = !ShowPanel;
                if (k.pKey.wasPressedThisFrame && !_player.Ended) Pause(!_paused);
            }
            if (_paused || _player.Ended) return;
            Seconds += Time.deltaTime;
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.08f);
            if (_move.IsMovementLocked && _unlock > 0 && Seconds >= _unlock)
            {
                _move.SetMovementLocked(false);
                _unlock = 0;
            }
            if (_moving != null && !_moving.IsDead)
                _moving.GetComponent<Rigidbody2D>().position = new Vector2(3 + Mathf.Sin(Seconds * 2), 1.8f);
            if (Zone == 6)
            {
                if (Seconds >= 60) { Finish(); return; }
                Wave();
            }
            if (k == null) return;
            if (k.tKey.wasPressedThisFrame) _lamp.SetScrollingEnabled(!_lamp.IsScrolling);
            if (k.iKey.wasPressedThisFrame) Unlimited = !Unlimited;
            if (k.cKey.wasPressedThisFrame) ContractCost = 10;
            if (k.xKey.wasPressedThisFrame) { Finish(); return; }
            if (k.bKey.wasPressedThisFrame) Background(!_bright);
            if (k.vKey.wasPressedThisFrame) _player.Rosary.cursorPixels = _player.Rosary.cursorPixels == 64 ? 48 : 64;
            if (k.oKey.wasPressedThisFrame) Spawn(_body.position + Vector2.right * 3, 100, true);
            if (k.nKey.wasPressedThisFrame) _damageReceiver.TryTakeDamage(new PlayerDamageInfo(_body.position - Vector2.right, true, 3));
            if (k.mKey.wasPressedThisFrame) _damageReceiver.TryTakeDamage(new PlayerDamageInfo(_body.position, false, 0));
            if (k.jKey.wasPressedThisFrame) SaveSettings();
            if (k.zKey.wasPressedThisFrame) _souls.Initialize(0);
            if (k.gKey.wasPressedThisFrame) _souls.AddSoul(10);
            if (k.yKey.wasPressedThisFrame) _body.linearVelocity = _gravity.GravityDirection * 25f;
            if (Zone == 2)
            {
                if (k.commaKey.wasPressedThisFrame) _single = (_single + 1) % 4;
                if (k.periodKey.wasPressedThisFrame) _repeat = (_repeat + 1) % 4;
                if (!(k.wKey.isPressed || k.spaceKey.isPressed) || _move.IsGrounded)
                    _held = false;
                Tune(_held);
            }
        }

        private void LateUpdate()
        {
            if (_paused || _player.Ended) return;
            if (Zone == 2)
                _lamp.transform.position = new Vector3(0, Mathf.Max(0, _body.position.y + 0.75f), 0);
            if (Zone == 6 && !_camera.NormalArea.ContainsPoint(_body.position))
            {
                Finish();
                _message = "Outside normal area   R to retry";
            }
            _path.Enqueue(_body.position);
            if (_path.Count > 120) _path.Dequeue();
        }

        [System.Serializable]
        private class TrialSettings
        {
            public int singlePercent, repeatPercent, cursorPixels;
            public int bootsCost, bootsPower, rosaryCost, rosaryPower;
            public float bootsSpeed, bootsLifetime, spread, rosarySpeed, rosaryLifetime, rosarySize;
            public float first, repeat, minimum, maximum, delay, cooldown, focus, circle;
        }

        public string SaveSettings(string directory = null)
        {
            var b = _player.Boots;
            var r = _player.Rosary;
            var values = new TrialSettings
            {
                singlePercent = _tapPercent[_single], repeatPercent = _holdPercent[_repeat],
                bootsCost = b.cost, bootsPower = b.power, bootsSpeed = b.speed, bootsLifetime = b.lifetime,
                spread = b.spreadDegrees, rosarySpeed = r.speed, rosaryCost = r.cost, rosaryPower = r.power,
                rosaryLifetime = r.lifetime, rosarySize = r.scale, cursorPixels = r.cursorPixels, first = b.firstImpulse,
                repeat = b.repeatImpulse, minimum = b.minimumUp, maximum = b.maximumUp,
                delay = b.jumpDelay, cooldown = b.interval, focus = _player.Rosary.chargeSeconds, circle = b.circleWidth
            };
            string file = Path.Combine(directory ?? Application.temporaryCachePath, "Shooting-" +
                System.DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".json");
            File.WriteAllText(file, JsonUtility.ToJson(values, true));
            _message = file;
            Debug.Log(file);
            return file;
        }

        private void OnGUI()
        {
            if (!ShowPanel || _body == null || View == null) return;
            float scale = Mathf.Clamp(Screen.width / 1600f, 0.65f, 2f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            var style = new GUIStyle(GUI.skin.label) { fontSize = 15, normal = { textColor = Color.white } };
            float right = Screen.width / scale;
            float bottom = Screen.height / scale;
            GUI.color = new Color(0.04f, 0.09f, 0.16f, 0.94f);
            GUI.DrawTexture(new Rect(12, 12, 386, 230), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(12, bottom - 80, right - 24, 70), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float up = Vector2.Dot(_body.linearVelocity, _gravity.UpDirection);
            string phase = Zone == 6 && _phase >= 0 ? _phases[_phase] : "";
            string text = $"0{Zone}   {_names[Zone - 1]}    {Seconds:F2}s   {phase}   {(_paused ? "PAUSED" : "")}\n" +
                $"Height {_body.position.y - _originY:F3}    Up {up:F3}    {(_move.IsGrounded ? "Ground" : "Air")}\n" +
                $"G {_gravity.GravityDirection:F2}     {_fps:F0} FPS\n" +
                $"Interval   LMB {_interval[0]:F3}s   Boots {_interval[1]:F3}s\n" +
                $"Hits {Hits}/{FiredCount}   {Hits * 100f / Mathf.Max(1, FiredCount):F1}%    DPS {Damage / Mathf.Max(Seconds, 0.01f):F2}\n" +
                $"Souls {_souls.CurrentSoul} {(Unlimited ? "(auto)" : "")}   Score {_score.TotalScore}   Combo {_combo.ComboCount}\n" +
                $"Pool {_player.ActiveShots.Count}/{_player.Capacity}   Kills {Kills}   Recoil {Recoils}\n" +
                $"Tap {_tapPercent[_single]}%   Hold {_holdPercent[_repeat]}%   Aim {_player.Rosary.cursorPixels}px\n" +
                $"Focus {_player.Charge:P0}    {_message}";
            GUI.Label(new Rect(25, 20, 370, 222), text, style);
            GUI.Label(new Rect(24, bottom - 76, right - 48, 69),
                "1 Basic    2 Altitude    3 Pierce    4 Gravity    5 Soul    6 Scroll    7 View    8 Stress    R Reset    H HUD    P Pause    X End\n" +
                "A/D Move    W/Space Jump + Boots    Click Focus    Q/E Rotate    F Eye    T Scroll    I Auto souls    C Contract    Z Empty    G +10\n" +
                ", Tap    . Hold    B Background    V Aim    O Original enemy    M Hit    N Knockback    Y Fall    J Save JSON", style);
            if (Zone != 2 && Zone != 4) return;
            GUI.color = new Color(0.4f, 0.85f, 1f, 0.72f);
            foreach (Vector3 point in _path)
            {
                Vector3 screen = View.WorldToScreenPoint(point);
                GUI.DrawTexture(new Rect(screen.x / scale, bottom - screen.y / scale, 3, 3), Texture2D.whiteTexture);
            }
            if (Zone == 2)
                for (int i = Mathf.FloorToInt(_body.position.y - _originY) - 5; i < _body.position.y - _originY + 5; i++)
                {
                    float y = bottom - View.WorldToScreenPoint(new Vector3(0, _originY + i)).y / scale;
                    GUI.DrawTexture(new Rect(right - 85, y, 65, 2), Texture2D.whiteTexture);
                    GUI.Label(new Rect(right - 85, y - 25, 80, 24), i + " u", style);
                }
            GUI.color = Color.white;
        }

        private void OnDestroy()
        {
            if (_paused) Time.timeScale = 1;
            if (_defaults != null) Destroy(_defaults);
            if (_rosaryDefaults != null) Destroy(_rosaryDefaults);
            if (_floor != null) Destroy(_floor);
            if (_decoration != null) Destroy(_decoration);
            if (_player == null) return;
            _player.ResolveContracts -= Pay;
            _player.Fired -= OnFire;
            _player.Damaged -= OnDamage;
        }
    }
}
