using UnityEngine;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Integration
{
    public sealed partial class GameAudioController
    {
        private SoulSpawner _rewardSource;
        private SoulManager _soulStock;
        private static GameAudioController _inGame;

        /// <summary>敵の SE を鳴らしてよいか。本編では Playing 中かつポーズ中でないとき。本編以外では止めない。</summary>
        internal static bool AllowsEnemySe => !_inGame || (_inGame._playing && !_inGame._paused);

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
            _inGame = this;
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
            _soulStock = SoulManager.Instance;
            if (_soulStock != null) _soulStock.OnSoulAcquired += OnSoulAbsorbed;
            EnemyData.Died += OnEnemyDied;
            Chest.Opened += OnChestOpened;
        }

        private void UnbindSouls()
        {
            if (_crowAudio == this) _crowAudio = null;
            if (_inGame == this) _inGame = null;
            EnemyData.Died -= OnEnemyDied;
            Chest.Opened -= OnChestOpened;
            if (_soulStock != null) _soulStock.OnSoulAcquired -= OnSoulAbsorbed;
            _soulStock = null;
            if (_rewardSource != null) _rewardSource.BatchReleased -= OnSoulBatchReleased;
            _rewardSource = null;
        }

        private void OnEnemyDied(EnemyData enemy)
        {
            // EnemyAudio を持つ敵は自分で鳴らす。ここでも鳴らすと二重になる。
            if (enemy.TryGetComponent<EnemyAudio>(out _)) return;
            if (_playing && !_paused && enemy.gameObject.scene == gameObject.scene)
            {
                if (_crowSource && enemy.TryGetComponent<CrowVisual>(out var crow) && crow.DeathClip)
                    PlayCrow(crow.DeathClip);
                else _player.PlaySe(_settings.EnemyDeath);
            }
        }

        // 自然回復では通知されない。続けて届く間は、SoulAbsorb の最短間隔（0.2秒）でまとまる。
        private void OnSoulAbsorbed(int amount)
        {
            if (_playing && !_paused) _player.PlaySe(_settings.SoulAbsorb);
        }

        private void OnChestOpened(Chest chest)
        {
            if (_playing && !_paused && chest.gameObject.scene == gameObject.scene)
                _player.PlaySe(_settings.ChestOpen);
        }

        private void OnSoulBatchReleased()
        {
            if (_playing && !_paused) _player.PlaySe(_settings.SoulRelease);
        }
    }
}
