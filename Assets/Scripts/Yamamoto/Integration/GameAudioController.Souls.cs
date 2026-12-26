using UnityEngine;

namespace Yamamoto.Integration
{
    public sealed partial class GameAudioController
    {
        private SoulSpawner _rewardSource;

        private static GameAudioController _crowAudio;
        private AudioSource _crowSource;

        internal static void PlayCrow(AudioClip clip)
        {
            var audio = _crowAudio;
            if (clip && audio && audio._playing && !audio._paused && audio._crowSource)
                audio._crowSource.PlayOneShot(clip, 0.08f);
        }

        private void BindSouls()
        {
            var settings = Resources.Load<CrowSettings>("CrowSettings");
            if (settings && settings.output)
            {
                _crowAudio = this;
                _crowSource = gameObject.AddComponent<AudioSource>();
                _crowSource.playOnAwake = false;
                _crowSource.outputAudioMixerGroup = settings.output;
            }
            _rewardSource = SoulSpawner.Instance;
            if (_rewardSource != null) _rewardSource.BatchReleased += OnSoulBatchReleased;
            EnemyData.Died += OnEnemyDied;
        }

        private void UnbindSouls()
        {
            if (_crowAudio == this) _crowAudio = null;
            EnemyData.Died -= OnEnemyDied;
            if (_rewardSource != null) _rewardSource.BatchReleased -= OnSoulBatchReleased;
            _rewardSource = null;
        }

        private void OnEnemyDied(EnemyData enemy)
        {
            if (_playing && !_paused && enemy.gameObject.scene == gameObject.scene)
            {
                if (_crowSource && enemy.TryGetComponent<CrowVisual>(out var crow) && crow.DeathClip)
                    PlayCrow(crow.DeathClip);
                else _player.PlaySe(_settings.EnemyDeath);
            }
        }

        private void OnSoulBatchReleased()
        {
            if (_playing && !_paused) _player.PlaySe(_settings.SoulRelease);
        }
    }
}
