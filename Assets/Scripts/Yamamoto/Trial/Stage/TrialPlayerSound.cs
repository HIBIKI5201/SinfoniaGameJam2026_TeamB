using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練用のBGMとジャンプ・着地・足音。
    /// 本編の GameAudioController は GameScene でしか音を鳴らさないので、その代わりに使う。
    /// </summary>
    public sealed class TrialPlayerSound : MonoBehaviour
    {
        [SerializeField] private GroupAudioPlayer _audio;
        [SerializeField] private PlayerMovement _movement;
        [SerializeField] private AudioGroup _music, _jump, _land, _walk;
        [SerializeField, Min(0.01f), Tooltip("足音の間隔（ユニット）")] private float _stepDistance = 1.3f;
        [SerializeField, Min(0f), Tooltip("着地音に必要な滞空時間（秒）")] private float _landAirTime = 0.1f;

        private float _airTime, _travel;
        private Vector2 _last;
        private PlayerRecovery _recovery; // 実行時に付くので、後から探す

        private void Start()
        {
            _movement.Jumped += PlayJump;
            _audio.PlayBgm(_music);
        }

        private void PlayJump(bool grounded) => _audio.PlaySe(_jump);

        private void LateUpdate()
        {
            if (_recovery == null) _recovery = _movement.GetComponent<PlayerRecovery>();
            Vector2 now = _movement.transform.position;
            float moved = Vector2.Distance(now, _last);
            _last = now;
            // 停止中と転移中の移動は数えない。
            if (Time.timeScale <= 0f || !_movement.isActiveAndEnabled || (_recovery != null && _recovery.Active))
            {
                _airTime = _travel = 0f;
                return;
            }
            if (!_movement.IsGrounded)
            {
                _airTime += Time.deltaTime;
                _travel = 0f;
                return;
            }
            if (_airTime >= _landAirTime) _audio.PlaySe(_land);
            _airTime = 0f;
            _travel = _movement.HorizontalInput == 0f ? 0f : _travel + moved;
            if (_travel < _stepDistance) return;
            _travel = 0f;
            _audio.PlaySe(_walk);
        }

        private void OnDestroy()
        {
            if (_movement != null) _movement.Jumped -= PlayJump;
        }
    }
}
