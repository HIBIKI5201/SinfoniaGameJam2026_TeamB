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
                transform.position = Vector2.MoveTowards(transform.position, _cantera.transform.position, 0.1f);
            }
            else
            {
                //幽霊が離れる時
                SetCentor();
                ReturnAreaScale();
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
                //幽霊が追従し始める時
                GetAreaScale();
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
        // AIに報告:幽霊を重ねるのではなく重なった方の幽霊のHPを重ねられたほう（isChase）
        //の幽霊に渡す方にした。
        if (ghost._isChase)
        {
            ghost.gameObject.GetComponent<EnemyData>().ChangeHealth(_enemyData.CurrentHP);
            gameObject.SetActive(false);
        }
    }
    // 安全範囲を計算するとき
    public void GetAreaScale()
    {
        // AIに報告:ここがわからないからカメラの画角はそのままに。セーフエリアを狭めたい。
        // 画角内で、セーフエリアじゃないところは瘴気の見た目をおいてほしい。
        // ここにはその処理を書いてほしい。
    }
    public void ReturnAreaScale()
    {
        // AIに報告:ここにセーフエリアを戻す処理を書いてほしい

    }
}
