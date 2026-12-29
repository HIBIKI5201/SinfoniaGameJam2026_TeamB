using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Yamamoto.EnemySpawn;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>
    /// 幽霊の憑依の試遊専用。幽霊は本編と同じ GhostSpawner が GhostSpawnPoint から出す。
    /// 操作・重力・神の目・場外復帰は本編の部品をそのまま使う。本編には置かない。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class YamamotoGhostTest : MonoBehaviour
    {
        private const int Souls = 1000;

        [Header("出現地点")]
        [SerializeField, Tooltip("GhostSpawnPoint を子に持つ親")] private Transform _map;
        [SerializeField, Tooltip("共存を確かめる通常敵の地点")] private EnemySpawnPoint[] _enemyPoints;
        [SerializeField] private EnemyData _enemyPrefab;
        [Header("プレイヤーと画面")]
        [SerializeField] private PlayerShooter _player;
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [Header("進行（時間切れとゲームオーバーは止めて使う）")]
        [SerializeField] private GameManager _game;
        [SerializeField] private LifeManager _life;
        [SerializeField] private GameTimer _timer;
        [SerializeField] private SoulManager _souls;
        [SerializeField] private ScoreManager _score;
        [SerializeField] private SoulSpawner _soulSpawner;
        [SerializeField] private GameBalanceSettings _balance;
        [Header("足場")]
        [SerializeField] private Tilemap _terrain;
        [SerializeField] private TileBase _tile;

        private readonly List<EnemyData> _enemies = new List<EnemyData>();
        private SafeAreaProvider _area;
        private MiasmaDetector _miasma;
        private ComboManager _combo;
        private GhostSpawner _ghosts;
        private Tile _floor;
        private GUIStyle _text;

        private void Start()
        {
            // タイルの絵の輪郭で足が引っかからないよう、判定だけをマス目いっぱいにする。
            _floor = Instantiate((Tile)_tile);
            _floor.colliderType = Tile.ColliderType.Grid;
            _terrain.SwapTile(_tile, _floor);

            _area = _camera.GetComponent<SafeAreaProvider>();
            _miasma = _camera.GetComponent<MiasmaDetector>();
            _combo = _player.gameObject.AddComponent<ComboManager>();
            _combo.Bind(_balance);
            _player.gameObject.AddComponent<ComboHud>().Bind(_combo);

            _lamp.Initialize(_lamp.transform.position, Vector2.right);
            _camera.Bind(_lamp, _player.GetComponent<GravityController>());
            _soulSpawner.Configure(_balance, _lamp.transform);
            _player.Bind(_souls, _camera.GetComponent<Camera>(), _lamp);

            _game.StaysInScene = true;
            _life.Unlimited = true;
            _player.GetComponent<PlayerGameFlowConnector>().Bind(_game, _life, _miasma);
            _game.StartGame();
            _timer.StopTimer();
            _souls.Initialize(Souls);
            _score.Configure(_balance.Current.scoreRate);

            _ghosts = new GhostSpawner(_map, _player.transform.position, _balance, _combo);
            _ghosts.SetPlaying(true);
            foreach (var point in _enemyPoints) SpawnEnemy(point);
        }

        // 通常敵。EnemySpawner が1体を出すときと同じ準備をする。
        private void SpawnEnemy(EnemySpawnPoint point)
        {
            var enemy = Instantiate(_enemyPrefab, point.Foot, Quaternion.identity);
            enemy.GetComponent<EnemyMovement>().SetGravityEnum(point.Gravity);
            Vector2 up = EnemySpawnPoint.UpOf(point.Gravity);
            enemy.transform.position = point.Foot + up * enemy.GetComponent<EnemyBody>().PivotHeight;
            enemy.GetComponent<SpriteRenderer>().flipX = point.Flip;
            enemy.Combo = _combo;
            enemy.ConfigureReward(_balance.Current.enemyReward, _balance.enemyDrops);
            _enemies.Add(enemy);
        }

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.lKey.wasPressedThisFrame) _lamp.SetScrollingEnabled(!_lamp.IsScrolling);
            // 本編の再挑戦と同じく、シーンごと読み直す。
            if (keys.rKey.wasPressedThisFrame)
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(gameObject.scene.name);
            }
        }

        private void OnGUI()
        {
            if (_ghosts == null) return;
            float scale = Mathf.Max(0.5f, _camera.GamePixels.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            _text ??= new GUIStyle(GUI.skin.box)
                { alignment = TextAnchor.MiddleLeft, fontSize = 15, normal = { textColor = Color.white } };

            int alive = 0;
            foreach (var enemy in _enemies)
                if (!enemy.IsDead) alive++;
            string size = _area.Ghosts.Count > 0 ? "縦横80％" : "100％";
            GUI.Box(new Rect(12, 12, 500, 112),
                $" L：カンテラを{(_lamp.IsScrolling ? "止める" : "動かす")}　　R：最初からやり直す\n" +
                " 移動・射撃・重力（Q/E）・神の目は本編と同じ\n" +
                $" 憑依 {_area.Ghosts.Count}体　安全範囲 {size}　シスターは{(_miasma.IsInside ? "範囲内" : "範囲外")}\n" +
                $" 幽霊の撃破 {_ghosts.Kills}/{_ghosts.Spawned}　通常敵 残り{alive}体\n" +
                $" ソウル {_souls.CurrentSoul}　スコア {_score.TotalScore}　コンボ {_combo.ComboCount}", _text);
        }

        private void OnDestroy()
        {
            if (_floor) Destroy(_floor);
            ResultData.Reset();
        }
    }
}
