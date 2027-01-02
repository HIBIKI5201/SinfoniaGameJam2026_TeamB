using System;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>壁を作れる場所1つ。向かい合う石の面の、中心どうしを結ぶ線で表す（ワールド座標）。</summary>
    [Serializable]
    public struct NakigaraWallSpot
    {
        [Tooltip("片方の面（下か左）")] public Vector2 from;
        [Tooltip("向かいの面（上か右）")] public Vector2 to;

        public Vector2 Center => (from + to) * 0.5f;
        public Vector2 Way => (to - from).normalized;
        public float Length => Vector2.Distance(from, to);
    }
}
