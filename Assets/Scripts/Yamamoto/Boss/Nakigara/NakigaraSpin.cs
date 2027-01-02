using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 回転薙ぎ払い。両腕を引いてから外へ伸ばし、頭の周りを2周させながら、シスターがいた方向へまっすぐ進む。
    /// 当たるのは手が通る輪と、まん中の頭の楕円。輪と頭の間は安全。残っている腕が1本なら、その腕だけで行う。
    /// </summary>
    public sealed class NakigaraSpin : NakigaraAttack
    {
        private const NakigaraParts BothArms = NakigaraParts.LeftArm | NakigaraParts.RightArm;
        private const int RingPoints = 72;
        private const int HeadPoints = 32;
        private static readonly NakigaraParts[] Arms = { NakigaraParts.LeftArm, NakigaraParts.RightArm };

        [Header("回転（ユニット、秒）")]
        [SerializeField, Min(0.5f), Tooltip("頭の中心から手のひらまで")] private float _radius = 5.5f;
        [SerializeField, Min(0.05f), Tooltip("手のひらの判定の半径")] private float _handRadius = 0.7f;
        [SerializeField, Tooltip("頭の体当たりの楕円の、幅と高さ")] private Vector2 _headSize = new Vector2(2.9f, 3.8f);
        [SerializeField, Tooltip("1周ごとの秒数")] private float[] _lapSeconds = { 1.8f, 1.4f };
        [SerializeField, Min(0f), Tooltip("頭が進む速さ")] private float _headSpeed = 1.5f;
        [SerializeField, Min(0.1f), Tooltip("伸ばす前に、腕を引いておく距離")] private float _pullRadius = 2.5f;
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("腕を引くとき")] private AudioGroup _pullSe;
        [SerializeField, Tooltip("1周の始まりごと")] private AudioGroup _lapSe;

        private readonly List<Vector2> _ring = new List<Vector2>();
        private readonly Vector2[] _way = new Vector2[2];
        private NakigaraMark _mark;
        private NakigaraBlow[] _blows, _headBlows;
        private readonly Vector2[] _headShape = new Vector2[HeadPoints];
        private Vector2 _from, _direction;
        private float _baseAngle, _spin, _turned;
        private int _lap;

        public override NakigaraParts Parts => BothArms;
        protected override NakigaraParts SeenParts => _seen;
        private NakigaraParts _seen = BothArms;
        /// <summary>今、何周目か。0から始まる。検証用。</summary>
        public int Lap => _lap;

        private void Start() =>
            _mark = NakigaraMark.Create("回転薙ぎ払いの予告", GetComponent<NakigaraPose>().PaintMaterial, 2);

        public override bool IsUsable(NakigaraBrain boss)
        {
            _seen = boss.Working(BothArms);
            return Weight > 0f && boss.Battle.Form >= FirstForm && _seen != NakigaraParts.None;
        }

        public override bool UsesArms => true;
        protected override bool AllowsSide => true;

        // 両腕なら両目、片腕なら残っている側の目。
        public override void ListEyes(NakigaraBrain boss, List<NakigaraParts> order) => order.Add(boss.Working(BothArms));

        private float TotalSeconds
        {
            get
            {
                float total = 0f;
                foreach (float seconds in _lapSeconds) total += seconds;
                return total;
            }
        }

        public override void Aim(NakigaraBrain boss)
        {
            _from = boss.Motion.HoldPoint;
            Vector2 way = boss.Sister - _from;
            _direction = way.sqrMagnitude > 0.01f ? way.normalized : -boss.Motion.FaceUp;
            _baseAngle = boss.Motion.Angle;
            _spin = Random.value < 0.5f ? -1f : 1f;
            _turned = 0f;
            _lap = -1;
            _blows = new NakigaraBlow[_lapSeconds.Length * Arms.Length]; // 腕ごと、周ごとに1回ずつ
            for (int i = 0; i < _blows.Length; i++) _blows[i] = new NakigaraBlow();
            _headBlows = new NakigaraBlow[_lapSeconds.Length]; // 頭は周ごとに1回ずつ
            for (int i = 0; i < _headBlows.Length; i++) _headBlows[i] = new NakigaraBlow();
            EnemyAudio.Play(_pullSe);
        }

        private float AngleOf(int arm) => _baseAngle + (arm == 0 ? 180f : 0f) + _spin * _turned;

        private Vector2 PalmOf(Vector2 head, int arm, float radius) =>
            head + (Vector2)(Quaternion.Euler(0f, 0f, AngleOf(arm)) * Vector3.right) * radius;

        public override void Warn(NakigaraBrain boss, float rate)
        {
            // 前半で頭へ引き、後半で外へ伸ばす。回り始めるまでは当たらない。
            float radius = Mathf.Lerp(_pullRadius, _radius, Mathf.SmoothStep(0f, 1f, (rate - 0.45f) / 0.45f));
            Vector2 head = boss.Motion.Position;
            MoveArms(boss, head, radius, Mathf.Clamp01(rate / 0.35f));
            boss.Pose.SetHand(BothArms, rate > 0.45f ? NakigaraHand.Open : NakigaraHand.Normal);
            ShowMark(boss, _from, Mathf.Lerp(0.5f, 1f, rate));
        }

        private void MoveArms(NakigaraBrain boss, Vector2 head, float radius, float rate)
        {
            for (int i = 0; i < Arms.Length; i++)
                if (boss.Working(Arms[i]) != 0) boss.Motion.Reach(Arms[i], PalmOf(head, i, radius), head, rate);
        }

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            // 何周目の、どこまで回ったか。
            int lap = 0;
            float time = elapsed;
            while (lap < _lapSeconds.Length - 1 && time >= _lapSeconds[lap]) time -= _lapSeconds[lap++];
            float turned = (lap + Mathf.Clamp01(time / _lapSeconds[lap])) * 360f;

            Live = boss.Working(BothArms) | NakigaraParts.Head;
            Vector2 before = boss.Motion.Position;
            Vector2 head = _from + _direction * (_headSpeed * Mathf.Min(elapsed, TotalSeconds));
            if (_lap < 0) before = head;
            float turnedBefore = _turned;
            for (int step = 1; step <= 4; step++)
            {
                Vector2 h0 = Vector2.Lerp(before, head, (step - 1) / 4f), h1 = Vector2.Lerp(before, head, step / 4f);
                float t0 = Mathf.Lerp(turnedBefore, turned, (step - 1) / 4f);
                float t1 = Mathf.Lerp(turnedBefore, turned, step / 4f);
                int hitLap = Mathf.Min((int)(t1 / 360f), _lapSeconds.Length - 1);
                for (int i = 0; i < Arms.Length; i++)
                {
                    if ((Live & Arms[i]) == 0) continue;
                    _turned = t0;
                    Vector2 from = PalmOf(h0, i, _radius);
                    _turned = t1;
                    Vector2 to = PalmOf(h1, i, _radius);
                    NakigaraBlow blow = _blows[hitLap * Arms.Length + i];
                    boss.Hit(blow, from, to, _handRadius); // 壁に埋まった間は当たらず、抜けるとまた当たる
                    boss.Miasma.Leave(blow, from, to, _handRadius);
                }
            }
            _turned = turned;
            if (lap != _lap)
            {
                _lap = lap;
                boss.Sound.PlayAttack(_lapSe);
            }

            boss.Motion.Place(NakigaraParts.Head, head);
            // 腕が2周する間に、頭は逆向きに1周する。
            boss.Motion.TurnHead(_baseAngle - _spin * 360f * Mathf.SmoothStep(0f, 1f, elapsed / TotalSeconds));
            HitHead(boss, before, head, lap);
            MoveArms(boss, head, _radius, 1f);
            ShowMark(boss, head, 0.8f);
            return elapsed >= TotalSeconds;
        }

        // 頭の体当たりの形。予兆と判定の両方で使う。頭の絵の傾きに合わせて回る。
        private Vector2[] HeadShape(NakigaraBrain boss, Vector2 center)
        {
            NakigaraShape.Ellipse(_headShape, center, boss.Motion.FaceRight, _headSize);
            return _headShape;
        }

        // 回りながら進む頭を、体当たりの判定にする。
        private void HitHead(NakigaraBrain boss, Vector2 from, Vector2 to, int lap)
        {
            Vector2 push = boss.Sister - to;
            if (push.sqrMagnitude < 0.01f) push = _direction;
            for (int step = 1; step <= 2; step++)
                boss.HitShape(_headBlows[lap], HeadShape(boss, Vector2.Lerp(from, to, step / 2f)), to, push);
        }

        // 手が通る輪と、頭の体当たりの楕円と、残った腕の先へ流れる光と、頭が進む先を描く。
        private void ShowMark(NakigaraBrain boss, Vector2 head, float strength)
        {
            _ring.Clear();
            for (int i = 0; i <= RingPoints; i++)
                _ring.Add(head + (Vector2)(Quaternion.Euler(0f, 0f, i * 360f / RingPoints) * Vector3.right) * _radius);

            _mark.Clear();
            for (int i = 0; i <= RingPoints; i++)
                _mark.Rib(_ring, i, _handRadius * 2f, LightAt(boss, i * 360f / RingPoints, strength));
            _mark.Edges(_ring, _handRadius * 2f, boss.Zoom, strength * 0.7f);

            _mark.Area(HeadShape(boss, head), boss.Zoom, strength);

            _way[0] = head;
            _way[1] = _from + _direction * (_headSpeed * TotalSeconds);
            if (Vector2.Distance(_way[0], _way[1]) > 0.05f)
            {
                _mark.Band(_way, 0.16f * boss.Zoom, NakigaraMark.Fade(NakigaraMark.DangerEdge, 0.35f * strength));
                _mark.Disc(_way[1], 0.3f * boss.Zoom, NakigaraMark.Fade(NakigaraMark.DangerEdge, 0.4f * strength),
                    NakigaraMark.Fade(NakigaraMark.DangerEdge, 0f));
            }
            _mark.Apply();
        }

        private Color LightAt(NakigaraBrain boss, float angle, float strength)
        {
            float light = 0f;
            for (int i = 0; i < Arms.Length; i++)
            {
                if (boss.Working(Arms[i]) == NakigaraParts.None) continue;
                float ahead = Mathf.Repeat((angle - AngleOf(i)) * _spin, 360f); // 腕から進む向きへ何度先か
                if (ahead > 150f) continue;
                float wave = Mathf.Repeat(ahead / 50f - Time.time * 2.2f, 1f); // 先へ流れる明滅
                light = Mathf.Max(light, (1f - ahead / 150f) * wave * wave);
            }
            return NakigaraMark.Fade(Color.Lerp(NakigaraMark.Danger, new Color(1f, 0.35f, 0.3f, 0.9f), light), strength);
        }

        // 回った勢いが少し残り、それから両腕が垂れる。
        public override void Recover(NakigaraBrain boss, float rate)
        {
            Vector2 head = boss.Motion.Position;
            float drift = _turned + 45f * (1f - Mathf.Exp(-rate * 6f));
            float fall = Mathf.SmoothStep(0f, 1f, (rate - 0.15f) / 0.5f);
            boss.Pose.SetHand(BothArms, NakigaraHand.Normal);
            for (int i = 0; i < Arms.Length; i++)
            {
                if (boss.Working(Arms[i]) == NakigaraParts.None) continue;
                float side = i == 0 ? -1f : 1f;
                float keep = _turned;
                _turned = drift;
                Vector2 thrown = PalmOf(head, i, _radius);
                _turned = keep;
                Vector2 shoulder = head + boss.Motion.FaceRight * (side * 1.8f);
                Vector2 hang = shoulder - boss.Motion.Up * 3.1f +
                    boss.Motion.Right * (Mathf.Sin(rate * Mathf.PI * 4f) * 0.5f * (1f - rate));
                boss.Motion.Reach(Arms[i], Vector2.Lerp(thrown, hang, fall), Vector2.Lerp(head, shoulder, fall));
            }
        }

        public override void Finish()
        {
            base.Finish();
            if (_mark != null) _mark.Hide();
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
