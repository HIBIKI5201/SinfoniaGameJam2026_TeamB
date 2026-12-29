using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Player;

namespace Yamamoto.Tests
{
    /// <summary>
    /// 試験用シーンのプレイヤーと魂の効果音。本編の GameAudioController は GameScene でしか鳴らないので、
    /// 同じ音を同じきっかけで鳴らす。敵の音は、本編と同じく敵の EnemyAudio が鳴らす。
    /// </summary>
    public sealed class YamamotoEnemyTestSound : MonoBehaviour
    {
        [SerializeField] private GroupAudioPlayer _audio;
        [SerializeField] private PlayerShooter _player;
        [SerializeField] private SoulSpawner _souls;
        [SerializeField] private AudioGroup _rosary, _boots, _playerDamage, _soulRelease;

        private PlayerDamageController _damage;
        private bool _bootsPlaying;

        private void OnEnable()
        {
            _damage = _player.GetComponent<PlayerDamageController>();
            _player.Fired += PlayShot;
            _damage.Damaged += PlayPlayerDamage;
            _souls.BatchReleased += PlaySoulRelease;
        }

        private void OnDisable()
        {
            if (_player) _player.Fired -= PlayShot;
            if (_damage) _damage.Damaged -= PlayPlayerDamage;
            if (_souls) _souls.BatchReleased -= PlaySoulRelease;
        }

        private void PlaySoulRelease() => _audio.PlaySe(_soulRelease);
        private void PlayPlayerDamage(PlayerDamageInfo hit) => _audio.PlaySe(_playerDamage);

        private void PlayShot(SoulShot shot, bool recoil)
        {
            if (shot.Rosary) _audio.PlaySe(_rosary);
            else if (!_bootsPlaying) _bootsPlaying = _audio.PlayLoopSe(_boots);
        }

        private void LateUpdate()
        {
            if (!_bootsPlaying || _player.FiringBoots) return;
            _audio.StopLoopSe(_boots, 0.06f);
            _bootsPlaying = false;
        }
    }
}
