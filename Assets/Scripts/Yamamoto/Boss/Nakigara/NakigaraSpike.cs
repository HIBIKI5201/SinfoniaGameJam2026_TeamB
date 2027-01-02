using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 骨のトゲ1本。飛ぶ、石に刺さる、抜けて落ちる、の全部を同じ物で行う。
    /// 刺さったトゲは、撃つなどしてヒビを入れ、露出した端の向きに重力を合わせると抜ける。
    /// 毎フレームの処理と、砕けた後の片付けは NakigaraSpikes が行う。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyData), typeof(PolygonCollider2D), typeof(Rigidbody2D))] // 重なりを調べるのに Rigidbody2D が要る（Kinematic）
    public sealed class NakigaraSpike : MonoBehaviour
    {
        public enum Step { Forming, Fly, Stuck, Fall, Gone }

        private const float ShotHP = 1000f; // 弾が当たったことを知るためだけのHP。減っても倒れない

        [SerializeField] private SpriteRenderer _picture;
        [SerializeField] private Sprite _whole;
        [SerializeField] private Sprite _broken;
        [SerializeField, Tooltip("ヒビから漏れる瘴気")] private ParticleSystem _leak;
        [Header("形（ユニット）")]
        [SerializeField, Tooltip("長さと太さ。判定はひし形")] private Vector2 _size = new Vector2(1.8f, 0.4f);
        [SerializeField, Min(0f), Tooltip("石に埋まる長さ")] private float _buried = 0.45f;
        [Header("速さ（ユニット、秒）")]
        [SerializeField, Min(0.1f), Tooltip("投げたときの速さ")] private float _speed = 12f;
        [SerializeField, Min(0.1f), Tooltip("抜けて落ちるときの加速")] private float _fallAcceleration = 16f;
        [SerializeField, Min(0.1f), Tooltip("落ちる速さの上限")] private float _fallSpeed = 12f;
        [SerializeField, Min(0.5f), Tooltip("何にも当たらないとき、消えるまでの秒数")] private float _maxSeconds = 6f;
        [Header("ヒビ")]
        [SerializeField, Min(1), Tooltip("聖靴なら何発でヒビが入るか。ロザリオは1発")] private int _bootShots = 3;

        public Step State { get; private set; }
        public bool Cracked { get; private set; }
        public Vector2 Center { get; private set; }
        /// <summary>先端の向き。刺さっている間は、露出した端の向き。</summary>
        public Vector2 Way { get; private set; }
        public Vector2 Tip => Center + Way * (_size.x * 0.5f);
        public Vector2 Velocity { get; private set; }
        public IReadOnlyList<Vector2> Shape => _corners;
        public SpriteRenderer Picture => _picture;

        private static readonly ContactFilter2D Everything = new ContactFilter2D { useTriggers = true };
        private readonly Vector2[] _corners = new Vector2[4];
        private readonly List<Collider2D> _touched = new List<Collider2D>();
        private EnemyData _data;
        private PolygonCollider2D _collider;
        private NakigaraBrain _boss;
        private NakigaraBlow _blow;
        private float _seconds;
        private int _shots;

        /// <summary>作った直後に1回呼ぶ。投げるまでは当たらない。</summary>
        internal void Prepare(NakigaraBrain boss, Vector2 center, Vector2 way)
        {
            _boss = boss;
            _data = GetComponent<EnemyData>();
            _data.ConfigureHP(ShotHP);
            _data.SetSoulCount(0);
            _data.Damaged += OnShot;
            _data.enabled = false; // 弾は、有効な EnemyData にだけ当たる
            _collider = GetComponent<PolygonCollider2D>();
            NakigaraShape.Diamond(_corners, Vector2.zero, Vector2.right, _size);
            _collider.SetPath(0, _corners);
            _picture.sprite = _whole;
            Place(center, way);
        }

        /// <summary>現れる途中の大きさ。0から1。</summary>
        internal void Grow(float rate) => _picture.transform.localScale = Vector3.one * rate;

        internal void Launch()
        {
            Grow(1f);
            _blow = new NakigaraBlow(); // 1回飛ぶ間に当たるのは1回だけ
            State = Step.Fly;
            if (_boss.IsWall(Center)) Shatter();
        }

        /// <summary>投げる前に腕が壊れたときなど、砕けずに消える。</summary>
        internal void Vanish() => State = Step.Gone;

        private void Place(Vector2 center, Vector2 way)
        {
            Center = center;
            Way = way;
            NakigaraShape.Diamond(_corners, center, way, _size);
            transform.SetPositionAndRotation(center, Quaternion.FromToRotation(Vector3.right, way));
        }

        internal void Move(float dt)
        {
            if (State == Step.Fly) Fly(dt);
            else if (State == Step.Stuck) Stay();
            else if (State == Step.Fall) Fall(dt);
        }

        // 重力が変わっても、まっすぐ飛び続ける。
        private void Fly(float dt)
        {
            float move = _speed * dt, half = _size.x * 0.5f;
            bool lands = _boss.FindWall(Center, Way, half + move, out Vector2 point, out Vector2 normal);
            Place(lands ? point - Way * half : Center + Way * move, Way);
            _boss.HitShape(_blow, _corners, Center, Way);
            _seconds += dt;
            if (lands) Stick(point, normal);
            else if (_seconds > _maxSeconds || _boss.IsWall(Center)) Shatter();
        }

        private void Stick(Vector2 point, Vector2 normal)
        {
            if (!HasRoom(point, normal))
            {
                Shatter();
                return;
            }
            Place(point + normal * (_size.x * 0.5f - _buried), normal);
            if (_boss.Spikes.IsTaken(this))
            {
                Shatter();
                return;
            }
            State = Step.Stuck;
            _data.enabled = true;
            _boss.Spikes.OnStuck(this);
        }

        // 根元の両側まで平らな石で、露出する側が開いているか。角ではfalseになる。
        private bool HasRoom(Vector2 point, Vector2 normal)
        {
            var side = new Vector2(-normal.y, normal.x);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 root = point + side * (i * 0.3f);
                if (!_boss.IsWall(root - normal * 0.15f) || _boss.IsWall(root + normal * 0.15f)) return false;
            }
            float exposed = _size.x - _buried;
            return !_boss.IsWall(point + normal * (exposed * 0.5f)) && !_boss.IsWall(point + normal * exposed);
        }

        // 刺さっている間は、ヒビがあってもなくても触れると危ない。
        private void Stay()
        {
            _boss.HitShape(new NakigaraBlow(), _corners, Center, _boss.Sister - Center);
            // 回転の途中で一瞬だけ向きが合うのは数えない。回り終わった重力で決める。
            if (!Cracked || _boss.IsTurning || Vector2.Dot(_boss.Gravity, Way) < 0.99f) return;
            State = Step.Fall;
            Velocity = Vector2.zero;
            _seconds = 0f;
        }

        // シスターには当たらない。途中で重力が変わると曲がり、先端はいつも進む向きを向く。
        private void Fall(float dt)
        {
            Velocity = Vector2.ClampMagnitude(Velocity + _boss.Gravity * (_fallAcceleration * dt), _fallSpeed);
            float move = Velocity.magnitude * dt;
            if (move <= 0f) return;
            Vector2 way = Velocity.normalized;
            bool lands = _boss.FindWall(Center, way, _size.x * 0.5f + move, out Vector2 point, out _);
            Place(lands ? point - way * (_size.x * 0.5f) : Center + way * move, way);

            EnemyData enemy = FindEnemy();
            _seconds += dt;
            if (enemy != null)
            {
                Shatter();
                // ボスの頭や腕なら反撃になり、子供スケルトンの壁なら一撃で壊す。召喚された敵なら、トゲが砕けるだけ。
                if (enemy.TryGetComponent<BossPart>(out var part)) _boss.Counter.Strike(part, Tip);
                if (enemy.TryGetComponent<NakigaraWall>(out var wall)) _boss.Walls.Break(wall);
            }
            else if (lands || _seconds > _maxSeconds || _boss.IsWall(Center)) Shatter();
        }

        // 重なっている敵のうち、先端に一番近いもの。ほかのトゲは数えない。
        private EnemyData FindEnemy()
        {
            _collider.Overlap(Center, transform.eulerAngles.z, Everything, _touched);
            EnemyData nearest = null;
            float best = float.PositiveInfinity;
            foreach (var other in _touched)
            {
                var enemy = other.GetComponentInParent<EnemyData>();
                if (enemy == null || enemy.IsDead || enemy.TryGetComponent<NakigaraSpike>(out _)) continue;
                float distance = Vector2.Distance(other.ClosestPoint(Tip), Tip);
                if (distance >= best) continue;
                best = distance;
                nearest = enemy;
            }
            return nearest;
        }

        // 弾の種類は、減ったHPで見分ける。ロザリオは聖靴よりずっと強い。
        private void OnShot()
        {
            float power = ShotHP - _data.CurrentHP;
            _data.ConfigureHP(ShotHP);
            _shots++;
            if (_boss.IsRosary(power) || _shots >= _bootShots) Crack();
        }

        /// <summary>ヒビを入れる。この後は弾が通り抜ける。</summary>
        internal void Crack()
        {
            if (Cracked || State != Step.Stuck) return;
            Cracked = true;
            _data.enabled = false;
            _picture.sprite = _broken;
            _leak.Play();
            _boss.Spikes.OnCracked(this);
        }

        internal void Shatter()
        {
            if (State == Step.Gone) return;
            State = Step.Gone;
            _data.enabled = false;
            _boss.Spikes.OnShattered(this);
        }
    }
}
