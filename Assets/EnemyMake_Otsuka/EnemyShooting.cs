using UnityEngine;
using Yamamoto.EnemySpawn;
using Yamamoto.Player;

[DisallowMultipleComponent]
public class EnemyShooting : MonoBehaviour
{
    public EnemyBullet bulletPrefab;
    [SerializeField, Min(0f)] float _startDistance = 5f;
    [SerializeField, Min(0f)] float _stopDistance = 10f;
    [SerializeField, Min(0.01f)] float _shotInterval = 1f;
    [SerializeField, Min(0.01f)] float _bulletSpeed = 10f;
    [SerializeField, Min(0.01f)] float _bulletLifetime = 3f;
    [SerializeField, Min(1)] int _poolSize = 4;

    // Opt in only on the standalone Otsuka test scene instance.
    [SerializeField] private bool _standaloneSample;
    private bool _preview;

    private void Start()
    {
        if (!_standaloneSample || _bullet != null) return;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (!player) return;
        Configure(bulletPrefab, player.transform, null, null);
        _preview = true;
    }

    public event System.Action Fired;
    private EnemyAimLine _aimLine;
    private GameManager _game;
    private EnemyData _enemyData;
    private EnemyMovement _enemyMovement;
    private PlayerShooter _playershooter;
    private Transform _shotPosition;
    private EnemyBullet[] _bullet;
    private float _shotTimer;
    private Vector3 _startPosition;
    private bool _isShot;

    public void Configure(EnemyBullet prefab, Transform player, GameManager game, EnemyShooting settings)
    {
        // 線は EnemyAimLine が描く。LineRenderer は素材を借りるだけで、表示しない。
        var line = GetComponent<LineRenderer>();
        line.enabled = false;
        if (!TryGetComponent(out _aimLine)) _aimLine = gameObject.AddComponent<EnemyAimLine>();
        _aimLine.Prepare(line.sharedMaterial);
        ReleasePool();
        bulletPrefab = prefab;
        _shotPosition = player;
        _playershooter = _shotPosition.GetComponent<Yamamoto.Player.PlayerShooter>();
        _preview = false;
        _game = game;
        _enemyData = GetComponent<EnemyData>();
        _enemyMovement = GetComponent<EnemyMovement>();
        if (settings)
        {
            _startDistance = Mathf.Max(0f, settings._startDistance);
            _stopDistance = Mathf.Max(_startDistance, settings._stopDistance);
            _shotInterval = Mathf.Max(Time.fixedDeltaTime, settings._shotInterval);
            _bulletSpeed = Mathf.Max(0.01f, settings._bulletSpeed);
            _bulletLifetime = Mathf.Max(0.01f, settings._bulletLifetime);
            _poolSize = Mathf.Max(1, settings._poolSize);
        }
        // Keep the projectiles in world space so their owner cannot move or rotate them.
        _bullet = new EnemyBullet[_poolSize];
        if (bulletPrefab)
        {
            for (int i = 0; i < _bullet.Length; i++)
            {
                _bullet[i] = Instantiate(bulletPrefab);
                _bullet[i].gameObject.SetActive(false);
            }
        }
        _isShot = false;
        _shotTimer = 0f;
        StartPos();
    }

    private bool CanShoot => isActiveAndEnabled && (_preview || (_game && _game.CurrentState == GameState.Playing))
        && Time.timeScale > 0f && _enemyData && !_enemyData.IsDead && _enemyData.CurrentHP > 0
        && _shotPosition && _shotPosition.gameObject.activeInHierarchy && bulletPrefab;

    private void FixedUpdate()
    {
        StartPos();
        IsWarning();
        if (!CanShoot) return;
        ShotActive();
        PeriodicShooting();
    }

    public void StartPos()
    {
        _startPosition = transform.position + transform.up * 0.5f;
    }

    public void ShotActive()
    {
        if (!_shotPosition) return;
        float distance = Vector2.Distance(_startPosition, _shotPosition.position);
        if (_playershooter != null&& !_playershooter.IsEnemyOnScreen(_enemyData))
        {
            _isShot = false;
            return;
        }
        if (distance < _startDistance) _isShot = true;
        else if (distance > _stopDistance) _isShot = false;
    }

    public void PeriodicShooting()
    {
        if (!CanShoot) return;
        if (!_isShot)
        {
            _shotTimer = 0f;
            return;
        }
        _shotTimer += Time.fixedDeltaTime;
        if (_shotTimer + 0.00001f < _shotInterval) return;
        _shotTimer = Mathf.Max(0f, _shotTimer - _shotInterval);
        BulletShooting();
    }

    // 追加：予兆を表示するか返す新規メソッド
    public bool IsWarning()
    {
        // 射撃できないときや画面外のときは予兆を出さない
        // _shotIntervalと_shotTimerから発射までの残り時間を考える
        float warningStart = _shotInterval * 0.75f;
        Vector2 direction = _shotPosition ? (Vector2)(_shotPosition.position - _startPosition) : Vector2.zero;
        if (!CanShoot || !_isShot || _shotTimer < warningStart || direction.sqrMagnitude < 0.000001f)
        {
            if (_aimLine) _aimLine.Hide();
            return false;
        }
        _aimLine.Show(_startPosition, direction.normalized, bulletPrefab.HitSize, _bulletSpeed * _bulletLifetime,
            Mathf.InverseLerp(warningStart, _shotInterval, _shotTimer));
        // 予兆を出す時間に入っているかをboolで返す
        return true;
    }


    public bool BulletShooting()
    {
        if (!CanShoot || _bullet == null) return false;
        Vector2 dir = (Vector2)(_shotPosition.position - _startPosition);
        if (dir.sqrMagnitude < 0.000001f) return false;
        // Do not steal a projectile still in flight when the pool is full.
        for (int i = 0; i < _bullet.Length; ++i)
        {
            if (!_bullet[i]) _bullet[i] = Instantiate(bulletPrefab);
            else if (_bullet[i].gameObject.activeSelf) continue;
            _bullet[i].Launch(_startPosition, dir.normalized * _bulletSpeed, _bulletLifetime, _game, _preview);
            Fired?.Invoke();
            return true;
        }
        return false;
    }

    private void OnDisable()
    {
        _isShot = false;
        _shotTimer = 0f;
        if (_aimLine) _aimLine.Hide(); // 狙いの線を残さない
        if (_bullet == null) return;
        foreach (var shot in _bullet)
            if (shot) shot.Recycle();
    }

    private void ReleasePool()
    {
        if (_bullet == null) return;
        foreach (var shot in _bullet)
        {
            if (!shot) continue;
            shot.Recycle();
            Destroy(shot.gameObject);
        }
        _bullet = null;
    }

    private void OnDestroy() => ReleasePool();
}
