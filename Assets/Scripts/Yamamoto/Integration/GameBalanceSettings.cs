using UnityEngine;
using Yamamoto.EnemySpawn;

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
        [Range(0, 1), Tooltip("契約を支払った後の残額に掛けて切り捨て")] public float carry = 0.8f;

        [Header("通常敵の割合（合計で割った比になる。0 で出さない）")]
        [Min(0)] public float adultSkeleton = 50f;
        [Min(0)] public float childSkeleton = 30f;
        [Min(0)] public float crow = 20f;
        [Min(0), Tooltip("幽霊の数。通常敵の割合には入らない")] public int ghosts = 4;

        [Header("猶予の倍率（1 で元の秒数のまま）")]
        [Min(0), Tooltip("被弾後の無敵。元の秒数は Player の Prefab")] public float hitProtectionRate = 1f;
        [Min(0), Tooltip("場外から復帰した後の無敵。元の秒数は RecoverySettings")] public float recoveryProtectionRate = 1f;
        [Min(0), Tooltip("瘴気に出てから場外と確定するまで。元の秒数は ActivityAreaSettings")] public float miasmaGraceRate = 1f;

        [Header("ボス（どのボスにも共通。元の値は各ボスの Prefab）")]
        [Min(0.01f), Tooltip("本体のHPの倍率")] public float bossHealthRate = 1f;
        [Min(0.01f), Tooltip("腕など、別に壊せる部位のHPの倍率（仮の値）")] public float bossPartHealthRate = 1f;
        [Min(0.01f), Tooltip("技が終わってから次の技を選ぶまでの、休みの長さの倍率（仮の値）。大きいほど攻撃の頻度が低い")] public float bossRestRate = 1f;
        [Tooltip("オンなら、連続攻撃や同時攻撃などの特殊な行動の一部を省く")] public bool limitsBossActions;

        /// <summary>難易度選択に出す、ボスの攻撃頻度と特殊行動の言葉。</summary>
        public string BossPaceLabel => bossRestRate > 1f ? "低い" : bossRestRate < 1f ? "高い" : "標準";
        public string BossActionsLabel => limitsBossActions ? "一部無効" : "有効";

        public DifficultySettings(int start, int cost, int enemy, int chest, float scroll, float score)
        {
            startSouls = start;
            quota = cost;
            enemyReward = enemy;
            chestReward = chest;
            speed = scroll;
            scoreRate = score;
        }

        /// <summary>通常敵の出現の重み。</summary>
        public float WeightOf(EnemyKind kind) => kind == EnemyKind.AdultSkeleton ? adultSkeleton :
            kind == EnemyKind.ChildSkeleton ? childSkeleton : crow;
    }

    [CreateAssetMenu(menuName = "Sinfonia/Game Balance")]
    public class GameBalanceSettings : ScriptableObject
    {
        [Header("使用する難易度とマップ（5・7・9マス四方）")]
        public Difficulty difficulty = Difficulty.Normal;
        public MapSize size = MapSize.Normal;
        public DifficultySettings easy = new DifficultySettings(500, 600, 75, 300, 0.75f, 0.5f)
        {
            lives = 5, maxLives = 5, carry = 0.9f, adultSkeleton = 80f, childSkeleton = 20f, crow = 0f, ghosts = 2,
            hitProtectionRate = 1.5f, recoveryProtectionRate = 1.5f, miasmaGraceRate = 1.5f,
            bossHealthRate = 0.75f, bossPartHealthRate = 0.75f, bossRestRate = 1.5f, limitsBossActions = true
        };
        public DifficultySettings normal = new DifficultySettings(600, 900, 50, 200, 1f, 1f);
        public DifficultySettings hard = new DifficultySettings(750, 1250, 40, 150, 1.25f, 1.5f)
        {
            lives = 2, carry = 0.6f, adultSkeleton = 40f, childSkeleton = 35f, crow = 25f, ghosts = 6,
            bossHealthRate = 1.25f, bossPartHealthRate = 1.25f, bossRestRate = 0.7f
        };

        [Header("コンボ")]
        public bool comboEnabled = true;
        [Min(0.1f)] public float comboSeconds = 5f;
        [Min(0f)] public float comboStep = 0.1f;
        [Min(1f)] public float comboMaxMultiplier = 3f;
        [Range(1, 9999)] public int comboHudThreshold = 2;

        [Header("再出現")]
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
