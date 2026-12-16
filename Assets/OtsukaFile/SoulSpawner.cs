using System.Linq;
using UnityEngine;

public class SoulSpawner : MonoBehaviour
{
    public static SoulSpawner Instance;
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
    //↓ゲーム開始管理側から呼び出す
    public void GameStart()
    {
        Instance = this;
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
        //生成
        GameObject obj = Instantiate(_soul, spawnSoulPosition, Quaternion.identity);
        //魂のSoulMovementコンポーネントを取得し、位置を指定する
        obj.GetComponent<SoulMovement>()?.Initialize(_absorption);
        //魂のSoulMovementコンポーネントを取得し、取得魂量を指定する
        obj.GetComponent<Soul>()?.Initialize(getSoulAmount);
    }
    /// <summary>
    /// 魂を生成し、移動してほしい位置と、生成した魂の取得魂量を指定する(オブジェクトプール版)
    /// </summary>
    /// <param name="position">生成位置</param>
    /// <param name="amount">取得魂量</param>
    public void SpawnSoulObjectPool(Vector2 position, int amount)
    {
        // 同じフレームの複数撃破では、回収前に次の5個が必要になる。
        _soulPool ??= System.Array.Empty<GameObject>();
        GameObject obj = _soulPool.FirstOrDefault(item => item != null && !item.activeSelf);
        if (obj == null)
        {
            GameObject template = _soul != null ? _soul : _soulPool.FirstOrDefault(item => item != null);
            if (template == null)
            {
                Debug.LogError("魂の生成元が未設定です。", this);
                return;
            }
            obj = Instantiate(template, transform);
            System.Array.Resize(ref _soulPool, _soulPool.Length + 1);
            _soulPool[_soulPool.Length - 1] = obj;
        }
        // 複製元が吸収中でも、新しい魂は浮遊から始める。
        obj.GetComponent<Soul>()?.SetSoulState(Soul.SoulState.Floating);
        obj.SetActive(true);
        obj.transform.position = position;
        //魂のSoulMovementコンポーネントを取得し、位置を指定する
        SoulMovement smm =  obj.GetComponent<SoulMovement>();
        smm.Initialize(_absorption);
        smm.SetRandomFloating();
        //魂のSoulMovementコンポーネントを取得し、取得魂量を指定する
        obj.GetComponent<Soul>()?.Initialize(amount);
    }

    /// <summary>
    /// 魂を生成し、移動してほしい位置と、生成した魂の取得魂量を指定する(オブジェクトプール版)
    /// </summary>
    /// <param name="position">生成位置</param>
    /// <param name="amount">取得魂量</param>
    /// <param name="soulCount">生成する魂の数</param>
    public void SpawnSoulsObjectPool(Vector2 position, int amount, int soulCount)
    {
        for (int i = 0; i < soulCount; i++)
        {
            SpawnSoulObjectPool(position, amount);
        }
    }
}
