using UnityEngine;

namespace Yamamoto.Integration
{
    public enum Difficulty { Easy, Normal, Hard }
    public enum MapSize { Small = 2, Normal = 3, Large = 4 }
    public enum RespawnRule { None, All, Offscreen }

    [System.Serializable]
    public class DifficultySettings
    {
        [Min(0), Tooltip("開始時の所持ソウル")] public int startSouls;
        [Min(1), Tooltip("1回分の契約ノルマ")] public int quota;
        [Min(0), Tooltip("敵1体を倒したときの合計")] public int enemyReward;
        [Min(0), Tooltip("宝箱1個の合計")] public int chestReward;
        [Range(0.1f, 5f), Tooltip("毎秒の進行距離")] public float speed;
        [Min(0), Tooltip("獲得量と独立した得点倍率")] public float scoreRate;
        [Min(1), Tooltip("開始ライフ")] public int lives = 3;
        [Min(1), Tooltip("最大ライフ")] public int maxLives = 3;
        [Min(1), Tooltip("契約間隔（秒）")] public int interval = 60;
        [Min(1), Tooltip("クリアに必要な契約回数")] public int contracts = 3;

        public DifficultySettings(int start, int cost, int enemy, int chest, float scroll, float score)
        {
            startSouls = start;
            quota = cost;
            enemyReward = enemy;
            chestReward = chest;
            speed = scroll;
            scoreRate = score;
        }
    }

    [CreateAssetMenu(menuName = "Sinfonia/Game Balance")]
    public class GameBalanceSettings : ScriptableObject
    {
        [Header("使用する難易度とマップ（5・7・9マス四方）")]
        public Difficulty difficulty = Difficulty.Normal;
        public MapSize size = MapSize.Normal;
        public DifficultySettings easy = new DifficultySettings(1500, 750, 75, 300, 0.75f, 0.5f);
        public DifficultySettings normal = new DifficultySettings(1000, 1000, 50, 200, 1f, 1f);
        public DifficultySettings hard = new DifficultySettings(750, 1250, 40, 150, 1.25f, 1.5f);

        [Header("コンボ")]
        public bool comboEnabled = true;
        [Min(0.1f)] public float comboSeconds = 5f;
        [Min(0f)] public float comboStep = 0.1f;
        [Min(1f)] public float comboMaxMultiplier = 3f;
        [Range(1, 9999)] public int comboHudThreshold = 2;

        [Header("契約・再出現")]
        [Range(0, 1), Tooltip("支払い後の残額に掛けて切り捨て")] public float carry = 0.8f;
        public RespawnRule respawn = RespawnRule.Offscreen;
        [Min(0), Tooltip("開始点と再出現時の対人安全距離")] public float safeRadius = 3f;
        [Header("報酬の分割数（総額は難易度ごとに設定）")]
        [Min(1)] public int enemyDrops = 5;
        [Min(1)] public int chestDrops = 10;
        [Header("自然回復（スコア対象外）")]
        [Min(0)] public int recoveryLimit = 10;
        [Min(0.01f), Tooltip("1ソウル回復する秒数")] public float recoveryPeriod = 1f;
        [Header("魂の散開・吸収")]
        [Min(0)] public float floatSeconds = 0.3f;
        [Min(0)] public float initialSpeed = 2f;
        [Min(0)] public float acceleration = 30f;
        [Min(0.1f)] public float maxSpeed = 20f;
        [Header("カンテラ（速度は各難易度の Speed）")]
        [HideInInspector] public float height = 1.35f; // 旧配置との互換用。本編は開始ピースの中心。
        [Tooltip("比較時のみ共通速度を使用")] public bool overrideSpeed;
        [Range(0.5f, 1.5f)] public float comparisonSpeed = 1f;
        [Min(0), Tooltip("毎秒の速度増加。0で加速なし")] public float scrollAcceleration;
        [Min(0.1f)] public float scrollLimit = 2f;

        public DifficultySettings Current => For(difficulty);
        public DifficultySettings For(Difficulty difficulty) => difficulty == Difficulty.Easy ? easy :
            difficulty == Difficulty.Hard ? hard : normal;
        public float StartSpeed => overrideSpeed ? comparisonSpeed : Current.speed;
    }
}
