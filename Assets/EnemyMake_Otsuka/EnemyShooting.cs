using Unity.AppUI.UI;
using UnityEngine;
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
        Debug.Log("こない");
        if (!_standaloneSample || _bullet != null) return; 
        Debug.Log("こない");
        var player = GameObject.FindGameObjectWithTag("Player");
        if (!player) return;
        Debug.Log("こない");
        Configure(bulletPrefab, player.transform, null, null);
        _preview = true;
    }

    public event System.Action Fired;
    private LineRenderer _line;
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
        _line = GetComponent<LineRenderer>();
        _line.positionCount = 2;
        _line.useWorldSpace = true;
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
        if(!CanShoot ||!_isShot)
        {
            _line.enabled = false;
            return false;
        }
        else
        {
            // _shotIntervalと_shotTimerから発射までの残り時間を考える
            if (_shotTimer >= _shotInterval * 0.75f)
            {
                _line.enabled = true;
                _line.SetPosition(0, _startPosition);
                _line.SetPosition(1, _shotPosition.position);
                // 予兆を出す時間に入っているかをboolで返す
                return true;
            }
            else
            {
                return false;
            }
        }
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
