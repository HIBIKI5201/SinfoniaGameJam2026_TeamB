using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UIElements;

public class EnemyShooting : MonoBehaviour
{
    public enum GravityDirectionName
    {
        [InspectorName("上")]
        Up,
        [InspectorName("右")]
        Right,
        [InspectorName("下")]
        Down,
        [InspectorName("左")]
        Left
    }
    
    /// <summary> あたってほしくないレイヤー</summary>
    [SerializeField, Header("あたってほしくないレイヤー")]
    private LayerMask _layer;
    /// <summary>飛ばす弾</summary>
    [SerializeField, Header("飛ばす弾")]
    private GameObject[] _bullet;
    /// <summary>視野角</summary>
    
    [SerializeField, Header("入ってなかったら入れる")]
    private EnemyData _enemyData;
    [SerializeField, Header("入ってなかったら入れる")]
    private Rigidbody2D _rb;
    [SerializeField, Header("入ってなかったら入れる")]
    private SpriteRenderer _spriteRenderer;
    [SerializeField, Min(0f), Tooltip("敵の重力加速度（ユニット/秒²）")]
    private float _gravityAcceleration = 29.43f;
    [SerializeField, Min(0f), Tooltip("足裏から地形の継ぎ目を確認する距離（ユニット）")]
    private float _seamDistance = 0.04f;
    [SerializeField, Tooltip("このレイヤーのタイル地形（合成を含む）を床にする")]
    private LayerMask _groundLayers = 1;
    [SerializeField, Header("重力方向Enum")]
    private GravityDirectionName _gravityDirectionName;
    /// <summary>玉を飛ばす位置</summary>
    [SerializeField, Tooltip("玉を飛ばす位置")]
    public Transform _shotPosition; 
    [SerializeField, Min(0.05f), Tooltip("射撃間隔（秒）")]
    private float _shotInterval = 1.0f;
    private float _shotTimer;

    private bool _isShot;

    private List<ContactPoint2D> _contactPoints = new List<ContactPoint2D>(8);
    private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(4);
    [SerializeField, Range(0f, 89f)]
    private float _maxSlopeAngle = 45f;
    /// <summary>The current gravity vector.</summary>
    private Vector2 _gravityCurrent;
    public Vector2 _gravityDirection = new Vector2(0, -1);

    public Vector2 GravityDirection => _gravityDirection;//基本重力 (0, -1)

    public Vector2 UpDirection => -GravityDirection; //(0, 1)
    public Vector2 GravityCurrent => _gravityCurrent;
    public GravityDirectionName GravityDirectionNameProp => _gravityDirectionName;


    public Vector2 RightDirection => new Vector2(-GravityDirection.y, GravityDirection.x);//( 1, 0);
    public bool _isGround;
    public bool _grounded;
    private BoxCollider2D _collider;

