using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 子供スケルトンが集まって道をふさぐ壁1枚。両側の面から伸び、中央でつながると本物の地形と同じになる。
    /// シスターや敵が立て、弾と光線を止める。灯と瘴気と衝撃波は通り抜ける。触れても危なくない。
    /// HPは普通の敵と同じ EnemyData に持たせるので、プレイヤーの弾で削れる。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyData), typeof(BoxCollider2D))]
    public sealed class NakigaraWall : MonoBehaviour
    {
        // 弾は、同じ距離なら地形を先に当てる。削れるように、当たりを地形よりわずかに外へ出す。
        private const float HitMargin = 0.06f;
        private const float Spacing = 0.62f; // 仮の絵で、子供を並べる間隔

        /// <summary>つながって、地形になったか。</summary>
        public bool IsSolid { get; private set; }
        public EnemyData Data { get; private set; }
        public NakigaraWallSpot Spot { get; private set; }

        private readonly Vector2[] _corners = new Vector2[4];
        private readonly List<SpriteRenderer> _pictures = new List<SpriteRenderer>();
        private readonly List<float> _reveal = new List<float>(); // 伸びがこの割合を超えると現れる
        private readonly List<Color> _colors = new List<Color>();
        private BoxCollider2D _hit;
        private GameObject _ground;
        private Tile _tile;
        private NakigaraMark _back;
        private float _thickness, _grown, _flash;

        /// <summary>作った直後に1回呼ぶ。まだ伸びていないので、何にも当たらない。</summary>
        internal void Prepare(NakigaraWalls owner, NakigaraWallSpot spot, NakigaraBrain boss)
        {
            Spot = spot;
            _thickness = owner.Thickness;
            // 横を壁の伸びる向きに合わせる。
            transform.SetPositionAndRotation(spot.Center, Quaternion.FromToRotation(Vector3.right, spot.Way));
            NakigaraShape.Box(_corners, spot.Center, spot.Way, new Vector2(spot.Length, _thickness));

            Data = GetComponent<EnemyData>();
            Data.ConfigureHP(owner.HP);
            Data.EnemyInitialized();
            Data.SetSoulCount(0); // 魂は、壊れたときに演出の子供から出す
            Data.Combo = boss.Combo;
            Data.Damaged += () => _flash = 1f;
            Data.enabled = false; // 完成するまでは弾が当たらない
            _hit = GetComponent<BoxCollider2D>();
            _hit.isTrigger = true;
            _hit.size = new Vector2(spot.Length, _thickness + HitMargin * 2f);
            _hit.enabled = false;

            _back = NakigaraMark.Create("壁の影", boss.Pose.PaintMaterial, 5);
            if (owner.Picture != null)
            {
                MakePicture(owner.Picture); // Grow が先頭の2枚を下地とみなすので、子供より先に作る
                MakeChildren(owner.Crowd, owner.TemporarySprites);
            }
            else MakeCrowd(owner.TemporarySprites, owner.TemporaryScale);
            Grow(0f);
        }

        // 専用の下地。両側の面から中央へ、半分ずつ伸ばす。
        private void MakePicture(Sprite sprite)
        {
            for (int i = 0; i < 2; i++)
            {
                SpriteRenderer half = AddPicture(sprite, 6, Color.white, 0f);
                half.drawMode = SpriteDrawMode.Tiled;
            }
        }

        // 下地の上に、決めておいた姿勢で子供を並べる。
        private void MakeChildren(NakigaraWallCrowd crowd, Sprite[] sprites)
        {
            if (crowd == null) return;
            bool vertical = Mathf.Abs(Spot.Way.y) > 0.5f;
            int length = Mathf.RoundToInt(Spot.Length);
            foreach (var pose in crowd.Children)
            {
                if (pose.vertical != vertical || pose.length != length) continue;
                SpriteRenderer child = AddPicture(sprites[pose.frame], pose.order,
                    new Color(1f, 1f, 1f, pose.alpha), pose.reveal);
                child.transform.localPosition = pose.offset;
                child.transform.localRotation = Quaternion.Euler(0f, 0f, pose.angle);
                child.transform.localScale = Vector3.one * pose.scale;
                child.flipX = pose.flip;
            }
        }

        // 仮の絵。奥の暗い列と手前の列に、向きを変えた子供を間をあけて並べ、顔が詰まらないようにする。
        private void MakeCrowd(Sprite[] sprites, float scale)
        {
            var random = new System.Random(Mathf.RoundToInt(Spot.Center.x * 31f + Spot.Center.y * 17f));
            int count = Mathf.Max(2, Mathf.RoundToInt(Spot.Length / Spacing));
            for (int row = 0; row < 3; row++)
            {
                for (int i = 0; i < count; i++)
                {
                    float along = (i + (row * 0.33f + 0.17f)) / count - 0.5f;
                    float shade = row == 0 ? 0.5f : 1f; // 0が奥の列
                    var color = new Color(shade, shade * 0.92f, shade * 1.08f, 1f);
                    SpriteRenderer child = AddPicture(sprites[random.Next(sprites.Length)], 6 + Mathf.Min(row, 1), color,
                        1f - Mathf.Abs(along) * 2f);
                    child.transform.localPosition = new Vector3(along * Spot.Length,
                        (row - 1) * 0.28f + (i % 2 == 0 ? 0.06f : -0.06f), 0f);
                    child.transform.localRotation = Quaternion.Euler(0f, 0f, random.Next(-70, 70) + (i % 2) * 180f);
                    child.transform.localScale = Vector3.one * (scale * 1.15f);
                    child.flipX = random.Next(2) == 0;
                }
            }
        }

        private SpriteRenderer AddPicture(Sprite sprite, int order, Color color, float reveal)
        {
            var picture = new GameObject("Picture").AddComponent<SpriteRenderer>();
            picture.transform.SetParent(transform, false);
            picture.sprite = sprite;
            picture.sortingOrder = order;
            _pictures.Add(picture);
            _reveal.Add(reveal);
            _colors.Add(color);
            return picture;
        }

        /// <summary>どこまで伸びたかを見せる。0で両側の面、1で中央につながる。</summary>
        internal void Grow(float rate)
        {
            _grown = rate;
            float reach = Spot.Length * 0.5f * rate;
            for (int i = 0; i < _pictures.Count; i++)
            {
                if (_pictures[i].drawMode == SpriteDrawMode.Simple)
                {
                    _pictures[i].enabled = rate > 0f && _reveal[i] <= rate;
                    continue;
                }
                _pictures[i].enabled = rate > 0f;
                _pictures[i].size = new Vector2(Mathf.Max(0.01f, reach), _thickness);
                float side = i == 0 ? -1f : 1f;
                _pictures[i].transform.localPosition = Vector3.right * (side * (Spot.Length - reach) * 0.5f);
            }
        }

        /// <summary>シスターの体が、壁になる場所に重なっているか。</summary>
        internal bool Covers(IReadOnlyList<Vector2> corners) => NakigaraShape.Overlaps(_corners, corners);

        /// <summary>丸が壁に触れているか。</summary>
        internal bool Touches(Vector2 center, float radius) => NakigaraShape.Touches(_corners, center, radius);

        /// <summary>地形にする。大きな1マスのタイルを使うので、継ぎ目に引っかからない。</summary>
        internal void Solidify(int layer)
        {
            Grow(1f);
            IsSolid = true;
            _ground = new GameObject("Ground", typeof(Rigidbody2D)) { layer = layer };
            _ground.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            _ground.transform.SetPositionAndRotation(transform.position, transform.rotation);
            _ground.transform.SetParent(transform, true);
            var grid = _ground.AddComponent<Grid>();
            grid.cellSize = new Vector3(Spot.Length, _thickness, 1f);
            var map = new GameObject("Tile") { layer = layer }.AddComponent<Tilemap>();
            map.transform.SetParent(_ground.transform, false);
            // マス目は左下の角から始まるので、中心が壁の中心に来るように半分ずらす。
            map.transform.localPosition = new Vector3(-Spot.Length * 0.5f, -_thickness * 0.5f, 0f);
            _tile = ScriptableObject.CreateInstance<Tile>();
            _tile.colliderType = Tile.ColliderType.Grid;
            map.SetTile(Vector3Int.zero, _tile);
            map.gameObject.AddComponent<TilemapCollider2D>().ProcessTilemapChanges();
            _hit.enabled = true;
            Data.enabled = true;
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            // 隙間から奥が見えないように、後ろを暗い瘴気の色で塗る。完成を待つ間は薄いまま揺れる。
            float reach = Spot.Length * 0.5f * _grown;
            float alpha = IsSolid ? 0.95f : 0.5f + 0.15f * Mathf.Sin(Time.time * 12f);
            var color = new Color(0.012f, 0.004f, 0.022f, alpha);
            _back.Clear();
            if (_grown > 0f)
            {
                _back.Band(new[] { Spot.from, Spot.from + Spot.Way * reach }, _thickness, color);
                _back.Band(new[] { Spot.to, Spot.to - Spot.Way * reach }, _thickness, color);
            }
            _back.Apply();

            _flash = Mathf.Max(0f, _flash - Time.deltaTime * 6f);
            for (int i = 0; i < _pictures.Count; i++)
            {
                Color shown = Color.Lerp(_colors[i], new Color(1f, 0.45f, 0.4f, 1f), _flash);
                shown.a = _colors[i].a * (IsSolid ? 1f : 0.65f);
                _pictures[i].color = shown;
            }
        }

        private void OnDestroy()
        {
            if (_back != null) Destroy(_back.gameObject);
            if (_tile != null) Destroy(_tile);
        }
    }
}
