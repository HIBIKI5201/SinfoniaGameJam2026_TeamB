using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練用のBGMと、本編と共通の動作音。
    /// 本編の GameAudioController は GameScene でしか動作音を鳴らさないので、その代わりに使う。
    /// 音は GameAudio.prefab に登録した本編のグループをそのまま使い、「いつ鳴らすか」だけをここで決める。
    /// 契約・奉納・授与・案内・コンボの音は、それぞれの演出の側が鳴らすので、ここでは鳴らさない。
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

        private GameAudioSettings _sounds; // 本編と同じ登録
        private TrialSession _session;
        private PlayerShooter _shooter;
        private GravityController _gravity;
        private DivineEyeController _eye;
        private SoulSpawner _spawner;
        private SoulManager _souls;
        private bool _bootsPlaying;

        private void Start()
        {
            _sounds = _audio.GetComponent<GameAudioController>().Settings;
            _session = FindFirstObjectByType<TrialSession>();
            _shooter = _movement.GetComponent<PlayerShooter>();
            _gravity = _movement.GetComponent<GravityController>();
            _eye = _movement.GetComponent<DivineEyeController>();
            // 魂の出どころは、試練が始まるまで非表示になっている。
            _spawner = FindFirstObjectByType<SoulSpawner>(FindObjectsInactive.Include);
            _souls = FindFirstObjectByType<SoulManager>(FindObjectsInactive.Include);

            // 登録はSceneごとに1回だけ。やり直しではSceneを読み直さないので、増えない。
            _movement.Jumped += PlayJump;
            _movement.Placed += ForgetMotion;
            _shooter.Fired += OnFired;
            _shooter.Damaged += OnEnemyHit;
            _gravity.TurnFinished += OnTurnFinished;
            _eye.OnDivineEyeStateChanged += OnEyeChanged;
            _eye.DirectionConfirmed += OnRouteConfirmed;
            _spawner.BatchReleased += OnSoulsReleased;
            _souls.OnSoulAcquired += OnSoulAbsorbed;
            EnemyData.Died += OnEnemyDied;
            Chest.Opened += OnChestOpened;
            _audio.PlayBgm(_music);
        }

        private void PlayJump(bool grounded) => _audio.PlaySe(_jump);

        // 演出のスキップなどで置き直されたら、そこまでの移動と落下をなかったことにする。
        private void ForgetMotion()
        {
            _airTime = _travel = 0f;
            _last = _movement.transform.position;
        }

        private void LateUpdate()
        {
            UpdateBoots();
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

        // ---- 射撃と敵 ----

        private void OnFired(SoulShot shot, bool recoil)
        {
            if (shot.Rosary) _audio.PlaySe(_sounds.Rosary);
            else if (!_bootsPlaying) _bootsPlaying = _audio.PlayLoopSe(_sounds.Boots);
        }

        // 聖靴は撃ち続けている間だけのループ。止める条件は本編と同じ。
        private void UpdateBoots()
        {
            if (!_bootsPlaying) return;
            bool interrupted = Time.timeScale <= 0f || _movement.IsMovementLocked || _eye.IsDivineEyeActive;
            if (interrupted) StopBoots(0f);
            else if (_movement.IsGrounded || !_shooter.FiringBoots) StopBoots(_sounds.BootsFade);
        }

        private void StopBoots(float fade)
        {
            _audio.StopLoopSe(_sounds.Boots, fade);
            _bootsPlaying = false;
        }

        // 倒したときは撃破の音だけにする。
        private void OnEnemyHit(EnemyData enemy, float damage, bool killed, bool first)
        {
            if (!killed) _audio.PlaySe(_sounds.SkeletonDamaged);
        }

        private void OnEnemyDied(EnemyData enemy) => _audio.PlaySe(_sounds.EnemyDeath);

        // ---- 魂と宝箱 ----

        private void OnSoulsReleased() => _audio.PlaySe(_sounds.SoulRelease);

        // 続けて届く間は、グループの最短間隔（0.2秒）でまとまる。撃つための補充は吸収ではないので鳴らさない。
        private void OnSoulAbsorbed(int amount)
        {
            if (!_session.Refilling) _audio.PlaySe(_sounds.SoulAbsorb);
        }

        private void OnChestOpened(Chest chest) => _audio.PlaySe(_sounds.ChestOpen);

        // ---- 神の目・進路・重力 ----

        private void OnEyeChanged(bool active)
        {
            if (active) Restart(_sounds.DivineEye);
        }

        private void OnRouteConfirmed(Vector2 direction) => _audio.PlaySe(_sounds.RouteChange);

        // 演出の回転でも、最後まで回ったときだけ届く。スキップで向きを直したときは届かない。
        private void OnTurnFinished(bool success)
        {
            if (success) Restart(_sounds.Route);
        }

        // 前の余韻が残っていても、頭から鳴らす。
        private void Restart(AudioGroup group)
        {
            _audio.StopSe(group);
            _audio.PlaySe(group);
        }

        private void OnDestroy()
        {
            // 敵と宝箱の通知はSceneをまたいで残るので、必ず外す。
            EnemyData.Died -= OnEnemyDied;
            Chest.Opened -= OnChestOpened;
            if (_spawner != null) _spawner.BatchReleased -= OnSoulsReleased;
            if (_souls != null) _souls.OnSoulAcquired -= OnSoulAbsorbed;
            if (_movement == null || _shooter == null) return;
            _movement.Jumped -= PlayJump;
            _movement.Placed -= ForgetMotion;
            _shooter.Fired -= OnFired;
            _shooter.Damaged -= OnEnemyHit;
            _gravity.TurnFinished -= OnTurnFinished;
            _eye.OnDivineEyeStateChanged -= OnEyeChanged;
            _eye.DirectionConfirmed -= OnRouteConfirmed;
        }
    }
}
