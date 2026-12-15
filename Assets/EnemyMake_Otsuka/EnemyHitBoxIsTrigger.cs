using UnityEngine;

public class EnemyHitBoxIsTrigger : MonoBehaviour
{
    [SerializeField, Header("入ってなかったら入れる")]
    private EnemyData _enemyData;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if(collision.CompareTag("Bullet"))
        {
            // 弾に当たったときの処理。プレイヤーの攻撃力を参照する必要がある
            //例：Player player = collision.GetComponent<Player>();
            //↓本来はこう書く
            //_enemyData.EnemyTakeDamage(player.Damage, player.Combo);

            //今回は仮でダメージ量を10、コンボ数を0.8として処理する
            _enemyData.TakeDamage(_enemyData.DamageTest, 0.8f);
        }
    }
}
