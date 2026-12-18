using UnityEngine;

namespace Yamamoto.Player
{
    [CreateAssetMenu(menuName = "Yamamoto/Rosary")]
    public sealed class RosarySettings : ScriptableObject
    {
        [Min(1)] public int cost = 10;
        [Min(1)] public int power = 5;
        [Min(0.02f), InspectorName("発射後の待ち時間（秒）")] public float chargeSeconds = 0.5f;
        [Min(0.01f)] public float speed = 20f;
        [Min(0.02f)] public float lifetime = 2f;
        [Min(0.1f)] public float scale = 1.5f;
        [Min(1)] public int cursorPixels = 64;
        public GameObject projectile;
    }
}
