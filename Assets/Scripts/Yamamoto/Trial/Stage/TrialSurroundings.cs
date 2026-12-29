using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練の道の外側。神の目で見えるだけで、遊びには使わない。
    /// 上から暗い色を重ねて本来の道と見分けられるようにし、操作している間は見えない壁でふさぐ。
    /// いつも暗い地形には、当たり判定とMapPieceを付けない。場外から戻る場所を探す処理が、この2つを数えるため。
    /// </summary>
    public sealed class TrialSurroundings : MonoBehaviour
    {
        private const float PieceSize = 14f; // ステージのピース1つの幅

        [SerializeField, Tooltip("いつも暗い地形の親。すぐ下にピースを並べる")] private Transform _scenery;
        [SerializeField, Tooltip("来た道と、出口の先の親。操作している間だけ暗くする")] private Transform _ways;
        [SerializeField, Tooltip("見えない壁。操作している間だけ道をふさぐ")] private GameObject _walls;
        [SerializeField, Tooltip("上から重ねる色。透明度が大きいほど暗い")] private Color _shade = new Color(0.03f, 0.01f, 0.08f, 0.62f);

        private readonly List<SpriteRenderer> _wayShades = new List<SpriteRenderer>();
        private Sprite _square;

        private void Awake()
        {
            _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
            foreach (Transform piece in _scenery) AddShade(piece);
            foreach (Transform piece in _ways) _wayShades.Add(AddShade(piece));
            Open();
        }

        // 通路の背景も一緒に暗くするため、ピースと同じ大きさの四角を重ねる。
        private SpriteRenderer AddShade(Transform piece)
        {
            var terrain = piece.GetComponentInChildren<TilemapRenderer>();
            var shade = new GameObject("Shade").AddComponent<SpriteRenderer>();
            shade.transform.SetParent(piece, false);
            shade.transform.localScale = new Vector3(PieceSize, PieceSize, 1f);
            shade.sprite = _square;
            shade.color = _shade;
            shade.sortingLayerID = terrain.sortingLayerID;
            shade.sortingOrder = terrain.sortingOrder + 1;
            return shade;
        }

        private void OnDestroy() => Destroy(_square);

        /// <summary>操作の間。来た道と出口の先をふさいで暗くする。</summary>
        public void Close() => Set(true);

        /// <summary>導入と締めの間。二人が通れるようにする。</summary>
        public void Open() => Set(false);

        private void Set(bool closed)
        {
            _walls.SetActive(closed);
            foreach (var shade in _wayShades) shade.enabled = closed;
        }
    }
}
