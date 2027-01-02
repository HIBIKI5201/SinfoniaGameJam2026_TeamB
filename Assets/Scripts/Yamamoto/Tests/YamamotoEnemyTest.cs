using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using Yamamoto.EnemySpawn;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>
    /// 敵3体（子供スケルトン・大人スケルトン・カラス）の見比べ専用。再生するだけで始まり、Rで何度でもやり直せる。
    /// 敵の能力は Samples の Prefab のまま使い、ここでは数値を上書きしない。本編には置かない。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class YamamotoEnemyTest : MonoBehaviour
    {
        [Serializable]
        private sealed class Lane
        {
            public string label;
            public EnemyData prefab;
            [Tooltip("敵の足元と向き")] public EnemySpawnPoint point;
            [NonSerialized] public EnemyData enemy;
        }

        private const int Souls = 1000;

        [SerializeField] private Lane[] _lanes;
        [Header("プレイヤーと画面")]
        [SerializeField] private PlayerShooter _player;
        [SerializeField] private Transform _playerStart;
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [Header("進行（時間切れとゲームオーバーは止めて使う）")]
        [SerializeField] private GameManager _game;
        [SerializeField] private LifeManager _life;
        [SerializeField] private GameTimer _timer;
        [SerializeField] private SoulManager _souls;
        [SerializeField] private SoulSpawner _soulSpawner;
        [SerializeField] private GameBalanceSettings _balance;
        [Header("足場")]
        [SerializeField] private Tilemap _terrain;
        [SerializeField] private TileBase _tile;

        private Camera _view;
        private Tile _floor;
        private PlayerDamageReceiver _receiver;
        private bool _protected = true;
        private int _hits;
        private GUIStyle _text, _title;

        private void Start()
        {
            // タイルの絵の輪郭で足が引っかからないよう、判定だけをマス目いっぱいにする。
            _floor = Instantiate((Tile)_tile);
            _floor.colliderType = Tile.ColliderType.Grid;
            _terrain.SwapTile(_tile, _floor);

            _view = _camera.GetComponent<Camera>();
            _receiver = _player.GetComponent<PlayerDamageReceiver>();
            _player.GetComponent<PlayerDamageController>().Damaged += CountHit;
            // 重力の回転と神の目は使わない。3体を同じ画面で見比べるため。
            _player.gameObject.AddComponent<PlayerAbilityGate>().Allowed = PlayerAbility.Rosary | PlayerAbility.Boots;

            _lamp.Initialize(_lamp.transform.position, Vector2.right);
            _lamp.SetScrollingEnabled(false);
            _camera.Bind(_lamp, _player.GetComponent<GravityController>());
            _soulSpawner.Configure(_balance, _lamp.transform);
            _player.Bind(_souls, _view, _lamp);

            // カラスは進行が Playing の間だけ撃つので、本編と同じ部品で進行を始める。
            _game.StaysInScene = true;
            _life.Unlimited = true;
            _player.GetComponent<PlayerGameFlowConnector>().Bind(_game, _life, _camera.GetComponent<MiasmaDetector>());
            _game.StartGame();
            _timer.StopTimer();

            Restart();
        }

        private void Restart()
        {
            foreach (var soul in FindObjectsByType<Soul>(FindObjectsSortMode.None))
                soul.gameObject.SetActive(false);
            _hits = 0;
            _souls.Initialize(Souls);
            _player.ResetShooting();
            _player.GetComponent<PlayerMovement>().PlaceAt(_playerStart.position);
            _receiver.Protected = _protected;
            foreach (var lane in _lanes) Spawn(lane);
        }

        // EnemySpawner が1体を出すときと同じ順番で準備する。
        private void Spawn(Lane lane)
        {
            if (lane.enemy)
            {
                lane.enemy.gameObject.SetActive(false);
                Destroy(lane.enemy.gameObject);
            }

            var enemy = Instantiate(lane.prefab, lane.point.Foot, Quaternion.identity);
            lane.enemy = enemy;
            enemy.GetComponent<EnemyMovement>().SetGravityEnum(lane.point.Gravity);
            // 地点は足元なので、根はその分だけ上に置く。
            Vector2 up = EnemySpawnPoint.UpOf(lane.point.Gravity);
            enemy.transform.position = lane.point.Foot + up * enemy.GetComponent<EnemyBody>().PivotHeight;
            enemy.GetComponent<SpriteRenderer>().flipX = lane.point.Flip;
            enemy.ConfigureReward(_balance.Current.enemyReward, _balance.enemyDrops);

            // 射撃は Configure を呼ぶまで使えず、毎フレームエラーになる。生成と同じフレームで必ず呼ぶ。
            if (enemy.TryGetComponent<EnemyShooting>(out var shooting))
                shooting.Configure(shooting.bulletPrefab, _player.transform, _game, null);
        }

        private void CountHit(PlayerDamageInfo hit) => _hits++;

        private void Update()
        {
            if (_souls.CurrentSoul < Souls / 2) _souls.Initialize(Souls); // 弾切れで確認が止まらないように補充
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.rKey.wasPressedThisFrame) Restart();
            if (keys.tKey.wasPressedThisFrame)
            {
                _protected = !_protected;
                _receiver.Protected = _protected;
            }
        }

        private void OnGUI()
        {
            if (!_view) return;
            float scale = Mathf.Max(0.5f, _camera.GamePixels.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            _text ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, fontSize = 16, normal = { textColor = Color.white } };
            _title ??= new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter };

            float left = _camera.GamePixels.x / scale, top = (Screen.height - _camera.GamePixels.yMax) / scale;
            GUI.Box(new Rect(left + 12, top + 12, 560, 134),
                " A / D：移動　　W・Space：ジャンプ（空中で押すと聖靴の射撃）\n" +
                " 左クリック長押し：ロザリオの射撃（カーソルの方向）\n" +
                " カラスの被弾の反応：真上で聖靴を撃つ（ロザリオは1発で倒れる）\n" +
                " R：3体とも復活してやり直し\n" +
                $" T：プレイヤーの無敵の切替（いま {(_protected ? "無敵" : $"被弾あり・被弾 {_hits} 回")}）", _text);

            foreach (var lane in _lanes)
            {
                Vector3 screen = _view.WorldToScreenPoint(lane.point.Foot + Vector2.up * 2.4f);
                string state = lane.enemy.IsDead ? "撃破　Rで復活" :
                    $"HP {lane.enemy.CurrentHP:0} / {lane.enemy.MaxHP:0}　速度 {lane.enemy.CurrentSpeed:0.0}";
                GUI.Box(new Rect(screen.x / scale - 90, (Screen.height - screen.y) / scale - 24, 180, 48),
                    $"{lane.label}\n{state}", _title);
            }
        }

        private void OnDestroy()
        {
            if (_floor) Destroy(_floor);
            ResultData.Reset();
        }
    }
}
