using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Integration
{
    /// <summary>本編のピースを開いて絵だけを読み取り、外周用の一覧を作る。ピースは変更しない。</summary>
    public static class OuterPieceCatalogBuilder
    {
        private const string PieceFolder = "Assets/EnemyAndChestInMap_Otsuka/InMapPrefab"; // 本編のMapGeneratorと同じ
        private const string CatalogPath = "Assets/Resources/OuterPieceCatalog.asset";
        private const string MaterialPath = "Assets/Prefabs/Yamamoto/OuterMap.mat";

        [MenuItem("Yamamoto/外周の絵を作り直す")]
        public static void Rebuild()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<OuterPieceCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<OuterPieceCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            catalog.sprites.Clear();
            catalog.pieces.Clear();

            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { PieceFolder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal);
            foreach (var path in paths)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                if (root.TryGetComponent<MapPiece>(out var piece)) catalog.pieces.Add(Read(catalog, piece));
                PrefabUtility.UnloadPrefabContents(root);
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            Debug.Log($"外周の絵を作り直しました。ピース {catalog.pieces.Count}、画像 {catalog.sprites.Count}");
        }

        private static OuterPieceCatalog.Piece Read(OuterPieceCatalog catalog, MapPiece piece)
        {
            // 奥の絵から順に並べる（zが大きいほど奥）。
            var parts = new List<(float z, Sprite sprite, OuterPieceCatalog.Part part)>();
            var station = new SerializedObject(piece).FindProperty("_startingStation").objectReferenceValue as GameObject;

            foreach (var map in piece.GetComponentsInChildren<Tilemap>())
            {
                var renderer = map.GetComponent<TilemapRenderer>();
                if (renderer == null || !renderer.enabled || !IsScenery(map, station)) continue;
                foreach (var cell in map.cellBounds.allPositionsWithin)
                {
                    var sprite = map.GetSprite(cell);
                    if (sprite == null) continue;
                    var place = map.transform.localToWorldMatrix *
                        Matrix4x4.Translate(map.CellToLocalInterpolated(cell + map.tileAnchor)) *
                        map.orientationMatrix * map.GetTransformMatrix(cell);
                    Add(place, sprite, renderer.sortingOrder, map.color * map.GetColor(cell));
                }
            }
            foreach (var renderer in piece.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!renderer.enabled || renderer.sprite == null || !IsScenery(renderer, station)) continue;
                var flip = Matrix4x4.Scale(new Vector3(renderer.flipX ? -1 : 1, renderer.flipY ? -1 : 1, 1));
                Add(renderer.transform.localToWorldMatrix * flip, renderer.sprite, renderer.sortingOrder, renderer.color);
            }

            var data = new List<int>();
            foreach (var item in parts.OrderByDescending(p => p.z))
            {
                int index = catalog.sprites.IndexOf(item.sprite);
                if (index < 0)
                {
                    index = catalog.sprites.Count;
                    catalog.sprites.Add(item.sprite);
                }
                OuterPieceCatalog.Write(data, index, item.part);
            }
            return new OuterPieceCatalog.Piece
            {
                name = piece.name, shape = piece.Shape, connections = piece.Connections.All.ToArray(), parts = data.ToArray()
            };

            void Add(Matrix4x4 place, Sprite sprite, int order, Color color)
            {
                var m = Matrix4x4.Translate(-piece.transform.position) * place;
                parts.Add((m.m23, sprite, new OuterPieceCatalog.Part
                {
                    order = order, position = m.GetColumn(3), right = m.GetColumn(0), up = m.GetColumn(1), color = color
                }));
            }
        }

        // 開始足場・敵・宝箱などは、外周には描かない。
        private static bool IsScenery(Component part, GameObject station)
        {
            if (station != null && part.transform.IsChildOf(station.transform)) return false;
            return !part.GetComponentInParent<Chest>() && !part.GetComponentInParent<EnemyData>() &&
                !part.GetComponentInParent<EnemySpawnPoint>() && !part.GetComponentInParent<GhostSpawnPoint>();
        }
    }
}
