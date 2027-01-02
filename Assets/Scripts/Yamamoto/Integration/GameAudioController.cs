using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yamamoto.AudioTools;
using Yamamoto.Player;

namespace Yamamoto.Integration
{
    [System.Serializable]
    public sealed class GameAudioSettings
    {
        [Header("BGM・減衰")]
        [Min(0f)] public float Crossfade = 0.5f;
        [Range(0f, 1f)] public float EyeVolume = 0.7f;
        [Range(0f, 1f)] public float PauseVolume = 0.4f;
        [Min(0f)] public float DuckSeconds = 0.2f;
        [Header("契約・移動・聖靴")]
        [Min(0f)] public float WarningSeconds = 10f;
        [Min(0.01f), Tooltip("足音を鳴らす接地方向の移動距離")] public float StepDistance = 1.3f;
        [Min(0f), Tooltip("着地音に必要な滞空秒数")] public float LandAirTime = 0.1f;
        [Min(0f)] public float BootsFade = 0.06f;

        [Header("BGM")]
        public AudioGroup Title, Ruins, LastStand, Result;
        [Header("効果音・ボイス")]
        public AudioGroup Button, Walk, Jump, Land, Boots, Rosary, DivineEye, Route;
        public AudioGroup Damage, Voice, Boost, Death, Miasma, Clock, Contract, EnemyDeath, SoulRelease;
        [Tooltip("カンテラの進路が決まったとき。重力回転の成功は Route")] public AudioGroup RouteChange;
        [Tooltip("魂がカンテラに吸収されたとき。続けて吸収する間は、グループの最短間隔でまとめる")] public AudioGroup SoulAbsorb;
        public AudioGroup ChestOpen;
        [Tooltip("骸骨が被弾して倒れなかったとき。試練だけで使う。本編では敵の側が鳴らす")] public AudioGroup SkeletonDamaged;
    }

    /// <summary>本編の成立イベントを、各シーン共通のAudioTools出力へ渡す。</summary>
    [DefaultExecutionOrder(900), DisallowMultipleComponent, RequireComponent(typeof(GroupAudioPlayer))]
    public sealed partial class GameAudioController : MonoBehaviour
    {
        private const string PauseDuckId = "Pause";
        [SerializeField] private GameAudioSettings _settings = new GameAudioSettings();
        /// <summary>試練でも、本編と同じ音の登録を使う。</summary>
        internal GameAudioSettings Settings => _settings;
        private GroupAudioPlayer _player;
        private GameManager _game;
        private GameTimer _timer;
        private ContractManager _contracts;
        private PlayerLastStand _stand;
        private MenuNavigation _menu;
        private readonly List<Button> _buttons = new List<Button>();
        private bool _playing, _paused, _restoreMusic;
        private int _buttonFrame = -1;
        private static bool _pendingButton;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPendingButton() => _pendingButton = false;

        private void Start()
        {
            var scene = gameObject.scene;
            if (scene != SceneManager.GetActiveScene()) return;
            _player = GetComponent<GroupAudioPlayer>();
            _player.ClearAllBgmPositions();
            _menu = FindFirstObjectByType<MenuNavigation>();
            if (_menu != null)
            {
                _menu.BackAccepted += Confirm;
                _menu.Hidden += DeferConfirm;
            }
            foreach (var root in scene.GetRootGameObjects())
                _buttons.AddRange(root.GetComponentsInChildren<Button>(true));
            foreach (var button in _buttons) button.onClick.AddListener(Confirm);

            if (_pendingButton) FinishConfirm();
            switch (scene.name)
            {
                case "TitleScene":
                    PlaySceneMusic(_settings.Title);
                    break;
                case "GameScene":
                    BindGame();
                    break;
                case "ResultScene":
                    PlayResult();
                    break;
            }
        }

        private void BindGame()
        {
            var bootstrap = FindFirstObjectByType<MockGameBootstrap>();
            if (bootstrap == null || !bootstrap.Ready) return;
            _game = FindFirstObjectByType<GameManager>();
            _timer = FindFirstObjectByType<GameTimer>();
            _contracts = FindFirstObjectByType<ContractManager>();
            var shooter = FindFirstObjectByType<PlayerShooter>();
            _stand = shooter.GetComponent<PlayerLastStand>();
            _stand.Changed += OnStandChanged;
            _game.OnStateChanged += OnState;
            _contracts.Paid += OnPaid;
            BindPlayer(shooter);
            BindSouls();
            _playing = _game.CurrentState == GameState.Playing;
            // Ready? 開始。直前のプレイと同じ曲でも必ず先頭から。
            PlaySceneMusic(_settings.Ruins, restart: true);
        }

        private void PlaySceneMusic(AudioGroup group, bool restart = false)
        {
            // AudioToolsは候補なしで前の曲を維持する。別シーンの曲は持ち越さない。
            bool started = restart ? _player.ResumeBgm(group) : _player.PlayBgm(group);
            if (!started) _player.StopBgm();
        }

