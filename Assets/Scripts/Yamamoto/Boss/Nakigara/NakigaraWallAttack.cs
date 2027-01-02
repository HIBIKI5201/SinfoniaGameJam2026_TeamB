using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 進路封鎖。灯が進む先の、決めておいた場所の1つを子供スケルトンの壁でふさぐ。
    /// 向かい合う面の瘴気で予告し、両側から伸びて中央でつながる。
    /// 合う場所がないときは選ばれず、ほかの技になる。
    /// </summary>
    [RequireComponent(typeof(NakigaraWalls))]
    public sealed class NakigaraWallAttack : NakigaraAttack
    {
        [Header("場所")]
        [SerializeField, Tooltip("シスターから灯の進む向きへの距離の最小と最大（ユニット）")] private Vector2 _distance = new Vector2(4f, 7f);
        [SerializeField, Tooltip("壁を作れる場所の一覧。双回廊を原点に置いたときのワールド座標")] private NakigaraWallSpot[] _spots;
        [Header("予告の瘴気")]
        [SerializeField] private Color _core = new Color(0.07f, 0.008f, 0.13f, 0.95f);
        [SerializeField] private Color _edge = new Color(0.16f, 0.02f, 0.3f, 0f);
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("瘴気が湧き始めたとき")] private AudioGroup _warnSe;

        private readonly List<NakigaraWallSpot> _choices = new List<NakigaraWallSpot>();
        private NakigaraMark _mark;
        private NakigaraWallSpot _spot;
        private bool _found, _built;

        public NakigaraWallSpot[] Spots => _spots;

        private void Start() =>
            _mark = NakigaraMark.Create("壁の予告の瘴気", GetComponent<NakigaraPose>().PaintMaterial, 5);

        public override bool IsUsable(NakigaraBrain boss) =>
            base.IsUsable(boss) && boss.Walls.HasRoom && Collect(boss) > 0;

        protected override bool AllowsSide => true;

        /// <summary>今使える場所を集めて、その数を返す。</summary>
        public int Collect(NakigaraBrain boss)
        {
            _choices.Clear();
            Vector2 way = boss.LampWay;
            if (way == Vector2.zero) return 0; // 灯が止まっているときは、行く先が決まらない
            foreach (var spot in _spots)
                if (Fits(boss, spot, way)) _choices.Add(spot);
            return _choices.Count;
        }

        // 進む向きと直角で、距離が合い、シスターの通り道をふさぎ、間に石や別の壁がないこと。
        private bool Fits(NakigaraBrain boss, NakigaraWallSpot spot, Vector2 way)
        {
            if (Mathf.Abs(Vector2.Dot(spot.Way, way)) > 0.1f) return false;
            float ahead = Vector2.Dot(spot.Center - boss.Sister, way);
            if (ahead < _distance.x || ahead > _distance.y) return false;
            float along = Vector2.Dot(boss.Sister - spot.from, spot.Way);
            if (along < 0f || along > spot.Length) return false;
            float gap = ahead - boss.Walls.Thickness * 0.5f;
            if (boss.ClearLength(boss.Sister, way, 0.1f, gap) < gap - 0.15f) return false;
            return !boss.Walls.IsTaken(spot) && !boss.Spikes.IsNear(spot.from, spot.to, boss.Walls.Thickness);
        }

        public override void Aim(NakigaraBrain boss)
        {
            _built = false;
            _found = Collect(boss) > 0;
            if (_found) _spot = _choices[Random.Range(0, _choices.Count)];
            boss.Sound.PlayAttack(_warnSe);
        }

        // 赤い範囲は出さず、両側の面に黒紫の瘴気を湧かせるだけにする。
        public override void Warn(NakigaraBrain boss, float rate)
        {
            boss.Pose.Tilt = Mathf.Sin(rate * Mathf.PI * 2f) * 6f;
            boss.Pose.Jaw = 0.35f * rate;
            if (_found) DrawMiasma(boss, rate);
        }

        private void DrawMiasma(NakigaraBrain boss, float rate)
        {
            _mark.Clear();
            DrawFace(boss, _spot.from, _spot.Way, rate);
            DrawFace(boss, _spot.to, -_spot.Way, rate);
            _mark.Apply();
        }

        // 面の上で、泡のように大きさを変えながら湧く瘴気。inward は通路の内側への向き。
        private void DrawFace(NakigaraBrain boss, Vector2 face, Vector2 inward, float rate)
        {
            var side = new Vector2(-inward.y, inward.x);
            for (int i = 0; i < 7; i++)
            {
                float place = (i / 6f - 0.5f) * boss.Walls.Thickness * 1.3f;
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f + i * 1.9f);
                Vector2 point = face + side * place + inward * (0.08f + 0.55f * rate * beat);
                _mark.Disc(point, (0.2f + 0.22f * beat) * (0.4f + 0.6f * rate), NakigaraMark.Fade(_core, 0.4f + 0.6f * rate), _edge);
            }
            _mark.Disc(face, boss.Walls.Thickness * 0.8f * rate, NakigaraMark.Fade(_core, rate), _edge);
        }

        public override bool IsBlocked(NakigaraBrain boss) => !_found || !boss.Walls.HasRoom;

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            if (!_built)
            {
                _built = true;
                boss.Walls.Build(_spot);
            }
            float rate = Mathf.Clamp01(elapsed / boss.Walls.GrowSeconds);
            DrawMiasma(boss, 1f - rate);
            boss.Pose.Jaw = 0.8f;
            return rate >= 1f;
        }

        public override void Recover(NakigaraBrain boss, float rate)
        {
            boss.Pose.Jaw = 0.8f * (1f - rate);
            boss.Pose.Drop = 0.25f * Mathf.Sin(rate * Mathf.PI);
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
