using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Integration
{
    // 配置済みの敵を使い回す。元ピースの親子関係と回転は変えない。
    internal sealed class MapPopulation
    {
        private sealed class Entry
        {
            public EnemyData enemy;
            public Vector3 origin;
            public EnemyMovement.GravityDirectionName gravity;
            public EnemyData.EnemyState state;
            public float speed;
            public bool flip;
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<Chest> _chests = new List<Chest>();
        private readonly GameBalanceSettings _settings; 
        private readonly EnemySpawner _spawner; // 出現地点を使わないマップでは null
        private readonly GhostSpawner _ghosts; // 幽霊専用。通常敵の一覧には入れない
        private int _excluded, _respawned;
        public int Excluded => _excluded + (_spawner?.Excluded ?? 0) + _ghosts.Excluded;
        public int Respawned => _respawned + (_spawner?.Respawned ?? 0);

#if UNITY_EDITOR
        public int Kills => _respawned + System.Linq.Enumerable.Count(_entries, e => e.enemy.IsDead) + (_spawner?.Kills ?? 0) + _ghosts.Kills;
        public int Opened => System.Linq.Enumerable.Count(_chests, c => c.IsOpened);
#endif

        public MapPopulation(MapGenerator map, Vector2 start, GameBalanceSettings settings, Transform player, GameManager game)
        {
            _settings = settings;
            var combo = player.GetComponent<ComboManager>();
            // 出現地点があるマップは EnemySpawner だけが敵を出す。なければ従来の配置とカラス化を使う。
            bool usePoints = map.GetComponentInChildren<EnemySpawnPoint>();
            foreach (var enemy in map.GetComponentsInChildren<EnemyData>())
            {
                if (enemy.GetComponent<GhostControler>())
                {
                    // 幽霊は EnemyMovement を持たないので、通常敵として扱えない。
                    Debug.LogWarning("MapPopulation: 幽霊は直接置かず、GhostSpawnPoint を置いてください。", enemy);
                    enemy.gameObject.SetActive(false);
                    continue;
                }
                if (usePoints)
                {
                    // 移し忘れの敵を残すと同じ場所に2体出るため、ここで止める。
                    Debug.LogWarning($"MapPopulation: 出現地点のあるマップに配置済みの敵 {enemy.name} が残っています。", enemy);
                    enemy.gameObject.SetActive(false);
                    continue;
                }
                if (Vector2.Distance(start, enemy.transform.position) < settings.safeRadius)
                {
                    // 一覧に入れなければ、契約時にも再有効化されない。
                    enemy.gameObject.SetActive(false);
                    _excluded++;
                    continue;
                }

                _entries.Add(new Entry
                {
                    enemy = enemy,
                    origin = enemy.transform.localPosition,
                    gravity = enemy.GetComponent<EnemyMovement>().GravityDirectionNameProp,
                    state = enemy.CurrentEnemyState,
                    speed = enemy.CurrentSpeed,
                    flip = enemy.GetComponent<SpriteRenderer>().flipX
                });
                enemy.Combo = combo;
                enemy.ConfigureReward(settings.Current.enemyReward, settings.enemyDrops);
            }
            if (usePoints)
                _spawner = new EnemySpawner(map, start, Resources.Load<EnemySpawnSettings>("EnemySpawnSettings"),
                    settings, player, game);
            else ConfigureCrows(player, game);
            _ghosts = new GhostSpawner(map.transform, start, settings, combo,
                Resources.Load<GhostSpawnSettings>("GhostSpawnSettings"));
            foreach (var chest in map.GetComponentsInChildren<Chest>())
            {
                chest.Combo = combo;
                chest.ConfigureReward(settings.Current.chestReward, settings.chestDrops);
                _chests.Add(chest);
            }
            SetPlaying(false);
        }

        // 安全圏を除いた配置から、重複なく必要数だけ抽選する。
        private void ConfigureCrows(Transform player, GameManager game)
        {
            var cfg = Resources.Load<CrowSettings>("CrowSettings");
            if (!cfg || !cfg.template || !cfg.template.bulletPrefab || !cfg.visual || cfg.ratio <= 0f) return;
            var hp = cfg.template.GetComponent<EnemyData>().MaxHP;
            int remaining = Mathf.RoundToInt(_entries.Count * Mathf.Clamp01(cfg.ratio));
            for (int i = 0; i < _entries.Count && remaining > 0; i++)
            {
                if (Random.Range(0, _entries.Count - i) >= remaining) continue;
                remaining--;
                var enemy = _entries[i].enemy;
                enemy.ConfigureHP(hp);
                //追加
                BoxCollider2D boxColl = enemy.gameObject.GetComponent<BoxCollider2D>();
                boxColl.size = Vector3.one * cfg.boxColliderScale;
                CircleCollider2D cirColl = enemy.gameObject.GetComponentInChildren<CircleCollider2D>();
                cirColl.radius = cfg.circleColliderScale;
                boxColl.offset = new Vector2(0, cfg.groundOffset);
                cirColl.offset = new Vector2(0, cfg.groundOffset - 0.5f);
                enemy.gameObject.AddComponent<EnemyShooting>().Configure(cfg.template.bulletPrefab, player, game, cfg.template);
                enemy.gameObject.AddComponent<CrowVisual>().Configure(cfg.visual, cfg.damaged, cfg.death, cfg.say);
            }
        }

        public void SetPlaying(bool playing)
        {
            _spawner?.SetPlaying(playing);
            _ghosts.SetPlaying(playing);
            foreach (var entry in _entries)
            {
                var enemy = entry.enemy;
                if (!enemy || enemy.IsDead) continue;
                enemy.GetComponent<EnemyMovement>().enabled = playing;
                foreach (var body in enemy.GetComponentsInChildren<Rigidbody2D>())
                    body.simulated = playing;
            }
            // 開始前に触れた場合でも、GO後に初めてトリガーを発生させる。
            foreach (var chest in _chests)
                if (chest) chest.GetComponent<Collider2D>().enabled = playing;
        }

        /// <summary>最後の契約の後。敵と幽霊を止め、カラスの弾を消す。</summary>
        public void Halt()
        {
            SetPlaying(false);
            _spawner?.Halt();
            foreach (var entry in _entries)
                if (entry.enemy && entry.enemy.TryGetComponent<EnemyShooting>(out var shooting)) shooting.enabled = false;
        }

        /// <summary>憑依中の幽霊を弾き消す。</summary>
        public void ExpelGhosts() => _ghosts.Expel();

        /// <summary>残った敵、幽霊、宝箱をすべて報酬なしで消す。</summary>
        public void Clear()
        {
            _spawner?.Clear();
            _ghosts.Clear();
            foreach (var entry in _entries)
                if (entry.enemy) entry.enemy.gameObject.SetActive(false);
            _entries.Clear();
            foreach (var chest in _chests)
                if (chest) chest.gameObject.SetActive(false);
            _chests.Clear();
        }

        public void Respawn(Transform player, Camera camera)
        {
            _spawner?.Respawn(player, camera);
            if (_settings.respawn == RespawnRule.None) return;
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            foreach (var entry in _entries)
            {
                var enemy = entry.enemy;
                if (!enemy || !enemy.IsDead) continue;
                Vector3 point = enemy.transform.parent.TransformPoint(entry.origin);
                if (Vector2.Distance(player.position, point) < _settings.safeRadius) continue;
                if (_settings.respawn == RespawnRule.Offscreen &&
                    GeometryUtility.TestPlanesAABB(planes, new Bounds(point, Vector3.one))) continue;

                enemy.transform.localPosition = entry.origin;
                enemy.EnemyInitialized();
                enemy.SetCurrentSpeed(entry.speed);
                enemy.SetCurrentState(entry.state);
                enemy.ConfigureReward(_settings.Current.enemyReward, _settings.enemyDrops);
                enemy.GetComponent<SpriteRenderer>().flipX = entry.flip;
                enemy.GetComponent<EnemyMovement>().SetGravityEnum(entry.gravity);
                enemy.gameObject.SetActive(true);
                var body = enemy.GetComponent<Rigidbody2D>();
                body.position = point;
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0;
                _respawned++;
            }
        }
    }
}
