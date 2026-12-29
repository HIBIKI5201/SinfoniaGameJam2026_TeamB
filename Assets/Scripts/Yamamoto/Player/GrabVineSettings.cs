using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Player
{
    /// <summary>つかまり蔦の調整値。時間はゲーム内秒、長さはユニット。</summary>
    [CreateAssetMenu(menuName = "Yamamoto/Grab Vine Settings")]
    public sealed class GrabVineSettings : ScriptableObject
    {
        [Header("時間（ゲーム内秒）")]
        [Min(0.1f), Tooltip("つかまっていられる時間。重力の回転中は数えない")]
        public float holdSeconds = 6f;
        [Min(0f), Tooltip("手を離してから次につかまれるまで。全ての蔦で共通")]
        public float cooldownSeconds = 1.5f;

        [Header("時間切れ前の白点滅")]
        [Min(0f), Tooltip("時間切れの何秒前から点滅するか")] public float warningSeconds = 4f;
        [Min(0.1f), Tooltip("点滅の開始時の速さ（1秒あたりの回数）")] public float blinkStart = 1.5f;
        [Min(0.1f), Tooltip("手を離す直前の速さ（1秒あたりの回数）")] public float blinkEnd = 8f;

        [Header("つかまる条件")]
        [Min(0f), Tooltip("これより遅い落下ではつかまらない（ユニット/秒）")] public float minimumFallSpeed = 0.1f;
        [Min(0f), Tooltip("手が蔦をわずかに通り過ぎていても、つかまれる距離")] public float reachBelow = 0.1f;

        [Header("手を離すとき")]
        [Min(0f), Tooltip("A/Dで離れるときの横の初速（ユニット/秒）")] public float moveOffSpeed = 2f;

        [Header("見た目")]
        [Tooltip("体の中心から両手までの高さ。画像の基準点は両手の中点に合わせる")] public float handHeight = 0.63f;
        public Sprite pose;
        [Tooltip("白点滅用。被弾の表示と同じDamageSpriteを使う")] public Shader flashShader;

        [Header("効果音")]
        [Tooltip("つかまった瞬間")] public AudioGroup caughtSe;
    }
}
