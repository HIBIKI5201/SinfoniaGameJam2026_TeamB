using UnityEngine;

namespace Yamamoto.Player
{
    [CreateAssetMenu(menuName = "Yamamoto/Divine Eye")]
    public sealed class DivineEyeSettings : ScriptableObject
    {
        [Header("入力の待ち時間（秒）")]
        [Min(0)] public float reactivationDelay = 0.2f;
        [Min(0), Tooltip("進路が実際に変わってから再び選べるまでの秒数。0で制限なし")]
        public float directionDelay = 5f;
        [Min(0f)] public float gravityDelay = 1f;

        public enum EyeSpeed { Normal, Half, Quarter, Stopped }
        public EyeSpeed timeMode = EyeSpeed.Normal;
        public float Speed => timeMode switch
        {
            EyeSpeed.Half => 0.5f,
            EyeSpeed.Quarter => 0.25f,
            EyeSpeed.Stopped => 0f,
            _ => 1f
        };

        [Header("神の目の視野")]
        [Min(1), Tooltip("通常視野の縦と横に掛ける倍率")] public float zoomFactor = 3f;
        [Min(0)] public float zoomOutSeconds = 0.2f;
        [Min(0)] public float zoomInSeconds = 0.1f;
    }
}
