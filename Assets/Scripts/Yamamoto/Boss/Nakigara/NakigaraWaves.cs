using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 床を走る衝撃波。着弾した場所から左右へ1本ずつ進み、低い段差は上り下りして、穴や高い壁や崖で消える。
    /// 進む面は出たときに決まり、途中で重力が変わっても変わらない。波どうしはすれ違う。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraWaves : MonoBehaviour
    {
        [SerializeField, Min(0.1f), Tooltip("進む速さ")] private float _speed = 7f;
        [SerializeField, Tooltip("判定の幅と高さ")] private Vector2 _size = new Vector2(0.5f, 0.9f);
        [SerializeField, Min(1f), Tooltip("一番遠くまで進む距離")] private float _maxLength = 12f;
        [SerializeField, Min(0f), Tooltip("上り下りできる段差の高さ")] private float _stepHeight = 2f;
        [SerializeField, Min(0.01f), Tooltip("撃破の後に消えるまでの秒数")] private float _fadeSeconds = 0.5f;
        [SerializeField, Tooltip("空間をゆがませる板")] private NakigaraWarp _warp;
        [SerializeField, Tooltip("細い輪郭の色")] private Color _edge = new Color(0.88f, 0.88f, 0.86f, 0.6f);

        private sealed class Wave
        {
            public NakigaraWavePath Path;
            public float Moved;
            public readonly NakigaraBlow Blow = new NakigaraBlow();
        }

        public int Count => _waves.Count;
        public float Height => _size.y;
        public float Speed => _speed;
        /// <summary>空間のゆがみ。叫びや着弾のゆがみも、ここへ足す。</summary>
        public NakigaraWarp Warp => _warp;

        private readonly List<Wave> _waves = new List<Wave>();
        private readonly Vector2[] _box = new Vector2[4];
        private readonly Vector2[] _line = new Vector2[13];
        private NakigaraBrain _boss;
        private NakigaraMark _mark;
        private float _left = 1f; // 撃破の後に、消えるまでの残り。1から0

        private void Start()
        {
            _boss = GetComponent<NakigaraBrain>();
            _mark = NakigaraMark.Create("衝撃波の輪郭", _boss.Pose.PaintMaterial, 16);
            _boss.Battle.StateChanged += state =>
            {
                _left = 1f;
                if (!state.IsOver()) Clear();
            };
        }

        /// <summary>予告で見せた道に、波を1本ずつ出す。</summary>
        public void Launch(IReadOnlyList<NakigaraWavePath> paths)
        {
            foreach (var path in paths) _waves.Add(new Wave { Path = path });
        }

        /// <summary>床の点 floor から左右へ進む道を調べる。up は着弾したときの重力の反対で、後から変わらない。</summary>
        public NakigaraWavePath[] FindPaths(Vector2 floor, Vector2 up)
        {
            var right = new Vector2(up.y, -up.x);
            return new[] { FindPath(floor, -right, up), FindPath(floor, right, up) };
        }

        private NakigaraWavePath FindPath(Vector2 floor, Vector2 way, Vector2 up)
        {
            var path = new NakigaraWavePath(floor, way, up);
            float height = 0f;
            for (float moved = NakigaraWavePath.Step; moved < _maxLength; moved += NakigaraWavePath.Step)
            {
                Vector2 ground = floor + way * moved;
                // 段の角とちょうど重なると側面に当たるので、少し先でもう一度調べる。
                if (!FindNext(ground, up, ref height) && !FindNext(ground + way * 0.04f, up, ref height)) break;
                path.Add(height);
            }
            return path;
        }

        // その場所の床の高さを調べる。穴、高すぎる壁、深すぎる崖ならfalse。
        private bool FindNext(Vector2 ground, Vector2 up, ref float height)
        {
            // 床のつなぎ目を壁と間違えないように、少し浮かせて調べる。段の上面とちょうど重ならない半端な値にする。
            const float Lift = 0.25f;
            float from = height + Lift;
            while (_boss.IsWall(ground + up * from))
            {
                from += 0.2f;
                if (from > height + _stepHeight + Lift + 0.01f) return false;
            }
            float length = from - height + _stepHeight + 0.05f;
            if (!_boss.FindWall(ground + up * from, -up, length, out Vector2 floor, out Vector2 normal, true)) return false;
            if (Vector2.Dot(normal, up) < 0.9f) return false;
            float next = Vector2.Dot(floor - ground, up);
            // 上った先に、波が通る高さがあるか。
            if (next > height + _stepHeight + 0.05f || _boss.IsWall(ground + up * (next + _size.y - 0.1f))) return false;
            height = Mathf.Abs(next - height) < 0.05f ? height : next;
            return true;
        }

        private void Update()
        {
            float dt = _boss.Delta;
            if (dt <= 0f) return;
            // 撃破の後は、当たらないまま遅く薄くなって消える。
            bool harmful = _boss.Battle.State == BossState.Fighting;
            if (!harmful) _left = Mathf.MoveTowards(_left, 0f, dt / _fadeSeconds);
            if (_left <= 0f) _waves.Clear();
            _mark.Clear();
            _warp.Clear();
            for (int i = _waves.Count - 1; i >= 0; i--)
            {
                Wave wave = _waves[i];
                wave.Moved += _speed * _left * dt;
                if (wave.Moved >= wave.Path.Length)
                {
                    _waves.RemoveAt(i);
                    continue;
                }
                Vector2 way = wave.Path.Way, center = wave.Path.At(wave.Moved) + wave.Path.Up * (_size.y * 0.5f);
                NakigaraShape.Box(_box, center, way, _size);
                if (harmful)
                {
                    _boss.HitShape(wave.Blow, _box, center, way);
                    _boss.Spikes.CrackTouching(_box);
                }
                // 出始めと消える直前は、薄くする。
                float strength = Mathf.Clamp01(Mathf.Min(wave.Moved + 0.2f, wave.Path.Length - wave.Moved) / 0.5f);
                Draw(wave, center, strength * _left);
            }
            _mark.Apply();
            _warp.StepPulses(dt);
            _warp.Apply(_boss.Zoom);
        }

        // 進む側へふくらんだ、細い三日月の輪郭。空間のゆがみは、判定より少し広く見せる。
        private void Draw(Wave wave, Vector2 center, float strength)
        {
            _warp.Add(center, wave.Path.Way * (_size.x * 1.1f), wave.Path.Up * (_size.y * 0.6f), strength);
            for (int line = 0; line < 2; line++)
            {
                int last = _line.Length - 1;
                for (int i = 0; i <= last; i++)
                {
                    float height = i / (float)last;
                    float bulge = Mathf.Sin(height * Mathf.PI * 0.5f + Mathf.PI * 0.5f);
                    float shake = Mathf.Sin(height * 9f - wave.Moved * 6f + line) * 0.03f;
                    _line[i] = center + wave.Path.Way * (_size.x * (bulge * 0.7f - 0.2f - line * 0.45f) + shake) +
                        wave.Path.Up * (_size.y * (height - 0.5f));
                }
                for (int i = 0; i <= last; i++)
                    _mark.Rib(_line, i, 0.045f * _boss.Zoom,
                        NakigaraMark.Fade(_edge, strength * (1f - line * 0.55f) * (1f - i / (float)last * 0.7f)));
            }
        }

        private void Clear()
        {
            _waves.Clear();
            _mark.Hide();
            _warp.Hide();
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
