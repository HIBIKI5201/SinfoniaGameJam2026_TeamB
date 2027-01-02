using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Integration;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// マップ上の EnemySpawnPoint に敵を1体ずつ出す。
    /// 1. 安全圏・無効・重複の地点を除く
    /// 2. 残った地点数を重みの比で種別ごとの体数に分ける（地点ごとの抽選はしない）
    /// 3. 地点の順番をシャッフルして、種別を順に割り当てる
    /// 倒された敵は契約時に同じ地点・同じ種別のまま再出現する（同じインスタンスを使い回す）。
    /// </summary>
    public sealed class EnemySpawner
    {
        private sealed class Slot
        {
            public EnemySpawnPoint point;
            public EnemyKind kind;
            public EnemyData prefab;
            public EnemyData enemy;
            public Vector2 foot;
            public EnemyMovement.GravityDirectionName gravity;
            public bool flip;
            public bool asleep; // 遠くにいるので休んでいる
            public float landing; // この時刻までは、着地のために起こしておく
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private readonly GameBalanceSettings _balance;
        private Transform _root;
        private bool _playing;

        /// <summary>開始地点の安全圏に入っていて使わなかった地点数。</summary>
        public int Excluded { get; private set; }
        /// <summary>無効・使用中・近すぎて使わなかった地点数。</summary>
        public int Rejected { get; private set; }
        public int Respawned { get; private set; }
        public int Spawned => _slots.Count;

        public EnemySpawner(MapGenerator map, Vector2 start, EnemySpawnSettings settings,
            GameBalanceSettings balance, Transform player, GameManager game)
        {
            _balance = balance;
            if (!map || !settings || !balance)
            {
                Debug.LogWarning("EnemySpawner: map・settings・balance のどれかが未設定のため敵を出しません。");
                return;
            }

            var entries = UsableEntries(settings, balance.Current);
            var points = CollectPoints(map, start, settings.minSpacing, balance.safeRadius);
            if (entries.Count == 0 || points.Count == 0) return;

            // ステージ全体の体数を種別に分け、「種別の並び」を作る。例: 大人スケルトン×5, 子供スケルトン×3, カラス×2
            var weights = new List<float>();
            foreach (var entry in entries) weights.Add(balance.Current.WeightOf(entry.kind));
            int[] counts = EnemyKindAllocation.Split(points.Count, weights);

            // 地点の順番を混ぜてから、種別の並びを前から当てる。これで配置だけがランダムになる。
            EnemyKindAllocation.Shuffle(points);

            // MapPopulation が map の子の EnemyData を集めるので、敵は map の外にまとめる。
            _root = new GameObject("SpawnedEnemies").transform;
            var combo = player ? player.GetComponent<ComboManager>() : null;
            int next = 0;
            for (int e = 0; e < entries.Count; e++)
            {
                for (int n = 0; n < counts[e]; n++)
                {
                    var point = points[next++];
                    var slot = new Slot
                    {
                        point = point,
                        kind = entries[e].kind,
                        prefab = entries[e].prefab,
                        foot = point.Foot,
                        gravity = point.Gravity,
                        flip = point.Flip
                    };
                    slot.enemy = Spawn(slot, combo, player, game);
                    point.Occupant = slot.enemy;
                    _slots.Add(slot);
                }
            }
            SetPlaying(false);
            _root.gameObject.AddComponent<EnemySleep>().Bind(this, settings);
        }

        /// <summary>種別ごとに出した数（デバッグ表示用）。</summary>
        public int CountOf(EnemyKind kind)
        {
            int count = 0;
            foreach (var slot in _slots)
                if (slot.kind == kind) count++;
            return count;
        }

        public int Kills
        {
            get
            {
                int dead = 0;
                foreach (var slot in _slots)
                    if (slot.enemy && slot.enemy.IsDead) dead++;
                return Respawned + dead;
            }
        }

        public void SetPlaying(bool playing)
        {
            _playing = playing;
            foreach (var slot in _slots)
                if (slot.enemy && !slot.enemy.IsDead) SetMoving(slot.enemy, playing && !slot.asleep);
        }

        /// <summary>EnemySleep が毎フレーム呼ぶ。遠い敵を休ませ、近づいたら起こす。休んでいる数を返す。</summary>
        internal int UpdateSleep(EnemySleep sleep)
        {
            int sleeping = 0;
            if (!_playing) return sleeping;
            foreach (var slot in _slots)
            {
                if (!slot.enemy || slot.enemy.IsDead || slot.kind == EnemyKind.Crow) continue; // カラスは休ませない
                bool far = sleep.ShouldSleep(slot.enemy.transform.position, slot.asleep);
                // 落ちている途中では休ませない。起きたときに空中から始まらないようにする。
                if (far && !slot.asleep && (Time.time < slot.landing || !slot.enemy.GetComponent<EnemyMovement>()._isGround)) far = false;
                if (far != slot.asleep)
                {
                    slot.asleep = far;
                    SetMoving(slot.enemy, !far);
                }
                if (far) sleeping++;
            }
            return sleeping;
        }

        private static void SetMoving(EnemyData enemy, bool moving)
        {
            enemy.GetComponent<EnemyMovement>().enabled = moving;
            foreach (var body in enemy.GetComponentsInChildren<Rigidbody2D>(true))
                body.simulated = moving;
        }

        /// <summary>動きと射撃を止め、飛んでいる弾を消す。ボス戦の前に使う。</summary>
        public void Halt()
        {
            SetPlaying(false);
            foreach (var slot in _slots)
                if (slot.enemy)
                    foreach (var shooting in slot.enemy.GetComponentsInChildren<EnemyShooting>(true)) shooting.enabled = false;
        }

        /// <summary>契約時に呼ぶ。倒された敵だけを、元の地点に同じ種別で戻す。</summary>
        public void Respawn(Transform player, Camera camera)
        {
            if (_balance == null || _balance.respawn == RespawnRule.None || !player || !camera) return;
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            foreach (var slot in _slots)
            {
                var enemy = slot.enemy;
                // 生きている敵・表示中の敵は戻さない。これで同じ敵の二重出現を防ぐ。
                if (!enemy || !enemy.IsDead || enemy.gameObject.activeSelf) continue;
                if (Vector2.Distance(player.position, slot.foot) < _balance.safeRadius) continue;
                if (_balance.respawn == RespawnRule.Offscreen &&
                    GeometryUtility.TestPlanesAABB(planes, new Bounds(slot.foot, Vector3.one))) continue;

                slot.asleep = false;
                slot.landing = Time.time + 1f;
                Vector2 position = Prepare(enemy, slot);
                // 倒されている間に停止・再開があっても、今の進行状態に合わせる。
                SetMoving(enemy, _playing);
                enemy.gameObject.SetActive(true);
                ResetBody(enemy, position);
                Respawned++;
            }
        }

        /// <summary>出した敵をすべて消し、地点を空きに戻す。</summary>
        public void Clear()
        {
            foreach (var slot in _slots)
                if (slot.point && slot.point.Occupant == slot.enemy) slot.point.Occupant = null;
            _slots.Clear();
            if (_root) Object.Destroy(_root.gameObject);
            _root = null;
        }

        private EnemyData Spawn(Slot slot, ComboManager combo, Transform player, GameManager game)
        {
            var prefab = slot.prefab;
            var enemy = Object.Instantiate(prefab, slot.foot, Quaternion.identity, _root);
            enemy.name = $"{prefab.name} ({slot.kind})";
            enemy.Combo = combo;
            Vector2 position = Prepare(enemy, slot);
            ResetBody(enemy, position);

            // 射撃は Prefab に付いている EnemyShooting をそのまま使う。ここで足さないので二重発射にならない。
            // プレイヤーと進行の参照だけは実行時にしか分からないので、生成時に1回だけ渡す。
            foreach (var shooting in enemy.GetComponentsInChildren<EnemyShooting>(true))
            {
                if (!shooting.GetComponent<LineRenderer>())
                {
                    Debug.LogWarning($"EnemySpawner: {prefab.name} の EnemyShooting に LineRenderer がないため射撃を止めます。", prefab);
                    shooting.enabled = false;
                    continue;
                }
                if (player) shooting.Configure(shooting.bulletPrefab, player, game, null);
            }
            return enemy;
        }

        /// <summary>位置・向き・重力・ステータスを初期状態にする。根の置き場所を返す。</summary>
        private Vector2 Prepare(EnemyData enemy, Slot slot)
        {
            enemy.GetComponent<EnemyMovement>().SetGravityEnum(slot.gravity);

            // 足元基準: 地点は足元なので、根は「上」へ PivotHeight だけずらした所に置く。
            float pivot = enemy.TryGetComponent<EnemyBody>(out var body) ? body.PivotHeight : 0f;
            Vector2 position = slot.foot + EnemySpawnPoint.UpOf(slot.gravity) * pivot;
            enemy.transform.position = new Vector3(position.x, position.y, enemy.transform.position.z);

            // EnemyInitialized は速度と状態を「初期値」の欄に戻す。既存の敵 Prefab は初期値の欄が
            // 停止・速度10のままなので、実際に使われている「現在値」の欄を Prefab から取り直す。
            enemy.EnemyInitialized();
            enemy.SetCurrentSpeed(slot.prefab.CurrentSpeed);
            enemy.SetCurrentState(slot.prefab.CurrentEnemyState);
            enemy.ConfigureReward(_balance.Current.enemyReward, _balance.enemyDrops);
            // EnemyMovement は根の SpriteRenderer.flipX を歩く向きとして使う。
            if (enemy.TryGetComponent<SpriteRenderer>(out var direction))
                direction.flipX = slot.flip;
            return position;
        }

        private static void ResetBody(EnemyData enemy, Vector2 position)
        {
            var body = enemy.GetComponent<Rigidbody2D>();
            body.position = position;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
        }

        /// <summary>Prefab が正しく、この難易度で割合が 0 より大きい行だけを返す。同じ種別が2行あれば最初の行を使う。</summary>
        private static List<EnemySpawnSettings.Entry> UsableEntries(EnemySpawnSettings settings, DifficultySettings difficulty)
        {
            var result = new List<EnemySpawnSettings.Entry>();
            var seen = new HashSet<EnemyKind>();
            foreach (var entry in settings.entries)
            {
                if (entry == null || !EnemyKindAllocation.IsUsable(difficulty.WeightOf(entry.kind))) continue;
                if (!entry.prefab)
                {
                    Debug.LogWarning($"EnemySpawner: {entry.kind} の Prefab が未設定です。", settings);
                    continue;
                }
                if (!entry.prefab.GetComponent<EnemyMovement>() || !entry.prefab.GetComponent<Rigidbody2D>())
                {
                    Debug.LogWarning($"EnemySpawner: {entry.prefab.name} に EnemyMovement か Rigidbody2D がありません。", entry.prefab);
                    continue;
                }
                if (!seen.Add(entry.kind))
                {
                    Debug.LogWarning($"EnemySpawner: {entry.kind} が2回以上設定されています。最初の行だけ使います。", settings);
                    continue;
                }
                result.Add(entry);
            }
            return result;
        }

        /// <summary>使える地点を集める。安全圏・無効・使用中・近すぎる地点は除く。</summary>
        private List<EnemySpawnPoint> CollectPoints(MapGenerator map, Vector2 start, float minSpacing, float safeRadius)
        {
            var result = new List<EnemySpawnPoint>();
            // 非アクティブな地点は GetComponentsInChildren に入らない＝使わない。
            foreach (var point in map.GetComponentsInChildren<EnemySpawnPoint>())
            {
                Vector2 foot = point.Foot;
                if (!point.enabled || point.Occupant || !float.IsFinite(foot.x) || !float.IsFinite(foot.y))
                {
                    Rejected++;
                    continue;
                }
                if (Vector2.Distance(start, foot) < safeRadius)
                {
                    Excluded++;
                    continue;
                }
                if (IsTooClose(foot, result, minSpacing))
                {
                    Rejected++;
                    continue;
                }
                result.Add(point);
            }
            return result;
        }

        private static bool IsTooClose(Vector2 foot, List<EnemySpawnPoint> accepted, float minSpacing)
        {
            foreach (var other in accepted)
                if (Vector2.Distance(foot, other.Foot) < minSpacing) return true;
            return false;
        }
    }
}
