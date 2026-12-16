using System.Collections.Generic;
using Unity.AppUI.Core;
using Unity.AppUI.UI;
using UnityEngine;
using UnityEngine.Android;
using static UnityEditor.IMGUI.Controls.PrimitiveBoundsHandle;

public class EnemyMovement : MonoBehaviour
{
    public enum GravityDirectionName
    {
        [InspectorName("下")]
        Down,
        [InspectorName("上")]
        Up,
        [InspectorName("左")]
        Left,
        [InspectorName("右")]
        Right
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
    [SerializeField, Header("重力方向Enum")]
    private GravityDirectionName _gravityDirectionName;
    [SerializeField, Header("重力方向")]
    private Vector2 _gravityCurrent;
    public Vector2 _gravityDirection =new Vector2(0, -1);

    public Vector2 GravityDirection => _gravityDirection;//基本重力 (0, -1)

    public Vector2 UpDirection => -GravityDirection; //(0, 1)

    public Vector2 RightDirection => new Vector2(-GravityDirection.y, GravityDirection.x);//( 1, 0);
    private bool _isGrounded;

    /// <summary>SpriteRendererのFlipXがtrueなら-1、falseなら1の数を返す値。
    ///レイキャストの線の方向に使う</summary>
    float _dirX => _spriteRenderer.flipX ? -1f : 1f;

    public Transform ChasePosition => _chasePosition;
    public Vector2 GravityCurrent => _gravityCurrent;
    public bool IsGrounded => _isGrounded;
    private void Awake()
    {
        if(_gravityDirectionName == GravityDirectionName.Down)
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

    void FixedUpdate()
    {
        StateToMove();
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
        Vector2 dir = new Vector2(_dirX, _gravityCurrent.y).normalized;
        Ray2D ray = new Ray2D(transform.position, dir * 5);
        RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, 5, ~_layer);
        Debug.DrawLine(ray.origin, hit.point, Color.red);
        if (hit.collider == null)
        {
            FlipX();
        }
    }

    /// <summary>
    ///敵の正面にレイキャストを飛ばして壁があったら反転する
    /// </summary>
    public void HorizontalRayCastFlip()
    {
        Vector2 dir = new Vector2(_dirX, _gravityCurrent.y).normalized;
        Ray2D ray = new Ray2D(transform.position, dir * 0.75f);
        RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, 0.75f, ~_layer);
        Debug.DrawLine(ray.origin, hit.point, Color.blue);
        if (hit.collider != null && hit.collider.gameObject.CompareTag("Stage"))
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
        float sigh = Mathf.Sign(_chasePosition.position.x - transform.position.x);
        _spriteRenderer.flipX = sigh < 0;
        _rb.linearVelocityX = _enemyData.CurrentSpeed * sigh;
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
        _isGrounded = false;
        _rb.AddForce(Vector2.up * 10, ForceMode2D.Impulse);
    }
    /// <summary>
    /// Applies manual downward gravity to the enemy while it is airborne.
    /// </summary>
    /// <remarks>No gravity is applied while the enemy is grounded.</remarks>
    public void UseManualGravity()
    {
        Vector2 dir = Vector2.down;
        if (!_isGrounded)
        {
            _rb.AddForce(GravityCurrent * (_gravityAcceleration * _rb.mass));
        }
    }
}
