using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>そのステージで何をすればクリアになるか。</summary>
    public enum TrialTask
    {
        /// <summary>台座に着き、会話の後にカンテラを授かる。</summary>
        ReceiveLamp,
        /// <summary>シスターとカンテラの両方が終点に着く。</summary>
        BothAtGoal,
        /// <summary>敵を全員倒し、出た魂がすべてカンテラに届く。</summary>
        CollectSoul,
        /// <summary>シスターが終点に着地する。</summary>
        LandAtGoal,
        /// <summary>カンテラが終点に入る。</summary>
        LampAtGoal,
        /// <summary>時間制限なしで必要量を集め、短い契約を1回果たす。</summary>
        PracticeContract,
        /// <summary>本編と同じ規則で契約を果たす。復帰以外の救済はない。</summary>
        RealContract
    }

    /// <summary>試練1つ分の設定。地形は含まない。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Trial Stage")]
    public sealed class TrialStage : ScriptableObject
    {
        [Range(1, 8)] public int number = 1;
        public TrialTask task;
        [Tooltip("このステージで使える能力。移動とジャンプは常に使える")] public PlayerAbility abilities;

        [Header("カンテラ")]
        [Tooltip("始めからカンテラを持っているか")] public bool startsWithLamp = true;
        [Min(0f), Tooltip("ユニット/秒。本編のNORMALは1")] public float lampSpeed = 0.5f;

        [Header("ソウル")]
        [Min(0)] public int startSouls = 100;
        [Min(0), Tooltip("撃とうとして足りないときに補充する量。0なら補充しない")] public int refillSouls = 100;
        [Tooltip("撃って0になったら、次に撃つのを待たずにその場で補充する（第4）")] public bool refillsAtZero;

        [Header("契約（第7・第8）")]
        [Min(1)] public int quota = 300;
        [Min(1), Tooltip("第7：必要量が揃ってからの秒数。第8：制限時間")] public int contractSeconds = 5;

        [Header("通知")]
        [Tooltip("重力変更を使ったら、早すぎる使用として知らせる（第4）")] public bool noticeEarlyTurn;
        [Tooltip("重力変更の危険予告を使う")] public bool warnsTurnDanger;
        [Min(0f), Tooltip("この秒数だけ進展がなければ知らせる。0なら知らせない")] public float stallSeconds = 20f;

        /// <summary>ライフが減らず、詰まったら練習地点へ戻る練習用のステージか。</summary>
        public bool IsPractice => task != TrialTask.RealContract;
    }
}
