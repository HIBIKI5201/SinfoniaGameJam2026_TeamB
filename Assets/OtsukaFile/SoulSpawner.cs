using System.Linq;
using UnityEngine;

public class SoulSpawner : MonoBehaviour
{
    public static SoulSpawner Instance;
    [SerializeField,Header("魂が生成される初期位置(テスト)")]Transform _spawnPos;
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

    private void Awake()
    {
        Instance = this;
        InitializeTest();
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
    /// <param name="position">生成位置</param>
    /// <param name="amount">取得魂量</param>
    public void SpawnSoul(Vector2 position, int amount)
    {
        //生成
        GameObject obj = Instantiate(_soul, position, Quaternion.identity);
        //魂のSoulMovementコンポーネントを取得し、位置を指定する
        obj.GetComponent<SoulMovement>()?.Initialize(_absorption);
        //魂のSoulMovementコンポーネントを取得し、取得魂量を指定する
        obj.GetComponent<Soul>()?.Initialize(amount);
    }
    /// <summary>
    /// 魂を生成し、移動してほしい位置と、生成した魂の取得魂量を指定する(オブジェクトプール版)
    /// </summary>
    /// <param name="position">生成位置</param>
    /// <param name="amount">取得魂量</param>
    public void SpawnSoulObjectPool(Vector2 position, int amount)
    {
        //生成
        GameObject obj = _soulPool.First(x => !x.activeSelf);
        obj.SetActive(true);
        obj.transform.position = position;
        //魂のSoulMovementコンポーネントを取得し、位置を指定する
        obj.GetComponent<SoulMovement>()?.Initialize(_absorption);
        //魂のSoulMovementコンポーネントを取得し、取得魂量を指定する
        obj.GetComponent<Soul>()?.Initialize(amount);
    }
    //以下テスト
    public void InitializeTest()
    {
        Initialize(_lantan);
        SpawnSoulObjectPool(_spawnPos.position, 5);
    }
    private void OnEnable()
    {
        ScoreManager.Instance._initializeTest += InitializeTest;
    }
    private void OnDisable()
    {
        ScoreManager.Instance._initializeTest -= InitializeTest;
    }
}
