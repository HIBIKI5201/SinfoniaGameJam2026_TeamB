using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>
    /// 壁の間に張った蔦。オブジェクトの位置が太い蔦の中央、右方向（X軸）が長手方向。
    /// 当たり判定は持たず、つかまれるかどうかだけを答える。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GrabVine : MonoBehaviour
    {
        // 蔦の向きと重力が直交しているとみなす誤差。
        private const float AngleTolerance = 0.1f;
        private static readonly List<GrabVine> Active = new List<GrabVine>();

        [SerializeField, Min(0f), Tooltip("中央から、つかまれる端までの長さ。壁を這う飾りは含めない")]
        private float _halfLength = 2f;

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        /// <summary>次の物理更新までに手が蔦へ届くかを調べる。</summary>
        /// <param name="hand">両手の中点のワールド座標。</param>
        /// <param name="up">現在の重力に対する上方向。</param>
        /// <param name="fall">次の物理更新までに落ちる距離。高速落下でも通り抜けないために使う。</param>
        /// <param name="below">手が蔦より下にあっても許す距離。</param>
        /// <param name="height">蔦から見た手の高さ。上が正。</param>
        internal static bool TryFind(Vector2 hand, Vector2 up, float fall, float below, out float height)
        {
            foreach (var vine in Active)
            {
                Vector2 along = vine.transform.right;
                if (Mathf.Abs(Vector2.Dot(along, up)) > AngleTolerance) continue;
                Vector2 offset = hand - (Vector2)vine.transform.position;
                if (Mathf.Abs(Vector2.Dot(offset, along)) > vine._halfLength) continue;
                height = Vector2.Dot(offset, up);
                if (height <= fall && height >= -below) return true;
            }
            height = 0f;
            return false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Vector3 side = transform.right * _halfLength;
            Gizmos.DrawLine(transform.position - side, transform.position + side);
        }
    }
}
