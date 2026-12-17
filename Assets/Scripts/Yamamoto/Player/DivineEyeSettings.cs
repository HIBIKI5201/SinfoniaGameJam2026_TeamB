using UnityEngine;

namespace Yamamoto.Player
{
    [CreateAssetMenu(menuName = "Yamamoto/Divine Eye")]
    public sealed class DivineEyeSettings : ScriptableObject
    {
        [Header("入力の待ち時間（秒）")]
        [Min(0)] public float reactivationDelay = 0.2f;
        [Min(0), Tooltip("進路が実際に変わってから再び選べるまでの秒数。0で制限なし")]
        public float directionDelay = 10f;
        [Header("神の目の視野")]
        [Min(1), Tooltip("通常視野の縦と横に掛ける倍率")] public float zoomFactor = 2f;
        [Min(0)] public float zoomOutSeconds = 0.2f;
        [Min(0)] public float zoomInSeconds = 0.1f;
    }
}
