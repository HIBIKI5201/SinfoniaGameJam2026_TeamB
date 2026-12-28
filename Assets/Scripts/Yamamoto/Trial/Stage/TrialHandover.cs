namespace Yamamoto.Trial
{
    /// <summary>
    /// 第4試練から第5試練へ、Sceneをまたいで1つだけ値を渡す。保存はしない。
    /// 第4をクリアして進むときに入れ、第5が始まるときに1回だけ受け取る。
    /// </summary>
    public static class TrialHandover
    {
        /// <summary>第4で重力を変えたか。</summary>
        public static bool GravityTurned { get; set; }

        /// <summary>値を受け取り、次に残らないように消す。</summary>
        public static bool TakeGravityTurned()
        {
            bool turned = GravityTurned;
            GravityTurned = false;
            return turned;
        }
    }
}
