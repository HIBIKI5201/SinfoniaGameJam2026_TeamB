using UnityEngine;

namespace Yamamoto.Player
{
    [CreateAssetMenu(menuName = "Yamamoto/Activity Area")]
    public sealed class ActivityAreaSettings : ScriptableObject
    {
        [Min(0), Tooltip("範囲外の連続秒数。0は境界を越えたフレームで通知")]
        public float graceSeconds = 0.2f;
    }
}
