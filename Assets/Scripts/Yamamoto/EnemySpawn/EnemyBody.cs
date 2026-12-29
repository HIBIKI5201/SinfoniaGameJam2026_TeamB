using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// 共通親 Prefab の根に付ける。足元を基準に、全体サイズと
    /// 「移動判定・被弾判定・見た目」それぞれの調整をまとめて当てる。
    /// 根の Transform はスケール 1 のままにする（EnemyMovement のレイの長さが変わらないように）。
    /// 被弾判定の子は根と同じ位置・回転・スケール 1 に置く。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyBody : MonoBehaviour
    {
        [Header("全体")]
        [SerializeField, Min(0.01f), Tooltip("全部まとめた大きさの倍率")]
        private float _size = 1f;
        [SerializeField, Min(0f), Tooltip("足元から根（移動の基準点）までの高さ。size 倍される")]
        private float _pivotHeight = 0.2f;

        [Header("移動判定（根の BoxCollider2D）")]
        [SerializeField] private BoxCollider2D _body;
        [SerializeField, Tooltip("size=1 のときの外寸")]
        private Vector2 _bodySize = Vector2.one;
        [SerializeField, Tooltip("足元に下端を合わせた位置からのずれ。size 倍される")]
        private Vector2 _bodyOffset;

        [Header("被弾判定（子の CircleCollider2D）")]
        [SerializeField] private CircleCollider2D _hit;
        [SerializeField, Min(0.01f), Tooltip("size=1 のときの半径")]
        private float _hitRadius = 0.5f;
        [SerializeField, Tooltip("移動判定の中心からのずれ。size 倍される")]
        private Vector2 _hitOffset;

        [Header("見た目（Animator / SpriteRenderer を持つ子）")]
        [SerializeField] private Transform _visual;
        [SerializeField, Min(0.01f), Tooltip("見た目だけの倍率。size と掛け合わせる")]
        private float _visualScale = 1f;
        [SerializeField, Tooltip("足元からのずれ。絵のピボットが足元なら 0。size 倍される")]
        private Vector2 _visualOffset;

        /// <summary>足元から根までの実際の高さ。Spawner が根の置き場所を決めるのに使う。</summary>
        public float PivotHeight => _pivotHeight * _size;

        private void Awake() => Apply();

        /// <summary>設定値を各部品に当てる。何度呼んでも同じ結果になる。</summary>
        [ContextMenu("Apply")]
        public void Apply()
        {
            float s = _size;
            float footY = -PivotHeight;   // 根から見た足元の高さ
            Vector2 bodyCenter = new Vector2(0f, footY + _bodySize.y * s * 0.5f) + _bodyOffset * s;

            if (_body)
            {
                // EnemyMovement が角を丸めると外側に edgeRadius 分ふくらむので、その分を引いておく。
                Vector2 outer = _bodySize * s;
                Vector2 inner = outer - Vector2.one * (2f * _body.edgeRadius);
                _body.size = Vector2.Max(inner, Vector2.one * 0.01f);
                _body.offset = bodyCenter;
            }

            if (_hit)
            {
                _hit.radius = _hitRadius * s;
                _hit.offset = bodyCenter + _hitOffset * s;
            }

            if (_visual)
            {
                _visual.localPosition = new Vector3(0f, footY, 0f) + (Vector3)(_visualOffset * s);
                _visual.localScale = Vector3.one * (_visualScale * s);
            }
        }

        // コンポーネントを付けたときに、よくある構成なら自動で埋める。
        private void Reset()
        {
            _body = GetComponent<BoxCollider2D>();
            foreach (var circle in GetComponentsInChildren<CircleCollider2D>(true))
            {
                if (circle.gameObject == gameObject) continue;
                _hit = circle;
                break;
            }
            var animator = GetComponentInChildren<Animator>(true);
            if (animator && animator.gameObject != gameObject) _visual = animator.transform;
        }
    }
}
