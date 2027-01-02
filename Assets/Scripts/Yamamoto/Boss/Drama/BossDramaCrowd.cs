using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 演出だけに出る、絵の子供スケルトンと魂。本物の敵ではないので、当たり判定も報酬もコンボもない。
    /// 登場では床、左右の壁、天井を歩き回って集まり、撃破では飛び出し、空中で崩れて魂になり、灯へ吸われる。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossDramaCrowd : MonoBehaviour
    {
        [Header("子供スケルトンの絵")]
        [SerializeField, Tooltip("歩く絵")] private Sprite[] _walk;
        [SerializeField, Tooltip("立ち止まった絵")] private Sprite _stand;
        [SerializeField, Tooltip("飛び出す絵。服を着た SkeletonAttack3")] private Sprite _leap;
        [SerializeField, Tooltip("崩れる絵。順番に出す")] private Sprite[] _death;
        [SerializeField, Min(0.01f)] private float _scale = 0.176f;
        [SerializeField, Min(0f), Tooltip("足元から絵の中心までの高さ")] private float _height = 0.3f;
        [SerializeField, Min(0.1f)] private float _walkSpeed = 0.8f;
        [Header("魂の絵")]
        [SerializeField] private Sprite _soul;
        [SerializeField, Min(0.001f)] private float _soulScale = 0.115f;
        [SerializeField] private Color _soulColor = new Color(0.54f, 1f, 0.93f, 0.88f);
        [Header("撃破")]
        [SerializeField, Min(0.1f), Tooltip("飛び出してから崩れ始めるまでの秒数")] private float _leapSeconds = 0.75f;
        [SerializeField, Min(0.1f), Tooltip("崩れて魂になるまでの秒数")] private float _deathSeconds = 0.6f;
        [SerializeField, Min(0.1f), Tooltip("魂が灯まで飛ぶ秒数")] private float _absorbSeconds = 0.55f;

        private enum Step { Walk, Stand, Hug, Shiver, Wait, Dive, Leap, Death, Soul, Absorb }

        private sealed class Child
        {
            public Step Step;
            public Transform Body;
            public SpriteRenderer[] Pictures;
            public Vector2 From, To, Bend;
            public Vector2 Up = Vector2.up; // 足をつけている面から離れる向き
            public Vector2 Right => new Vector2(Up.y, -Up.x);
            public float Time, Seconds, Way, Spin, Scale;
        }

        /// <summary>魂が1つ灯に入ったとき。引数は、まだ残っている魂の数。</summary>
        public event Action<int> SoulArrived;
        /// <summary>子供が1体、体に合わさったとき。</summary>
        public event Action<Vector2> Merged;

        public int Count => _children.Count;
        /// <summary>まだ魂になっていない子供の数。</summary>
        public int Bodies => _children.FindAll(c => c.Step < Step.Soul).Count;

        private readonly List<Child> _children = new List<Child>();
        private Child _first, _second; // 縋り合う2体
        private Transform _lamp;
        private BossStage _stage;

        public void Bind(BossStage stage, Transform lamp)
        {
            _stage = stage;
            _lamp = lamp;
        }

        public void Clear()
        {
            foreach (var child in _children) Destroy(child.Body.gameObject);
            _children.Clear();
            _first = _second = null;
        }

        private Child Add(Vector2 point, Step step, int pictures = 1)
        {
            var body = new GameObject("演出の子供スケルトン").transform;
            body.SetParent(transform, false);
            body.position = point;
            body.localScale = Vector3.one * _scale;
            var child = new Child { Step = step, Body = body, From = point, To = point, Way = 1f, Scale = 1f, Pictures = new SpriteRenderer[pictures] };
            for (int i = 0; i < pictures; i++)
            {
                var picture = new GameObject("Picture").AddComponent<SpriteRenderer>();
                picture.transform.SetParent(body, false);
                // 2体目からは、もつれて見えるように場所と向きをずらす。
                if (i > 0)
                {
                    picture.transform.localPosition = Random.insideUnitCircle * (0.42f / _scale);
                    picture.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-60f, 60f));
                }
                picture.flipX = i > 0 && Random.value < 0.5f;
                picture.sprite = _stand;
                picture.sortingOrder = 14;
                child.Pictures[i] = picture;
            }
            _children.Add(child);
            return child;
        }

        private static void Show(Child child, Sprite sprite)
        {
            foreach (var picture in child.Pictures) picture.sprite = sprite;
        }

        // ---- 登場 ----

        /// <summary>area の中の床、左右の壁、天井に、足をつけて count 体を歩かせる。avoid の近くには置かない。</summary>
        public void Gather(int count, Rect area, Vector2 avoid)
        {
            // 空いている場所から4方向のどれかへ進み、当たった面に立たせる。近すぎる場所はやり直す。
            for (int tries = 0; tries < count * 30 && _children.Count < count; tries++)
            {
                var from = new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
                Vector2 up = Sides[_children.Count % Sides.Length];
                if (_stage.IsWall(from) || !_stage.FindWall(from, -up, 9f, out Vector2 face, out Vector2 normal)) continue;
                Vector2 point = face + up * _height;
                if (Vector2.Dot(normal, up) < 0.9f || !area.Contains(point) || Vector2.Distance(point, avoid) < 1.6f) continue;
                if (_children.Exists(c => Vector2.Distance(c.Body.position, point) < 0.55f) || !HasFooting(point, up)) continue;
                Child child = Add(point, Step.Walk);
                child.Up = up;
                child.Body.rotation = Quaternion.FromToRotation(Vector3.up, up);
                child.Way = Random.value < 0.5f ? -1f : 1f;
                child.Time = Random.value;
                child.Scale = Random.Range(0.8f, 1.15f); // 歩く速さの違い
            }
        }

        // 立つ面から離れる向き。床を多めにする。
        private static readonly Vector2[] Sides =
            { Vector2.up, Vector2.right, Vector2.down, Vector2.up, Vector2.left, Vector2.down };

        // そこに体が入り、足の下に石があるか。
        private bool HasFooting(Vector2 point, Vector2 up) =>
            !_stage.IsWall(point) && _stage.IsWall(point - up * (_height + 0.1f));

        /// <summary>全員が足を止め、at の方を向く。</summary>
        public void Face(Vector2 at)
        {
            foreach (var child in _children)
            {
                child.Step = Step.Stand;
                Show(child, _stand);
                child.Pictures[0].flipX = Vector2.Dot(at - (Vector2)child.Body.position, child.Right) < 0f;
            }
        }

        /// <summary>near に一番近い、同じ高さの2体が身を寄せる。</summary>
        public void Hug(Vector2 near, float seconds)
        {
            float best = float.PositiveInfinity;
            foreach (var a in _children)
                foreach (var b in _children)
                {
                    Vector2 p = a.Body.position, q = b.Body.position;
                    if (a.Up != Vector2.up || b.Up != Vector2.up || p.x >= q.x || Mathf.Abs(p.y - q.y) > 0.05f) continue;
                    float score = (q.x - p.x) * 2f + Vector2.Distance((p + q) * 0.5f, near);
                    if (score >= best) continue;
                    best = score;
                    _first = a;
                    _second = b;
                }
            if (_first == null) return;
            float middle = (_first.Body.position.x + _second.Body.position.x) * 0.5f;
            StartHug(_first, middle - 0.14f, 1f, seconds);
            StartHug(_second, middle + 0.14f, -1f, seconds);
        }

        private static void StartHug(Child child, float x, float way, float seconds)
        {
            child.Step = Step.Hug;
            child.From = child.Body.position;
            child.To = new Vector2(x, child.From.y);
            child.Way = way;
            child.Time = 0f;
            child.Seconds = seconds;
            child.Pictures[0].flipX = way < 0f;
        }

        /// <summary>全員がその場で震える。Merge を呼ぶまで続く。</summary>
        public void Shiver()
        {
            foreach (var child in _children)
            {
                child.Step = Step.Shiver;
                child.From = child.Body.position;
                Show(child, _stand);
            }
        }

        /// <summary>縋り合った2体から順に、seconds 秒の間に時間をずらして、弧を描いて center へ飛び込む。</summary>
        public void Merge(Vector2 center, float seconds)
        {
            var others = new List<Child>(_children);
            others.Remove(_first);
            others.Remove(_second);
            // 近い子から飛び込む。
            others.Sort((a, b) => Vector2.Distance(a.Body.position, center).CompareTo(Vector2.Distance(b.Body.position, center)));
            if (_first != null) StartDive(_first, center, 0f);
            if (_second != null) StartDive(_second, center, 0f);
            for (int i = 0; i < others.Count; i++)
                StartDive(others[i], center, 0.45f + seconds * i / Mathf.Max(1, others.Count));
        }

        private void StartDive(Child child, Vector2 center, float wait)
        {
            child.Step = Step.Wait;
            child.From = child.Body.position;
            child.To = center + Random.insideUnitCircle * new Vector2(2.6f, 1.4f);
            child.Bend = child.Up * Random.Range(1.5f, 3.5f);
            child.Time = -wait;
            child.Seconds = Random.Range(0.65f, 0.85f);
            child.Spin = Random.Range(-260f, 260f);
        }

        /// <summary>瘴気を漏らしている子供の場所を list に足す。</summary>
        public void CollectSources(List<Vector2> list)
        {
            list.Clear();
            foreach (var child in _children)
                if (child.Step < Step.Leap) list.Add(child.Body.position);
        }

        // ---- 撃破 ----

        /// <summary>from から count 体が飛び出し、画面の上半分の円へ弧を描く。group がtrueなら、3体ずつもつれた塊にする。</summary>
        public void Leap(Vector2 from, Vector2 center, Vector2 up, int count, bool group = false)
        {
            var right = new Vector2(up.y, -up.x);
            for (int i = 0; i < count; i++)
            {
                Child child = Add(from + Random.insideUnitCircle * 0.5f, Step.Leap, group ? 3 : 1);
                float turn = Mathf.Lerp(8f, 172f, (i + Random.value) / count) * Mathf.Deg2Rad;
                child.To = center + (right * Mathf.Cos(turn) * 1.35f + up * Mathf.Sin(turn)) * Random.Range(3f, 5.2f);
                child.Bend = up * Random.Range(0.8f, 2f);
                child.Seconds = _leapSeconds * Random.Range(0.85f, 1.15f);
                child.Spin = Random.Range(-200f, 200f);
                child.Pictures[0].flipX = Vector2.Dot(child.To - child.From, right) < 0f;
                Show(child, _leap);
            }
        }

        /// <summary>登場で縋り合った2体を、point にもう一度現す。</summary>
        public void ShowPair(Vector2 point, Vector2 up)
        {
            var right = new Vector2(up.y, -up.x);
            _first = Add(point - right * 0.14f, Step.Stand);
            _second = Add(point + right * 0.14f, Step.Stand);
            _second.Pictures[0].flipX = true;
            float angle = Vector2.SignedAngle(Vector2.up, up);
            _first.Body.rotation = Quaternion.Euler(0f, 0f, angle - 9f);
            _second.Body.rotation = Quaternion.Euler(0f, 0f, angle + 9f);
        }

        /// <summary>縋り合った2体が、同時に崩れて魂になる。</summary>
        public void ReleasePair()
        {
            if (_first == null) return;
            StartDeath(_first);
            StartDeath(_second);
        }

        private static void StartDeath(Child child)
        {
            child.Step = Step.Death;
            child.Time = 0f;
            child.From = child.Body.position;
        }

        /// <summary>漂っている魂を、早くできた順に seconds 秒の間で灯へ送る。</summary>
        public void Absorb(float seconds)
        {
            var souls = _children.FindAll(c => c.Step == Step.Soul);
            for (int i = 0; i < souls.Count; i++)
            {
                souls[i].Step = Step.Absorb;
                // 最後の2つは一緒に入る。
                int order = Mathf.Min(i, Mathf.Max(0, souls.Count - 2));
                souls[i].Time = -seconds * order / Mathf.Max(1, souls.Count - 1);
                souls[i].From = souls[i].Body.position;
                souls[i].Bend = Random.insideUnitCircle * 1.2f;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            for (int i = _children.Count - 1; i >= 0; i--)
            {
                Child child = _children[i];
                child.Time += dt;
                if (!Move(child, dt)) continue;
                Destroy(child.Body.gameObject);
                _children.RemoveAt(i);
                if (child.Step == Step.Absorb) SoulArrived?.Invoke(_children.Count);
                else Merged?.Invoke(child.To);
            }
        }

        private static Vector2 Curve(Child child, float rate) =>
            Vector2.Lerp(child.From, child.To, rate) + child.Bend * (4f * rate * (1f - rate));

        // 消してよくなったらtrue。
        private bool Move(Child child, float dt)
        {
            float rate = child.Seconds > 0f ? Mathf.Clamp01(child.Time / child.Seconds) : 1f;
            switch (child.Step)
            {
                case Step.Walk: Walk(child, dt); return false;
                case Step.Hug:
                    child.Body.position = Vector2.Lerp(child.From, child.To, Mathf.SmoothStep(0f, 1f, rate));
                    child.Body.rotation = Quaternion.Euler(0f, 0f, -9f * child.Way * Mathf.InverseLerp(0.7f, 1f, rate));
                    Show(child, rate < 0.9f ? _walk[(int)(child.Time * 9f) % _walk.Length] : _stand);
                    return false;
                case Step.Shiver:
                    child.Body.position = child.From + child.Right * (Mathf.Sin(Time.time * 70f + child.Scale * 40f) * 0.035f);
                    return false;
                case Step.Wait:
                    if (child.Time < 0f) return false;
                    child.Step = Step.Dive;
                    child.Time = 0f;
                    Show(child, _leap);
                    return false;
                case Step.Dive:
                    child.Body.position = Curve(child, rate * rate * (2f - rate));
                    child.Body.Rotate(0f, 0f, child.Spin * dt);
                    child.Body.localScale = Vector3.one * (_scale * Mathf.Lerp(1f, 0.6f, rate));
                    return rate >= 1f;
                case Step.Leap:
                    child.Body.position = Curve(child, 1f - (1f - rate) * (1f - rate));
                    child.Body.Rotate(0f, 0f, child.Spin * (1f - rate) * dt);
                    if (rate >= 1f) StartDeath(child);
                    return false;
                case Step.Death: Fall(child); return false;
                case Step.Soul:
                    child.Body.position = child.From + new Vector2(Mathf.Sin(child.Time * 1.7f + child.Spin), Mathf.Sin(child.Time * 2.3f + child.Spin)) * 0.14f;
                    return false;
                case Step.Absorb:
                    if (child.Time < 0f) return false;
                    float near = Mathf.Clamp01(child.Time / _absorbSeconds);
                    child.Body.position = Vector2.Lerp(child.From, _lamp.position, near * near) + child.Bend * (4f * near * (1f - near));
                    return near >= 1f;
            }
            return false;
        }

        // 面の端や角で向きを変えながら、行ったり来たりする。
        private void Walk(Child child, float dt)
        {
            Vector2 point = child.Body.position, way = child.Right * child.Way;
            if (HasFooting(point + way * 0.25f, child.Up)) child.Body.position = point + way * (_walkSpeed * child.Scale * dt);
            else child.Way = -child.Way;
            child.Pictures[0].flipX = child.Way < 0f;
            Show(child, _walk[(int)(child.Time * 8f * child.Scale) % _walk.Length]);
        }

        // 空中で死亡アニメを最後まで見せてから、魂に変わる。
        private void Fall(Child child)
        {
            float rate = child.Time / _deathSeconds;
            if (rate < 1f)
            {
                Show(child, _death[(int)(rate * _death.Length)]);
                return;
            }
            child.Step = Step.Soul;
            child.From = child.Body.position;
            child.Time = 0f;
            child.Body.rotation = Quaternion.identity;
            child.Body.localScale = Vector3.one * _soulScale;
            for (int i = 0; i < child.Pictures.Length; i++)
            {
                child.Pictures[i].sprite = _soul;
                child.Pictures[i].color = _soulColor;
                child.Pictures[i].sortingOrder = 12;
                child.Pictures[i].transform.localPosition *= _scale / _soulScale;
            }
        }
    }
}
