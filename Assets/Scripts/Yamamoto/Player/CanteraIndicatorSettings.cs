using UnityEngine;

namespace Yamamoto.Player
{
    [CreateAssetMenu(menuName = "Yamamoto/Cantera Indicator")]
    public sealed class CanteraIndicatorSettings : ScriptableObject
    {
        [Header("進行方向（1080p基準、通常／神の目）")]
        public Color gold = new Color(1f, 0.79f, 0.24f);
        [Min(1)] public float size = 24;
        [Min(1)] public float enlargedSize = 48;
        [Min(0)] public float offset = 79;
        [Range(0, 1)] public float opacity = 0.7f;
        [Range(0, 1)] public float enlargedOpacity = 1;
        [Min(0)] public float flashSeconds = 0.2f;
        [Min(0)] public float lampSeconds = 0.2f;
        [Header("進路候補の矢印（1080p基準）")]
        [Min(1), Tooltip("現在の進行方向以外の3方向の寸法")] public float optionSize = 24f;
        [Range(0, 1), Tooltip("候補の矢印の不透明度")] public float optionOpacity = 0.34f;
        [Min(0), Tooltip("候補の表示にかける秒数")] public float optionInSeconds = 0.12f;
        [Min(0), Tooltip("候補の消去にかける秒数。0で即時")] public float optionOutSeconds = 0f;

        [Header("カンテラの光輪（1080p基準）")]
        [Min(1), Tooltip("光輪の半径。ズーム中も画面上の寸法を維持")] public float auraRadius = 46f;
        [Min(0), Tooltip("光輪の線幅。0で粒子だけを残す")] public float auraWidth = 1.6f;
        [Tooltip("光輪と光粒の基本色")] public Color auraColor = new Color(1f, 0.84f, 0.46f);
        [Range(0, 1), Tooltip("光輪全体の不透明度")] public float auraOpacity = 0.8f;
        [Range(1, 96), Tooltip("円周上の光粒数")] public int auraCount = 32;
        [Min(0.1f), Tooltip("光粒の基準寸法")] public float moteSize = 4.2f;
        [Min(0), Tooltip("光粒の円周移動速度（度/秒）")] public float moteSpeed = 17f;
        [Tooltip("輪全体の回転（度/秒）")] public float spinSpeed = 8f;
        [Min(0.1f), Tooltip("待機中の明滅周期（秒）")] public float breatheSeconds = 2.8f;
        [Range(0, 1), Tooltip("待機中の明滅幅")] public float breatheStrength = 0.18f;
        [Min(0), Tooltip("光輪が現れる秒数")] public float appearSeconds = 0.18f;
        [Min(0), Tooltip("光輪が消える秒数。0で即時")] public float vanishSeconds = 0f;
        [Range(0, 2), Tooltip("進路変更が回復した瞬間の光の増幅量")] public float readyBoost = 0.8f;
        [Min(0), Tooltip("回復の光が収まるまでの秒数")] public float readySeconds = 0.38f;

        [Header("プレイヤー周囲の光粒（ワールド単位）")]
        public Color first = Color.white;
        public Color second = new Color(1f, 0.91f, 0.55f);
        [Range(0, 120)] public float particlesPerSecond = 32;
        [Min(0.01f)] public float lifetime = 0.95f;
        [Min(0)] public float rise = 0.82f;
        [Min(0)] public float spread = 0.46f;
        [Min(0)] public float particleSize = 0.054f;
    }
}
