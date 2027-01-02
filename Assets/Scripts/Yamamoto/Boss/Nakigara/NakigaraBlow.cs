namespace Yamamoto.Boss
{
    /// <summary>
    /// 1回の打撃。シスターに当たるのは、1つの打撃につき1回まで。
    /// 打撃が残した瘴気にも同じものを渡すので、打撃と瘴気で2回当たることはない。
    /// </summary>
    public sealed class NakigaraBlow
    {
        public bool Used { get; set; }
    }
}
