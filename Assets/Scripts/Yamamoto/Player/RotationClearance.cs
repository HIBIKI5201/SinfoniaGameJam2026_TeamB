using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>中心配置のPlayerの箱を仮の姿勢で調べる。物理演算には確定した姿勢だけを渡す。</summary>
    internal sealed class RotationClearance
    {
        internal RotationClearance(BoxCollider2D box)
        {
            _box = box;
        }

        // 同じ経路検査を開始前、各物理ステップ、取り消し時に使用する。
        internal bool TryPath(Vector2 center, float from, float to, float limit,
            out Vector2 result, out float cost)
        {
            result = center;
            cost = 0f;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(_box.gameObject.layer));
            float radius = _box.bounds.extents.magnitude + limit + Skin;
            Physics2D.OverlapCircle(center, radius, filter, _nearby);
            if (_nearby.Count == 0) return true;

            // 2度以下なら現在の箱の角が1区間に進むのは最大約0.019ユニット。
            int count = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / 2f));
            for (int i = 1; i <= count; i++)
            {
                float angle = Mathf.Lerp(from, to, (float)i / count);
                if (!TryFit(ref result, angle, filter, limit, ref cost)) return false;
            }
            return true;
        }

        private const float Skin = 0.002f;
        private const float MaxStep = 0.04f;
        private readonly BoxCollider2D _box;
        private readonly List<Collider2D> _nearby = new List<Collider2D>(12);
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(8);

        private bool TryFit(ref Vector2 position, float angle, ContactFilter2D filter,
            float limit, ref float cost)
        {
            // 内角で一方を押し戻すと他方に重なる場合がある。解けない挟み込みは拒否する。
            for (int pass = 0; pass < 6; pass++)
            {
                bool clear = true;
                foreach (Collider2D other in _nearby)
                {
                    if (Ignore(other)) continue;
                    ColliderDistance2D gap = Distance(position, angle, other);
                    if (!gap.isValid) return false;
                    if (gap.distance >= -0.0001f) continue;

                    float length = Skin - gap.distance;
                    if (length > MaxStep || cost + length > limit) return false;
                    Vector2 delta = gap.normal * length;
                    // 距離が増える側にだけ補正する。面の反対側の空き位置は探索しない。
                    if (Distance(position + delta, angle, other).distance <= gap.distance)
                        delta = -delta;
                    if (Distance(position + delta, angle, other).distance <= gap.distance) return false;

                    _box.Cast(position, angle, delta.normalized, filter, _hits, length);
                    foreach (RaycastHit2D hit in _hits)
                    {
                        if (Ignore(hit.collider) || hit.collider == other) continue;
                        if (hit.distance > 0f && hit.distance < length - 0.0001f) return false;
                    }
                    position += delta;
                    cost += length;
                    clear = false;
                }
                if (clear) return true;
            }
            return false;
        }

        private ColliderDistance2D Distance(Vector2 center, float angle, Collider2D other)
        {
            // 仮の座標を2組渡すDistanceは静的Tilemapには使えない。
            // 物理ステップの外で自分の姿勢だけを仮置きし、判定直後に必ず戻す。
            Rigidbody2D body = _box.attachedRigidbody;
            Vector2 original = body.position;
            float rotation = body.rotation;
            try
            {
                body.position = center;
                body.rotation = angle;
                return _box.Distance(other);
            }
            finally
            {
                body.position = original;
                body.rotation = rotation;
            }
        }

        private bool Ignore(Collider2D other)
        {
            return other.attachedRigidbody == _box.attachedRigidbody || other.isTrigger ||
                Physics2D.GetIgnoreCollision(_box, other);
        }
    }
}
