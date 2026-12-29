using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Tilemaps;
using Yamamoto.Player;

public class Chest : MonoBehaviour
{
    [SerializeField, Header("宝箱から出る魂の獲得量")] float _chestSoulAmount;
    [SerializeField, Header("宝箱から出る魂の個数")] int _chestSoulCount;
    [SerializeField, Header("開けたときのイベント")] UnityEvent _openEvent;
    [SerializeField, Header("宝箱の外観")] SpriteRenderer _view;
    [SerializeField] Sprite _closedSprite;
    [SerializeField] Sprite _openedSprite;
    public float ChestSoulAmount => _chestSoulAmount;
    public int ChestSoulCount => _chestSoulCount;
    bool _isOpened = false;
    public ComboManager Combo { get; set; }
    private int _totalReward = -1;
    public void ConfigureReward(int total, int count)
    {
        _totalReward = Mathf.Max(0, total);
        _chestSoulCount = Mathf.Max(1, count);
        _chestSoulAmount = _totalReward / (float)_chestSoulCount;
    }

    // ピースの回転後に一度だけ、子の絵を近くの床と壁に合わせる。
    // 当たり判定を離れて別の足場に見えないよう、補正は0.22ユニット以内に限る。
    private void Start()
    {
        if (!_view || !_closedSprite || _view.transform == transform) return;
        var visual = _view.transform;
        float bottom = -_closedSprite.bounds.min.y * visual.lossyScale.y;
        float halfWidth = _closedSprite.bounds.extents.x * visual.lossyScale.x;
        if (!AlignTo(transform.up) && !AlignTo(transform.right) &&
            !AlignTo(-transform.right)) AlignTo(-transform.up);

        bool AlignTo(Vector2 up)
        {
            if (!Surface(-up, bottom + 0.2f, out float floor)) return false;
            Vector2 offset = up * (bottom - floor);
            Vector2 right = new Vector2(up.y, -up.x);
            if (Surface(right, halfWidth, out float wall)) offset -= right * (halfWidth - wall);
            else if (Surface(-right, halfWidth, out wall)) offset += right * (halfWidth - wall);

            visual.rotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, up));
            visual.position = transform.position + (Vector3)Vector2.ClampMagnitude(offset, 0.22f);
            return true;
        }
    }

    private bool Surface(Vector2 direction, float distance, out float gap)
    {
        const int terrainMask = 1 << 0; // 地形はDefaultレイヤー
        var hit = Physics2D.Raycast(transform.position, direction, distance, terrainMask);
        gap = hit.distance;
        if (!hit || gap <= 0f || Vector2.Dot(hit.normal, -direction) < 0.9f ||
            !hit.collider.TryGetComponent(out Tilemap tiles)) return false;
        // Outline型Compositeの裏面を足場と誤認しない。
        return tiles.GetColliderType(tiles.WorldToCell(transform.position)) == Tile.ColliderType.None;
    }

    public bool IsOpened => _isOpened;
    /// <summary>宝箱が開いたときだけ、1個につき1回通知する。</summary>
    internal static event System.Action<Chest> Opened;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetListeners() => Opened = null;

    /// <summary>
    /// 宝箱を開ける処理
    /// </summary>
    public void OpenChest(float combo)
    {
        if (!_isOpened)
        {
            _isOpened = true;
            if (Combo) combo = Combo.Multiplier;
            if (_view && _openedSprite) _view.sprite = _openedSprite;
            Debug.Log($"宝箱を開けた！獲得魂量：{ReturnSoulAmount(combo)}魂個数：{_chestSoulCount}");
            _openEvent?.Invoke();
            Opened?.Invoke(this);
            if (SoulSpawner.Instance == null) return;
            if (_totalReward >= 0)
            {
                SoulSpawner.Instance.SpawnReward(transform.position, ComboManager.Reward(_totalReward, combo), _chestSoulCount);
                if (!_openedSprite && TryGetComponent<SpriteRenderer>(out var sprite))
                    sprite.color *= new Color(0.45f, 0.45f, 0.45f);
            }
            else SoulSpawner.Instance.SpawnSoulsObjectPool(transform.position, ReturnSoulAmount(combo), _chestSoulCount);
        }
    }
    /// <summary>
    /// 宝箱の初期化
    /// </summary>
    public void Initialized()
    {
        _isOpened = false;
        if (_view && _closedSprite) _view.sprite = _closedSprite;
    }
    //以下テスト
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player") && collision.GetComponent<PlayerMovement>().IsGrounded)
        {
            OpenChest(1f);
        }
    }

    /// <summary>
    /// 元魂量、コンボを基に魂量を算出し、返すメソッド
    /// </summary>
    /// <param name="combo">コンボ量</param>
    public int ReturnSoulAmount(float combo)
    {
        return Mathf.FloorToInt(_chestSoulAmount * combo);
    }
}
