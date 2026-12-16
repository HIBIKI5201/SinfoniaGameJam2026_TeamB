using UnityEngine;

namespace Yamamoto.Player
{
    [CreateAssetMenu(menuName = "Yamamoto/Holy Boots")]
    public sealed class HolyBootsSettings : ScriptableObject
    {
        [Min(1)] public int cost = 1;
        [Min(1)] public int power = 1;
        [Min(0.02f)] public float interval = 0.1f;
        [Min(0)] public float jumpDelay = 0.2f;
        [Min(0.01f)] public float speed = 15f;
        [Min(0.02f)] public float lifetime = 2f;
        [Range(0, 90), Tooltip("重力方向から左右それぞれの最大角度。15で合計30度")] public float spreadDegrees = 15f;
        [Min(0)] public float firstImpulse = 5.4f;
        [Min(0)] public float repeatImpulse = 8f;
        [Min(0)] public float minimumUp = 5.4f;
        [Min(0)] public float maximumUp = 5.748f;
        [Min(0)] public float circleWidth = 1.5f;
        public GameObject projectile;
    }
}
