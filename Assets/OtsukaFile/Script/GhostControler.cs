using UnityEngine;
using Yamamoto.Player;

/// <summary>
/// 幽霊の動き。普段は出現した場所の周りを浮遊し、カンテラに触れると憑依してその周りを旋回する。
/// 憑依は倒されるまで続く。HP・撃破・報酬は、同じオブジェクトに付ける EnemyData に任せる。
/// </summary>
public class GhostControler : MonoBehaviour
{
    [Header("浮遊（憑依する前）")]
    [SerializeField, Tooltip("浮遊する円の半径")]
    private float _radius = 0.5f;
    [SerializeField, Tooltip("浮遊の速さ（ラジアン/秒）")]
    private float _speed = 1.5f;

    [Header("憑依")]
    [SerializeField, Tooltip("カンテラとの中心の距離がこれ以下になったら「触れた」とみなす")]
    private float _touchDistance = 0.8f;
    [SerializeField, Tooltip("カンテラの周りを回る円の半径")]
    private float _orbitRadius = 1.3f;
    [SerializeField, Tooltip("カンテラの周りを回る速さ（度/秒）")]
    private float _orbitSpeed = 40f;
    [SerializeField, Tooltip("等間隔の位置まで詰めるときに足す速さ（度/秒）")]
    private float _catchUpSpeed = 90f;

    /// <summary>ゲームの開始前と終了後は false にして動きを止める。</summary>
    public bool IsMoving { get; set; } = true;
    /// <summary>カンテラに取り憑いているか。</summary>
    public bool IsChase => _isChase;
    /// <summary>カンテラに憑依した瞬間に1回通知する。</summary>
    public event System.Action<SafeAreaProvider> Attached;

    private CanteraController _cantera;
    private SafeAreaProvider _area;
    private bool _isChase;
    private Vector2 _center;       // 浮遊の中心。最初に置かれた場所から動かさない
    private float _angle;          // 浮遊の角度（ラジアン）
    private float _orbitAngle;     // 旋回の角度（度）
    private float _orbitDistance;  // カンテラからの今の距離

    private void Awake()
    {
        SetCentor();
    }

    private void Start()
    {
        _cantera = FindFirstObjectByType<CanteraController>();
        _area = FindFirstObjectByType<SafeAreaProvider>();
        if (_cantera == null || _area == null)
            Debug.LogWarning("GhostControler: カンテラか SafeAreaProvider がないので、浮遊だけをします。", this);
    }

    // カンテラは Update で動く。その後、カメラと場外判定（200以降）より前に動かして、同じフレームで反映する。
    private void LateUpdate()
    {
        if (!IsMoving || Time.deltaTime <= 0f) return;

        if (!_isChase)
        {
            Movement();
            if (IsTouchingCantera()) Chase();
        }
        else if (_cantera != null)
        {
            Orbit();
        }
    }

    // 撃破（EnemyData.Death が SetActive(false) にする）・リトライ・破棄のどれでも必ず通る。
    private void OnDisable()
    {
        if (_area != null) _area.DetachGhost(this);
        _isChase = false;
    }

    public void SetCentor()
    {
        _center = transform.position;
    }

    // 本編のカンテラには Collider がないため、OnTriggerEnter2D ではなく距離で調べる。
    // カンテラだけを見るので、シスターに触れても何も起きない。
    private bool IsTouchingCantera()
    {
        if (_cantera == null || _area == null) return false;
        return Vector2.Distance(transform.position, _cantera.transform.position) <= _touchDistance;
    }

    /// <summary>浮遊。中心の周りを小さく回る。</summary>
    public void Movement()
    {
        _angle += Time.deltaTime * _speed;
        MoveTo(_center + new Vector2(Mathf.Cos(_angle), Mathf.Sin(_angle)) * _radius);
    }

    /// <summary>憑依を始める。安全範囲は登録された瞬間に縮む。</summary>
    public void Chase()
    {
        _isChase = true;
        _area.AttachGhost(this);

        // 触れた場所から旋回を始め、瞬間移動しないようにする。
        Vector2 offset = transform.position - _cantera.transform.position;
        _orbitDistance = offset.magnitude;
        _orbitAngle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
        Attached?.Invoke(_area);
    }

    // 先頭の幽霊は一定の速さで回り、2体目からは先頭を基準にした等間隔の角度を目指す。
    private void Orbit()
    {
        int index = _area.Ghosts.IndexOf(this);
        if (index <= 0)
        {
            _orbitAngle += _orbitSpeed * Time.deltaTime;
        }
        else
        {
            float target = _area.Ghosts[0]._orbitAngle + 360f / _area.Ghosts.Count * index;
            _orbitAngle = Mathf.MoveTowardsAngle(_orbitAngle, target, (_orbitSpeed + _catchUpSpeed) * Time.deltaTime);
        }

        _orbitDistance = Mathf.MoveTowards(_orbitDistance, _orbitRadius, 2f * Time.deltaTime);
        float radian = _orbitAngle * Mathf.Deg2Rad;
        Vector2 offset = new Vector2(Mathf.Cos(radian), Mathf.Sin(radian)) * _orbitDistance;
        MoveTo((Vector2)_cantera.transform.position + offset);
    }

    private void MoveTo(Vector2 position)
    {
        transform.position = new Vector3(position.x, position.y, transform.position.z);
    }
}
