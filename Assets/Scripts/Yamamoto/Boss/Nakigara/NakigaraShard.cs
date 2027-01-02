using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸から飛び散った頭蓋骨の欠片。今の重力で落ちて一度だけ跳ね、落ち着くと瘴気が集まって大人スケルトンになる。
    /// 生まれる前に壊すと、大人1体分の魂になる。触れても危なくない。
    /// 毎フレームの処理と片付けは NakigaraSummons が行う。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyData), typeof(CircleCollider2D), typeof(Rigidbody2D))]
    public sealed class NakigaraShard : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _picture;
        [SerializeField, Tooltip("大人の死亡アニメのコマ。最後が頭蓋骨だけの絵。生まれるときは逆から出す")] private Sprite[] _deathSprites;
        [SerializeField, Min(1f)] private float _hp = 5f;
        [Header("動き（ユニット、秒）")]
        [SerializeField, Min(0.05f), Tooltip("頭蓋骨の半径。床や壁に当たる大きさ")] private float _radius = 0.15f;
        [SerializeField, Min(0.1f), Tooltip("落ちるときの加速")] private float _acceleration = 16f;
        [SerializeField, Min(0.1f), Tooltip("落ちる速さの上限")] private float _maxSpeed = 12f;
        [SerializeField, Range(0f, 1f), Tooltip("跳ね返ったときに残る速さの割合")] private float _bounce = 0.45f;
        [SerializeField, Min(1f), Tooltip("落ち着けないとき、消えるまでの秒数")] private float _maxSeconds = 12f;
        [Header("大人になるまで")]
        [SerializeField, Min(0.1f), Tooltip("瘴気が集まって生まれるまでの秒数")] private float _gatherSeconds = 1f;
        [SerializeField, Tooltip("頭蓋骨の中心から見た、絵の中心の高さ")] private float _pictureHeight = 0.3515f;
        [SerializeField, Min(0f), Tooltip("大人の体の幅の半分。壁に埋まらないようにずらすのに使う")] private float _halfWidth = 0.35f;
        [SerializeField] private Color _core = new Color(0.45f, 0.1f, 0.7f, 0.75f);
        [SerializeField] private Color _edge = new Color(0.1f, 0f, 0.16f, 0f);
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("跳ねたとき")] private AudioGroup _bounceSe;
        [SerializeField, Tooltip("瘴気が集まり始めたとき")] private AudioGroup _gatherSe;
        [SerializeField, Tooltip("大人が生まれたとき")] private AudioGroup _bornSe;

        /// <summary>生まれたか、壊れたか、落ち着けずに消えるか。もう片付けてよい。</summary>
        public bool IsOver { get; private set; }
        /// <summary>跳ねた回数。検証用。</summary>
        public int Bounces { get; private set; }
        /// <summary>床に落ち着いて、瘴気が集まっているか。</summary>
        public bool IsGathering { get; private set; }

        private NakigaraBrain _boss;
        private EnemyData _data;
        private NakigaraMark _mark;
        private Vector2 _position, _velocity, _up; // up は落ち着いた床の向き
        private float _seconds, _gathered, _spin;

        /// <summary>作った直後に1回呼ぶ。</summary>
        internal void Launch(NakigaraBrain boss, Vector2 from, Vector2 velocity)
        {
            _boss = boss;
            _data = GetComponent<EnemyData>();
            _data.ConfigureHP(_hp);
            _data.EnemyInitialized();
            _data.Combo = boss.Combo;
            boss.Summons.Reward(_data);
            _mark = NakigaraMark.Create("欠片に集まる瘴気", boss.Pose.PaintMaterial, 5);
            _velocity = velocity;
            _spin = -velocity.x * 90f;
            _position = OutOfWall(from);
            _picture.sprite = _deathSprites[_deathSprites.Length - 1];
            Place(0f);
        }

        // ボスの体は壁に重なることがある。壁の中からは、シスターの方へ外に出るまで寄せる。
        private Vector2 OutOfWall(Vector2 from)
        {
            Vector2 way = _boss.Sister - from;
            int steps = Mathf.CeilToInt(way.magnitude / 0.25f);
            for (int i = 0; i < steps; i++)
            {
                Vector2 point = Vector2.Lerp(from, _boss.Sister, i / (float)steps);
                if (!IsBlocked(point) && _boss.ClearLength(point, way.normalized, _radius, 0.1f) > 0f) return point;
            }
            return _boss.Sister;
        }

        private bool IsBlocked(Vector2 point) => _boss.IsWall(point) || _boss.Walls.Contains(point);

        // 絵は、頭蓋骨の中心が自分の位置に来るようにずらして置く。
        private void Place(float angle)
        {
            transform.SetPositionAndRotation(_position, Quaternion.Euler(0f, 0f, angle));
            _picture.transform.localPosition = Vector3.up * _pictureHeight;
        }

        internal void Move(float dt)
        {
            if (_data.IsDead) // 弾で壊された。魂は EnemyData がもう出している
            {
                _boss.Effects.Chips(_position, 8);
                IsOver = true;
                return;
            }
            if (IsGathering) Gather(dt);
            else Fall(dt);
        }

        private void Fall(float dt)
        {
            _seconds += dt;
            if (_seconds > _maxSeconds)
            {
                IsOver = true;
                return;
            }
            _velocity = Vector2.ClampMagnitude(_velocity + _boss.Gravity * (_acceleration * dt), _maxSpeed);
            float move = _velocity.magnitude * dt;
            Vector2 way = _velocity.normalized;
            if (!_boss.FindWall(_position, way, _radius + move, out Vector2 point, out Vector2 normal))
            {
                _position += way * move;
                Place(transform.eulerAngles.z + _spin * dt);
                return;
            }

            _position = point + normal * _radius;
            bool floor = Vector2.Dot(normal, -_boss.Gravity) > 0.9f;
            if (floor && Bounces > 0 && !_boss.IsTurning)
            {
                Settle(normal);
                return;
            }
            if (floor) Bounces++;
            _velocity = Vector2.Reflect(_velocity, normal) * _bounce;
            _spin = -_spin;
            EnemyAudio.Play(_bounceSe);
            Place(transform.eulerAngles.z);
        }

        private void Settle(Vector2 up)
        {
            IsGathering = true;
            _gathered = 0f;
            _up = up;
            _velocity = Vector2.zero;
            Place(Vector2.SignedAngle(Vector2.up, up));
            _boss.Sound.Play(_gatherSe);
        }

        // 周りの瘴気が縮みながら集まり、骨が崩れたときの逆の順番で組み上がる。
        private void Gather(float dt)
        {
            // 重力が変わったり、乗っていた壁が壊れたりしたら、また落ちる。
            if (Vector2.Dot(_up, -_boss.Gravity) < 0.9f ||
                !_boss.FindWall(_position, -_up, _radius + 0.1f, out _, out _))
            {
                IsGathering = false;
                _picture.sprite = _deathSprites[_deathSprites.Length - 1];
                _mark.Hide();
                return;
            }

            _gathered += dt;
            float rate = Mathf.Clamp01(_gathered / _gatherSeconds);
            _mark.Clear();
            Vector2 middle = _position + _up * (_pictureHeight * rate);
            for (int i = 0; i < 9; i++)
            {
                float near = Mathf.Repeat(rate * 2f + i / 9f, 1f); // 1で中心に着く
                float turn = i * 2.4f + rate * 3f;
                Vector2 point = middle + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * (1.1f * (1f - near));
                _mark.Disc(point, 0.12f + 0.2f * (1f - near), NakigaraMark.Fade(_core, near), _edge);
            }
            _mark.Disc(middle, 0.35f + 0.35f * rate, NakigaraMark.Fade(_core, rate), _edge);
            _mark.Apply();
            // 前半は頭蓋骨のまま瘴気を集め、後半で組み上がる。
            int last = _deathSprites.Length - 1;
            _picture.sprite = _deathSprites[last - Mathf.Min(last, (int)(Mathf.Clamp01(rate * 2f - 1f) * _deathSprites.Length))];
            if (rate < 1f) return;

            Vector2 foot = AwayFromSides(_position - _up * _radius);
            _boss.Effects.Puff(middle, 8);
            EnemyAudio.Play(_bornSe);
            IsOver = true; // 先に欠片を終わらせ、数え直しで大人と二重に数えないようにする
            _boss.Summons.SpawnAdult(foot, _up, Random.value < 0.5f);
        }

        // 左右の壁に近すぎるときは、体が埋まらない所まで横へずらす。
        private Vector2 AwayFromSides(Vector2 foot)
        {
            var side = new Vector2(_up.y, -_up.x);
            Vector2 waist = foot + _up * 0.3f;
            if (_boss.FindWall(waist, side, _halfWidth, out Vector2 right, out _))
                foot -= side * (_halfWidth - Vector2.Distance(waist, right));
            else if (_boss.FindWall(waist, -side, _halfWidth, out Vector2 left, out _))
                foot += side * (_halfWidth - Vector2.Distance(waist, left));
            return foot;
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
