using System;
using UnityEngine;

namespace Yamamoto.Dialogue
{
    /// <summary>台詞が出たときの吹き出しの動き。</summary>
    public enum DialogueMotion { None, Hop, Shake }

    [Serializable]
    public sealed class DialogueLine
    {
        public DialogueSpeaker speaker;
        [TextArea(2, 4)] public string text;
        [Min(0.1f), Tooltip("話者の文字送りの速さに掛ける倍率")] public float speed = 1f;
        [Min(0f), Tooltip("この台詞が出るまでの間（秒）")] public float delay;
        public DialogueMotion motion;
        [Tooltip("空なら必ず出す。書くと、再生する側がその名前を「はい」と答えたときだけ出す")] public string condition;
    }

    /// <summary>1回の会話の台本。どのステージで使うかは持たない。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Dialogue Script")]
    public sealed class DialogueScript : ScriptableObject
    {
        [Tooltip("オフ：入力で送る会話。オン：ゲームを止めず、時間で消える短い発話")] public bool automatic;
        [Min(0.1f), Tooltip("時間で消える発話を、全文が出てから残す秒数")] public float holdSeconds = 2.5f;
        [Min(0f), Tooltip("「、」の後の間（秒）")] public float commaPause = 0.08f;
        [Min(0f), Tooltip("「。」「……」「？」「！」の後の間（秒）")] public float stopPause = 0.18f;
        public DialogueLine[] lines = Array.Empty<DialogueLine>();
    }
}
