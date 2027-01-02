using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 衝撃波が進む道。着弾した床から片側へ、一定の間隔で床の高さを並べたもの。
    /// 予告も実際の波も同じ道を使うので、見えた所だけを波が通る。段差の垂直な面は道に入らない。
    /// </summary>
    public sealed class NakigaraWavePath
    {
        public const float Step = 0.1f; // 床を調べる間隔（ユニット）

        public readonly Vector2 From, Way, Up;
        private readonly List<float> _heights = new List<float> { 0f }; // 着弾した床から見た高さ

        public NakigaraWavePath(Vector2 from, Vector2 way, Vector2 up)
        {
            From = from;
            Way = way;
            Up = up;
        }

        internal void Add(float height) => _heights.Add(height);

        /// <summary>進める距離。段差の上り下りは数えない。</summary>
        public float Length => (_heights.Count - 1) * Step;

        /// <summary>moved だけ進んだ所の、床の点。</summary>
        public Vector2 At(float moved) =>
            From + Way * moved + Up * _heights[Mathf.Clamp(Mathf.CeilToInt(moved / Step), 0, _heights.Count - 1)];

        /// <summary>同じ高さが続く範囲ごとに、床から middle の高さに予告の帯を描く。</summary>
        internal void Mark(NakigaraMark mark, Vector2[] line, float height, float zoom, float strength)
        {
            int first = 0;
            for (int i = 1; i <= _heights.Count; i++)
            {
                if (i < _heights.Count && Mathf.Approximately(_heights[i], _heights[first])) continue;
                Vector2 middle = From + Up * (_heights[first] + height * 0.5f);
                line[0] = middle + Way * (Mathf.Max(0, first - 1) * Step);
                line[1] = middle + Way * ((i - 1) * Step);
                if (i - 1 > Mathf.Max(0, first - 1)) mark.Warning(line, height, zoom, strength);
                first = i;
            }
        }
    }
}
