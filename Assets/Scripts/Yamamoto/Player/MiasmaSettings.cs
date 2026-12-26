using UnityEngine;

namespace Yamamoto.Player
{
    [CreateAssetMenu(menuName = "Yamamoto/Miasma")]
    public sealed class MiasmaSettings : ScriptableObject
    {
        [Header("通常画面の四辺の霧")]
        public bool edgeFogEnabled = true;
        [Range(0.01f, 0.2f), Tooltip("各辺から内側へ霧を描く割合（画面の幅・高さ基準）")]
        public float edgeFogWidth = 0.08f;
        [Range(0, 1)] public float edgeFogOpacity = 0.18f;
        [Range(0, 1)] public float edgeFogMaxOpacity = 0.36f;
        [Range(0.01f, 0.5f), Tooltip("プレイヤーの中心が各辺からこの割合以内に入ると濃くする")]
        public float edgeFogApproach = 0.20f;
        [ColorUsage(false)] public Color edgeFogColor = new Color(0.44f, 0.14f, 0.72f);
        [Min(0)] public float edgeFogSpeed = 0.45f;
        [Range(0, 1)] public float edgeFogStrength = 0.35f;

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
