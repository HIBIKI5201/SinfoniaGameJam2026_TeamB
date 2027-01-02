using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 当たり判定を、絵の部品（骨）と同じ位置と向きに合わせ続ける。
    /// 腕の絵は 上腕 → 前腕 → 手 の親子なので、HPを持つ部位とは別のオブジェクトにしている。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D))]
    public sealed class BossHitArea : MonoBehaviour
    {
        [SerializeField, Tooltip("合わせる絵の部品")] private Transform _bone;

        private void OnEnable() => Follow();
        private void LateUpdate() => Follow(); // 絵が動き終わってから合わせる

        private void Follow()
        {
            if (transform.position == _bone.position && transform.rotation == _bone.rotation) return;
            transform.SetPositionAndRotation(_bone.position, _bone.rotation);
        }
    }
}
