using UnityEngine;

namespace Yamamoto.Trial
{
    public enum TrialZoneKind { Start, Checkpoint, Pedestal, LampStart, Goal, WrongRoute, Fall, EnemyRefill }

    /// <summary>
    /// 地形に置く四角い目印。当たり判定（Collider）は使わず、中にいるかだけを調べる。
    /// StartとCheckpointでは、このオブジェクトの位置が足元、下向きが重力の向きになる。
    /// </summary>
    public sealed class TrialZone : MonoBehaviour
    {
        public TrialZoneKind kind;
        public Vector2 size = new Vector2(2f, 2f);
        [Tooltip("四角の中心を、このオブジェクトの位置からずらす量")] public Vector2 offset = new Vector2(0f, 1f);
        [Header("StartとCheckpoint、Pedestalだけで使う")]
        [Tooltip("ここへ戻ったときのカンテラの位置。空なら足元から2上")] public Transform lampPoint;
        [Tooltip("ここへ戻ったときのカンテラの進む向き（ワールド）")] public Vector2 lampDirection = Vector2.right;

        public Vector2 LampPosition => lampPoint != null ? (Vector2)lampPoint.position : (Vector2)(transform.position + transform.up * 2f);
        /// <summary>重力の向き。0が下で、反時計回りに90度ずつ。</summary>
        internal int Quarter => (Mathf.RoundToInt(transform.eulerAngles.z / 90f) % 4 + 4) % 4;

        public bool Contains(Vector2 point)
        {
            Vector2 local = (Vector2)transform.InverseTransformPoint(point) - offset;
            return Mathf.Abs(local.x) <= size.x * 0.5f && Mathf.Abs(local.y) <= size.y * 0.5f;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = kind == TrialZoneKind.Fall || kind == TrialZoneKind.WrongRoute ? Color.red :
                kind == TrialZoneKind.Goal ? Color.yellow : Color.cyan;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(offset, size);
            Gizmos.matrix = Matrix4x4.identity;
            if (kind != TrialZoneKind.Start && kind != TrialZoneKind.Checkpoint && kind != TrialZoneKind.Pedestal) return;
            Gizmos.DrawWireSphere(LampPosition, 0.25f);
            Gizmos.DrawLine(LampPosition, LampPosition + lampDirection.normalized);
        }
    }
}
