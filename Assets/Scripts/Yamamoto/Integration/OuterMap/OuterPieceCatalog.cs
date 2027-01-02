using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 外周に描くピースの見た目だけを集めた一覧。当たり判定や敵、宝箱の情報は入っていない。
    /// 本編のピースの絵を変えたら、メニュー「Yamamoto/外周の絵を作り直す」で更新する。
    /// </summary>
    public sealed class OuterPieceCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Piece
        {
            public string name;
            public PieceShape shape;
            [Tooltip("上・右・下・左の出入り口")] public PieceConnection[] connections;
            [Tooltip("絵を1枚につき9個の整数で並べたもの。OuterPieceCatalog.Read で読む")] public int[] parts;
        }

        /// <summary>1枚の絵。ピースの中心から見た位置と向き。</summary>
        public struct Part
        {
            public Sprite sprite;
            public int order;
            public Vector2 position, right, up;
            public Color32 color;
        }

        public const int PartLength = 9;
        private const float Unit = 1000f; // 小数を千倍した整数で保存し、ファイルを小さくする

        public Material material;
        public List<Sprite> sprites = new List<Sprite>();
        public List<Piece> pieces = new List<Piece>();

        public Part Read(int[] p, int i) => new Part
        {
            sprite = sprites[p[i]],
            order = p[i + 1],
            position = new Vector2(p[i + 2], p[i + 3]) / Unit,
            right = new Vector2(p[i + 4], p[i + 5]) / Unit,
            up = new Vector2(p[i + 6], p[i + 7]) / Unit,
            color = new Color32((byte)(p[i + 8] >> 24), (byte)(p[i + 8] >> 16), (byte)(p[i + 8] >> 8), (byte)p[i + 8])
        };

        public static void Write(List<int> to, int sprite, Part part)
        {
            to.Add(sprite);
            to.Add(part.order);
            foreach (var v in new[] { part.position, part.right, part.up })
            {
                to.Add(Mathf.RoundToInt(v.x * Unit));
                to.Add(Mathf.RoundToInt(v.y * Unit));
            }
            Color32 c = part.color;
            to.Add(c.r << 24 | c.g << 16 | c.b << 8 | c.a);
        }
    }
}
