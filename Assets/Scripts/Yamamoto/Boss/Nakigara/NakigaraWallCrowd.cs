using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 子供スケルトンの壁に並べる、子供の姿勢の一覧。絵だけの設定で、当たり判定には関係しない。
    /// 壁の向き（縦か横）と長さが合うものを、全部使う。
    /// </summary>
    public sealed class NakigaraWallCrowd : ScriptableObject
    {
        /// <summary>子供1人の置き方。位置と角度は、壁の中央と壁の伸びる向きを基準にする。</summary>
        [Serializable]
        public struct Child
        {
            [Tooltip("縦に伸びる壁で使うか")] public bool vertical;
            [Tooltip("使う壁の長さ（ユニット）")] public int length;
            [Tooltip("描く順番。大きいほど手前")] public int order;
            [Tooltip("NakigaraWalls の子供の絵の番号")] public int frame;
            public Vector2 offset;
            [Tooltip("回転（度）")] public float angle;
            public bool flip;
            public float scale;
            [Range(0f, 1f)] public float alpha;
            [Range(0f, 1f), Tooltip("壁がこの割合まで伸びたら現れる")] public float reveal;
        }

        [SerializeField] private Child[] _children;

        public IReadOnlyList<Child> Children => _children;
    }
}
