using UnityEngine;
using Yamamoto.Player;

/// <summary>
/// 幽霊の動き。普段は出現した場所の周りを不規則に浮遊し、カンテラが近づくと気づいて追いかける。
/// 遠く離れると諦めて浮遊に戻り、カンテラに触れると憑依してその周りを旋回する。
/// 憑依は倒されるまで続く。HP・撃破・報酬は、同じオブジェクトに付ける EnemyData に任せる。
/// </summary>
public class GhostControler : MonoBehaviour
{
    private enum State { Float, Approach, Possess }

    [Header("浮遊（カンテラに気づく前）")]
    [SerializeField, Tooltip("出現した場所から離れてよい距離")]
    private float _floatRadius = 3f;
    [SerializeField, Tooltip("浮遊の速さ（ユニット/秒）")]
    private float _floatSpeed = 0.8f;
    [SerializeField, Tooltip("行き先を変えるまでの秒数の、最短と最長")]
    private Vector2 _changeSeconds = new Vector2(2f, 4f);
    [SerializeField, Tooltip("行き先を変えたときに曲がる速さ（度/秒）")]
    private float _turnSpeed = 180f;

    [Header("追尾（壁は通り抜ける）")]
    [SerializeField, Tooltip("カンテラとの距離がこれ以下になったら気づいて追いかける")]
    private float _noticeDistance = 6f;
    [SerializeField, Tooltip("カンテラとの距離がこれ以上になったら諦める")]
    private float _giveUpDistance = 10f;
    [SerializeField, Tooltip("カンテラの速度の何倍で追いかけるか")]
    private float _approachRate = 2f;
    [SerializeField, Tooltip("諦めた後、浮遊の速さまで落とすときの減速（ユニット/秒²）")]
    private float _slowDown = 3f;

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
    public bool IsChase => _state == State.Possess;
    /// <summary>カンテラに気づいて追いかけているか。憑依した後は false。</summary>
    public bool IsApproaching => _state == State.Approach;
    /// <summary>カンテラに気づいた瞬間に1回通知する。諦めた後にまた気づけば、もう一度通知する。</summary>
    public event System.Action Noticed;
    /// <summary>カンテラに憑依した瞬間に1回通知する。</summary>
    public event System.Action<SafeAreaProvider> Attached;

    private CanteraController _cantera;
    private SafeAreaProvider _area;
    private State _state;
    private Vector2 _center;       // 浮遊の中心。最初に置かれた場所から動かさない
    private Vector2 _goal;         // 浮遊の今の行き先
    private float _goalSeconds;    // 行き先を変えるまでの残り秒数
    private Vector2 _heading;      // 今の進む向き（長さ1）
    private float _currentSpeed;   // 今の速さ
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

        if (_state == State.Possess)
        {
            if (_cantera != null) Orbit();
            return;
        }

        float distance = DistanceToCantera();
        if (_state == State.Float && distance <= _noticeDistance) Notice();
        else if (_state == State.Approach && distance >= _giveUpDistance) GiveUp();

        if (_state == State.Approach) Approach();
        else Movement();

        if (DistanceToCantera() <= _touchDistance) Chase();
    }

    // 撃破（EnemyData.Death が SetActive(false) にする）・リトライ・破棄のどれでも必ず通る。
    private void OnDisable()
    {
        if (_area != null) _area.DetachGhost(this);
        _state = State.Float;
        _goalSeconds = 0f;
    }

    public void SetCentor()
    {
        _center = transform.position;
    }

    // 本編のカンテラには Collider がないため、OnTriggerEnter2D ではなく距離で調べる。
    // カンテラだけを見るので、シスターに触れても何も起きない。
    private float DistanceToCantera()
    {
        if (_cantera == null || _area == null) return float.PositiveInfinity;
        return Vector2.Distance(transform.position, _cantera.transform.position);
    }

    /// <summary>浮遊。中心の周りの行き先を、数秒ごとに選び直す。遠くにいるときは、ゆっくり戻ってくる。</summary>
    public void Movement()
    {
        _goalSeconds -= Time.deltaTime;
        if (_goalSeconds <= 0f) ChooseGoal();

        Vector2 position = transform.position;
        Vector2 wanted = (_goal - position).normalized;
        if (_heading == Vector2.zero) _heading = wanted;
        // 急に折れ曲がらないよう、少しずつ向きを変える。
        float angle = Vector2.SignedAngle(_heading, wanted);
        float limit = _turnSpeed * Time.deltaTime;
        _heading = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -limit, limit)) * _heading;
        _currentSpeed = _currentSpeed <= _floatSpeed ? _floatSpeed :
            Mathf.MoveTowards(_currentSpeed, _floatSpeed, _slowDown * Time.deltaTime);
        MoveTo(position + _heading * (_currentSpeed * Time.deltaTime));
    }

    // 着く前に次の行き先へ変わるよう、最短の秒数では着かない遠さの場所を選ぶ。
    private void ChooseGoal()
    {
        // 曲がるときの膨らみの分だけ内側から選び、範囲の外へ出ないようにする。
        float bulge = 2f * _floatSpeed / (_turnSpeed * Mathf.Deg2Rad);
        float radius = Mathf.Max(0f, _floatRadius - bulge);
        float distance = 0f;
        for (int i = 0; i < 20 && distance < _floatSpeed * _changeSeconds.x; i++)
        {
            _goal = _center + Random.insideUnitCircle * radius;
            distance = Vector2.Distance(transform.position, _goal);
        }
        _goalSeconds = Mathf.Clamp(distance / _floatSpeed, _changeSeconds.x, Random.Range(_changeSeconds.x, _changeSeconds.y));
    }

    // 気づいたフレームから追いかける。
    private void Notice()
    {
        _state = State.Approach;
        Noticed?.Invoke();
    }

    private void GiveUp()
    {
        _state = State.Float;
        _goalSeconds = 0f;
    }

    // 位置を直接動かすので、壁に止められない。速さは難易度ごとのカンテラの速度に合わせて変わる。
    private void Approach()
    {
        Vector2 position = transform.position;
        Vector2 target = _cantera.transform.position;
        if (target != position) _heading = (target - position).normalized;
        _currentSpeed = _cantera.MoveSpeed * _approachRate;
        MoveTo(Vector2.MoveTowards(position, target, _currentSpeed * Time.deltaTime));
    }

    /// <summary>憑依を始める。安全範囲は登録された瞬間に縮む。</summary>
    public void Chase()
    {
        _state = State.Possess;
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
