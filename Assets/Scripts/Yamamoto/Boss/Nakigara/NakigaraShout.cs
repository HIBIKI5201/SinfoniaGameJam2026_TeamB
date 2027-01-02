using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 叫びの波紋と、口を中心にした空間のゆがみ。見た目だけで、ダメージも効果もない。
    /// 名乗り、形態の移行、いつもの咆哮、両腕を失った嘆きで、同じものを使う。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraShout : MonoBehaviour
    {
        private const int Rings = 3;

        [SerializeField, Min(1f), Tooltip("波紋が広がる半径（ユニット）")] private float _ringRadius = 14f;
        [SerializeField] private Color _ringColor = new Color(0.86f, 0.84f, 0.9f, 0.5f);
        [SerializeField, Min(0.5f), Tooltip("口元で強くゆがむ半径（ユニット）")] private float _mouthRadius = 3.2f;
        [SerializeField, Min(1f), Tooltip("外へ広がるゆがみの半径（ユニット）")] private float _warpRadius = 10f;

        /// <summary>始めた回数。検証用。</summary>
        public int Count { get; private set; }

        private readonly Vector2[] _ring = new Vector2[49];
        private NakigaraBrain _boss;
        private NakigaraMark _mark;
        private NakigaraWarp.Pulse _near, _far;
        private float _elapsed, _seconds;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            GetComponent<BossBattle>().StateChanged += state =>
            {
                if (state == BossState.Waiting) End();
            };
        }

        private void Start() => _mark = NakigaraMark.Create("叫びの波紋", _boss.Pose.PaintMaterial, 16);

        /// <summary>seconds 秒の叫びを始める。口が動けば、中心もついていく。</summary>
        public void Play(float seconds)
        {
            Count++;
            _elapsed = 0f;
            _seconds = seconds;
            Vector2 mouth = _boss.Pose.MouthAt(_boss.Motion.Position);
            _near = _boss.Waves.Warp.AddPulse(mouth, _mouthRadius, seconds, 1.6f);
            _far = _boss.Waves.Warp.AddPulse(mouth, _warpRadius, seconds, 1f, true);
        }

        private void Update()
        {
            if (_seconds <= 0f || _boss.Delta <= 0f) return;
            _elapsed += _boss.Delta;
            if (_elapsed >= _seconds)
            {
                End();
                return;
            }
            Vector2 mouth = _boss.Pose.MouthAt(_boss.Motion.Position);
            _near.Center = _far.Center = mouth;
            _mark.Clear();
            for (int i = 0; i < Rings; i++) DrawRing(mouth, _elapsed / _seconds - i * 0.12f);
            _mark.Apply();
        }

        private void DrawRing(Vector2 center, float rate)
        {
            if (rate <= 0f) return;
            float radius = _ringRadius * (1f - (1f - rate) * (1f - rate));
            for (int i = 0; i < _ring.Length; i++)
            {
                float turn = i * Mathf.PI * 2f / (_ring.Length - 1);
                _ring[i] = center + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * radius;
            }
            _mark.Band(_ring, 0.3f * (1f - rate) + 0.05f * _boss.Zoom, NakigaraMark.Fade(_ringColor, 1f - rate));
        }

        private void End()
        {
            _seconds = 0f;
            if (_mark != null) _mark.Hide();
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