    /// <summary>SpriteRendererのFlipXがtrueなら-1、falseなら1の数を返す値。
    ///レイキャストの線の方向に使う</summary>
    float _dirX => _spriteRenderer.flipX ? -1f : 1f;
    private void Awake()
    {
        SetShootPos();
        SetGravity();
        // 外寸を保ったまま親の移動用 BoxCollider2D の角だけを丸める。
        _collider = GetComponent<BoxCollider2D>();
        var box = _collider;
        if (!box || box.isTrigger || box.edgeRadius != 0f) return;

        // size はローカル寸法だが、edgeRadius は物理空間の長さ。
        // 検証済みの半径を保ち、外側に増える分を各軸の縮尺で戻して引く。
        Vector2 scale = new Vector2(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
        if (scale.x <= 0f || scale.y <= 0f) return;

        Vector2 outer = Vector2.Scale(box.size, scale);
        float radius = Mathf.Min(0.02f / scale.x, 0.45f * Mathf.Min(outer.x, outer.y));
        box.size -= new Vector2(2f * radius / scale.x, 2f * radius / scale.y);
        box.edgeRadius = radius;
    }

    void FixedUpdate()
    {
        _grounded = _isGround;
        PeriodicShooting();
        StateToMove();
        ShotActive();
    }

    /// <summary>
    /// 接地判定
    /// </summary>
    /// <returns></returns>
    public bool IsGroundedCheck()
    {
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(_groundLayers);
        _collider.GetContacts(filter, _contactPoints);
        float minDot = Mathf.Cos(_maxSlopeAngle * Mathf.Deg2Rad);
        foreach (var contact in _contactPoints)
        {
            if (!IsTerrain(contact.collider)) continue;
            if (Vector2.Dot(contact.normal, -_gravityCurrent) < minDot) continue;
            if (Vector2.Dot(_rb.linearVelocity, contact.normal) > 0.01f) continue;
            return true;
        }
        // 継ぎ目の補助は接触中かつ上下に動いていない場合だけ使う。
        if (_contactPoints.Count == 0 || Mathf.Abs(Vector2.Dot(_rb.linearVelocity, _gravityCurrent)) > 0.01f)
            return false;

        Vector2 size = Vector2.Scale(_collider.size, transform.lossyScale)
            + Vector2.one * (2f * _collider.edgeRadius);
        Vector2 center = _rb.position + _gravityCurrent * (size.y * 0.25f);
        Vector2 strip = new Vector2(size.x * 0.9f, 0.02f);
        float distance = size.y * 0.25f - strip.y * 0.5f + _seamDistance;
        Physics2D.BoxCast(center, strip, transform.eulerAngles.z, _gravityCurrent,
            filter, _hits, distance);
        foreach (RaycastHit2D hit in _hits)
        {
            // 開始時点で壁と重なると、法線にキャストの逆方向が返るため除く。
            if (hit.distance > 0f && IsTerrain(hit.collider) &&
                Vector2.Dot(hit.normal, -_gravityCurrent) >= minDot) return true;
        }
        return false;
    }

    /// <summary>
    ///敵の眼下にレイキャストを飛ばして落とし穴があったら反転する
    /// </summary>
    public void RayCastFlip()
    {
        if (_gravityDirectionName == GravityDirectionName.Down || _gravityDirectionName == GravityDirectionName.Up)
        {
            Vector2 dir = new Vector2(_dirX, _gravityCurrent.y).normalized;
            Ray2D ray = new Ray2D(transform.position, dir * 1);
            RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, 1.5f, ~_layer);
            Debug.DrawLine(ray.origin, hit.point, Color.yellow);
            if (hit.collider == null)
            {
                FlipX();
            }
        }
        else
        {

            Vector2 dir = new Vector2(_gravityCurrent.x, _dirX).normalized;
            Ray2D ray = new Ray2D(transform.position, dir * 5);
            RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, 1.5f, ~_layer);
            Debug.DrawLine(ray.origin, hit.point, Color.yellow);
            if (hit.collider == null)
            {
                FlipX();
            }
        }
    }

    /// <summary>
    ///敵の正面にレイキャストを飛ばして壁があったら反転する
    /// </summary>
    public void HorizontalRayCastFlip()
    {
        bool vertical = _gravityDirectionName == GravityDirectionName.Down ||
                        _gravityDirectionName == GravityDirectionName.Up;
        Vector2 dir = vertical ? Vector2.right * _dirX : Vector2.up * _dirX;
        RaycastHit2D hit = Physics2D.Raycast(transform.position, dir, 0.75f, ~_layer);
        Debug.DrawLine(transform.position, hit.point, Color.blue);
        // 従来の Stage と、タグのないタイル地形の両方に対応する。
        if (hit.collider && (hit.collider.CompareTag("Stage") || IsTerrain(hit.collider)))
        {
            FlipX();
        }
    }

    /// <summary>
    /// ステートによって動きを変える
    /// </summary>
    public void StateToMove()
    {
        if (_enemyData.CurrentEnemyState == EnemyData.EnemyState.DisActive)
        {
            //何もしない
            UseManualGravity();
        }
        else if (_enemyData.CurrentEnemyState == EnemyData.EnemyState.Move)
        {
            //徘徊する
            UseManualGravity();
            // 空中では足元のレイが両側とも外れ、毎フレーム反転してしまう。
            // 着地までは慣性と重力に任せ、初回の巡回も足場ができてから始める。
            if (!_isGround) return;
            RayCastFlip();
            HorizontalRayCastFlip();
            NomalMove();
        }
    }

    /// <summary>
    ///　落とし穴あったら引き返す
    /// </summary>
    public void NomalMove()
    {
        if (_gravityDirectionName == GravityDirectionName.Down)
        {
            if (_spriteRenderer.flipX == false)
            {
                _rb.linearVelocityX = _enemyData.CurrentSpeed;
            }
            else
            {
                _rb.linearVelocityX = -_enemyData.CurrentSpeed;
            }
        }
        else if (_gravityDirectionName == GravityDirectionName.Up)
        {
            if (_spriteRenderer.flipX == false)
            {
                _rb.linearVelocityX = _enemyData.CurrentSpeed;
            }
            else
            {
                _rb.linearVelocityX = -_enemyData.CurrentSpeed;
            }
        }
        else if (_gravityDirectionName == GravityDirectionName.Right)
        {
            if (_spriteRenderer.flipX == false)
            {
                _rb.linearVelocityY = _enemyData.CurrentSpeed;
            }
            else
            {
                _rb.linearVelocityY = -_enemyData.CurrentSpeed;
            }
        }
        else if (_gravityDirectionName == GravityDirectionName.Left)
        {
            if (_spriteRenderer.flipX == false)
            {
                _rb.linearVelocityY = _enemyData.CurrentSpeed;
            }
            else
            {
                _rb.linearVelocityY = -_enemyData.CurrentSpeed;
            }
        }
    }

    /// <summary>
    /// 立ち絵を反転させる
    /// </summary>
    public void FlipX()
    {
        _spriteRenderer.flipX = !_spriteRenderer.flipX;
    }

    private static bool IsTerrain(Collider2D surface) =>
        surface is TilemapCollider2D ||
        surface is CompositeCollider2D &&
        surface.TryGetComponent<TilemapCollider2D>(out _);

    /// <summary>
    /// ジャンプするメソッド
    /// </summary>
    public void Jump()
    {
        if (IsGroundedCheck())
        {
            _rb.AddForce(-_gravityCurrent * 10, ForceMode2D.Impulse);
        }
    }
    public void UseManualGravity()
    {
        _isGround = IsGroundedCheck();
        if (!_isGround)
        {
            _rb.AddForce(GravityCurrent * (_gravityAcceleration * _rb.mass));
        }
    }
    //重力セット
    public void SetGravity()
    {
        if (_gravityDirectionName == GravityDirectionName.Down)
        {
            _gravityCurrent = GravityDirection;
            transform.rotation = Quaternion.identity;
        }
        else if (_gravityDirectionName == GravityDirectionName.Up)
        {
            _gravityCurrent = UpDirection;
            transform.rotation = Quaternion.Euler(0, 0, 180);
        }
        else if (_gravityDirectionName == GravityDirectionName.Left)
        {
            _gravityCurrent = RightDirection * -1;
            transform.rotation = Quaternion.Euler(0, 0, -90);
        }
        else if (_gravityDirectionName == GravityDirectionName.Right)
        {
            _gravityCurrent = RightDirection;
            transform.rotation = Quaternion.Euler(0, 0, 90);
        }
    }
    public void SetGravityEnum(GravityDirectionName gravity)
    {
        _gravityDirectionName = gravity;
        // 親ピースの回転後に、ワールド姿勢と重力を同じ絶対方向へ揃える。
        SetGravity();
    }
    public void BulletShooting()
    {
        if(_shotPosition != null)
        {
            GameObject currentBullet = _bullet.ToList().First(x => !x.activeSelf);
            currentBullet.SetActive(true);
            currentBullet.transform.position = transform.position;
            currentBullet.GetComponent<EnemyBullet>()?.Initialized(_enemyData.CurrentPower);
            Vector2 dir = (_shotPosition.position - transform.position).normalized;
            currentBullet.transform.LookAt(_shotPosition.position);
            currentBullet.GetComponent<Rigidbody2D>()?.AddForce(dir * 10, ForceMode2D.Impulse);
        }
    }
    public void SetShootPos()
    {
        _shotPosition = GameObject.FindGameObjectWithTag("Player").transform;
    }
    public void ShotActive()
    {
        float distance = Vector2.Distance(transform.position,_shotPosition.position);
        if (distance < 5)
        {
            _isShot = true;
        }
        else if(distance > 10)
        {
            _isShot = false;
        }
    }/// <summary>
     /// 射撃可能状態のときに一定間隔で弾を撃つ
     /// </summary>
    public void PeriodicShooting()
    {
        if (_isShot)
        {
            _shotTimer += Time.fixedDeltaTime;
            if (_shotTimer >= _shotInterval)
            {
                _shotTimer -= _shotInterval;
                BulletShooting();
            }
        }
        else
        {
            _shotTimer = 0f;
        }
    }
}
