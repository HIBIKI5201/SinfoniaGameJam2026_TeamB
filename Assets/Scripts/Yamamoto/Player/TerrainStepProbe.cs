using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Yamamoto.Player
{
    /// <summary>足元で横方向を遮られたときに限り、移動先の床と空間を調べる。</summary>
    internal sealed class TerrainStepProbe
    {
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(8);
        private readonly List<Collider2D> _overlaps = new List<Collider2D>(8);

        internal float Lift(PlayerAxes axes, Rigidbody2D body, BoxCollider2D box, float limit,
            float input, float acceleration, List<ContactPoint2D> contacts, bool grounded, bool improved)
        {
            if (limit <= 0f || acceleration <= 0f) return 0f;
            Vector2 up = axes.UpDirection;
            Vector2 forward = axes.RightDirection * Mathf.Sign(input);
            float vertical = Vector2.Dot(body.linearVelocity, up);
            if (vertical > 0.01f || vertical < -0.8f) return 0f;

            // 物理的に床に触れており、かつ足元の側面だけが止められた場合に限定。
            Vector2 extent = Vector2.Scale(box.size * 0.5f + Vector2.one * box.edgeRadius, box.transform.lossyScale);
            Vector2 foot = body.position - up * extent.y;
            bool support = false, blocked = false;
            foreach (var contact in contacts)
            {
                if (!(contact.collider is TilemapCollider2D)) continue;
                if (Vector2.Dot(contact.normal, up) >= 0.70711f) support = true;
                if (Vector2.Dot(contact.normal, forward) > -0.9f) continue;
                if (Vector2.Dot(contact.point - foot, up) > limit + 0.01f) return 0f;
                blocked = true;
            }
            if (!blocked || (!support && (!improved || grounded))) return 0f;

            Vector2 ahead = foot + forward * (extent.x + 0.04f);
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(box.gameObject.layer));
            Physics2D.Raycast(ahead + up * (limit + 0.02f), -up, filter, _hits, limit + 0.04f);
            float rise = -1f;
            foreach (var hit in _hits)
            {
                if (hit.collider.attachedRigidbody == body) continue;
                if (hit.distance <= 0f || !(hit.collider is TilemapCollider2D) ||
                    Vector2.Dot(hit.normal, up) < 0.70711f) return 0f;
                rise = Vector2.Dot(hit.point - foot, up);
                break;
            }
            if (rise < -0.01f || rise > limit) return 0f;

            // 頭上と進行先の余裕を確認。位置は書き換えず、上向き速度だけを与える。
            float lift = Mathf.Max(0.016f, rise + 0.012f);
            float room = lift + 0.025f;
            Vector2 center = body.position + up * (extent.y + room * 0.5f) + forward * 0.055f;
            Physics2D.OverlapBox(center, new Vector2(2 * extent.x + 0.11f, room + 0.01f),
                axes.RotationAngle, filter, _overlaps);
            foreach (var other in _overlaps) if (other.attachedRigidbody != body) return 0f;
            float speed = Mathf.Sqrt(2f * acceleration * lift) + acceleration * Time.fixedDeltaTime * 0.5f;
            body.linearVelocity += up * (speed - vertical);
            return lift;
        }
    }
}
