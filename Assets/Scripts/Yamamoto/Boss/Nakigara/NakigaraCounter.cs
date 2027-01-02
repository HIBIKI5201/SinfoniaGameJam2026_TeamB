using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// トゲでの反撃が決まったとき。部位を傷つけ、揺らし、骨片と瘴気を散らし、体を作っていた子供スケルトンを離れさせる。
    /// 離れたスケルトンは絵だけで、戦わない。崩れると魂になり、いつもの魂と同じように灯へ向かう。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraCounter : MonoBehaviour
    {
        [SerializeField, Min(1f), Tooltip("トゲ1本分のダメージ")] private float _damage = 20f;
        [SerializeField, Min(0f), Tooltip("ボスとトゲだけが止まる秒数")] private float _stopSeconds = 0.06f;
        [SerializeField, Min(0f), Tooltip("当たった部位が揺れる秒数")] private float _shakeSeconds = 0.3f;
        [Header("離れる子供スケルトン")]
        [SerializeField, Tooltip("離れるときの絵")] private Sprite[] _runSprites;
        [SerializeField, Tooltip("崩れるときの絵。順番に出す")] private Sprite[] _deathSprites;
        [SerializeField, Tooltip("最小と最大の人数")] private Vector2Int _count = new Vector2Int(5, 7);
        [SerializeField, Min(0.01f), Tooltip("絵の大きさ")] private float _scale = 0.176f;
        [SerializeField, Tooltip("飛び出す速さの最小と最大")] private Vector2 _speed = new Vector2(3f, 6f);
        [SerializeField, Min(0.1f), Tooltip("崩れ始めるまでの秒数")] private float _leaveSeconds = 0.7f;
        [SerializeField, Min(0.1f), Tooltip("崩れるのにかかる秒数")] private float _fallApartSeconds = 0.4f;
        [SerializeField, Min(0), Tooltip("1人の魂で増えるソウル。0なら魂の絵が灯へ飛ぶだけ")] private int _souls;
        [SerializeField, Tooltip("比較用。オンにすると、反撃で離れた子供が崩れるたびにコンボが1増える。壁から離れた子供は数えない")]
        private bool _childrenAddCombo;
        [Header("弾が当たって飛び出す子供スケルトン")]
        [SerializeField, Tooltip("上へ飛び出す速さの最小と最大")] private Vector2 _leapSpeed = new Vector2(4.5f, 6.5f);
        [SerializeField, Min(0f), Tooltip("左右へ飛び出す速さの最大")] private float _leapSide = 3f;
        [SerializeField, Min(0.1f), Tooltip("落ちる加速")] private float _leapGravity = 15f;
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("反撃が決まったとき")] private AudioGroup _hitSe;

        private sealed class Child
        {
            public SpriteRenderer Picture;
            public Vector2 Velocity;
            public float Spin, Age;
            public int Souls;      // 崩れたときに増えるソウル
            public bool AddsCombo; // 反撃や弾で離れた子供か
            public bool Falls;     // 放物線を描いて落ちるか
        }

        /// <summary>やり直してから、反撃が決まった回数。検証用。</summary>
        public int Hits { get; private set; }
        /// <summary>最後の反撃で離れた人数。検証用。</summary>
        public int LastLeft { get; private set; }
        /// <summary>反撃で離れた子供が崩れたとき、コンボに数えるか。</summary>
        public bool ChildrenAddCombo { get => _childrenAddCombo; set => _childrenAddCombo = value; }

        private readonly List<Child> _children = new List<Child>();
        private NakigaraBrain _boss;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            GetComponent<BossBattle>().StateChanged += OnStateChanged;
        }

        private void OnStateChanged(BossState state)
        {
            if (state != BossState.Waiting) return; // 撃破の一撃で離れた分は、最後まで見せる
            foreach (var child in _children) Destroy(child.Picture.gameObject);
            _children.Clear();
            Hits = LastLeft = 0;
        }

        /// <summary>トゲ1本分の反撃。壊れた部位には何もしない。</summary>
        public void Strike(BossPart part, Vector2 point)
        {
            if (part.IsBroken) return;
            Hits++;
            _boss.Freeze(_stopSeconds);
            _boss.Motion.Shake(part, _shakeSeconds);
            _boss.Effects.Chips(point, 22);
            _boss.Effects.Puff(point, 16);
            EnemyAudio.Play(_hitSe);
            Leave(point);
            // これで部位が壊れたり、撃破になったりすることがあるので最後に行う。
            part.Data.TakeDamage(_damage, 1f);
        }

        private void Leave(Vector2 point)
        {
            LastLeft = Random.Range(_count.x, _count.y + 1);
            // 全方向へ均等に散らす。
            for (int i = 0; i < LastLeft; i++)
                AddChild(point + Random.insideUnitCircle * 0.4f, (i + Random.value) * 360f / LastLeft, _souls, true);
        }

        /// <summary>まだ離れている途中の人数。</summary>
        public int Leaving => _children.Count;

        /// <summary>形態の移行や腕の破壊で、体から子供を離れさせる。souls は全員分の合計。コンボには数えない。</summary>
        public void LeaveBody(Vector2 point, float spread, int count, int souls)
        {
            for (int i = 0; i < count; i++)
                AddChild(point + Random.insideUnitCircle * spread, (i + Random.value) * 360f / count,
                    ShareOf(souls, count, i), false);
        }

        /// <summary>弾が当たった場所から、放物線を描いて飛び出させる。souls は1人分。</summary>
        public void LeaveHit(Vector2 point, int count, int souls)
        {
            Vector2 up = -_boss.Gravity, right = new Vector2(up.y, -up.x);
            for (int i = 0; i < count; i++)
            {
                Child child = AddChild(point, 0f, souls, true);
                // 重ならないように、左から右へ順に分ける。
                float side = Mathf.Lerp(-_leapSide, _leapSide, (i + Random.value) / count);
                child.Velocity = up * Random.Range(_leapSpeed.x, _leapSpeed.y) + right * side;
                child.Spin *= 0.4f;
                child.Falls = true;
                child.Picture.transform.rotation = Quaternion.LookRotation(Vector3.forward, up);
            }
        }

        // 割り切れない分は、先頭から1ずつ配る。
        private static int ShareOf(int souls, int count, int i) => souls / count + (i < souls % count ? 1 : 0);

        /// <summary>壊れた壁から子供を離れさせる。souls は全員分の合計で、割り切れない分は先頭から1ずつ配る。</summary>
        public void LeaveWall(NakigaraWallSpot spot, int count, int souls)
        {
            for (int i = 0; i < count; i++)
                AddChild(Vector2.Lerp(spot.from, spot.to, (i + 0.5f) / count), Random.Range(0f, 360f),
                    ShareOf(souls, count, i), false);
        }

        private Child AddChild(Vector2 point, float angle, int souls, bool addsCombo)
        {
            var picture = new GameObject("離れる子供スケルトン").AddComponent<SpriteRenderer>();
            picture.sprite = _runSprites[Random.Range(0, _runSprites.Length)];
            picture.sortingOrder = 14; // 骨片や瘴気より手前
            picture.transform.position = point;
            picture.transform.localScale = Vector3.one * _scale;
            var child = new Child
            {
                Picture = picture,
                Velocity = Quaternion.Euler(0f, 0f, angle) * Vector2.right * Random.Range(_speed.x, _speed.y),
                Spin = Random.Range(-220f, 220f),
                Souls = souls,
                AddsCombo = addsCombo
            };
            _children.Add(child);
            return child;
        }

        private void Update()
        {
            float dt = _boss.Delta;
            if (dt <= 0f) return;
            for (int i = _children.Count - 1; i >= 0; i--)
            {
                Child child = _children[i];
                Transform body = child.Picture.transform;
                child.Age += dt;
                if (child.Falls && child.Age < _leaveSeconds) child.Velocity += _boss.Gravity * (_leapGravity * dt);
                else child.Velocity *= Mathf.Exp(-(child.Falls ? 6f : 2.5f) * dt); // だんだんゆっくりになる
                body.position += (Vector3)(child.Velocity * dt);
                body.Rotate(0f, 0f, child.Spin * dt);
                float rate = (child.Age - _leaveSeconds) / _fallApartSeconds;
                if (rate < 0f)
                {
                    child.Picture.sprite = _runSprites[(int)(child.Age * 12f + i) % _runSprites.Length];
                    continue;
                }
                if (rate < 1f)
                {
                    child.Picture.sprite = _deathSprites[(int)(rate * _deathSprites.Length)];
                    continue;
                }
                if (SoulSpawner.Instance != null)
                    SoulSpawner.Instance.SpawnSoulsObjectPool(body.position, child.Souls, 1);
                if (child.AddsCombo && _childrenAddCombo && _boss.Combo != null) _boss.Combo.SuccesCombo();
                Destroy(child.Picture.gameObject);
                _children.RemoveAt(i);
            }
        }
    }
}
