using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// マップ上の GhostSpawnPoint に、幽霊を1体ずつ出す。通常敵の数・抽選・契約時の再出現には関わらない。
    /// 報酬は通常敵と同じ設定を使う。
    /// </summary>
    public sealed class GhostSpawner
    {
        private readonly List<EnemyData> _ghosts = new List<EnemyData>();

        /// <summary>開始地点に近すぎて使わなかった地点数。</summary>
        public int Excluded { get; private set; }
        public int Spawned => _ghosts.Count;
        public int Kills
        {
            get
            {
                int dead = 0;
                foreach (var ghost in _ghosts)
                    if (ghost && ghost.IsDead) dead++;
                return dead;
            }
        }

        /// <param name="map">GhostSpawnPoint を子に持つマップ。</param>
        /// <param name="start">プレイヤーの開始地点。</param>
        /// <param name="settings">地点の選び方。null なら使える地点すべてに出す（検証シーン用）。</param>
        public GhostSpawner(Transform map, Vector2 start, GameBalanceSettings balance, ComboManager combo,
            GhostSpawnSettings settings = null)
        {
            float startClear = settings ? Mathf.Max(balance.safeRadius, settings.startClear) : balance.safeRadius;
            var points = CollectPoints(map, start, startClear);
            if (settings)
                points = Choose(points, balance.Current.ghosts, settings.minSpacing);

            // map の子に置くと通常敵として集められるので、外にまとめる。
            Transform root = null;
            foreach (var point in points)
            {
                if (!root) root = new GameObject("SpawnedGhosts").transform;
                var ghost = Object.Instantiate(point.Prefab, point.transform.position, Quaternion.identity, root)
                    .GetComponent<EnemyData>();
                ghost.EnemyInitialized();
                ghost.Combo = combo;
                ghost.ConfigureReward(balance.Current.enemyReward, balance.enemyDrops);
                _ghosts.Add(ghost);
            }
            SetPlaying(false);
            if (_ghosts.Count > 0) AddLampView();
        }

        // 使える地点を集める。開始地点に近い地点と、設定が足りない地点は除く。
        private List<GhostSpawnPoint> CollectPoints(Transform map, Vector2 start, float startClear)
        {
            var result = new List<GhostSpawnPoint>();
            foreach (var point in map.GetComponentsInChildren<GhostSpawnPoint>())
            {
                if (!point.enabled) continue;
                if (Vector2.Distance(start, point.transform.position) < startClear)
                {
                    Excluded++;
                    continue;
                }
                if (!point.Prefab || !point.Prefab.GetComponent<EnemyData>())
                {
                    Debug.LogWarning("GhostSpawner: Prefab が未設定か、EnemyData が付いていません。", point);
                    continue;
                }
                result.Add(point);
            }
            return result;
        }

        // 順番を混ぜて前から選ぶので、同じ地点を2回選ぶことはない。
        private static List<GhostSpawnPoint> Choose(List<GhostSpawnPoint> points, int count, float minSpacing)
        {
            EnemyKindAllocation.Shuffle(points);
            var chosen = new List<GhostSpawnPoint>();
            foreach (var point in points)
            {
                if (chosen.Count >= count) break;
                bool tooClose = false;
                foreach (var other in chosen)
                    if (Vector2.Distance(other.transform.position, point.transform.position) < minSpacing) tooClose = true;
                if (!tooClose) chosen.Add(point);
            }
            if (chosen.Count < count)
                Debug.LogWarning($"GhostSpawner: 幽霊を置ける地点が足りません。{count}体のうち{chosen.Count}体だけ出します。");
            return chosen;
        }

        // 憑依中のカンテラの絵。開始前でまだ非表示のカンテラにも付ける。
        private static void AddLampView()
        {
            var lamp = Object.FindFirstObjectByType<CanteraController>(FindObjectsInactive.Include);
            if (lamp && !lamp.GetComponent<LampGhostView>()) lamp.gameObject.AddComponent<LampGhostView>();
        }

        /// <summary>カンテラに憑依した幽霊だけを、報酬なしで弾き消す。視界は憑依が外れたときに戻る。</summary>
        public void Expel()
        {
            foreach (var ghost in _ghosts)
            {
                if (!ghost || !ghost.gameObject.activeSelf || !ghost.GetComponent<GhostControler>().IsChase) continue;
                if (ghost.TryGetComponent<GhostVisual>(out var visual)) visual.PlayDeath();
                ghost.gameObject.SetActive(false);
            }
        }

        /// <summary>残った幽霊をすべて、報酬なしで消す。</summary>
        public void Clear()
        {
            foreach (var ghost in _ghosts)
                if (ghost) Object.Destroy(ghost.gameObject);
            _ghosts.Clear();
        }

        /// <summary>開始前と終了後は止める。憑依は解除しない。</summary>
        public void SetPlaying(bool playing)
        {
            foreach (var ghost in _ghosts)
                if (ghost) ghost.GetComponent<GhostControler>().IsMoving = playing;
        }
    }
}
