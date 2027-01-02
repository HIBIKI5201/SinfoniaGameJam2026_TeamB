using System.Collections.Generic;
using UnityEngine;
using Yamamoto.EnemySpawn;
using Yamamoto.Player;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸が呼び出した本物の敵（大人と子供のスケルトン）の生成と片付け。
    /// 敵の動き、HP、魂、コンボは、本編と同じPrefabのものをそのまま使う。
    /// 絵だけの子供（反撃や壁の演出）は、ここでは数えない。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraSummons : MonoBehaviour
    {
        [Header("本編と同じ敵のPrefab")]
        [SerializeField] private EnemyData _adultPrefab;
        [SerializeField] private EnemyData _childPrefab;
        [Header("上限")]
        [SerializeField, Min(0), Tooltip("大人の数。生まれる前の欠片も含める")] private int _adultLimit = 20;
        [SerializeField, Min(0), Tooltip("子供の数。飛んでいる途中も含める")] private int _childLimit = 40;
        [Header("遠くに置いていかれた敵")]
        [SerializeField, Min(0.1f), Tooltip("神の目で見える範囲の外に、続けてこの秒数いると消える。魂は出ない")] private float _awaySeconds = 10f;

        [Header("撃破の後に眠るとき")]
        [SerializeField, Min(0f), Tooltip("次の1体が崩れ始めるまでの秒数")] private float _restInterval = 0.18f;
        [SerializeField, Min(0.1f), Tooltip("全員が崩れ始めるまでの秒数の上限")] private float _restLimit = 1.6f;
        [SerializeField, Min(0f), Tooltip("崩れ始めてから魂になるまでの秒数。死亡アニメの長さに合わせる")] private float _deathSeconds = 2.5f;

        private sealed class Summoned
        {
            public EnemyData Enemy;
            public Rigidbody2D Body;
            public SpriteRenderer Direction; // 根の絵。flipX が歩く向きになる
            public float Away;               // 続けて範囲の外にいる秒数
        }

        private readonly List<Summoned> _adults = new List<Summoned>();
        private readonly List<Summoned> _children = new List<Summoned>();
        private readonly List<NakigaraShard> _shards = new List<NakigaraShard>();
        private readonly List<EnemyData> _waiting = new List<EnemyData>(); // 撃破の後、眠る順番を待つ敵
        private readonly List<Fallen> _fallen = new List<Fallen>();       // 崩れている途中の敵
        private float _restEvery, _restClock;
        private NakigaraBrain _boss;

        private sealed class Fallen
        {
            public Vector2 Point;
            public float Left; // 魂になるまでの秒数
        }

        /// <summary>生きている大人の数。</summary>
        public int Adults => Count(_adults);
        /// <summary>生きている子供の数。飛んでいる途中も含む。</summary>
        public int Children => Count(_children);
        /// <summary>大人が生まれる前の欠片の数。</summary>
        public int Shards => _shards.Count;
        /// <summary>あと何体の大人を呼べるか。</summary>
        public int AdultRoom => Mathf.Max(0, _adultLimit - Adults - Shards);
        /// <summary>あと何体の子供を呼べるか。</summary>
        public int ChildRoom => Mathf.Max(0, _childLimit - Children);
        /// <summary>遠くに離れて消えた数。検証用。</summary>
        public int Left { get; private set; }

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            GetComponent<BossBattle>().StateChanged += OnStateChanged;
        }

        // 壊された敵は次の Update で一覧から外れる。それまでの間も数えない。
        private static int Count(List<Summoned> list)
        {
            int count = 0;
            foreach (var one in list)
                if (one.Enemy != null && !one.Enemy.IsDead) count++;
            return count;
        }

        // やり直しでは全部片付ける。撃破と撤退では敵を残し、これから生まれる欠片だけを砕く。
        private void OnStateChanged(BossState state)
        {
            if (state == BossState.Fighting) return;
            foreach (var shard in _shards)
            {
                if (state.IsOver()) _boss.Effects.Chips(shard.transform.position, 8);
                Destroy(shard.gameObject);
            }
            _shards.Clear();
            if (state.IsOver())
            {
                foreach (var one in _adults) Calm(one);
                foreach (var one in _children) Calm(one);
                return;
            }
            Clear(_adults);
            Clear(_children);
            _waiting.Clear();
            _fallen.Clear();
            Left = 0;
        }

        private static void Clear(List<Summoned> list)
        {
            foreach (var one in list)
                if (one.Enemy != null) Destroy(one.Enemy.gameObject);
            list.Clear();
        }

        /// <summary>
        /// 撃破の後、残った敵を少しずつ間をあけて眠らせる。1体ずつ自分の死亡アニメで崩れ、終わってから魂になる。
        /// 報酬もコンボもない。
        /// </summary>
        public void LayToRest()
        {
            foreach (var one in _adults) _waiting.Add(one.Enemy);
            foreach (var one in _children) _waiting.Add(one.Enemy);
            // シスターに近い敵から順に。
            _waiting.Sort((a, b) => DistanceOf(a).CompareTo(DistanceOf(b)));
            _restEvery = Mathf.Min(_restInterval, _restLimit / Mathf.Max(1, _waiting.Count));
            _restClock = 0f;
        }

        private float DistanceOf(EnemyData enemy) => Vector2.Distance(enemy.transform.position, _boss.Sister);

        /// <summary>眠る順番を待っているか、崩れている途中の敵がいるか。</summary>
        public bool IsLayingToRest => _waiting.Count > 0 || _fallen.Count > 0;

        private void StepRest(float dt)
        {
            for (int i = _fallen.Count - 1; i >= 0; i--)
            {
                Fallen one = _fallen[i];
                one.Left -= dt;
                if (one.Left > 0f) continue;
                _fallen.RemoveAt(i);
                if (SoulSpawner.Instance != null) SoulSpawner.Instance.SpawnSoulsObjectPool(one.Point, 0, 1);
            }
            _restClock -= dt;
            if (_waiting.Count == 0 || _restClock > 0f) return;
            _restClock = _restEvery;
            EnemyData enemy = _waiting[0];
            _waiting.RemoveAt(0);
            _fallen.Add(new Fallen { Point = enemy.transform.position, Left = _deathSeconds });
            enemy.Combo = null;
            enemy.SetSoulCount(0);
            enemy.Death(1f); // 死亡アニメは EnemyVisual が、通常の撃破と同じように見せる
        }

        // 歩くのをやめ、シスターに触れても何も起きないようにする。
        private void Calm(Summoned one)
        {
            if (one.Enemy == null) return;
            one.Enemy.SetCurrentState(EnemyData.EnemyState.DisActive);
            foreach (var part in one.Enemy.GetComponentsInChildren<Collider2D>())
                part.excludeLayers |= 1 << _boss.SisterLayer;
        }

        /// <summary>大人になる欠片を1つ飛ばす。上限なら何もせずfalse。</summary>
        public bool DropShard(NakigaraShard shard, Vector2 from, Vector2 velocity)
        {
            if (AdultRoom <= 0) return false;
            NakigaraShard made = Instantiate(shard);
            _shards.Add(made);
            made.Launch(_boss, from, velocity);
            return true;
        }

        /// <summary>足元の場所と、足元から頭への向きを決めて、大人を1体立たせる。</summary>
        public EnemyData SpawnAdult(Vector2 foot, Vector2 up, bool flip) =>
            Spawn(_adultPrefab, _adults, foot, up, flip).Enemy;

        /// <summary>子供を1体、point から velocity の速さで飛ばす。上限なら何もせずfalse。</summary>
        public bool ThrowChild(Vector2 point, Vector2 velocity, float spin)
        {
            if (ChildRoom <= 0) return false;
            Summoned one = Spawn(_childPrefab, _children, point, Vector2.up, velocity.x < 0f);
            one.Enemy.gameObject.AddComponent<NakigaraFlyingChild>().Launch(_boss, point, velocity, spin);
            return true;
        }

        // 初期化の順番は、本編の EnemySpawner と同じ。
        private Summoned Spawn(EnemyData prefab, List<Summoned> list, Vector2 foot, Vector2 up, bool flip)
        {
            EnemyData enemy = Instantiate(prefab, foot, Quaternion.identity);
            enemy.name = $"{prefab.name}（召喚）";
            enemy.Combo = _boss.Combo;
            enemy.GetComponent<EnemyMovement>().SetGravityEnum(GravityOf(-up));
            Vector2 position = foot + up * enemy.GetComponent<EnemyBody>().PivotHeight;
            enemy.transform.position = position;
            enemy.EnemyInitialized();
            enemy.SetCurrentSpeed(prefab.CurrentSpeed);
            enemy.SetCurrentState(prefab.CurrentEnemyState);
            Reward(enemy);
            var one = new Summoned
            {
                Enemy = enemy,
                Body = enemy.GetComponent<Rigidbody2D>(),
                Direction = enemy.GetComponent<SpriteRenderer>()
            };
            one.Direction.flipX = flip;
            one.Body.position = position;
            one.Body.linearVelocity = Vector2.zero;
            list.Add(one);
            return one;
        }

        /// <summary>倒したときの魂を、本編の敵1体と同じにする。</summary>
        internal void Reward(EnemyData enemy)
        {
            if (_boss.Balance != null)
                enemy.ConfigureReward(_boss.Balance.Current.enemyReward, _boss.Balance.enemyDrops);
        }

        /// <summary>重力の向きに一番近い、上下左右の名前。</summary>
        internal static EnemyMovement.GravityDirectionName GravityOf(Vector2 gravity)
        {
            if (Mathf.Abs(gravity.x) > Mathf.Abs(gravity.y))
                return gravity.x > 0f ? EnemyMovement.GravityDirectionName.Right : EnemyMovement.GravityDirectionName.Left;
            return gravity.y > 0f ? EnemyMovement.GravityDirectionName.Up : EnemyMovement.GravityDirectionName.Down;
        }

        private void Update()
        {
            float dt = _boss.Delta;
            if (dt > 0f)
            {
                for (int i = _shards.Count - 1; i >= 0; i--)
                {
                    NakigaraShard shard = _shards[i];
                    shard.Move(dt);
                    if (!shard.IsOver) continue;
                    _shards.RemoveAt(i);
                    Destroy(shard.gameObject);
                }
            }
            CheckAway(_adults);
            CheckAway(_children);
            if (_waiting.Count > 0 || _fallen.Count > 0) StepRest(Time.deltaTime);
        }

        private void CheckAway(List<Summoned> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Summoned one = list[i];
                if (one.Enemy.IsDead)
                {
                    Remove(list, i);
                    continue;
                }
                if (_boss.Battle.State != BossState.Fighting) continue; // 撃破の後は、その場に残す
                one.Away = _boss.IsInEyeView(one.Enemy.transform.position) ? 0f : one.Away + Time.deltaTime;
                if (one.Away < _awaySeconds) continue;
                Left++;
                Remove(list, i);
            }
        }

        // 撃破の通知を通さずに消すので、魂もコンボも出ない。
        private static void Remove(List<Summoned> list, int index)
        {
            Destroy(list[index].Enemy.gameObject);
            list.RemoveAt(index);
        }

        private void FixedUpdate()
        {
            if (!_boss.Battle.State.IsOver()) return;
            foreach (var one in _adults) LookAtBoss(one);
            foreach (var one in _children) LookAtBoss(one);
        }

        private void LookAtBoss(Summoned one)
        {
            var movement = one.Enemy.GetComponent<EnemyMovement>();
            if (!movement.enabled) return; // まだ飛んでいる子供。着地してから向く
            Vector2 down = movement.GravityCurrent, way = _boss.Motion.Position - (Vector2)one.Enemy.transform.position;
            one.Body.linearVelocity = down * Vector2.Dot(one.Body.linearVelocity, down); // 横に滑らない
            // flipX は、床と天井では左、壁では下を向く印。
            one.Direction.flipX = Mathf.Abs(down.y) > 0.5f ? way.x < 0f : way.y < 0f;
        }
    }
}
