using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>単一プレイヤー用。通常配置時はStart、加算ロードなどではBindで明示接続。</summary>
    [DefaultExecutionOrder(240), DisallowMultipleComponent, RequireComponent(typeof(PlayerDamageController))]
    public sealed class PlayerGameFlowConnector : MonoBehaviour
    {
        private GameManager _game;
        private LifeManager _life;
        private MiasmaDetector _area;
        private PlayerDamageController _damage;
        private PlayerShooter _shooter;
        private PlayerMovement _move;
        private PlayerRecovery _recovery;

        private void Awake()
        {
            _damage = GetComponent<PlayerDamageController>();
            _shooter = GetComponent<PlayerShooter>();
            _move = GetComponent<PlayerMovement>();
            // 共有のPlayer Prefabを変えずに、本編でも試遊でも同じ復帰処理を使う。
            if (!TryGetComponent(out _recovery)) _recovery = gameObject.AddComponent<PlayerRecovery>();
        }

        private void Start()
        {
            if (_game != null || _damage.Playing) return;
            var game = FindFirstObjectByType<GameManager>();
            var life = FindFirstObjectByType<LifeManager>();
            if (game == null || life == null || game.gameObject.scene != life.gameObject.scene) return;
            Bind(game, life, _shooter.Area);
        }

        public void Bind(GameManager game, LifeManager life, MiasmaDetector area)
        {
            if (!isActiveAndEnabled || game == null || life == null) return;
            if (_game == game && _life == life && _area == area) return;
            foreach (var previous in FindObjectsByType<PlayerGameFlowConnector>(FindObjectsSortMode.None))
                if (previous != this && previous._game == game) previous.Disconnect();

            Disconnect();
            _game = game;
            _life = life;
            _area = area;
            _life.OnLifeChanged += LivesChanged;
            _game.OnStateChanged += StateChanged;
            _game.BindShooter(_shooter);
            if (_area != null) _area.OutOfBoundsRequested += OutOfBounds;
            StateChanged(_game.CurrentState);
        }

        private void StateChanged(GameState state)
        {
            if (state == GameState.Playing)
            {
                _move.SetMovementLocked(false);
                _shooter.GetComponent<DivineEyeController>().ResetState();
                _damage.Begin(_life.TakeDamage, _life.RemainingLives);
                _recovery.Begin(_game, _life, _area);
                return;
            }
            _recovery.Stop();
            if (_area != null) _area.EndPlay();
            _damage.Finish(state == GameState.GameOver);
            _move.SetMovementLocked(true);
            if (state == GameState.Clear || state == GameState.GameOver) Disconnect();
        }

        private void OutOfBounds(MiasmaDetector area)
        {
            if (_game != null && _damage.Playing) _recovery.Request();
        }

        // 場外でライフが1になったときは、再構築が終わるまでLast Standの発動を待つ。
        private void LivesChanged(int lives)
        {
            if (!_recovery.HoldsLastStand) _damage.LivesChanged(lives);
        }

        public void Disconnect()
        {
            if (_game != null)
            {
                _game.OnStateChanged -= StateChanged;
                _game.BindShooter(null);
                _move.SetMovementLocked(true);
            }
            if (_life != null) _life.OnLifeChanged -= LivesChanged;
            if (_area != null) _area.OutOfBoundsRequested -= OutOfBounds;
            _recovery.Stop();
            _damage.Finish(false);
            _game = null;
            _life = null;
            _area = null;
        }

        private void OnDisable() => Disconnect();
    }
}
