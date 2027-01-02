using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 慟哭で両目から噴き上がる涙の弾。今の重力に引かれて落ちる。
    /// 昇っている間は半透明で、地形もシスターも通り抜ける。落ち始めると当たるようになり、地形で弾けて消える。
    /// 技が終わっても、腕を叩きつけている間も、残った弾は最後まで飛ぶ。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraTears : MonoBehaviour
    {
        private const float LookStep = 0.05f; // 画面に戻る場所を先読みする間隔（秒）

        [SerializeField, Min(0.05f), Tooltip("弾の直径（ユニット）")] private float _diameter = 0.35f;
        [SerializeField, Min(0.1f), Tooltip("落ちる加速")] private float _gravity = 10f;
        [SerializeField, Min(0.1f), Tooltip("落ちる速さの上限")] private float _maxFall = 9f;
        [SerializeField, Range(0f, 1f), Tooltip("当たらない間の濃さ")] private float _faint = 0.4f;
        [SerializeField, Min(0.1f), Tooltip("画面の外から戻る前に、画面の端で予告する秒数。足りなかった分は、入った後も当たらない")] private float _warnSeconds = 0.5f;
        [SerializeField, Min(1f), Tooltip("これより長く飛んだ弾は消す（秒）")] private float _life = 10f;
        [SerializeField, Min(0.01f), Tooltip("戦いが終わってから、薄くなって消えるまでの秒数")] private float _fadeSeconds = 0.4f;
        [Header("色")]
        [SerializeField, Tooltip("芯")] private Color _core = new Color(0.86f, 0.72f, 1f, 1f);
        [SerializeField, Tooltip("縁と尾")] private Color _edge = new Color(0.3f, 0.05f, 0.5f, 1f);
        [SerializeField, Tooltip("画面の端の予告")] private Color _warning = new Color(0.72f, 0.3f, 1f, 0.9f);

        private sealed class Tear
        {
            public Vector2 Point, Velocity;
            public float Age;
            public bool WasOut;   // 前のフレームで画面の外にいたか
            public bool Buried;   // 地形の中で落ち始めたか。外へ出るまで当たらない
            public float Warned;  // 画面の端で予告した秒数
            public float Safe;    // 予告が足りなかったので、当たらない残りの秒数
            public readonly NakigaraBlow Blow = new NakigaraBlow();
        }

        public int Count => _tears.Count;
        /// <summary>やり直してから出した数、当たった数、地形で弾けた数、予告が足りずに入った数。検証用。</summary>
        public int Launched { get; private set; }
        public int Hits { get; private set; }
        public int Splashes { get; private set; }
        public int LateEntries { get; private set; }

        private readonly List<Tear> _tears = new List<Tear>();
        private readonly Vector2[] _tail = new Vector2[4];
        private NakigaraBrain _boss;
        private NakigaraMark _mark;
        private float _left = 1f; // 戦いが終わった後の濃さ

        private void Start()
        {
            _boss = GetComponent<NakigaraBrain>();
            _mark = NakigaraMark.Create("慟哭の涙", _boss.Pose.PaintMaterial, 17);
            _boss.Battle.StateChanged += state =>
            {
                if (state.IsOver()) return; // 当たらないまま、薄くなって消える
                Clear();
                Launched = Hits = Splashes = LateEntries = 0;
            };
        }

        /// <summary>1発出す。</summary>
        public void Launch(Vector2 point, Vector2 velocity)
        {
            _tears.Add(new Tear { Point = point, Velocity = velocity });
            Launched++;
        }

        private void Clear()
        {
            _tears.Clear();
            _left = 1f;
            _mark.Hide();
        }

        private void Update()
        {
            if (_mark == null || _tears.Count == 0) return;
            float dt = _boss.Delta;
            if (dt <= 0f) return;
            bool fighting = _boss.Battle.State == BossState.Fighting;
            if (!fighting) _left -= dt / _fadeSeconds;
            if (_left <= 0f)
            {
                Clear();
                return;
            }
            _mark.Clear();
            for (int i = _tears.Count - 1; i >= 0; i--)
            {
                Tear tear = _tears[i];
                bool alive = Move(tear, dt, fighting, out bool harmful);
                if (alive) Draw(tear, harmful);
                else _tears.RemoveAt(i);
                // この弾でシスターが倒れて戦いが終わると、残りの弾は次のフレームから当たらない。
                if (fighting && _boss.Battle.State != BossState.Fighting) fighting = false;
            }
            _mark.Apply();
        }

        private Vector2 Accelerate(Vector2 velocity, float dt)
        {
            Vector2 down = _boss.Gravity;
            velocity += down * (_gravity * dt);
            float extra = Vector2.Dot(velocity, down) - _maxFall;
            return extra > 0f ? velocity - down * extra : velocity;
        }

        // 1フレーム分動かす。消えるならfalse。
        private bool Move(Tear tear, float dt, bool fighting, out bool harmful)
        {
            harmful = false;
            tear.Age += dt;
            if (tear.Age > _life) return false;
            tear.Velocity = Accelerate(tear.Velocity, dt); // 飛んでいる間に重力が変わると、新しい向きへ落ちる
            Vector2 from = tear.Point, to = from + tear.Velocity * dt;
            bool falls = Vector2.Dot(tear.Velocity, _boss.Gravity) > 0f;
            tear.Buried = falls && _boss.IsWall(from);
            tear.Safe = Mathf.Max(0f, tear.Safe - dt);

            bool lands = false;
            Vector2 wall = to;
            if (falls && !tear.Buried)
            {
                Vector2 way = to - from;
                lands = way.sqrMagnitude > 0f && _boss.FindWall(from, way.normalized, way.magnitude, out wall, out _);
                if (lands) to = wall;
            }
            tear.Point = to;
            CheckView(tear, dt);

            harmful = fighting && falls && !tear.Buried && !tear.WasOut && tear.Safe <= 0f;
            if (harmful)
            {
                _boss.Hit(tear.Blow, from, to, _diameter * 0.5f);
                if (tear.Blow.Used) Hits++;
            }
            if (!lands && !tear.Blow.Used) return true;
            if (lands) Splashes++;
            _boss.Effects.Puff(to, 3);
            return false;
        }

        // 画面の外にいる間は、戻ってくる場所を画面の端で予告する。
        private void CheckView(Tear tear, float dt)
        {
            if (_boss.IsInNormalView(tear.Point))
            {
                if (!tear.WasOut) return;
                tear.WasOut = false;
                tear.Safe = Mathf.Max(0f, _warnSeconds - tear.Warned);
                if (tear.Safe > 0f) LateEntries++;
                tear.Warned = 0f;
                return;
            }
            tear.WasOut = true;
            if (!FindEntry(tear, out Vector2 edge, out float seconds)) return;
            tear.Warned += dt;
            float near = 1f - seconds / (_warnSeconds + 0.3f), size = (0.22f + 0.16f * near) * _boss.Zoom;
            float blink = 0.65f + 0.35f * Mathf.Sin(Time.time * 26f);
            _mark.Disc(edge, size * 1.9f, NakigaraMark.Fade(_warning, 0.75f * blink * _left), NakigaraMark.Fade(_warning, 0f));
            _mark.Disc(edge, size * 0.6f, NakigaraMark.Fade(_core, blink * _left), NakigaraMark.Fade(_warning, blink * _left));
        }

        // 少し先まで動きを試し、画面に入る場所を今の画面の上の点で返す。画面は灯と一緒に動く。
        private bool FindEntry(Tear tear, out Vector2 edge, out float seconds)
        {
            Vector2 point = tear.Point, velocity = tear.Velocity;
            edge = point;
            for (seconds = LookStep; seconds <= _warnSeconds + 0.3f; seconds += LookStep)
            {
                velocity = Accelerate(velocity, LookStep);
                point += velocity * LookStep;
                edge = point - _boss.LampMove(seconds);
                if (_boss.IsInNormalView(edge)) return true;
            }
            return false;
        }

        // 薄紫の芯、濃紫の縁、短い尾。
        private void Draw(Tear tear, bool harmful)
        {
            float alpha = (harmful ? 1f : _faint) * _left, radius = _diameter * 0.5f;
            Vector2 back = -tear.Velocity.normalized * Mathf.Min(0.6f, tear.Velocity.magnitude * 0.08f);
            for (int i = 0; i < _tail.Length; i++) _tail[i] = tear.Point + back * (i / (float)(_tail.Length - 1));
            for (int i = 0; i < _tail.Length; i++)
            {
                float rate = 1f - i / (float)(_tail.Length - 1);
                _mark.Rib(_tail, i, _diameter * 0.8f * rate, NakigaraMark.Fade(_edge, 0.8f * alpha * rate));
            }
            Color edge = NakigaraMark.Fade(_edge, alpha), core = NakigaraMark.Fade(_core, alpha);
            _mark.Disc(tear.Point, radius, edge, edge);
            _mark.Disc(tear.Point, radius * 0.68f, core, core);
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
