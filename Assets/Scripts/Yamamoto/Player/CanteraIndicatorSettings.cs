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

        [Header("重力変更の光輪（1080p基準）")]
        public Color gravityColor = new Color32(168, 85, 247, 255);
        [Min(1)] public float gravityRadius = 60;
        [Min(0)] public float gravityWidth = 2;
        [Range(0, 1)] public float gravityOpacity = 0.9f;
        [Range(0, 2)] public float gravityBoost = 0.8f;
        [Min(0)] public float gravityFlashSeconds = 0.38f;

        [Header("プレイヤー周囲の光粒（ワールド単位）")]
        public Color first = Color.white;
        public Color second = new Color(1f, 0.91f, 0.55f);
        [Range(0, 120)] public float particlesPerSecond = 32;
        [Min(0.01f)] public float lifetime = 0.95f;
        [Min(0)] public float rise = 0.82f;
        [Min(0)] public float spread = 0.46f;
        [Min(0)] public float particleSize = 0.054f;

        [Header("重力変更・画面上の回転矢印")]
        public TurnEffect turn = new TurnEffect();

        [Header("進路変更・カンテラから流れる山形")]
        public RouteEffect route = new RouteEffect();

        [System.Serializable]
        public sealed class TurnEffect
        {
            [Tooltip("重力変更を受け付けたときの表示")] public bool enabled = true;
            [Min(0.01f), Tooltip("表示時間（秒）")] public float seconds = 0.5f;
            [Min(1), Tooltip("プレイヤーの当たり判定の高さに対する外径の倍率")] public float diameter = 2f;
            [Min(0), Tooltip("画面上の回転量（度）。向きは入力に従う")] public float degrees = 360f;
            [Range(1, 4), Tooltip("減速の指数。1で等速、2で二次のEase Out")] public float easing = 2f;
            [Range(0.04f, 0.25f), Tooltip("外半径に対する帯の幅")] public float thickness = 0.13f;
            [Range(0.18f, 0.5f), Tooltip("外半径に対する矢尻の長さ")] public float head = 0.35f;
            [Range(5, 90), Tooltip("矢尻の先から次の弧までの角度")] public float gap = 26f;
            [Min(0), Tooltip("出現にかける秒数")] public float fadeIn = 0.05f;
            [Min(0), Tooltip("終了までに薄くなる秒数")] public float fadeOut = 0.15f;
            public Ink colors = new Ink(new Color32(168, 85, 247, 255), new Color32(216, 180, 254, 255));
        }

        [System.Serializable]
        public sealed class RouteEffect
        {
            [Tooltip("神の目で実際に進路を変更したときの表示")] public bool enabled = true;
            [Min(0.01f), Tooltip("3つを表示し終えるまでの合計秒数")] public float seconds = 0.75f;
            [Tooltip("カンテラに近い順にX・Y・Z。1080p基準の高さ（px）")]
            public Vector3 sizes = new Vector3(32, 48, 64);
            [Min(0), Tooltip("山形と次の山形の間隔（px）")] public float gap = 12f;
            [Min(0), Tooltip("次の山形が現れるまでの秒数")] public float stagger = 0.08f;
            [Min(0), Tooltip("カンテラ中心から最初の山形中心までの距離（px）")] public float offset = 138f;
            [Min(0), Tooltip("各山形の移動距離（px）")] public float travel = 80f;
            [Range(1, 4), Tooltip("移動の減速指数。1で等速")] public float easing = 1.5f;
            [Min(0), Tooltip("終了までに薄くなる秒数")] public float fadeOut = 0.2f;
            public Ink colors = new Ink(new Color32(255, 149, 0, 255), new Color32(255, 213, 79, 255));
        }

        [System.Serializable]
        public sealed class Ink
        {
            [Tooltip("矢印の色")] public Color fill;
            [Tooltip("縁取りの色")] public Color outline = Color.white;
            [Range(0, 6), Tooltip("1080p基準の縁取り幅（px）")] public float width = 2f;
            [Tooltip("周囲の光の色")] public Color glow;
            [Range(0, 2), Tooltip("Bloomを使わない光の強さ")] public float intensity = 0.65f;

            public Ink(Color body, Color light)
            {
                fill = body;
                glow = light;
            }
        }
    }
}
