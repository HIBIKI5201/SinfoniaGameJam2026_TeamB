using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// ちびゲロ。頭を右から左へ傾けながら、子供スケルトンを扇形に吐き出す。
    /// シスターがボスの下の方にいて、子供の数に空きがあるときだけ選ぶ。
    /// 出てきた子供は、本編と同じ本物の敵になる。
    /// </summary>
    [RequireComponent(typeof(NakigaraSummons))]
    public sealed class NakigaraVomit : NakigaraAttack
    {
        [Header("選ぶ条件")]
        [SerializeField, Range(0f, 180f), Tooltip("ボスの真下から左右にこの角度まで（度）")] private float _angle = 60f;
        [Header("人数（最小と最大）")]
        [SerializeField] private Vector2Int _count = new Vector2Int(5, 7);
        [SerializeField, Tooltip("やさしい難易度での人数")] private Vector2Int _easyCount = new Vector2Int(3, 5);
        [Header("吐き出し方")]
        [SerializeField, Min(0.01f), Tooltip("1人ずつの間隔（秒）")] private float _interval = 0.1f;
        [SerializeField, Tooltip("速さの最小と最大（ユニット、毎秒）")] private Vector2 _speed = new Vector2(9f, 12f);
        [SerializeField, Min(0f), Tooltip("向きのばらつき（度）")] private float _spread = 5f;
        [SerializeField, Min(0f), Tooltip("頭を左右に傾ける角度（度）")] private float _lean = 22f;
        [Header("飛んでいる子供")]
        [SerializeField, Tooltip("FTTGRの Skeleton.png の SkeletonAttack3（Attack.anim の0.25秒、4コマ目）")] private Sprite _flySprite;
        [SerializeField, Min(0f), Tooltip("回る速さ（度、毎秒）")] private float _spin = 540f;
        [SerializeField, Min(0.1f), Tooltip("落ちるときの加速")] private float _acceleration = 16f;
        [SerializeField, Min(0.1f), Tooltip("速さの上限")] private float _maxSpeed = 14f;
        [SerializeField, Range(0f, 1f), Tooltip("壁で跳ね返る強さ")] private float _bounce = 0.4f;
        [SerializeField, Min(0f), Tooltip("飛び出してから、触れても安全な秒数")] private float _safeSeconds = 0.15f;
        [Header("予兆で口の奥に見える子供")]
        [SerializeField] private Sprite _peekSprite;
        [SerializeField, Min(0.01f), Tooltip("絵の大きさ")] private float _peekScale = 0.176f;
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("頭が震え始めたとき")] private AudioGroup _shakeSe;
        [SerializeField, Tooltip("1人吐き出すごと")] private AudioGroup _spitSe;

        internal Sprite FlySprite => _flySprite;
        internal float Acceleration => _acceleration;
        internal float MaxSpeed => _maxSpeed;
        internal float Bounce => _bounce;
        internal float SafeSeconds => _safeSeconds;
        /// <summary>この回で吐き出す人数と、もう出した人数。</summary>
        public int Planned { get; private set; }
        public int Thrown { get; private set; }

        private SpriteRenderer _peek;

        private void Start()
        {
            _peek = new GameObject("口の奥の子供スケルトン").AddComponent<SpriteRenderer>();
            _peek.sprite = _peekSprite;
            _peek.sortingOrder = 14;
            _peek.transform.localScale = Vector3.one * _peekScale;
            _peek.enabled = false;
        }

        private Vector2Int CountOf(NakigaraBrain boss) => boss.IsEasy ? _easyCount : _count;

        // 一番少ない人数を出せる空きがないと選ばない。
        public override bool IsUsable(NakigaraBrain boss) =>
            base.IsUsable(boss) && boss.Summons.ChildRoom >= CountOf(boss).x;

        // シスターが口の下の範囲にいて、口が石の中にならない場所だけ。
        protected override bool IsClear(NakigaraBrain boss, Vector2 head) =>
            Vector2.Angle(-boss.Motion.FaceUp, boss.Sister - head) <= _angle && !boss.IsWall(boss.Pose.MouthAt(head));

        public override void Aim(NakigaraBrain boss)
        {
            Vector2Int count = CountOf(boss);
            Planned = Mathf.Min(Random.Range(count.x, count.y + 1), boss.Summons.ChildRoom);
            Thrown = 0;
            boss.Pose.Leak.Play();
            EnemyAudio.Play(_shakeSe);
        }

        private Vector2 Mouth(NakigaraBrain boss) => boss.Pose.MouthAt(boss.Motion.Position);

        // 頭が震え、顎の隙間から瘴気が漏れ、口の奥に子供が見える。
        public override void Warn(NakigaraBrain boss, float rate)
        {
            float shake = Mathf.Sin(Time.time * 60f);
            boss.Motion.Place(NakigaraParts.Head, boss.Motion.HoldPoint + boss.Motion.FaceRight * (shake * 0.05f * rate));
            boss.Pose.Tilt = Mathf.Lerp(0f, -_lean, rate * 2f - 1f) + shake * 2.5f;
            boss.Pose.Jaw = Mathf.Lerp(0f, 0.5f, rate);
            boss.Pose.Leak.transform.position = Mouth(boss);
            _peek.enabled = rate > 0.35f;
            _peek.transform.SetPositionAndRotation(Mouth(boss) + boss.Motion.FaceRight * (shake * 0.04f),
                Quaternion.Euler(0f, 0f, boss.Motion.Angle));
            _peek.color = Color.Lerp(new Color(0.3f, 0.2f, 0.4f, 0f), new Color(0.75f, 0.65f, 0.85f, 1f), rate * 2f - 0.7f);
        }

        public override bool IsBlocked(NakigaraBrain boss) => boss.IsWall(Mouth(boss));

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            boss.Pose.Jaw = 1f;
            _peek.enabled = false;
            // ボスから見て、右 → 上 → 左 の順に等分する。頭も同じ向きに傾いていく。
            float last = Mathf.Max(1, Planned - 1);
            boss.Pose.Tilt = Mathf.Lerp(-_lean, _lean, elapsed / (_interval * last));
            boss.Pose.Leak.transform.position = Mouth(boss);
            while (Thrown < Planned && elapsed >= Thrown * _interval)
            {
                float angle = 180f * Thrown / last + Random.Range(-_spread, _spread);
                Vector2 way = Quaternion.Euler(0f, 0f, boss.Motion.Angle + angle) * Vector3.right;
                boss.Summons.ThrowChild(Mouth(boss), way * Random.Range(_speed.x, _speed.y), _spin * (angle < 90f ? -1f : 1f));
                boss.Effects.Puff(Mouth(boss), 5);
                EnemyAudio.Play(_spitSe);
                Thrown++;
            }
            return Thrown >= Planned;
        }

        // 吐き疲れて、顎が開いたまま頭が垂れる。
        public override void Recover(NakigaraBrain boss, float rate)
        {
            float down = Mathf.Sin(rate * Mathf.PI);
            if (rate > 0.5f) boss.Pose.Leak.Stop();
            boss.Pose.Leak.transform.position = Mouth(boss);
            boss.Pose.Jaw = 0.6f * (1f - rate);
            boss.Pose.Tilt = _lean * (1f - rate);
            boss.Pose.Drop = 0.35f * down;
        }

        public override void Finish()
        {
            base.Finish();
            if (_peek != null) _peek.enabled = false;
        }

        private void OnDestroy()
        {
            if (_peek != null) Destroy(_peek.gameObject);
        }
    }
}
