using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Player;

namespace Yamamoto.Integration
{
    public sealed partial class GameAudioController
    {
        private const string EyeDuckId = "DivineEye";

        private PlayerShooter _audioShooter;
        private PlayerMovement _audioMovement;
        private PlayerDamageController _audioDamage;
        private GravityController _audioGravity;
        private DivineEyeController _audioEye;
        private PlayerRecovery _audioRecovery;
        private Rigidbody2D _audioBody;
        private Vector2 _lastStepPosition;
        private float _stepTravel, _airTime;
        private bool _hadFloor, _bootsPlaying;
        private int _routeSoundFrame = -1;
        private double _nextRouteSound;
        private Random.State _playerSeRandom;

        private void BindPlayer(PlayerShooter shooter)
        {
            UnbindPlayer();
            if (shooter == null) return;

            _audioShooter = shooter;
            _audioMovement = shooter.GetComponent<PlayerMovement>();
            _audioDamage = shooter.GetComponent<PlayerDamageController>();
            _audioGravity = shooter.GetComponent<GravityController>();
            _audioEye = shooter.GetComponent<DivineEyeController>();
            _audioRecovery = shooter.GetComponent<PlayerRecovery>();
            _audioBody = shooter.GetComponent<Rigidbody2D>();
            _lastStepPosition = _audioBody.position;
            _stepTravel = _airTime = 0f;
            _hadFloor = _audioMovement.IsGrounded;
            _nextRouteSound = 0;
            _playerSeRandom = Random.state;

            _audioMovement.Jumped += OnPlayerJumped;
            _audioShooter.Fired += OnPlayerFired;
            if (_audioDamage != null) _audioDamage.Damaged += OnPlayerDamaged;
            if (_audioGravity != null) _audioGravity.TurnFinished += OnPlayerTurnFinished;
            if (_audioEye != null)
            {
                _audioEye.OnDivineEyeStateChanged += OnAudioEyeChanged;
                _audioEye.DirectionConfirmed += OnPlayerRouteConfirmed;
            }
        }

        private void UnbindPlayer()
        {
            if (_audioMovement != null) _audioMovement.Jumped -= OnPlayerJumped;
            if (_audioShooter != null) _audioShooter.Fired -= OnPlayerFired;
            if (_audioDamage != null) _audioDamage.Damaged -= OnPlayerDamaged;
            if (_audioGravity != null) _audioGravity.TurnFinished -= OnPlayerTurnFinished;
            if (_audioEye != null)
            {
                _audioEye.OnDivineEyeStateChanged -= OnAudioEyeChanged;
                _audioEye.DirectionConfirmed -= OnPlayerRouteConfirmed;
            }
            if (_player != null && _settings != null)
            {
                StopBootsLoop(0f);
                _player.RemoveDuck(EyeDuckId);
            }
            _audioMovement = null;
            _audioShooter = null;
            _audioDamage = null;
            _audioGravity = null;
            _audioEye = null;
            _audioRecovery = null;
            _audioBody = null;
        }

        private void PausePlayerAudio(bool paused)
        {
            if (paused) StopBootsLoop(0f);
            if (_audioBody != null) _lastStepPosition = _audioBody.position;
            _stepTravel = 0f;
        }

        // AudioGroupのランダム選択によって弾の拡散やマップ生成の乱数を進めない。
        private void PlayPlayerVariation(AudioGroup group)
        {
            var gameplay = Random.state;
            Random.state = _playerSeRandom;
            try { _player.PlaySe(group); }
            finally
            {
                _playerSeRandom = Random.state;
                Random.state = gameplay;
            }
        }

