using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Boss;
using Yamamoto.Player;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// 射撃する敵の狙い線。泣骸の攻撃と同じ赤い予告を、弾が実際に通る太さと長さで描く。
    /// いつ出すかは EnemyShooting が決める。当たり判定は持たない。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAimLine : MonoBehaviour
    {
        // シスターの短い台詞（13）より手前、瘴気（20）と敵の弾（60〜）より奥。
        private const int SortingOrder = 15;

        private readonly Vector2[] _line = new Vector2[2];
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(8);
        private NakigaraMark _mark;
        private CameraController _camera;
        private bool _shown;

        /// <summary>予告に使う板を1枚だけ用意する。2回目からは何もしない。</summary>
        public void Prepare(Material paint)
        {
            if (_mark != null) return;
            _mark = NakigaraMark.Create("カラスの狙い線", paint, SortingOrder);
            _camera = FindFirstObjectByType<CameraController>();
        }

        /// <param name="direction">撃つ向き（長さ1）。</param>
        /// <param name="bulletSize">弾の当たり判定の大きさ。弾は回転しない。</param>
        /// <param name="range">弾が消えるまでに飛ぶ距離。</param>
        /// <param name="rate">0で出始め、1で発射。</param>
        public void Show(Vector2 from, Vector2 direction, Vector2 bulletSize, float range, float rate)
        {
            if (_mark == null) return;
            _shown = true;
            _line[0] = from;
            _line[1] = from + direction * ClearLength(from, direction, bulletSize, range);
            // 弾は回転しない四角なので、斜めに飛ぶときは通る幅が広がる。
            float width = Mathf.Abs(direction.y) * bulletSize.x + Mathf.Abs(direction.x) * bulletSize.y;
            _mark.Clear();
            _mark.Warning(_line, width, _camera != null ? _camera.Zoom : 1f, Mathf.Lerp(0.5f, 1f, rate));
            _mark.Apply();
        }

        public void Hide()
        {
            if (!_shown || _mark == null) return;
            _shown = false;
            _mark.Hide();
        }

        // 弾と同じ大きさと条件で調べ、地形に当たる所までの長さを返す。
        private float ClearLength(Vector2 from, Vector2 direction, Vector2 bulletSize, float range)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            Physics2D.BoxCast(from, bulletSize, 0f, direction, filter, _hits, range);
            foreach (var hit in _hits)
                if (EnemyBullet.IsWall(hit.collider)) range = Mathf.Min(range, hit.distance);
            return range;
        }

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
