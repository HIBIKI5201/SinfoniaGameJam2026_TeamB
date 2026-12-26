using System.Linq;
using Yamamoto.Integration;
using UnityEngine;

public class SoulSpawner : MonoBehaviour
{
    public static SoulSpawner Instance;

    /// <summary>1個以上の魂を生成できたとき、まとめて1回だけ通知する。</summary>
    internal event System.Action BatchReleased;

    [SerializeField,Header("生成する魂")]GameObject _soul;
    [SerializeField,Header("生成する魂（オブジェクトプール版）")]GameObject[] _soulPool;
    [SerializeField,Header("ランタン")]Transform _lantan;
    /// <summary>
    /// 吸収先
    /// </summary>
    Transform _absorption;
    /// <summary>
    /// 吸収先
    /// </summary>
    Transform Absorption => _absorption;
    private GameBalanceSettings _settings;
    private int _used;

    public void Configure(GameBalanceSettings settings, Transform target)
    {
        _settings = settings;
        Initialize(target);
        _soulPool ??= System.Array.Empty<GameObject>();
        _used = _soulPool.Length;
    }

    public int InFlight
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _used; i++)
                if (_soulPool[i] != null && _soulPool[i].activeSelf) count++;
            return count;
        }
    }

    // 契約直前の表示専用。CollectPendingと同じ対象を読み、回収や得点通知は行わない。
    public int PendingAmount
    {
        get
        {
            int total = 0;
            for (int i = 0; i < _used; i++)
            {
                var obj = _soulPool[i];
                if (obj != null && obj.activeSelf) total += obj.GetComponent<Soul>().Amount;
            }
            return total;
        }
    }

    public void CollectPending()
    {
        for (int i = 0; i < _used; i++)
        {
            var obj = _soulPool[i];
            if (obj != null && obj.activeSelf) obj.GetComponent<Soul>().Disabled();
        }
    }

    // 総額が個数で割り切れない場合は、先頭の魂へ1ずつ配る。
    public void SpawnReward(Vector2 point, int total, int count)
    {
        if (total <= 0 || count <= 0) return;
        bool released = false;
        for (int i = 0; i < count; i++)
        {
            if (TrySpawnFromPool(point, total / count + (i < total % count ? 1 : 0))) released = true;
        }
        if (released) BatchReleased?.Invoke();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
    //↓ゲーム開始管理側から呼び出す
    public void GameStart()
    {
        Instance = this;
        _used = _soulPool?.Length ?? 0;
        Initialize(_lantan);
    }
    private void Awake()
    {
        GameStart();
    }
    /// <summary>
    /// Sets the lantern transform used for soul absorption.
    /// </summary>
    /// <param name="lanternTransform">The lantern transform used for absorption.</param>
    public void Initialize(Transform lanternTransform)
    {
        _absorption = lanternTransform;
    }
    /// <summary>
    /// 魂を生成し、移動してほしい位置と、生成した魂の取得魂量を指定する
    /// </summary>
    /// <param name="spawnSoulPosition">生成位置</param>
    /// <param name="getSoulAmount">取得魂量</param>
    public void SpawnSoul(Vector2 spawnSoulPosition, int getSoulAmount)
    {
        if (_settings != null)
        {
            SpawnSoulObjectPool(spawnSoulPosition, getSoulAmount);
            return;
        }
        //生成
        GameObject obj = Instantiate(_soul, spawnSoulPosition, Quaternion.identity);
        //魂のSoulMovementコンポーネントを取得し、位置を指定する
        obj.GetComponent<SoulMovement>()?.Initialize(_absorption);
        //魂のSoulMovementコンポーネントを取得し、取得魂量を指定する
        obj.GetComponent<Soul>()?.Initialize(getSoulAmount);
        BatchReleased?.Invoke();
    }
    /// <summary>
    /// 魂を生成し、移動してほしい位置と、生成した魂の取得魂量を指定する(オブジェクトプール版)
    /// </summary>
    /// <param name="position">生成位置</param>
    /// <param name="amount">取得魂量</param>
    public void SpawnSoulObjectPool(Vector2 position, int amount)
    {
        if (TrySpawnFromPool(position, amount)) BatchReleased?.Invoke();
    }

    private bool TrySpawnFromPool(Vector2 position, int amount)
    {
        // 同じフレームの複数撃破では、回収前に次の5個が必要になる。
        _soulPool ??= System.Array.Empty<GameObject>();
        GameObject obj = null;
        for (int i = 0; i < _used; i++)
        {
            if (_soulPool[i] == null || _soulPool[i].activeSelf) continue;
            obj = _soulPool[i];
            break;
        }
        if (obj == null)
        {
            GameObject template = _soul != null ? _soul : _soulPool.FirstOrDefault(item => item != null);
            if (template == null)
            {
                Debug.LogError("魂の生成元が未設定です。", this);
                return false;
            }
            obj = Instantiate(template, transform);
            if (_used == _soulPool.Length)
                System.Array.Resize(ref _soulPool, Mathf.Max(16, _used * 2));
            _soulPool[_used++] = obj;
            if (_settings != null)
            {
                // 既存の白いSpriteを小さくして、弾やプレイヤーを隠さない。
                obj.transform.localScale = Vector3.one * 0.115f;
                var sprite = obj.GetComponent<SpriteRenderer>();
                sprite.sortingOrder = 12;
                sprite.color = new Color(0.54f, 1f, 0.93f, 0.88f);
            }
        }
        // 複製元が吸収中でも、新しい魂は浮遊から始める。
        obj.GetComponent<Soul>()?.SetSoulState(Soul.SoulState.Floating);
        obj.SetActive(true);
        obj.transform.position = position;
        //魂のSoulMovementコンポーネントを取得し、位置を指定する
        SoulMovement smm =  obj.GetComponent<SoulMovement>();
        smm.Initialize(_absorption);
        if (_settings != null) smm.Configure(_settings);
        else smm.SetRandomFloating();
        //魂のSoulMovementコンポーネントを取得し、取得魂量を指定する
        obj.GetComponent<Soul>()?.Initialize(amount);
        return true;
    }

    /// <summary>
    /// 魂を生成し、移動してほしい位置と、生成した魂の取得魂量を指定する(オブジェクトプール版)
    /// </summary>
    /// <param name="position">生成位置</param>
    /// <param name="amount">取得魂量</param>
    /// <param name="soulCount">生成する魂の数</param>
    public void SpawnSoulsObjectPool(Vector2 position, int amount, int soulCount)
    {
        bool released = false;
        for (int i = 0; i < soulCount; i++)
        {
            if (TrySpawnFromPool(position, amount)) released = true;
        }
        if (released) BatchReleased?.Invoke();
    }
}
