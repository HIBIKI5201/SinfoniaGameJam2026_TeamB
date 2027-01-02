using System;

namespace Yamamoto.Boss
{
    /// <summary>泣骸の体の場所。1つの技が複数の場所を使えるように、組み合わせて持てる。左右は画面から見た向き。</summary>
    [Flags]
    public enum NakigaraParts
    {
        None = 0,
        Head = 1,
        LeftArm = 2,
        RightArm = 4,
        BothArms = LeftArm | RightArm
    }
}
