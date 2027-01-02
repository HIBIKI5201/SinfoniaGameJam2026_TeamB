using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>骨片、黒紫の瘴気、砂埃。当たり判定はない。</summary>
    [DisallowMultipleComponent]
    public sealed class NakigaraEffects : MonoBehaviour
    {
        [SerializeField, Tooltip("骨のかけら")] private ParticleSystem _chips;
        [SerializeField, Tooltip("黒紫の瘴気")] private ParticleSystem _puff;
        [SerializeField, Tooltip("砂埃と石のかけら")] private ParticleSystem _dust;

        private void Awake() => GetComponent<BossBattle>().StateChanged += state =>
        {
            if (state != BossState.Waiting) return;
            _chips.Clear();
            _puff.Clear();
            _dust.Clear();
        };

        public void Chips(Vector2 point, int count) => Burst(_chips, point, Quaternion.identity, count);
        public void Puff(Vector2 point, int count) => Burst(_puff, point, Quaternion.identity, count);

        /// <summary>着弾した場所だけに出す砂埃と石片。up は床から離れる向き。</summary>
        public void Dust(Vector2 point, Vector2 up, int count) =>
            Burst(_dust, point, Quaternion.LookRotation(up, Vector3.back), count);

        private static void Burst(ParticleSystem particles, Vector2 point, Quaternion rotation, int count)
        {
            particles.transform.SetPositionAndRotation(point, rotation);
            particles.Emit(count);
        }
    }
}
