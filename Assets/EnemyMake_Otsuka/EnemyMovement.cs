using Unity.AppUI.UI;
using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
    [SerializeField, Header("敵データ")] EnemyData _enemyData;
    [SerializeField, Header("入ってなかったら入れる")]Rigidbody2D _rb;
    Transform _chasePosition;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    public void Move(Vector2 direction)
    {
        _rb.linearVelocity = direction * _enemyData.CurrentSpeed * Time.deltaTime;
    }
}
