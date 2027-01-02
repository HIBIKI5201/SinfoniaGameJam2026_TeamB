using UnityEngine;
using Yamamoto.Dialogue;

namespace Yamamoto.Integration
{
    /// <summary>操作中のシスターの短い台詞。Resources/SisterVoice.asset に置く。</summary>
    [CreateAssetMenu(menuName = "Sinfonia/Sister Voice")]
    public sealed class SisterVoiceSettings : ScriptableObject
    {
        [Tooltip("会話と同じ吹き出し")] public DialoguePlayer dialogue;
        public DialogueSpeaker sister;
        [Min(0.1f), Tooltip("会話のときと比べた吹き出しの大きさ。小さくして、周りを隠さないようにする")] public float size = 0.8f;
        [Min(0f), Tooltip("カンテラの中心から、吹き出しを重ねない距離（ユニット）")] public float lampRadius = 0.7f;

        [Header("ライフが残り1になったとき（直前と違うものをランダムに選ぶ）")]
        [TextArea] public string[] lifeLines = new string[0];
        [Min(0.1f), Tooltip("文字送りの速さの倍率")] public float lifeSpeed = 2f;
        [Min(0f), Tooltip("全文が出てから残す秒数")] public float lifeHold = 1.65f;

        [Header("本編で初めて蔦につかまったとき")]
        [TextArea] public string vineLine;
        [Min(0.1f)] public float vineSpeed = 1.3f;
        [Min(0f)] public float vineHold = 1.8f;
    }
}
