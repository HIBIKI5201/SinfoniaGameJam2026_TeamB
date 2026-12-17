using System.Collections.Generic;
using Unity.AppUI.Core;
using Unity.AppUI.UI;
using UnityEngine;
using UnityEngine.Tilemaps;

public class EnemyMovement : MonoBehaviour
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
    /// <summary>EnemyStateがPlayerChaseのときに追跡する位置 </summary>
    [SerializeField, Header("追跡位置")]
    private Transform _chasePosition;
    /// <summary> あたってほしくないレイヤー</summary>
    [SerializeField, Header("あたってほしくないレイヤー")]
    private LayerMask _layer;

    [SerializeField, Header("入ってなかったら入れる")]
    private EnemyData _enemyData;
    [SerializeField, Header("入ってなかったら入れる")]
    private Rigidbody2D _rb;
    [SerializeField, Header("入ってなかったら入れる")] 
    private SpriteRenderer _spriteRenderer;
    [SerializeField, Min(0f), Tooltip("プレイヤー専用の重力加速度（ユニット/秒²）")]
    private float _gravityAcceleration = 29.43f; 
    [SerializeField, Min(0f), Tooltip("足裏から地形の継ぎ目を確認する距離（ユニット）")]
    private float _seamDistance = 0.04f; 
    [SerializeField, Tooltip("このレイヤー上のTilemapCollider2Dだけを地形にする")]
    private LayerMask _groundLayers = 1;
    [SerializeField, Header("重力方向Enum")]
    private GravityDirectionName _gravityDirectionName;
    private List<ContactPoint2D> _contactPoints = new List<ContactPoint2D>(8);
    private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(4);
    [SerializeField, Range(0f, 89f)]
    private float _maxSlopeAngle = 45f;

    //あとでしっかりしろ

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

    public Transform ChasePosition => _chasePosition;

    /// <summary>SpriteRendererのFlipXがtrueなら-1、falseなら1の数を返す値。
    ///レイキャストの線の方向に使う</summary>
    float _dirX => _spriteRenderer.flipX ? -1f : 1f;
    private void Awake()
    {
        SetGravity();
    }

    void FixedUpdate()
    {
        bool grounded = _isGround;
        _grounded = grounded;
        StateToMove();
    }

    /// <summary>
    /// 接地判定
    /// </summary>
    /// <returns></returns>
    public bool IsGroundedCheck()
    {
        _collider = GetComponent<BoxCollider2D>();
        var filter = new ContactFilter2D { useTriggers = false };
        ;
        _collider.GetContacts(_contactPoints);
        float minDot = Mathf.Cos(_maxSlopeAngle * Mathf.Deg2Rad);
        foreach (var contact in _contactPoints)
        {
            if (!(contact.collider is TilemapCollider2D)) continue;
            if (Vector2.Dot(contact.normal, -_gravityCurrent) < minDot) continue;
            if (Vector2.Dot(_rb.linearVelocity, contact.normal) > 0.01f) continue;
            return true;
        }
        if(_grounded || _contactPoints.Count <= 0) return false;
        Vector2 size = _collider.size * (Vector2)transform.lossyScale;
        Vector2 center = _rb.position + _gravityCurrent * (size.y * 0.25f);
        Vector2 strip = new Vector2(size.x * 0.9f, 0.02f);
        float distance = size.y * 0.25f - strip.y * 0.5f + _seamDistance;
        Physics2D.BoxCast(center, strip, transform.rotation.z, _gravityCurrent,
            filter, _hits, distance);
        foreach (RaycastHit2D hit in _hits)
        {
            // 開始時点で壁と重なると、法線にキャストの逆方向が返るため除く。
            if (hit.distance > 0f && hit.collider is TilemapCollider2D &&
                Vector2.Dot(hit.normal, -_gravityCurrent) >= minDot) return true;
        }
        return false;
    }

    /// <summary>
    /// 目的地設定
    /// </summary>
    /// <param name="chasePosition">設定したい目的地</param>
    public void SetChasePosition(Transform chasePosition)
    {
        _chasePosition = chasePosition;
    }

    /// <summary>
    ///敵の眼下にレイキャストを飛ばして落とし穴があったら反転する
    /// </summary>
    public void RayCastFlip()
    {
        if(_gravityDirectionName == GravityDirectionName.Down || _gravityDirectionName == GravityDirectionName.Up)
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
        if (_gravityDirectionName == GravityDirectionName.Down || _gravityDirectionName == GravityDirectionName.Up)
        {
            Vector2 dir = new Vector2(_dirX, 0).normalized;
            Ray2D ray = new Ray2D(transform.position, dir * 0.75f);
            RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, 0.75f, ~_layer);
            Debug.DrawLine(ray.origin, hit.point, Color.blue);
            if (hit.collider != null && hit.collider.gameObject.CompareTag("Stage"))
            {
                FlipX();
            }
        }
        else
        {
            Vector2 dir = new Vector2(0, _dirX).normalized;
            Ray2D ray = new Ray2D(transform.position, dir * 0.75f);
            RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, 0.75f, ~_layer);
            Debug.DrawLine(ray.origin, hit.point, Color.blue);
            if (hit.collider != null )
            {
                if( hit.collider.gameObject.CompareTag("Stage"))
                {
                    FlipX();
                }
            }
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
        else if (_enemyData.CurrentEnemyState == EnemyData.EnemyState.PlayerChase)
        {
            //目的地に向かって移動する
            UseManualGravity();
            ChaseMove();
        }
        else if (_enemyData.CurrentEnemyState == EnemyData.EnemyState.Move)
        {
            //徘徊する
            UseManualGravity();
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
        if(_gravityDirectionName == GravityDirectionName.Down)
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
    ///　_chasePositionに向かってx座標で向かう
    /// </summary>
    public void ChaseMove()
    {
        if(_chasePosition != null)
        {
            float distance = Vector2.Distance(_chasePosition.position, transform.position);
            if (_gravityDirectionName == GravityDirectionName.Down || _gravityDirectionName == GravityDirectionName.Up)
            {
                float sigh = Mathf.Sign(_chasePosition.position.x - transform.position.x);
                _spriteRenderer.flipX = sigh < 0;
                _rb.linearVelocityX = _enemyData.CurrentSpeed * sigh;
            }
            else if (_gravityDirectionName == GravityDirectionName.Right || _gravityDirectionName == GravityDirectionName.Left)
            {
                float sigh = Mathf.Sign(_chasePosition.position.y - transform.position.y);
                _spriteRenderer.flipX = sigh < 0;
                _rb.linearVelocityY = _enemyData.CurrentSpeed * sigh;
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
        Vector2 dir = Vector2.down;
        if (!IsGroundedCheck())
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
    }
    public void FloorAquiped()
    {
        float footDistance = transform.localScale.y / 2;
        Vector2 progressDir = new Vector2();
        if(_gravityDirectionName == GravityDirectionName.Down || _gravityDirectionName == GravityDirectionName.Up)
        {
            progressDir = new Vector2(_dirX, 0).normalized;
        }
        else
        {
            progressDir = new Vector2(0, _dirX).normalized;
        }
        Ray2D ray = new Ray2D(new Vector2(transform.position.x, transform.position.y - footDistance), progressDir * 0.2f);
        RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, 0.2f, ~_layer);
        Debug.DrawLine(ray.origin, hit.point, Color.deepPink);
        if (hit.collider != null && hit.collider.gameObject.CompareTag("Stage"))
        {
            FlipX();
        }
    }

}
