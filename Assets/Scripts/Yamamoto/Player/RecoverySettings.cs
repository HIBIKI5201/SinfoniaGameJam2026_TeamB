using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Player
{
    /// <summary>場外復帰の調整値。Resources/RecoverySettings に置いた1つを本編と試遊で共有する。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Recovery Settings")]
    public sealed class RecoverySettings : ScriptableObject
    {
        [Header("時間")]
        [Min(0.05f), Tooltip("分解から再構築までの長さ（実際の秒数）")] public float transferSeconds = 0.5f;
        [Min(0f), Tooltip("再構築後の無敵（ゲーム内秒）")] public float protectionSeconds = 1.5f;

        [Header("復帰地点（長さはユニット）")]
        [Min(0f), Tooltip("体の端から画面端までに必ず空ける距離")] public float edgeMargin = 0.5f;
        [Min(0f), Tooltip("カンテラがこの秒数進んだ後も画面内に残る足場を優先する")] public float lookAheadSeconds = 1.5f;
        [Min(0f), Tooltip("敵と敵の弾から空ける距離")] public float enemyClearance = 0.5f;

        [Header("黄金の光")]
        [Tooltip("魂と同じ四角形の絵")] public Sprite lightSprite;
        public Color lightColor = new Color(1f, 0.8f, 0.3f, 0.95f);
        [Range(1, 80)] public int lightCount = 32;
        [Min(0.01f), Tooltip("魂の表示と同じ倍率は0.115")] public float lightScale = 0.115f;
        [Min(0f), Tooltip("弧のふくらみ。移動距離に掛ける")] public float arc = 0.18f;

        [Header("効果音（差し替え可能）")]
        public AudioGroup dissolveSe;
        public AudioGroup rebuildSe;
    }
}
