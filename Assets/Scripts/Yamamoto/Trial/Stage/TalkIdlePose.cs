using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 会話でゲームが止まっている間、シスターに待機アニメを続けさせる。
    /// 絵だけを実際の時間で動かす。操作と物理は止まったまま。
    /// </summary>
    public sealed class TalkIdlePose : MonoBehaviour
    {
        private static readonly int MotionId = Animator.StringToHash("Motion");
        private static readonly int IdleId = Animator.StringToHash("Idle");

        [SerializeField, Tooltip("いつもの絵を選ぶ部品。会話の間だけ休ませる")] private PlayerAnimationController _normal;

        private Animator _animator;
        private bool _talking, _paused;

        private void Awake() => _animator = _normal.GetComponent<Animator>();

        /// <summary>待機アニメを初めから流す。</summary>
        public void Begin()
        {
            _talking = true;
            _normal.enabled = false;
            _animator.SetInteger(MotionId, 0);
            _animator.Play(IdleId, 0, 0f);
            ApplyTime();
            _animator.Update(0f);
        }

        /// <summary>いつもの制御へ返す。</summary>
        public void End()
        {
            if (!_talking) return;
            _talking = false;
            ApplyTime();
            _normal.enabled = true;
        }

        /// <summary>ポーズ画面を開いている間は、待機アニメも止める。</summary>
        public void SetPaused(bool paused)
        {
            _paused = paused;
            ApplyTime();
        }

        private void ApplyTime() =>
            _animator.updateMode = _talking && !_paused ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
    }
}
