using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 出ている子供スケルトンの壁を全部まとめて受け持つ。伸ばす、完成を待つ、壊す、片付けるの4つを行う。
    /// 撃破では完成した壁を残し、やり直しでは全部消す。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraWalls : MonoBehaviour
    {
        [SerializeField, Min(1), Tooltip("同時に出せる枚数")] private int _limit = 2;
        [SerializeField, Min(1f)] private float _hp = 15f;
        [SerializeField, Min(0.1f), Tooltip("壁の厚さ（ユニット）")] private float _thickness = 1f;
        [SerializeField, Min(0.01f), Tooltip("両側から伸びて中央でつながるまでの秒数")] private float _growSeconds = 0.5f;
        [Header("見た目")]
        [SerializeField, Tooltip("壁の下地。横向きに繰り返す絵を入れる。空なら仮の絵を並べる")] private Sprite _picture;
        [SerializeField, Tooltip("下地の上に並べる子供の姿勢の一覧")] private NakigaraWallCrowd _crowd;
        [SerializeField, Tooltip("並べる子供の絵。姿勢の一覧の番号は、この並び順を指す。下地が空のときの仮の絵にも使う")] private Sprite[] _temporarySprites;
        [SerializeField, Min(0.01f), Tooltip("仮の絵の大きさ")] private float _temporaryScale = 0.176f;
        [Header("壊れたとき")]
        [SerializeField, Tooltip("離れる子供の人数の最小と最大。絵だけで、魂は全員で子供1体分")] private Vector2Int _leaves = new Vector2Int(3, 5);
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("伸び始めたとき")] private AudioGroup _growSe;
        [SerializeField, Tooltip("つながったとき")] private AudioGroup _closeSe;
        [SerializeField, Tooltip("壊れたとき")] private AudioGroup _breakSe;

        internal float HP => _hp;
        internal float Thickness => _thickness;
        internal Sprite Picture => _picture;
        internal NakigaraWallCrowd Crowd => _crowd;
        internal Sprite[] TemporarySprites => _temporarySprites;
        internal float TemporaryScale => _temporaryScale;
        public float GrowSeconds => _growSeconds;
        public IReadOnlyList<NakigaraWall> All => _walls;
        /// <summary>もう1枚出せるか。</summary>
        public bool HasRoom => _walls.Count < _limit;
        /// <summary>やり直してから壊れた枚数と、最後に出た魂の合計。検証用。</summary>
        public int Broken { get; private set; }
        public int LastReward { get; private set; }

        private readonly List<NakigaraWall> _walls = new List<NakigaraWall>();
        private readonly Dictionary<NakigaraWall, float> _ages = new Dictionary<NakigaraWall, float>(); // 伸びている途中の壁
        private NakigaraBrain _boss;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            GetComponent<BossBattle>().StateChanged += OnStateChanged;
        }

        private void OnEnable() => EnemyData.Died += OnDied;
        private void OnDisable() => EnemyData.Died -= OnDied;

        private void OnStateChanged(BossState state)
        {
            if (state == BossState.Fighting) return;
            for (int i = _walls.Count - 1; i >= 0; i--)
                if (state == BossState.Waiting || !_walls[i].IsSolid) Remove(_walls[i]);
            if (state == BossState.Waiting) Broken = LastReward = 0;
        }

        private void Remove(NakigaraWall wall)
        {
            _walls.Remove(wall);
            _ages.Remove(wall);
            Destroy(wall.gameObject);
        }

        /// <summary>壁を伸ばし始める。この後は、技が終わっても最後まで進む。</summary>
        public void Build(NakigaraWallSpot spot)
        {
            var wall = new GameObject("子供スケルトンの壁", typeof(NakigaraWall));
            wall.layer = _boss.Battle.Body.gameObject.layer; // 敵と同じ層。敵の足元や正面を調べる線の邪魔をしない
            var made = wall.GetComponent<NakigaraWall>();
            made.Prepare(this, spot, _boss);
            _walls.Add(made);
            _ages.Add(made, 0f);
            EnemyAudio.Play(_growSe);
        }

        private void Update()
        {
            float dt = _boss.Delta;
            if (dt <= 0f) return;
            foreach (var wall in _walls)
            {
                if (wall.IsSolid) continue;
                float age = _ages[wall] += dt;
                // シスターが重なっている間は、つながる直前で待つ。
                bool ready = age >= _growSeconds && !wall.Covers(_boss.SisterCorners());
                if (!ready)
                {
                    wall.Grow(Mathf.Min(0.9f, age / _growSeconds));
                    continue;
                }
                wall.Solidify(_boss.TerrainLayer);
                EnemyAudio.Play(_closeSe);
            }
        }

        /// <summary>その点が、完成した壁の中か。</summary>
        public bool Contains(Vector2 point)
        {
            foreach (var wall in _walls)
                if (wall.IsSolid && wall.Touches(point, 0f)) return true;
            return false;
        }

        /// <summary>もうある壁や、伸びている途中の壁と重なるか。</summary>
        public bool IsTaken(NakigaraWallSpot spot)
        {
            foreach (var wall in _walls)
                for (int i = 0; i <= 8; i++)
                    if (wall.Touches(Vector2.Lerp(spot.from, spot.to, i / 8f), _thickness)) return true;
            return false;
        }

        /// <summary>顎、拳、口が from から to へ動いた間に触れた、完成した壁を一撃で壊す。</summary>
        public void Smash(Vector2 from, Vector2 to, float radius)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / (radius * 0.5f)));
            for (int i = _walls.Count - 1; i >= 0; i--)
            {
                NakigaraWall wall = _walls[i];
                if (!wall.IsSolid) continue;
                for (int step = 0; step <= steps; step++)
                {
                    if (!wall.Touches(Vector2.Lerp(from, to, step / (float)steps), radius)) continue;
                    Break(wall);
                    break;
                }
            }
        }

        /// <summary>残りのHPに関係なく壊す。</summary>
        public void Break(NakigaraWall wall) => wall.Data.TakeDamage(wall.Data.CurrentHP, 1f);

        /// <summary>撃破の後、残った壁をほどく。報酬もコンボもない。子供は1人ずつ崩れて魂になる。</summary>
        public void Dissolve()
        {
            for (int i = _walls.Count - 1; i >= 0; i--)
            {
                NakigaraWallSpot spot = _walls[i].Spot;
                _boss.Counter.LeaveWall(spot, Random.Range(_leaves.x, _leaves.y + 1), 0);
                _boss.Effects.Chips(spot.Center, 10);
                Remove(_walls[i]);
            }
        }

        // 倒れた通知は EnemyData 全体で1つなので、自分の壁かどうかを確かめて使う。
        private void OnDied(EnemyData enemy)
        {
            NakigaraWall wall = _walls.Find(w => w.Data == enemy);
            if (wall == null) return;
            Broken++;
            LastReward = _boss.Balance == null ? 0 : ComboManager.Reward(
                _boss.Balance.Current.enemyReward, _boss.Combo != null ? _boss.Combo.Multiplier : 1f);
            _boss.Counter.LeaveWall(wall.Spot, Random.Range(_leaves.x, _leaves.y + 1), LastReward);
            for (int i = 0; i <= 4; i++)
            {
                Vector2 point = Vector2.Lerp(wall.Spot.from, wall.Spot.to, i / 4f);
                _boss.Effects.Chips(point, 6);
                _boss.Effects.Puff(point, 4);
            }
            EnemyAudio.Play(_breakSe);
            Remove(wall);
        }
    }
}
