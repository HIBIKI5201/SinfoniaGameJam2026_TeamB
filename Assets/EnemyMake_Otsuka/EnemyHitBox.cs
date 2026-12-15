using UnityEngine;

public class EnemyHitBox : MonoBehaviour
{
    [SerializeField, Header("入ってなかったら入れる")]
    private EnemyData _enemyData;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            // プレイヤーに当たったときの処理。プレイヤーの公開API被ダメージメソッドを参照する必要がある
            //例：Player player = collision.gameObject.GetComponent<Player>();
            //player.TakeDamage(_enemyData.CurrentPower);

            //今回は仮でプレイヤーにあたったとしてとして処理する
            Debug.Log($"プレイヤーに当て、{_enemyData.CurrentPower}ダメージ");
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Bullet"))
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
