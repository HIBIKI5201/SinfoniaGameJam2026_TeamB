using UnityEngine;

namespace Yamamoto.Player
{
    [CreateAssetMenu(menuName = "Yamamoto/Miasma")]
    public sealed class MiasmaSettings : ScriptableObject
    {
        [Header("活動範囲外の霧")]
        public Color mist = new Color(0.075f, 0.025f, 0.16f);
        [Range(0, 1)] public float darkness = 0.35f;
        [Min(0)] public float flow = 0.24f;
        [Header("境界線（1080p基準）")]
        public Color edge = new Color(1f, 0.88f, 0.58f);
        [Min(0)] public float thickness = 2;
        [Range(0, 2)] public float glow = 0.46f;
        [Header("危険な辺ごとの警告")]
        public Color warning = new Color(1f, 0.04f, 0.05f);
        [Range(0.01f, 0.5f)] public float warningFraction = 0.15f;
        [Range(0, 1)] public float warningOpacity = 0.4f;
    }
}