        private void PlayResult()
        {
            // AudioToolsはシーン変更時にSEを停止する。敗北の一音は遷移先で鳴らす。
            // クリアの契約音は、帰還の演出の前にOnPaidで鳴らし終えている。
            PlaySceneMusic(ResultData.IsClear ? _settings.Result : _settings.Title);
            if (ResultData.IsClear) return;
            if (ResultData.Reason == DefeatReason.Miasma)
                _player.PlaySe(_settings.Miasma);
            else if (ResultData.Reason == DefeatReason.Life || ResultData.Reason == DefeatReason.Contract)
                _player.PlaySe(_settings.Death);
        }

        private void OnState(GameState state)
        {
            _playing = state == GameState.Playing;
            if (_playing) return;
            _restoreMusic = false;
            _player.StopAllLoopSe();
            _player.ClearAllDucks();
            _player.ClearAllBgmPositions();
            _player.StopBgm();
        }

        private void OnStandChanged(bool active)
        {
            if (!_playing) return;
            // 最終契約でも先にライフ回復が通知されるため、通常曲への復帰は精算完了後に判定。
            if (!active) return;
            // ボス戦では発動の音だけを鳴らし、ボスの曲を続ける。
            if (_game.InBossBattle)
            {
                RestartCue(_settings.Boost);
                return;
            }
            if (_settings.Ruins && _settings.Ruins.FixedClip && _player.CurrentMusic == _settings.Ruins.FixedClip)
                _player.RememberBgmPosition();
            RestartCue(_settings.Boost);
            // 超強化曲がなければ通常曲を継続。解除時の巻き戻しも避ける。
            _restoreMusic = _player.CrossfadeBgm(_settings.LastStand, _settings.Crossfade);
            if (!_restoreMusic) _player.ClearBgmPosition(_settings.Ruins);
        }

        // 直前の発動音の余韻が残っていても、再発動時の頭出しを優先する。
        private void RestartCue(AudioGroup group)
        {
            if (group == null) return;
            _player.StopSe(group);
            _player.PlaySe(group);
        }

        private void OnPaid(int count)
        {
            _player.StopLoopSe(_settings.Clock);
            _player.PlaySe(_settings.Contract);
        }

        private void LateUpdate()
        {
            if (!_playing) return;
            if (_restoreMusic && !_stand.Active)
            {
                _restoreMusic = false;
                if (_stand.isActiveAndEnabled && _contracts.Remaining > 0 &&
                    !_player.CrossfadeResumeBgm(_settings.Ruins, _settings.Crossfade))
                    _player.StopBgm();
            }

            bool paused = _audioEye != null && _audioEye.Paused;
            if (_paused != paused)
            {
                _paused = paused;
                PausePlayerAudio(paused);
                if (paused) _player.SetDuck(PauseDuckId, _settings.PauseVolume, 1f, _settings.DuckSeconds);
                else
                {
                    _player.RemoveDuck(PauseDuckId, _settings.DuckSeconds);
                    if (_pendingButton) FinishConfirm();
                }
            }

            bool warn = !paused && _contracts.Remaining > 0 && _timer.UntilNext <= _settings.WarningSeconds &&
                _settings.Clock && (_settings.Clock.Mode != AudioGroup.Order.Fixed || _settings.Clock.FixedClip);
            if (warn != _player.IsLoopSePlaying(_settings.Clock))
            {
                if (warn) _player.PlayLoopSe(_settings.Clock);
                else _player.StopLoopSe(_settings.Clock);
            }
            if (!paused) UpdatePlayerAudio();
        }

        // Hideの直後はプレイ再開かシーン遷移。SEが停止される前には鳴らさない。
        private void DeferConfirm() => _pendingButton = true;

        private void FinishConfirm()
        {
            _pendingButton = false;
            Confirm();
        }

        private void Confirm()
        {
            if (_pendingButton || _buttonFrame == Time.frameCount || !isActiveAndEnabled) return;
            _buttonFrame = Time.frameCount;
            _player.PlaySe(_settings.Button);
        }

        private void OnDisable()
        {
            if (_menu != null)
            {
                _menu.BackAccepted -= Confirm;
                _menu.Hidden -= DeferConfirm;
            }
            foreach (var button in _buttons)
                if (button != null) button.onClick.RemoveListener(Confirm);
            _buttons.Clear();
            _playing = false;
            if (_game != null) _game.OnStateChanged -= OnState;
            if (_stand != null) _stand.Changed -= OnStandChanged;
            if (_contracts != null) _contracts.Paid -= OnPaid;
            UnbindPlayer();
            UnbindSouls();
            if (_player == null) return;
            _player.StopAllLoopSe();
            _player.ClearAllDucks();
        }
    }
}
