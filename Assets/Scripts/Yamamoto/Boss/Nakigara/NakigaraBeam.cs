using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 瘴気ビーム。口に瘴気を集めて撃つ。壁で止まり、当たった場所で飛び散る。
    /// 第1形態は同じ向きに撃ち続ける。第2形態からは、端で少し撃ってから反対の端まで振る。
    /// 撃つ間は頭を動かさない。腕は広げるだけで攻撃しないが、弾は当たる。
    /// </summary>
    public sealed class NakigaraBeam : NakigaraAttack
    {
        private const NakigaraParts BothArms = NakigaraParts.LeftArm | NakigaraParts.RightArm;
        private const int FanLines = 24;

        [Header("光線")]
        [SerializeField, Min(0.05f), Tooltip("判定の太さ（ユニット）")] private float _width = 0.65f;
        [SerializeField, Min(0.1f), Tooltip("向きを変えずに撃つ秒数（第1形態）")] private float _fixedSeconds = 1.3f;
        [Header("掃射")]
        [SerializeField, Range(1, 4), Tooltip("この形態から振る")] private int _sweepForm = 2;
        [SerializeField, Range(0f, 80f), Tooltip("シスターの方向から左右へ開く角度")] private float _sweepAngle = 30f;
        [SerializeField, Min(0f), Tooltip("振り始めるまで、端で撃つ秒数")] private float _startSeconds = 0.25f;
        [SerializeField, Min(0.1f), Tooltip("端から端まで振る秒数")] private float _sweepSeconds = 1.5f;
        [Header("色")]
        [SerializeField] private Color _core = new Color(0.97f, 0.9f, 1f, 1f);
        [SerializeField] private Color _body = new Color(0.72f, 0.16f, 1f, 0.95f);
        [SerializeField] private Color _edge = new Color(0.16f, 0.02f, 0.26f, 0.85f);
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("瘴気を集め始めるとき")] private AudioGroup _gatherSe;
        [SerializeField, Tooltip("撃ち始め。向きを変えずに撃つとき")] private AudioGroup _fireSe;
        [SerializeField, Tooltip("撃ち始め。振りながら撃つとき")] private AudioGroup _sweepSe;
        [SerializeField, Tooltip("撃ち終わり")] private AudioGroup _endSe;

        private NakigaraMark _mark, _light;
        private NakigaraBlow _blow;
        private Vector2 _mouth, _first, _last;
        private bool _sweeps;
        private readonly Vector2[] _line = new Vector2[2];
        private readonly List<Vector2> _fan = new List<Vector2>();

        public override NakigaraParts Parts => NakigaraParts.Head | BothArms;
        /// <summary>今の光線の向き。検証用。</summary>
        public Vector2 Direction { get; private set; }

        private void Start()
        {
            Material paint = GetComponent<NakigaraPose>().PaintMaterial;
            _mark = NakigaraMark.Create("瘴気ビームの予告", paint, 2);
            _light = NakigaraMark.Create("瘴気ビーム", paint, 16);
        }

        protected override bool AllowsSide => true;
        public override bool AllowsPair => true;

        // 腕の振り下ろし（約0.4秒）と重なる間に光線が通る、振り始めの扇形だけを調べる。その後は光線だけになる。
        public override bool Threatens(Vector2 point, float margin)
        {
            Vector2 turned = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(_first, _last) * 0.25f) * _first;
            Vector2 way = point - _mouth, middle = (_first + turned).normalized;
            float reach = _width * 0.5f + margin;
            if (Vector2.Angle(way, middle) <= Vector2.Angle(_first, turned) * 0.5f) return true;
            return DistanceTo(point, _mouth, _mouth + _first * 40f) < reach || DistanceTo(point, _mouth, _mouth + turned * 40f) < reach;
        }
        protected override int StrongForm(NakigaraBrain boss) => _sweepForm;

        // 発射口は、光線を飛ばすとき（SetLine）と同じ太さで調べる。中心だけでは、壁際で長さ0の光線になる。
        private bool IsMouthClear(NakigaraBrain boss, Vector2 mouth) => !boss.IsCovered(mouth, _width * 0.5f);
        protected override bool IsClear(NakigaraBrain boss, Vector2 head) => IsMouthClear(boss, boss.Pose.MouthAt(head));

        // 選ぶときに口が塞がっていれば、壁から離れるのを待たずに、ほかの技に任せる。
        public override bool IsUsable(NakigaraBrain boss) =>
            base.IsUsable(boss) && (boss.Current == this || IsClear(boss, boss.Motion.Position));

        // 撃つ間の口は、頭が止まる場所で決まる。
        public override bool CanStartHere(NakigaraBrain boss) =>
            base.CanStartHere(boss) && IsClear(boss, boss.Motion.StopPoint);

        public override void Aim(NakigaraBrain boss)
        {
            _blow = new NakigaraBlow();
            _mouth = boss.Pose.MouthAt(boss.Motion.HoldPoint);
            Vector2 way = boss.Sister - _mouth;
            Vector2 center = way.sqrMagnitude > 0.01f ? way.normalized : -boss.Motion.FaceUp;
            _sweeps = boss.Battle.Form >= _sweepForm;
            float angle = _sweeps ? _sweepAngle * (Random.value < 0.5f ? -1f : 1f) : 0f;
            _first = Quaternion.Euler(0f, 0f, angle) * center;
            _last = Quaternion.Euler(0f, 0f, -angle) * center;
            Direction = _first;
            boss.Pose.Gather.transform.position = _mouth;
            boss.Pose.Gather.Play();
            boss.Sound.PlayAttack(_gatherSe);
        }

        public override void Warn(NakigaraBrain boss, float rate)
        {
            boss.Pose.Jaw = Mathf.Lerp(0.2f, 1f, rate);
            SpreadArms(boss, rate * 2f);

            // 予兆の間は、撃ち始めの線だけを見せる。どちらへ振るかはまだ見せない。
            _mark.Clear();
            SetLine(boss);
            _mark.Warning(_line, _width, boss.Zoom, Mathf.Lerp(0.5f, 1f, rate));
            _mark.Apply();

            float size = Mathf.Lerp(0.1f, 0.6f, rate) * (1f + 0.08f * Mathf.Sin(Time.time * 40f));
            _light.Clear();
            _light.Disc(_mouth, size * 1.5f, _body, NakigaraMark.Fade(_edge, 0f));
            _light.Disc(_mouth, size * 0.6f, _core, NakigaraMark.Fade(_core, 0.1f));
            _light.Apply();
        }

        private void SpreadArms(NakigaraBrain boss, float rate)
        {
            NakigaraParts arms = boss.Working(BothArms);
            Vector2 head = boss.Motion.HoldPoint, right = boss.Motion.FaceRight, up = boss.Motion.FaceUp;
            foreach (var arm in new[] { NakigaraParts.LeftArm, NakigaraParts.RightArm })
            {
                if ((arms & arm) == 0) continue;
                float side = arm == NakigaraParts.LeftArm ? -1f : 1f;
                boss.Motion.Reach(arm, head + right * (side * 4.6f) + up * 0.9f,
                    head + right * (side * 1.9f) + up * 0.2f, Mathf.Clamp01(rate));
            }
        }

        private void SetLine(NakigaraBrain boss)
        {
            _line[0] = _mouth;
            _line[1] = _mouth + Direction * boss.ClearLength(_mouth, Direction, _width * 0.5f);
        }

        public override bool IsBlocked(NakigaraBrain boss) => !IsMouthClear(boss, _mouth);

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            if (Live == NakigaraParts.None) Fire(boss);
            float total = _sweeps ? _startSeconds + _sweepSeconds : _fixedSeconds;
            if (_sweeps)
            {
                float turn = Mathf.Clamp01((elapsed - _startSeconds) / _sweepSeconds);
                Direction = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(_first, _last) * turn) * _first;
            }
            SpreadArms(boss, 1f);
            SetLine(boss);
            boss.Hit(_blow, _line[0], _line[1], _width * 0.5f);
            ShowLight(boss, Mathf.Clamp01((total - elapsed) / 0.12f));
            return elapsed >= total;
        }

        private void Fire(NakigaraBrain boss)
        {
            Live = NakigaraParts.Head;
            boss.Pose.Gather.Stop();
            boss.Pose.Splash.Play();
            boss.Sound.PlayAttack(_sweeps ? _sweepSe : _fireSe);

            _mark.Clear();
            if (_sweeps)
            {
                _fan.Clear();
                for (int i = 0; i <= FanLines; i++)
                {
                    float angle = Vector2.SignedAngle(_first, _last) * i / FanLines;
                    Vector2 way = Quaternion.Euler(0f, 0f, angle) * _first;
                    _fan.Add(_mouth + way * boss.ClearLength(_mouth, way, _width * 0.5f));
                }
                _mark.Fan(_mouth, _fan, NakigaraMark.Fade(NakigaraMark.Danger, 0.7f));
            }
            _mark.Apply();
        }

        private void ShowLight(NakigaraBrain boss, float strength)
        {
            float shake = 1f + 0.12f * Mathf.Sin(Time.time * 55f);
            _light.Clear();
            _light.Band(_line, _width, NakigaraMark.Fade(_edge, strength));
            _light.Band(_line, _width * 0.68f * shake, NakigaraMark.Fade(_body, strength));
            _light.Band(_line, _width * 0.26f * shake, NakigaraMark.Fade(_core, strength));
            _light.Disc(_mouth, 0.6f * shake, NakigaraMark.Fade(_core, strength), NakigaraMark.Fade(_body, 0f));
            Vector2 end = _line[1] + Direction * (_width * 0.4f);
            _light.Disc(end, 0.8f * shake, NakigaraMark.Fade(_body, strength), NakigaraMark.Fade(_edge, 0f));
            _light.Apply();
            boss.Pose.Splash.transform.position = end;
            boss.Pose.Splash.transform.rotation = Quaternion.FromToRotation(Vector3.forward, -Direction);
        }

        // 口から瘴気が漏れ、頭が垂れる。
        public override void Recover(NakigaraBrain boss, float rate)
        {
            if (!boss.Pose.Leak.isPlaying && rate < 0.6f) boss.Pose.Leak.Play();
            if (rate >= 0.6f) boss.Pose.Leak.Stop();
            float down = Mathf.Sin(Mathf.Clamp01(rate * 1.2f) * Mathf.PI);
            boss.Pose.Jaw = 0.5f * down;
            boss.Pose.Tilt = 12f * down;
            boss.Pose.Drop = 0.35f * down;
            boss.Pose.Leak.transform.position = boss.Pose.MouthAt(boss.Motion.Position);
        }

        public override void Finish()
        {
            if (Live != NakigaraParts.None) EnemyAudio.Play(_endSe);
            base.Finish();
            if (_mark == null) return;
            _mark.Hide();
            _light.Hide();
            NakigaraPose pose = GetComponent<NakigaraPose>();
            pose.Gather.Stop();
            pose.Splash.Stop();
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
            if (_light != null) Destroy(_light.gameObject);
        }
    }
}
