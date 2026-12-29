using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>試練からUIへ知らせる出来事。Valueの意味は種類ごとに違う。</summary>
    public enum TrialNoticeKind
    {
        /// <summary>開始またはやり直しの完了。Value：1ならやり直し。</summary>
        StageStarted,
        /// <summary>台座に着いた。</summary>
        PedestalReached,
        LampGiven,
        LampStarted,
        /// <summary>操作に成功した。挑戦ごとに各操作の最初の1回だけ。Value：TrialAction。</summary>
        ActionDone,
        /// <summary>まだ使えない操作をした。Value：PlayerAbility。</summary>
        AbilityLocked,
        /// <summary>第4で重力変更を使った。挑戦ごとに1回。Value：90度単位の回転数。</summary>
        EarlyTurn,
        /// <summary>練習地点を更新した。Value：通過した数。</summary>
        CheckpointReached,
        /// <summary>近くの足場へ復帰した。Value：TrialFailure。</summary>
        Recovered,
        /// <summary>練習地点まで巻き戻した。Value：TrialFailure。</summary>
        Rewound,
        /// <summary>ソウルを補充した。Value：補充量。まだ敵に当てていなければ負の値。</summary>
        SoulsRefilled,
        /// <summary>聖靴を撃った後、終点以外に着地した（第4）。</summary>
        BootsMissed,
        /// <summary>カンテラが誤った進路に入った。</summary>
        WrongRoute,
        /// <summary>蔦につかまった。挑戦ごとに1回。</summary>
        VineCaught,
        /// <summary>続けて回して元の向きに戻った（第5）。</summary>
        FullCircle,
        /// <summary>進路を選ばずに神の目を閉じた（第6）。Value：続けた回数。</summary>
        EyeUnused,
        /// <summary>危険予告が初めて出た。挑戦ごとに1回。Value：TurnDanger。</summary>
        DangerSeen,
        /// <summary>しばらく進展がない。Value：秒数。</summary>
        Stalled,
        /// <summary>第7の契約時間が始まった、または再開した。Value：残りミリ秒。</summary>
        CountdownStarted,
        /// <summary>第7の契約時間が不足で止まった。Value：不足量。</summary>
        CountdownStopped,
        /// <summary>第7で敵を補充した。Value：数。</summary>
        EnemiesRefilled,
        /// <summary>契約が成立した。Value：奉納後のソウル。</summary>
        ContractPaid,
        StageCleared,
        /// <summary>第8で敗北した。Value：DefeatReason。</summary>
        StageFailed
    }

    public enum TrialAction { Move, Jump, Rosary, Boots, Turn90, Turn180, DivineEye, Route, ReservedTurn }

    /// <summary>復帰が必要になった原因。</summary>
    public enum TrialFailure { Fall, OutOfArea, AfterTurn }

    public readonly struct TrialNotice
    {
        public TrialNoticeKind Kind { get; }
        public int Stage { get; }
        /// <summary>冒頭からの挑戦回数。1から数える。</summary>
        public int Attempt { get; }
        public int Value { get; }
        public Vector2 Point { get; }

        public TrialNotice(TrialNoticeKind kind, int stage, int attempt, int value, Vector2 point)
        {
            Kind = kind;
            Stage = stage;
            Attempt = attempt;
            Value = value;
            Point = point;
        }

        public override string ToString() => $"{Stage}-{Attempt} {Kind} {Value}";
    }
}
