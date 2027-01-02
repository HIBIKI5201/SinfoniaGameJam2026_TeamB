using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Boss;

namespace Yamamoto.Integration
{
    /// <summary>
    /// シスターがいるピースを中心に、3×3ピース分の地形をボス部屋に入れ替える。
    /// 周りのピースは景色として残し、神の目でも映らない遠くだけを隠す。灯が動けば、また見せる。
    /// </summary>
    internal sealed class BossGround
    {
        private const float PieceSize = 14f;
        private const float Spare = 2f; // 映る前に出しておくための余裕

        /// <summary>部屋の中心。</summary>
        public Vector2 Center { get; }
        /// <summary>部屋の範囲。</summary>
        public Rect Room { get; private set; }

        private readonly MapPiece[] _pieces;
        private readonly OuterMap _outer;
        private readonly float _viewReach; // 画面の中心から、神の目で映る一番遠い角まで
        private readonly List<MapPiece> _around = new List<MapPiece>();
        private bool _swapped;

        public BossGround(MapGenerator map, OuterMap outer, Vector2 sister, float viewReach)
        {
            _pieces = map.GetComponentsInChildren<MapPiece>();
            _outer = outer;
            _viewReach = viewReach;
            Center = _pieces[0].transform.position;
            foreach (var piece in _pieces)
                if (Vector2.Distance(piece.transform.position, sister) < Vector2.Distance(Center, sister))
                    Center = piece.transform.position;
        }

        /// <summary>地形を入れ替える。端や四隅では、重なる外周の景色も取り除く。</summary>
        public void Swap(BossStage stage)
        {
            Room = new Rect(Center - stage.Size * 0.5f, stage.Size);
            foreach (var piece in _pieces)
            {
                Vector2 way = (Vector2)piece.transform.position - Center;
                if (Mathf.Abs(way.x) < PieceSize * 1.5f && Mathf.Abs(way.y) < PieceSize * 1.5f)
                {
                    piece.gameObject.SetActive(false);
                    continue;
                }
                // 周りは見えるだけにする。蔦につかまったり、ぶつかったりしない。
                foreach (var part in piece.GetComponentsInChildren<Collider2D>()) part.enabled = false;
                // 瘴気の板（1）で隠せるように、重なりの順を下げる。攻撃の予告（2）は瘴気より手前に残る。
                foreach (var picture in piece.GetComponentsInChildren<Renderer>(true))
                    picture.sortingOrder = Mathf.Min(picture.sortingOrder, 1);
                _around.Add(piece);
            }

            if (_outer != null)
            {
                var middle = Vector2Int.RoundToInt(Center / PieceSize);
                var cells = new List<Vector2Int>();
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++) cells.Add(middle + new Vector2Int(x, y));
                _outer.Remove(cells);
                _outer.RemoveMist();
            }
            stage.transform.SetParent(null, false);
            stage.transform.position = Center;
            stage.HideOutside();
            _swapped = true;
        }

        /// <summary>部屋の中のどこかから、または今の灯の場所から映るピースだけを見せる。</summary>
        public void ShowNear(Vector2 lamp)
        {
            if (!_swapped) return;
            foreach (var piece in _around)
            {
                var area = new Rect((Vector2)piece.transform.position - Vector2.one * (PieceSize * 0.5f), Vector2.one * PieceSize);
                bool near = IsNear(area, lamp);
                if (piece.gameObject.activeSelf != near) piece.gameObject.SetActive(near);
            }
            if (_outer != null) _outer.Show(area => IsNear(area, lamp));
        }

        private bool IsNear(Rect area, Vector2 lamp)
        {
            float reach = _viewReach + Spare;
            return Gap(area, Room) < reach || Gap(area, new Rect(lamp, Vector2.zero)) < reach;
        }

        // 2つの四角の間の、一番短い距離。重なっていれば0。
        private static float Gap(Rect a, Rect b)
        {
            float x = Mathf.Max(0f, a.xMin - b.xMax, b.xMin - a.xMax);
            float y = Mathf.Max(0f, a.yMin - b.yMax, b.yMin - a.yMax);
            return new Vector2(x, y).magnitude;
        }
    }
}