        private void UpdatePlayerAudio()
        {
            if (_audioShooter == null || !_audioShooter.isActiveAndEnabled || _audioShooter.Ended)
            {
                if (_bootsPlaying) StopBootsLoop(0f);
                return;
            }

            if (_audioRecovery != null && _audioRecovery.Active)
            {
                // 転移の移動距離と滞空時間で、足音や着地音を鳴らさない。
                StopBootsLoop(0f);
                _lastStepPosition = _audioRecovery.Destination;
                _stepTravel = _airTime = 0f;
                return;
            }

            bool grounded = _audioMovement.IsGrounded;
            bool interrupted = _audioMovement.IsMovementLocked || (_audioEye != null && _audioEye.IsDivineEyeActive);
            if (_bootsPlaying && (interrupted || grounded || !_audioShooter.FiringBoots))
                StopBootsLoop(interrupted ? 0f : _settings.BootsFade);

            Vector2 position = _audioBody.position;
            Vector2 delta = position - _lastStepPosition;
            _lastStepPosition = position;
            if (!grounded)
            {
                _airTime += Time.deltaTime;
                _stepTravel = 0f;
                return;
            }

            bool landed = _airTime > 0f;
            if (landed || !_hadFloor) CheckLanding();
            float input = _audioMovement.HorizontalInput;
            if (landed || interrupted || input == 0f || (_audioGravity != null && _audioGravity.IsRotating))
            {
                _stepTravel = 0f;
                return;
            }

            // 重力ごとの横軸に沿った、入力方向への実移動のみ数える。壁への押し付けは無音。
            float distance = Vector2.Dot(delta, _audioMovement.Axes.RightDirection) * Mathf.Sign(input);
            if (distance <= 0.001f) return;
            _stepTravel += distance;
            float interval = Mathf.Max(0.01f, _settings.StepDistance);
            if (_stepTravel < interval) return;
            _stepTravel %= interval;
            PlayPlayerVariation(_settings.Walk);
        }

        private void CheckLanding()
        {
            if (_hadFloor && _airTime > 0f && _airTime >= _settings.LandAirTime)
                PlayPlayerVariation(_settings.Land);
            _airTime = 0f;
            _hadFloor = true;
        }

        private void OnPlayerJumped(bool grounded)
        {
            if (!_playing || _paused) return;
            // 先行入力で接地と同じ物理刻みに踏み切ると、LateUpdateでは既に空中。
            if (grounded) CheckLanding();
            _stepTravel = _airTime = 0f;
            _hadFloor = true;
            _player.PlaySe(_settings.Jump);
        }

        private void OnPlayerFired(SoulShot shot, bool recoil)
        {
            if (!_playing || _paused) return;
            if (shot.Rosary) _player.PlaySe(_settings.Rosary);
            else if (!_bootsPlaying) _bootsPlaying = _player.PlayLoopSe(_settings.Boots);
        }

        private void StopBootsLoop(float fade)
        {
            // 即停止時は、先に始まっていたフェードアウトも打ち切る。
            _player.StopLoopSe(_settings.Boots, fade);
            _bootsPlaying = false;
        }

        private void OnPlayerDamaged(PlayerDamageInfo hit)
        {
            if (!_playing || _paused) return;
            StopBootsLoop(0f);
            _player.PlaySe(_settings.Damage);
            PlayPlayerVariation(_settings.Voice);
        }

        private void OnAudioEyeChanged(bool active)
        {
            if (!active)
            {
                _player.RemoveDuck(EyeDuckId, _settings.DuckSeconds);
                return;
            }
            if (!_playing || _paused) return;
            StopBootsLoop(0f);
            _player.SetDuck(EyeDuckId, _settings.EyeVolume, 1f, _settings.DuckSeconds);
            RestartCue(_settings.DivineEye);
        }

        private void OnPlayerTurnFinished(bool success)
        {
            if (success) PlayTurnOnce();
        }

        // 同時予約では回転完了と同じフレームに届く。別の音なので、それぞれ1回ずつ鳴らす。
        private void OnPlayerRouteConfirmed(Vector2 direction)
        {
            if (_playing && !_paused) _player.PlaySe(_settings.RouteChange);
        }

        private void PlayTurnOnce()
        {
            if (!_playing || _paused || _settings.Route == null) return;
            double now = AudioSettings.dspTime;
            if (_routeSoundFrame == Time.frameCount || now < _nextRouteSound) return;
            _routeSoundFrame = Time.frameCount;
            _nextRouteSound = now + _settings.Route.MinInterval;
            RestartCue(_settings.Route);
        }
    }
}
