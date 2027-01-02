using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Yamamoto.Player
{
    /// <summary>
    /// 場外からの復帰地点を探す。画面内を格子状に調べ、カンテラに近い順に選ぶ。
    /// 優先順位は「足場 → マップ内の空中 → マップ外の空中」。
    /// </summary>
    internal sealed class RecoverySpot
    {
        private const float Step = 0.25f; // 調べる間隔
        private const float FloorGap = 0.03f; // 床から浮かせる距離。物理判定の余白（約0.02）より大きくする

        private readonly RecoverySettings _settings;
        private readonly BoxCollider2D _box;
        private readonly CanteraController _lamp;
        private readonly List<(Tilemap map, Rect area)> _tiles = new List<(Tilemap, Rect)>();
        private readonly List<Tilemap> _nearTiles = new List<Tilemap>();
        private readonly List<Vector2> _floors = new List<Vector2>();
        private readonly List<Vector2> _airs = new List<Vector2>();
        private readonly List<Collider2D> _overlaps = new List<Collider2D>(16);
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(8);
        private readonly ContactFilter2D _everything = new ContactFilter2D { useTriggers = true };
        private readonly ContactFilter2D _solid = new ContactFilter2D { useTriggers = false };
        private readonly Rect _map;
        private readonly bool _hasMap, _onlyInside;

        /// <summary>試練用。復帰先にしない場所。本編ではnull。</summary>
        internal System.Predicate<Vector2> Avoid { get; set; }

        private PlayerAxes _axes;
        private SafeArea _area;
        private Vector2 _half; // 角の丸みを含む体の半分の大きさ

        /// <summary>マップの生成後に作る。地形の一覧はここで一度だけ集める。</summary>
        /// <param name="room">ボス部屋の範囲。渡すと、その外には戻さない。</param>
        internal RecoverySpot(RecoverySettings settings, BoxCollider2D box, CanteraController lamp, Rect? room = null)
        {
            _settings = settings;
            _box = box;
            _lamp = lamp;
            foreach (var surface in Object.FindObjectsByType<TilemapCollider2D>(FindObjectsSortMode.None))
            {
                var map = surface.GetComponent<Tilemap>();
                _tiles.Add((map, WorldRect(map)));
            }
            _onlyInside = room.HasValue;
            if (_onlyInside) _map = room.Value;
            _hasMap = _onlyInside || TryGetMapRect(out _map);
        }

        /// <summary>復帰地点を1つ選ぶ。空きが全くないときだけfalse。</summary>
        /// <param name="area">現在の通常視野。</param>
        /// <param name="axes">現在の重力の向き。</param>
        /// <param name="point">体の中心を置く位置。</param>
        /// <param name="onFloor">足場の上ならtrue、空中ならfalse。</param>
        internal bool TryFind(SafeArea area, PlayerAxes axes, out Vector2 point, out bool onFloor)
        {
            _area = area;
            _axes = axes;
            Vector2 scale = _box.transform.lossyScale;
            _half = new Vector2(Mathf.Abs(scale.x) * _box.size.x, Mathf.Abs(scale.y) * _box.size.y) * 0.5f
                + Vector2.one * _box.edgeRadius;
            FindNearTiles();

            onFloor = true;
            Collect(insideMap: true);
            if (TryNearest(_floors, out point)) return true;
            onFloor = false;
            if (TryNearest(_airs, out point)) return true;
            if (_onlyInside) return false;
            // カンテラがマップの外まで進んだ場合。足場扱いにはせず、空中に戻す。
            Collect(insideMap: false);
            return TryNearest(_airs, out point);
        }

        private void Collect(bool insideMap)
        {
            _floors.Clear();
            _airs.Clear();
            int columns = Mathf.FloorToInt((_area.Width * 0.5f - _half.x) / Step);
            int rows = Mathf.FloorToInt((_area.Height * 0.5f - _half.y) / Step);
            for (int x = -columns; x <= columns; x++)
            {
                for (int y = -rows; y <= rows; y++)
                {
                    Vector2 center = _area.CenterPosition + _axes.ScreenToWorld(new Vector2(x * Step, y * Step));
                    if (!IsFree(center, insideMap)) continue;
                    _airs.Add(center);
                    if (TryStand(center, out Vector2 standing) && IsFree(standing, insideMap)) _floors.Add(standing);
                }
            }
        }

        // カンテラが少し進んだ後も画面に残る場所を優先し、なければ今の画面だけで選ぶ。
        private bool TryNearest(List<Vector2> points, out Vector2 best)
        {
            Vector2 lamp = _lamp.transform.position;
            points.Sort((a, b) => (a - lamp).sqrMagnitude.CompareTo((b - lamp).sqrMagnitude));
            Vector2 scroll = _lamp.IsScrolling ?
                _lamp.MoveDirection * (_lamp.MoveSpeed * _settings.lookAheadSeconds) : Vector2.zero;
            foreach (var point in points)
            {
                best = point;
                if (HasMargin(point) && HasMargin(point - scroll)) return true;
            }
            foreach (var point in points)
            {
                best = point;
                if (HasMargin(point)) return true;
            }
            best = default;
            return false;
        }

        private bool HasMargin(Vector2 center)
        {
            Vector4 edge = _area.Margins(center); // 左・右・下・上
            float margin = _settings.edgeMargin;
            return Mathf.Min(edge.x, edge.y) >= _half.x + margin && Mathf.Min(edge.z, edge.w) >= _half.y + margin;
        }

        // 体が何にも重ならず、敵と敵の弾からも離れているか。
        private bool IsFree(Vector2 center, bool insideMap)
        {
            if (insideMap && !InsideMap(center)) return false;
            if (Avoid != null && Avoid(center)) return false;
            // 地形の判定は輪郭線だけなので、壁の内部は重なりでは分からない。タイルの有無も調べる。
            foreach (var map in _nearTiles)
                if (map.GetColliderType(map.WorldToCell(center)) != Tile.ColliderType.None) return false;

            Vector2 size = _half * 2f;
            Physics2D.OverlapBox(center, size, _axes.RotationAngle, _solid, _overlaps);
            foreach (var other in _overlaps)
                if (!IsPlayer(other)) return false;

            size += Vector2.one * (_settings.enemyClearance * 2f);
            Physics2D.OverlapBox(center, size, _axes.RotationAngle, _everything, _overlaps);
            foreach (var other in _overlaps)
                if (other.GetComponentInParent<EnemyData>() != null || other.GetComponentInParent<EnemyBullet>() != null)
                    return false;
            return true;
        }

        // 左足・中央・右足の3か所すべての真下に、同じ高さの平らな地形があるときだけ立てる。
        private bool TryStand(Vector2 center, out Vector2 standing)
        {
            standing = center;
            Vector2 up = _axes.UpDirection;
            float nearest = float.PositiveInfinity, farthest = 0f;
            // 1段下の候補が床に触れて外れても、この段から同じ床を見つけられる長さにする。
            float reach = _half.y + Step + FloorGap * 2f;
            for (int i = -1; i <= 1; i++)
            {
                Vector2 start = center + _axes.RightDirection * (_half.x * 0.9f * i);
                Physics2D.Raycast(start, -up, _solid, _hits, reach);
                bool found = false;
                foreach (var hit in _hits)
                {
                    if (IsPlayer(hit.collider)) continue;
                    if (!PlayerMovement.IsTerrain(hit.collider) || Vector2.Dot(hit.normal, up) < 0.99f) return false;
                    nearest = Mathf.Min(nearest, hit.distance);
                    farthest = Mathf.Max(farthest, hit.distance);
                    found = true;
                    break;
                }
                if (!found) return false;
            }
            if (farthest - nearest > 0.05f) return false;
            standing = center - up * (nearest - _half.y - FloorGap);
            return true;
        }

        private bool IsPlayer(Collider2D other) => other.attachedRigidbody == _box.attachedRigidbody;

        private bool InsideMap(Vector2 center)
        {
            // 正方形でない試練の地形では、どれかのタイルマップの範囲内なら内側とする。壁の外側の屋上などを除くため。
            if (!_hasMap) return _tiles.Count == 0 || _tiles.Exists(tile => tile.area.Contains(center));
            // 重力は90度単位なので、体の縦横は入れ替わるだけ。
            Vector2 x = _axes.RightDirection * _half.x, y = _axes.UpDirection * _half.y;
            float width = Mathf.Abs(x.x) + Mathf.Abs(y.x), height = Mathf.Abs(x.y) + Mathf.Abs(y.y);
            return center.x - width >= _map.xMin && center.x + width <= _map.xMax &&
                center.y - height >= _map.yMin && center.y + height <= _map.yMax;
        }

        private void FindNearTiles()
        {
            _nearTiles.Clear();
            float reach = Mathf.Max(_area.Width, _area.Height);
            var view = new Rect(_area.CenterPosition - Vector2.one * (reach * 0.5f), Vector2.one * reach);
            foreach (var (map, area) in _tiles)
                if (map != null && map.isActiveAndEnabled && area.Overlaps(view)) _nearTiles.Add(map);
        }

        private static Rect WorldRect(Tilemap map)
        {
            Vector2 a = map.CellToWorld(map.cellBounds.min), b = map.CellToWorld(map.cellBounds.max);
            Vector2 min = Vector2.Min(a, b), max = Vector2.Max(a, b);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        // マップは同じ大きさのピースを正方形に並べたもの。ピースの間隔から外周を求める。
        private static bool TryGetMapRect(out Rect rect)
        {
            rect = default;
            var pieces = Object.FindObjectsByType<MapPiece>(FindObjectsSortMode.None);
            if (pieces.Length < 4) return false;
            Vector2 min = pieces[0].transform.position, max = min;
            foreach (var piece in pieces)
            {
                min = Vector2.Min(min, piece.transform.position);
                max = Vector2.Max(max, piece.transform.position);
            }
            // 1列に並べた試練の地形などは、ここでは扱わない。
            float side = Mathf.Sqrt(pieces.Length);
            if (side != Mathf.Floor(side) || Mathf.Abs((max.x - min.x) - (max.y - min.y)) > 0.1f) return false;
            Vector2 half = (max - min) / (Mathf.Sqrt(pieces.Length) - 1f) * 0.5f;
            rect = Rect.MinMaxRect(min.x - half.x, min.y - half.y, max.x + half.x, max.y + half.y);
            return true;
        }
    }
}
