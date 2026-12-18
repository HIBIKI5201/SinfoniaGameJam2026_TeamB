using UnityEngine;

public class EnemyBullet : MonoBehaviour
{
    [SerializeField] float _damage;
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if(collision.gameObject.CompareTag("Player"))
        {
            
        }
        gameObject.SetActive(false);
    }
    public void Initialized(float amount)
    {
        _damage = amount;
    }

}
