/// <summary>
/// 一辺に対して取り得る出入り口の配置全て
/// </summary>
public enum PieceConnection
{
    /// <summary> 行き止まり </summary>
    None,
    /// <summary> 真ん中だけ </summary>
    Centor,
    /// <summary> 向かって左だけ </summary>
    Left,
    /// <summary> 向かって右だけ </summary>
    Right,
    /// <summary> 真ん中と向かって右 </summary>
    LeftWide,
    /// <summary> 真ん中と向かって左 </summary>
    RightWide,
    /// <summary> 左右 </summary>
    TwoWays,
    /// <summary> 全部開き </summary>
    All
}
