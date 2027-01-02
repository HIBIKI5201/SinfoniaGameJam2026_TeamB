using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>点をつないだ道。進み具合（0から1）を渡すと、その長さだけ進んだ場所を返す。</summary>
    public sealed class NakigaraPath
    {
        private readonly List<Vector2> _points = new List<Vector2>();
        private readonly List<float> _lengths = new List<float>();

        public IReadOnlyList<Vector2> Points => _points;
        private float Total => _lengths.Count > 0 ? _lengths[_lengths.Count - 1] : 0f;

        public void Clear()
        {
            _points.Clear();
            _lengths.Clear();
        }

        public void Add(Vector2 point)
        {
            float length = _points.Count > 0 ? Total + Vector2.Distance(_points[_points.Count - 1], point) : 0f;
            _points.Add(point);
            _lengths.Add(length);
        }

        public Vector2 At(float rate)
        {
            float length = Mathf.Clamp01(rate) * Total;
            for (int i = 1; i < _points.Count; i++)
                if (length <= _lengths[i])
                    return Vector2.Lerp(_points[i - 1], _points[i],
                        Mathf.InverseLerp(_lengths[i - 1], _lengths[i], length));
            return _points[_points.Count - 1];
        }
    }
}
