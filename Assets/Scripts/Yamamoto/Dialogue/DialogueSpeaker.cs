using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Dialogue
{
    /// <summary>話者1人分の見た目と声。心の声は、同じ人物でも別の話者として作る。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Dialogue Speaker")]
    public sealed class DialogueSpeaker : ScriptableObject
    {
        [Header("吹き出し")]
        public Sprite bubble;
        [Tooltip("オン：絵の縦横比を保って拡大する（雲形など）。オフ：9分割で中央だけ伸ばす")] public bool keepAspect;
        [Min(0.1f), Tooltip("絵の縮小率。大きいほど枠が細くなる（9分割のときだけ）")] public float borderScale = 1.8f;
        [Tooltip("しっぽの先の位置。左下からの、元の絵のピクセル数")] public Vector2 tail = new Vector2(235f, 24f);
        [Tooltip("文字を置ける範囲までの余白。左、下、右、上。元の絵のピクセル数")] public Vector4 padding = new Vector4(86f, 130f, 86f, 76f);
        public Color textColor = new Color(1f, 0.97f, 0.88f);
        [Min(100f), Tooltip("1行の最大の幅（1920×1080での長さ）")] public float maxTextWidth = 620f;

        [Header("文字送り")]
        [Min(1f), Tooltip("1秒に出す文字数")] public float charactersPerSecond = 28f;
        [Tooltip("文字を出すときに鳴らす短い音")] public AudioGroup voice;
        [Min(1), Tooltip("何文字ごとに音を鳴らすか")] public int voiceEvery = 2;
    }
}
