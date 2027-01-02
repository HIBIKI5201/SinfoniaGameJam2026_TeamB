using UnityEngine;

namespace Yamamoto.Emotion
{
    /// <summary>頭上に出す感情アイコンの種類。</summary>
    public enum EmotionKind
    {
        [InspectorName("！ 驚き・発見")] Exclamation,
        [InspectorName("？ 疑問")] Question,
        [InspectorName("… 沈黙")] Ellipsis,
        [InspectorName("汗 焦り")] Sweat,
        [InspectorName("怒り")] Anger
    }

    /// <summary>種類ごとの絵。Resources/EmotionIcons.asset に1つだけ置く。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Emotion Icon Set")]
    public sealed class EmotionIconSet : ScriptableObject
    {
        public Sprite exclamation;
        public Sprite question;
        public Sprite ellipsis;
        public Sprite sweat;
        public Sprite anger;

        public Sprite Get(EmotionKind kind) => kind switch
        {
            EmotionKind.Exclamation => exclamation,
            EmotionKind.Question => question,
            EmotionKind.Ellipsis => ellipsis,
            EmotionKind.Sweat => sweat,
            EmotionKind.Anger => anger,
            _ => null
        };
    }
}
