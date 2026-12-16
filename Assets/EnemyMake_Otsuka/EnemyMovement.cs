using Unity.AppUI.Core;
using Unity.AppUI.UI;
using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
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
    private bool _isGrounded;

    /// <summary>SpriteRendererのFlipXがtrueなら-1、falseなら1の数を返す値。
    ///レイキャストの線の方向に使う</summary>
    float _dirX => _spriteRenderer.flipX ? -1f : 1f;

    public Transform ChasePosition => _chasePosition;
    public bool IsGrounded => _isGrounded;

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
        Vector2 dir = new Vector2(_dirX, -1f).normalized;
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
        Vector2 dir = new Vector2(_dirX, 0).normalized;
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
        if (_spriteRenderer.flipX == false)
        {
            _rb.linearVelocityX = _enemyData.CurrentSpeed;
        }
        else
        {
            _rb.linearVelocityX = -_enemyData.CurrentSpeed;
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
    public void UseManualGravity()
    {
        if(!_isGrounded)
        {
            transform.position = new Vector2(transform.position.x, transform.position.y - 9 * Time.fixedDeltaTime);
        }
    }
}
