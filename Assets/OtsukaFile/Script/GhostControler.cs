using Unity.AppUI.MVVM;
using UnityEngine;
using Yamamoto.Player;
public class GhostControler : MonoBehaviour
{
    private CanteraController _cantera;
    private bool _isChase;
    private float _timer;
    [SerializeField, Header("最大追従時間")]
    private float _maxTimer;
    private Transform _centerTransform;
    [SerializeField, Header("半径")]
    private float _radius;
    [SerializeField, Header("速さ")]
    private float _speed;
    [SerializeField, Header("入ってなかったら入れる")]
    private EnemyData _enemyData;
    private float _angle;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        SetCentor();
        _cantera = FindFirstObjectByType<CanteraController>();
    }

    private void FixedUpdate()
    {
        if(_isChase)
        {
            if(_timer < _maxTimer)
            {
                _timer += Time.fixedDeltaTime;
                //transform.position = _cantera.transform.position;
                transform.position = Vector2.MoveTowards(transform.position, _cantera.transform.position, 0.1f);
            }
            else
            {
                SetCentor();
                _isChase = false;
            }
        }
        else
        {
            Movement();
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if(collision.gameObject.TryGetComponent<CanteraController>(out CanteraController c))
        {
            if(!_isChase)
            {
                Chase();
            }
        }
        if(collision.gameObject.TryGetComponent<GhostControler>(out GhostControler ghost))
        {
            AttachGhost(ghost);
        }
    }
    public void Chase()
    {
        _timer = 0;
        _isChase = true;
    }
    public void Movement()
    {
        _angle += Time.deltaTime * _speed;

        float x = _centerTransform.position.x + Mathf.Cos(_angle) * _radius;
        float y = _centerTransform.position.y + Mathf.Sin(_angle) * _radius;

        transform.position = new Vector2(x, y);
    }
    public void SetCentor()
    {
        _centerTransform = transform;
    }
    // 取り憑いたとき
    public void AttachGhost(GhostControler ghost)
    {
        // 同じ個体を二重に数えないよう、集合に追加する
        if (ghost._isChase)
        {
            ghost.gameObject.GetComponent<EnemyData>().ChangeHealth(_enemyData.CurrentHP);
            gameObject.SetActive(false);
        }
    }
    // 安全範囲を計算するとき
    public void GetAreaScale()
    {
        // 1体以上残っている間は縮小倍率、0体なら通常倍率を返す
    }
}
