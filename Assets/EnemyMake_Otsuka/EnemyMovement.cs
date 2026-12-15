using Unity.AppUI.UI;
using UnityEngine;
using static UnityEngine.UI.Image;

public class EnemyMovement : MonoBehaviour
{
    [SerializeField, Header("敵データ")] EnemyData _enemyData;
    [SerializeField, Header("入ってなかったら入れる")]Rigidbody2D _rb;
    [SerializeField, Header("入ってなかったら入れる")] SpriteRenderer _spriteRenderer;
    [SerializeField, Header("追跡位置")] Transform _chasePosition;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        ChaseMove();
    }
    public void NomalMove()
    {
        if(_spriteRenderer.flipX == false)
        {
            _rb.linearVelocityX =_enemyData.CurrentSpeed;
        }
        else
        {
            _rb.linearVelocityX = -_enemyData.CurrentSpeed;
        }
    }
    public void ChaseMove()
    {
        if (_chasePosition.position.x > transform.position.x)
        {
            _rb.linearVelocityX = _enemyData.CurrentSpeed;
            _spriteRenderer.flipX = false;
        }
        else
        {
            _rb.linearVelocityX = -_enemyData.CurrentSpeed;
            _spriteRenderer.flipX = true;
        }
    }
    public void RayCastFlip()
    {
        Ray2D ray = new Ray2D(transform.position, Vector2.right + Vector2.up * -1);
        RaycastHit2D hit = Physics2D.Raycast(ray.origin, ray.direction, 1f);
        Debug.DrawLine(ray.origin, hit.point, Color.red);
        if (hit.collider == null)
        {
            // 当たったときの処理
            FlipX();
        }
    }
    public void FlipX()
    {
        _spriteRenderer.flipX = !_spriteRenderer.flipX;
    }
}
