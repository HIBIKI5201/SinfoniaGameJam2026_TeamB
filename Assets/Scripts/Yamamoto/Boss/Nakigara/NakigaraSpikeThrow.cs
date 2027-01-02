using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 骨のトゲ。開いた手に集めた瘴気を振り抜き、三日月の軌跡を3本のトゲに固めて扇状に飛ばす。
    /// 第3形態は、振り下ろしの後に狙い直して振り上げ、もう3本投げる。やさしい難易度では1回だけ。
    /// 飛んだ後のトゲは NakigaraSpikes が受け持つので、腕が壊れても残る。
    /// </summary>
    public sealed class NakigaraSpikeThrow : NakigaraAttack
    {
        private const NakigaraParts BothArms = NakigaraParts.LeftArm | NakigaraParts.RightArm;
        private const int Count = 3;
        // 予兆の中の区切り。集める → 振り抜く → 3か所に固まる → 先端が光る
        private const float GatherEnd = 0.38f, SwingEnd = 0.58f, FormEnd = 0.78f;

        [Header("投げ方")]
        [SerializeField, Tooltip("左右のトゲの角度（度）")] private float _spread = 25f;
        [SerializeField, Min(0.5f), Tooltip("肩からトゲが固まる場所までの距離")] private float _distance = 2.4f;
        [SerializeField, Tooltip("手を振る角度。狙いの向きから片側（度）")] private float _swing = 75f;
        [Header("2回目")]
        [SerializeField, Range(1, 4), Tooltip("この形態から2回投げる。4なら1回だけ")] private int _secondForm = 3;
        [SerializeField, Min(0.1f), Tooltip("2回目の予兆の秒数")] private float _againSeconds = 0.65f;
        [Header("瘴気の色")]
        [SerializeField] private Color _dark = new Color(0.2f, 0.03f, 0.32f, 0.85f);
        [SerializeField] private Color _bright = new Color(0.8f, 0.5f, 1f, 0.95f);
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("手に瘴気を集めるとき")] private AudioGroup _gatherSe;
        [SerializeField, Tooltip("手を振り抜くとき")] private AudioGroup _swingSe;
        [SerializeField, Tooltip("トゲが飛ぶとき")] private AudioGroup _throwSe;

        private readonly NakigaraSpike[] _forming = new NakigaraSpike[Count];
        private readonly Vector2[] _trail = new Vector2[31];
        private NakigaraMark _mark;
        private NakigaraParts _arm = NakigaraParts.RightArm;
        private Vector2 _pivot, _way, _palm, _palmFrom;
        private bool _second, _swung;

        public override NakigaraParts Parts => _arm;
        protected override NakigaraParts SeenParts => _arm;
        private float Side => _arm == NakigaraParts.LeftArm ? -1f : 1f;

        private void Start() =>
            _mark = NakigaraMark.Create("骨のトゲの瘴気", GetComponent<NakigaraPose>().PaintMaterial, 15);

        public override bool IsUsable(NakigaraBrain boss) =>
            Weight > 0f && boss.Battle.Form >= FirstForm && boss.Working(BothArms) != NakigaraParts.None;

        // シスターのいる側の腕。その腕がなければ残った腕を使う。
        protected override void Prepare(NakigaraBrain boss, Vector2 head)
        {
            NakigaraParts natural = boss.Motion.ToLocal(head).x <= 0f ? NakigaraParts.RightArm : NakigaraParts.LeftArm;
            NakigaraParts working = boss.Working(BothArms);
            _arm = (working & natural) != 0 ? natural : working;
        }

        // 肩とシスターの間の、まん中のトゲが固まる場所が石の中なら、始めない。
        protected override bool IsClear(NakigaraBrain boss, Vector2 head)
        {
            Vector2 shoulder = Shoulder(boss, head);
            return !boss.IsWall(shoulder + (boss.Sister - shoulder).normalized * _distance);
        }

        public override bool UsesArms => true;
        protected override bool AllowsSide => true;
        protected override int StrongForm(NakigaraBrain boss) => boss.IsEasy ? 0 : _secondForm;

        // 1回につき、使う腕の側の目を1回。
        public override void ListEyes(NakigaraBrain boss, List<NakigaraParts> order)
        {
            order.Add(_arm);
            if (StrongForm(boss) > 0 && boss.SkillForm >= StrongForm(boss)) order.Add(_arm);
        }

        public override void Aim(NakigaraBrain boss)
        {
            _second = false;
            boss.Pose.SetHand(_arm, NakigaraHand.Open);
            TakeAim(boss, boss.Motion.HoldPoint);
            _palmFrom = PointAt(StartAngle);
        }

        private void TakeAim(NakigaraBrain boss, Vector2 head)
        {
            _pivot = Shoulder(boss, head);
            Vector2 way = boss.Sister - _pivot;
            _way = way.sqrMagnitude > 0.01f ? way.normalized : -boss.Motion.Up;
            _swung = false;
            boss.Sound.PlayAttack(_gatherSe);
        }

        private Vector2 Shoulder(NakigaraBrain boss, Vector2 head) =>
            head + boss.Motion.FaceRight * (Side * 1.8f) + boss.Motion.FaceUp * 0.3f;

        // 1回目は外側の上から内側の下へ、2回目はその逆へ振る。
        private float StartAngle => (_second ? -1f : 1f) * Side * _swing;

        private static Vector2 Turn(Vector2 way, float angle) => Quaternion.Euler(0f, 0f, angle) * way;
        private Vector2 PointAt(float angle) => _pivot + Turn(_way, angle) * _distance;

        // どのトゲも、肩から広がる向きへ飛ぶ。
        private float AngleOf(int spike) => (spike - 1) * _spread;

        public override void Warn(NakigaraBrain boss, float rate)
        {
            float swing = Mathf.Clamp01((rate - GatherEnd) / (SwingEnd - GatherEnd));
            float form = Mathf.Clamp01((rate - SwingEnd) / (FormEnd - SwingEnd));
            float angle = Mathf.Lerp(StartAngle, -StartAngle, swing);
            _palm = swing > 0f ? PointAt(angle) :
                Vector2.Lerp(_palmFrom, PointAt(StartAngle), Mathf.SmoothStep(0f, 1f, rate / GatherEnd));
            boss.Motion.Reach(_arm, _palm, Shoulder(boss, boss.Motion.Position), _second ? 1f : Mathf.Clamp01(rate / 0.3f));

            if (swing > 0f && !_swung)
            {
                _swung = true;
                EnemyAudio.Play(_swingSe);
            }
            if (form > 0f) Form(boss, form);

            _mark.Clear();
            if (swing < 1f) DrawPalm(rate / GatherEnd);
            if (swing > 0f && form < 1f) DrawTrail(angle, form);
            if (rate > FormEnd) DrawTips((rate - FormEnd) / (1f - FormEnd));
            _mark.Apply();
        }

        private void Form(NakigaraBrain boss, float rate)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_forming[i] == null) _forming[i] = boss.Spikes.Make(PointAt(AngleOf(i)), Turn(_way, AngleOf(i)));
                _forming[i].Grow(rate);
            }
        }

        // 手のひらに集まる瘴気。
        private void DrawPalm(float rate)
        {
            float radius = 0.55f * Mathf.Clamp01(rate);
            _mark.Disc(_palm, radius, _bright, NakigaraMark.Fade(_dark, 0.2f));
        }

        // 手が通った跡の三日月。固まるときは、一番近いトゲの場所へ寄っていく。
        private void DrawTrail(float angle, float form)
        {
            int last = _trail.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                float at = Mathf.Lerp(StartAngle, angle, i / (float)last);
                float near = Mathf.Clamp(Mathf.Round(at / _spread), -1f, 1f) * _spread;
                _trail[i] = PointAt(Mathf.Lerp(at, near, form));
            }
            for (int i = 0; i <= last; i++)
            {
                float middle = Mathf.Sin(i / (float)last * Mathf.PI);
                _mark.Rib(_trail, i, 0.7f * middle, NakigaraMark.Fade(Color.Lerp(_dark, _bright, middle * 0.6f), 1f - form * 0.7f));
            }
        }

        private void DrawTips(float rate)
        {
            float light = Mathf.Sin(rate * Mathf.PI * 0.5f);
            foreach (var spike in _forming)
                _mark.Disc(spike.Tip, 0.34f * light, new Color(0.97f, 0.9f, 1f, light), NakigaraMark.Fade(_bright, 0f));
        }

        public override bool IsBlocked(NakigaraBrain boss)
        {
            for (int i = 0; i < Count; i++)
                if (!boss.IsWall(PointAt(AngleOf(i)))) return false;
            return true;
        }

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            if (!_second)
            {
                Throw(boss);
                if (boss.IsEasy || boss.SkillForm < _secondForm) return true;
                _second = true;
                _palmFrom = _palm;
                TakeAim(boss, boss.Motion.Position);
                boss.Battle.SetWarning(true);
                return false;
            }
            float rate = Mathf.Clamp01(elapsed / _againSeconds);
            Warn(boss, rate);
            if (rate < 1f) return false;
            Throw(boss);
            return true;
        }

        private void Throw(NakigaraBrain boss)
        {
            Form(boss, 1f);
            for (int i = 0; i < Count; i++)
            {
                _forming[i].Launch();
                _forming[i] = null; // ここからは腕と関係なく飛ぶ
            }
            _mark.Hide();
            EnemyAudio.Play(_throwSe);
        }

        // 振り抜いた腕の力が抜け、肩から垂れる。
        public override void Recover(NakigaraBrain boss, float rate)
        {
            if (boss.Working(_arm) == NakigaraParts.None) return;
            Vector2 shoulder = Shoulder(boss, boss.Motion.Position);
            Vector2 hang = shoulder - boss.Motion.Up * 3f + boss.Motion.Right * (Mathf.Sin(rate * Mathf.PI * 4f) * 0.5f * (1f - rate));
            boss.Pose.SetHand(_arm, NakigaraHand.Normal);
            boss.Motion.Reach(_arm, Vector2.Lerp(_palm, hang, Mathf.SmoothStep(0f, 1f, rate * 2f)), shoulder);
        }

        public override void StopParts(NakigaraParts parts)
        {
            base.StopParts(parts);
            if ((parts & _arm) != 0) DropForming();
        }

        // まだ投げていないトゲは消える。
        private void DropForming()
        {
            for (int i = 0; i < Count; i++)
            {
                if (_forming[i] != null) _forming[i].Vanish();
                _forming[i] = null;
            }
        }

        public override void Finish()
        {
            base.Finish();
            DropForming();
            if (_mark != null) _mark.Hide();
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
