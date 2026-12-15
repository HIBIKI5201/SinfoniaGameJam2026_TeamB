using UnityEngine;

public class ShootingTest : MonoBehaviour
{
    [SerializeField, Header("発射する弾")] GameObject _bullet;
    public void Shoot()
    {
        if(SoulManager.Instance.TryConsumeSoul(-10))
        {
            SoulManager.Instance.AddSoul(-10);
            GameObject obj = Instantiate(_bullet, transform.position, Quaternion.identity);
            obj.GetComponent<Rigidbody2D>().AddForce(transform.up * -10, ForceMode2D.Impulse);
        }
    }
}
