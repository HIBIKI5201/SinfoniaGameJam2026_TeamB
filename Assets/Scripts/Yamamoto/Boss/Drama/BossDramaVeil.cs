using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 演出で使う光と瘴気。薄い黄金のバリア、周りを覆う瘴気、体へ吸い込まれる渦、灯の輝き。
    /// 値（0から1）を外から決めると、毎フレーム描き直す。当たり判定はない。
    /// </summary>
    [DefaultExecutionOrder(210)] // 灯とカメラの場所が決まった後
    [DisallowMultipleComponent]
    public sealed class BossDramaVeil : MonoBehaviour
    {
        [SerializeField, Tooltip("板を塗る素材。泣骸の絵と同じもの")] private Material _paint;
        [Header("バリア")]
        [SerializeField, Min(0.5f), Tooltip("半径（ユニット）。シスターと頭上の灯が入る大きさ")] private float _radius = 2.3f;
        [SerializeField] private Color _gold = new Color(1f, 0.83f, 0.42f, 1f);
        [Header("瘴気")]
        [SerializeField] private Color _dark = new Color(0.03f, 0.01f, 0.05f, 1f);
        [SerializeField] private Color _violet = new Color(0.36f, 0.13f, 0.58f, 0.6f);

        /// <summary>バリアの現れ具合。</summary>
        public float Barrier { get; set; }
        /// <summary>外を覆う瘴気。1でバリアの外が全部見えなくなる。</summary>
        public float Cover { get; set; }
        /// <summary>渦の強さ。</summary>
        public float Vortex { get; set; }
        /// <summary>灯の輝き。1を超えると大きく光る。</summary>
        public float Glow { get; set; }
        /// <summary>渦が吸い込まれる場所。</summary>
        public Vector2 VortexCenter { get; set; }
        /// <summary>渦へ瘴気を出している場所。</summary>
        public readonly List<Vector2> Sources = new List<Vector2>();
        public float Radius => _radius;

        private Transform _lamp;
        private BossDramaCamera _camera;
        private System.Func<Vector2> _barrierCenter;
        private NakigaraMark _front, _back, _inside;
        private readonly Vector2[] _line = new Vector2[13];

        public void Bind(Transform lamp, BossDramaCamera camera, System.Func<Vector2> barrierCenter)
        {
            _lamp = lamp;
            _camera = camera;
            _barrierCenter = barrierCenter;
            _inside = NakigaraMark.Create("バリアの中の瘴気", _paint, 4); // 地形より手前、シスターと灯より奥
            _back = NakigaraMark.Create("演出の渦と灯の光", _paint, 13);
            _front = NakigaraMark.Create("演出のバリアと瘴気", _paint, 27);
        }

        /// <summary>全部すぐに消す。</summary>
        public void Clear()
        {
            Barrier = Cover = Vortex = Glow = 0f;
            Sources.Clear();
            if (_front == null) return;
            _front.Hide();
            _back.Hide();
            _inside.Hide();
        }

        private void LateUpdate()
        {
            if (_front == null || Time.deltaTime <= 0f) return;
            _front.Clear();
            _back.Clear();
            _inside.Clear();
            if (Vortex > 0f) DrawVortex();
            if (Glow > 0f) DrawGlow();
            Vector2 center = _barrierCenter();
            if (Cover > 0f)
            {
                DrawCover(center);
                DrawInside(center);
            }
            if (Barrier > 0f) DrawBarrier(center);
            _front.Apply();
            _back.Apply();
            _inside.Apply();
        }

        private static Color Clear(Color color) => NakigaraMark.Fade(color, 0f);

        private void DrawBarrier(Vector2 center)
        {
            float time = Time.time, radius = _radius * Mathf.SmoothStep(0.2f, 1f, Barrier);
            Color inside = NakigaraMark.Fade(_gold, 0.05f * Barrier), edge = NakigaraMark.Fade(_gold, 0.24f * Barrier);
            _front.Ring(center, 0f, radius * 0.7f, inside, inside);
            _front.Ring(center, radius * 0.7f, radius, inside, edge);
            // 縁は細い2本の線。ゆっくり明滅する。
            float shine = Barrier * (0.72f + 0.16f * Mathf.Sin(time * 3f));
            _front.Ring(center, radius - 0.025f, radius + 0.035f, NakigaraMark.Fade(_gold, shine), NakigaraMark.Fade(_gold, shine));
            _front.Ring(center, radius + 0.035f, radius + 0.28f, NakigaraMark.Fade(_gold, shine * 0.4f), Clear(_gold));
            _front.Ring(center, radius * 0.93f, radius * 0.93f + 0.03f, NakigaraMark.Fade(_gold, shine * 0.35f),
                NakigaraMark.Fade(_gold, shine * 0.35f), 0.02f, time * 2f);
        }

        // 外が見えなくなる頃には、バリアの中の地形も隠す。マップが入れ替わる瞬間を見せないため。
        private void DrawInside(Vector2 center)
        {
            Color color = NakigaraMark.Fade(_dark, Mathf.InverseLerp(0.65f, 0.95f, Cover));
            _inside.Ring(center, 0f, _radius + 0.4f, color, color);
        }

        // 四方の外側からバリアの縁まで寄せる。
        private void DrawCover(Vector2 center)
        {
            float time = Time.time;
            float far = Vector2.Distance(center, _camera.Position) + _camera.Size * 2.1f + 2f;
            float inside = Mathf.Lerp(far, _radius + 0.05f, Mathf.SmoothStep(0f, 1f, Cover));
            float loose = Mathf.Clamp01((inside - _radius) * 0.5f); // 寄りきるまでは、縁が大きくゆらぐ
            _front.Ring(center, inside, inside + 0.5f + loose, Clear(_dark), _dark, 0.05f + 0.45f * loose, time * 1.6f);
            _front.Ring(center, inside + 0.5f + loose, inside + far + 40f, _dark, _dark, 0.05f + 0.45f * loose, time * 1.6f);
            for (int i = 0; i < 4; i++)
            {
                float start = inside + 0.6f + loose + i * 1.5f + 0.3f * Mathf.Sin(time * 0.9f + i);
                _front.Ring(center, start, start + 0.5f, Clear(_violet), NakigaraMark.Fade(_violet, 0.4f), 0.3f, time * (1.1f - i * 0.5f) + i * 2f);
                _front.Ring(center, start + 0.5f, start + 1.2f, NakigaraMark.Fade(_violet, 0.4f), Clear(_violet), 0.3f, time * (1.1f - i * 0.5f) + i * 2f);
            }
        }

        private void DrawVortex()
        {
            float time = Time.time;
            int last = _line.Length - 1;
            for (int arm = 0; arm < 6; arm++)
            {
                for (int i = 0; i <= last; i++)
                {
                    float rate = i / (float)last; // 0が外、1が中心
                    float turn = arm * Mathf.PI / 3f + time * 2.4f + rate * 3.2f;
                    float radius = Mathf.Lerp(4.6f, 0.15f, rate) * (0.94f + 0.06f * Mathf.Sin(time * 5f + arm));
                    _line[i] = VortexCenter + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn) * 0.8f) * radius;
                }
                for (int i = 0; i <= last; i++)
                {
                    float rate = i / (float)last;
                    _back.Rib(_line, i, Mathf.Lerp(0.75f, 0.1f, rate), NakigaraMark.Fade(_violet, Vortex * Mathf.Sin(rate * Mathf.PI) * 0.6f));
                }
            }
            for (int s = 0; s < Sources.Count; s++) DrawStream(Sources[s], s, time);
        }

        // 1体から漏れて、曲がりながら中心へ吸い込まれる瘴気。
        private void DrawStream(Vector2 from, int number, float time)
        {
            Vector2 way = VortexCenter - from;
            Vector2 bend = new Vector2(-way.y, way.x) * (number % 2 == 0 ? 0.22f : -0.16f);
            int last = _line.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                float rate = i / (float)last;
                _line[i] = from + way * rate + bend * (4f * rate * (1f - rate)) +
                    Vector2.up * (0.08f * Mathf.Sin(rate * 14f - time * 7f + number));
            }
            for (int i = 0; i <= last; i++)
                _back.Rib(_line, i, 0.16f, NakigaraMark.Fade(_violet, Vortex * (0.35f + 0.25f * Mathf.Sin(i * 0.9f - time * 9f + number))));
            for (int i = 0; i < 2; i++)
            {
                float rate = Mathf.Repeat(time * 0.8f + i * 0.5f + number * 0.13f, 1f);
                Vector2 point = from + way * rate + bend * (4f * rate * (1f - rate));
                _back.Disc(point, 0.24f, NakigaraMark.Fade(_violet, Vortex), Clear(_violet));
            }
        }

        private void DrawGlow()
        {
            Vector2 lamp = _lamp.position;
            var light = new Color(1f, 0.9f, 0.62f, Mathf.Min(0.75f, 0.45f * Glow));
            _back.Disc(lamp, 0.8f + 1.3f * Glow, light, Clear(light));
            _back.Disc(lamp, 0.35f + 0.5f * Glow, light, Clear(light));
        }

        private void OnDestroy()
        {
            if (_front != null) Destroy(_front.gameObject);
            if (_back != null) Destroy(_back.gameObject);
            if (_inside != null) Destroy(_inside.gameObject);
        }
    }
}
