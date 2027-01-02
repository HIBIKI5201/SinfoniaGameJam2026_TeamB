namespace Yamamoto.Boss
{
    /// <summary>ボス戦の段階。待機 → 戦闘中 → 撃破 の順に進み、リセットで待機に戻る。シスターが撤退したときは、撃破の代わりに中断になる。</summary>
    public enum BossState
    {
        Waiting,
        Fighting,
        Defeated,
        Stopped
    }

    public static class BossStates
    {
        /// <summary>戦いが終わったか。撃破と中断の両方。</summary>
        public static bool IsOver(this BossState state) => state == BossState.Defeated || state == BossState.Stopped;
    }
}
