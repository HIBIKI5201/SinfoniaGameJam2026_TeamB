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
                transform.position = _cantera.transform.position;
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
        if(collision.gameObject.CompareTag("Player"))
        {
            if(!_isChase)
            {
                Initialized();
            }
        }
    }
    public void Initialized()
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
}
