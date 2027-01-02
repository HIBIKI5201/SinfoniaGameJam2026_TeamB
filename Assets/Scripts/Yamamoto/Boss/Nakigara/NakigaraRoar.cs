using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 咆哮。通常視界の中に刺さっているトゲ全部に、同時にヒビを入れる。シスターには何もしない。
    /// ヒビのないトゲが3本以上あるときに選ばれる。形態が進んだときは、代わりに慟哭（NakigaraLament）を行う。
    /// </summary>
    public sealed class NakigaraRoar : NakigaraAttack
    {
        [Header("咆哮")]
        [SerializeField, Min(0), Tooltip("通常視界に、ヒビのないトゲがこの本数以上あれば選ばれる")] private int _needSpikes = 3;
        [SerializeField, Min(0.1f), Tooltip("口を開けて叫ぶ秒数。この後の隙と合わせて、止まっている時間になる")] private float _shoutSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("頭を仰け反らせる高さ")] private float _lift = 0.6f;
        [SerializeField, Tooltip("頭を仰け反らせる角度（度）")] private float _lean = 14f;
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("息を吸うとき")] private AudioGroup _breathSe;
        [SerializeField, Tooltip("叫ぶとき")] private AudioGroup _roarSe;

        private Vector2 _head, _up;
        private float _side;
        private bool _shouted;

        // 反復で試すときは、トゲがなくても使える。
        public override bool IsUsable(NakigaraBrain boss) =>
            base.IsUsable(boss) && (boss.Mode == NakigaraMode.Repeat || boss.Spikes.CountInView() >= _needSpikes);

        public override void Aim(NakigaraBrain boss)
        {
            _shouted = false;
            _head = boss.Motion.HoldPoint;
            _up = boss.Motion.FaceUp;
            // シスターと反対側へ反る。
            _side = Vector2.Dot(_head - boss.Sister, boss.Motion.FaceRight) >= 0f ? -1f : 1f;
            boss.Pose.Gather.Play();
            boss.Sound.PlayAttack(_breathSe);
        }

        public override void Warn(NakigaraBrain boss, float rate)
        {
            float lean = Mathf.SmoothStep(0f, 1f, rate);
            boss.Motion.Place(NakigaraParts.Head, _head + _up * (_lift * lean));
            boss.Pose.Gather.transform.position = boss.Pose.MouthAt(boss.Motion.Position);
            boss.Pose.Tilt = _side * _lean * lean;
            boss.Pose.Jaw = Mathf.Lerp(0f, 0.5f, lean);
        }

        public override bool Strike(NakigaraBrain boss, float elapsed)
        {
            if (!_shouted)
            {
                _shouted = true;
                boss.Pose.Gather.Stop();
                boss.Pose.Jaw = 1f;
                boss.Spikes.CrackInView();
                GetComponent<NakigaraShout>().Play(_shoutSeconds);
                boss.Sound.PlayAttack(_roarSe);
            }
            float rate = Mathf.Clamp01(elapsed / _shoutSeconds);
            boss.Pose.Tilt = _side * _lean + Mathf.Sin(elapsed * 70f) * 2f;
            return rate >= 1f;
        }

        protected override bool AllowsSide => true;

        public override void Recover(NakigaraBrain boss, float rate)
        {
            float back = 1f - Mathf.SmoothStep(0f, 1f, rate * 1.5f);
            boss.Pose.Tilt = _side * _lean * back;
            boss.Pose.Jaw = back;
        }
    }
}
