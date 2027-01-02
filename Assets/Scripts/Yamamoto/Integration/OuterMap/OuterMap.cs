using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 本編のマップの外側に、見えるだけの景色を並べる。
    /// 絵をまとめたメッシュだけを作るので、当たり判定・敵・宝箱などは一切生まれない。
    /// </summary>
    public sealed class OuterMap : MonoBehaviour
    {
        private const float PieceSize = 14f;
        private const int BaseRings = 2;
        // 灯がマップの端より外へ出て神の目を開くと、2層の先まで見える。その分を同じ景色で埋める。
        // 端の1ピース外まで広がるボス部屋でも足りるように、3層足す。
        private const int ExtraRings = 3;
        private const int ChunkSize = 4; // 4×4ピースごとに1つのメッシュへまとめ、画面外は描かない
        private const float Brightness = 0.72f; // 本編より少し暗くする
        private const int OrderShift = -10; // 本編の地形・敵・弾より必ず奥に描く

        // 本編の迷路に近い割合で形を選ぶ。並びは PieceShape と同じ（十字・L・直線・T・行き止まり）
        private static readonly float[] ShapeWeights = { 0.08f, 0.30f, 0.25f, 0.22f, 0.15f };

        /// <summary>1つのピースを、ある向きに置いた候補。</summary>
        private sealed class Choice
        {
            public OuterPieceCatalog.Piece piece;
            public int turns; // 時計回りに90度ずつ
            public PieceConnection[] sides; // 回した後の上・右・下・左
        }

        /// <summary>同じ画像・同じ重なり順の絵を1つのメッシュにするための入れ物。</summary>
        private sealed class Batch
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<Color32> colors = new List<Color32>();
            public readonly List<int> triangles = new List<int>();
        }

        private static readonly Vector2Int[] Around = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private readonly Dictionary<Texture2D, Material> _materials = new Dictionary<Texture2D, Material>();
        private readonly Dictionary<Vector2Int, GameObject> _chunks = new Dictionary<Vector2Int, GameObject>();
        private Dictionary<Vector2Int, Choice> _cells;
        private OuterPieceCatalog _catalog;
        private GameObject _mist;

        public int PieceCount { get; private set; }

        /// <summary>本編のマップができた後に1回だけ呼ぶ。Sceneを読み直すと一緒に消える。</summary>
        /// <param name="halfSize">本編の中心から端までのピース数（7×7なら3）。</param>
        public static OuterMap Build(int halfSize)
        {
            var catalog = Resources.Load<OuterPieceCatalog>("OuterPieceCatalog");
            if (catalog == null) return null;
            var map = new GameObject("OuterMap").AddComponent<OuterMap>();
            // UnityEngine.Random は使わない。本編の乱数の順番を変えないため。
            var cells = Arrange(catalog, halfSize, BaseRings + ExtraRings, new System.Random());
            map.PieceCount = cells.Count;
            map._catalog = catalog;
            map._cells = cells;
            map.Draw(cells);
            float side = (halfSize * 2 + 1) * PieceSize;
            map._mist = BossRoomMist.CreateForMain(new Rect(-side * 0.5f, -side * 0.5f, side, side));
            return map;
        }

        /// <summary>指定したマスの景色を取り除く。ボス部屋を重ねるときに使う。</summary>
        public void Remove(IEnumerable<Vector2Int> cells)
        {
            var changed = new HashSet<Vector2Int>();
            foreach (var cell in cells)
                if (_cells.Remove(cell)) changed.Add(ChunkOf(cell));
            foreach (var chunk in changed)
            {
                Destroy(_chunks[chunk]);
                _chunks.Remove(chunk);
            }
            Draw(_cells.Where(cell => changed.Contains(ChunkOf(cell.Key))));
            PieceCount = _cells.Count;
        }

        /// <summary>本編の外の薄い瘴気を消す。ボス部屋の濃い瘴気と重ねないため。</summary>
        public void RemoveMist()
        {
            if (_mist != null) Destroy(_mist);
        }

        /// <summary>まとまりごとに、見せるかどうかを決める。引数はそのまとまりの範囲。</summary>
        public void Show(System.Predicate<Rect> isNear)
        {
            const float size = PieceSize * ChunkSize;
            foreach (var chunk in _chunks)
            {
                Vector2 corner = (Vector2)chunk.Key * size - Vector2.one * (PieceSize * 0.5f);
                bool near = isNear(new Rect(corner, Vector2.one * size));
                if (chunk.Value.activeSelf != near) chunk.Value.SetActive(near);
            }
        }

        private static Vector2Int ChunkOf(Vector2Int cell) =>
            new Vector2Int(Mathf.FloorToInt((float)cell.x / ChunkSize), Mathf.FloorToInt((float)cell.y / ChunkSize));

        // 左上から順に、すでに置いた隣と出入り口が合うピースを選ぶ。
        private static Dictionary<Vector2Int, Choice> Arrange(OuterPieceCatalog catalog, int halfSize, int rings, System.Random random)
        {
            var choices = MakeChoices(catalog);
            var cells = new Dictionary<Vector2Int, Choice>();
            int edge = halfSize + rings;
            for (int y = edge; y >= -edge; y--)
            {
                for (int x = -edge; x <= edge; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (IsMain(cell, halfSize)) continue;
                    var fits = choices.Where(c => Fits(c, cell, cells, halfSize)).ToList();
                    if (fits.Count > 0) cells[cell] = Pick(fits, random);
                    else Debug.LogWarning($"外周に合うピースがありません {cell}");
                }
            }
            return cells;
        }

        private static bool IsMain(Vector2Int cell, int halfSize) =>
            Mathf.Abs(cell.x) <= halfSize && Mathf.Abs(cell.y) <= halfSize;

        private static List<Choice> MakeChoices(OuterPieceCatalog catalog)
        {
            var list = new List<Choice>();
            foreach (var piece in catalog.pieces)
            {
                for (int turns = 0; turns < 4; turns++)
                {
                    var sides = new PieceConnection[4];
                    for (int side = 0; side < 4; side++) sides[side] = piece.connections[(side - turns + 4) % 4];
                    list.Add(new Choice { piece = piece, turns = turns, sides = sides });
                }
            }
            return list;
        }

        private static bool Fits(Choice choice, Vector2Int cell, Dictionary<Vector2Int, Choice> cells, int halfSize)
        {
            for (int side = 0; side < 4; side++)
            {
                var next = cell + Around[side];
                // 本編に面した辺は必ず壁にする。
                if (IsMain(next, halfSize))
                {
                    if (choice.sides[side] != PieceConnection.None) return false;
                }
                else if (cells.TryGetValue(next, out var other) &&
                         choice.sides[side] != Mirror(other.sides[(side + 2) % 4])) return false;
            }
            return true;
        }

        // 向かい合う辺は左右が逆になる。
        private static PieceConnection Mirror(PieceConnection side) => side switch
        {
            PieceConnection.Left => PieceConnection.Right,
            PieceConnection.Right => PieceConnection.Left,
            PieceConnection.LeftWide => PieceConnection.RightWide,
            PieceConnection.RightWide => PieceConnection.LeftWide,
            _ => side
        };

        // 先に形を選び、次にその形の中から選ぶ。種類の多い十字ばかりになるのを防ぐ。
        private static Choice Pick(List<Choice> fits, System.Random random)
        {
            var shapes = fits.GroupBy(c => c.piece.shape).ToList();
            double left = random.NextDouble() * shapes.Sum(g => ShapeWeights[(int)g.Key]);
            foreach (var shape in shapes)
            {
                left -= ShapeWeights[(int)shape.Key];
                if (left <= 0) return shape.ElementAt(random.Next(shape.Count()));
            }
            return fits[random.Next(fits.Count)];
        }

        private void Draw(IEnumerable<KeyValuePair<Vector2Int, Choice>> cells)
        {
            var batches = new Dictionary<(Vector2Int chunk, Texture2D texture, int order), Batch>();
            foreach (var cell in cells)
            {
                var chunk = ChunkOf(cell.Key);
                var turn = Quaternion.Euler(0, 0, cell.Value.turns * -90);
                var parts = cell.Value.piece.parts;
                for (int i = 0; i < parts.Length; i += OuterPieceCatalog.PartLength)
                {
                    var part = _catalog.Read(parts, i);
                    var key = (chunk, part.sprite.texture, part.order);
                    if (!batches.TryGetValue(key, out var batch)) batches[key] = batch = new Batch();
                    AddPart(batch, part, (Vector2)cell.Key * PieceSize, turn);
                }
            }

            foreach (var pair in batches)
            {
                if (!_materials.TryGetValue(pair.Key.texture, out var material))
                {
                    material = new Material(_catalog.material) { mainTexture = pair.Key.texture };
                    material.color = new Color(Brightness, Brightness, Brightness, 1f);
                    _materials[pair.Key.texture] = material;
                }
                AddRenderer(pair.Key.chunk, pair.Value, material, pair.Key.order + OrderShift);
            }
        }

        private static void AddPart(Batch batch, OuterPieceCatalog.Part part, Vector2 center, Quaternion turn)
        {
            int first = batch.vertices.Count;
            foreach (var v in part.sprite.vertices)
            {
                Vector2 inPiece = part.position + part.right * v.x + part.up * v.y;
                batch.vertices.Add((Vector3)center + turn * inPiece);
                batch.colors.Add(part.color);
            }
            batch.uvs.AddRange(part.sprite.uv);
            foreach (var index in part.sprite.triangles) batch.triangles.Add(first + index);
        }

        private void AddRenderer(Vector2Int chunk, Batch batch, Material material, int order)
        {
            var mesh = new Mesh { name = "OuterMap", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(batch.vertices);
            mesh.SetUVs(0, batch.uvs);
            mesh.SetColors(batch.colors);
            mesh.SetTriangles(batch.triangles, 0);
            mesh.UploadMeshData(true); // 作った後は変えないので、読み書き用の控えを捨てる

            if (!_chunks.TryGetValue(chunk, out var parent))
            {
                _chunks[chunk] = parent = new GameObject($"Chunk {chunk.x},{chunk.y}");
                parent.transform.SetParent(transform, false);
            }
            var part = new GameObject(material.mainTexture.name);
            part.transform.SetParent(parent.transform, false);
            part.AddComponent<OuterMapMesh>().Mesh = mesh;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private void OnDestroy()
        {
            foreach (var material in _materials.Values) Destroy(material);
        }
    }
}
