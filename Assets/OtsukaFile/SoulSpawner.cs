using UnityEngine;

public class SoulSpawner : MonoBehaviour
{
    static SoulSpawner Instance;
    /// <summary>
    /// 吸収先
    /// </summary>
    public Transform _absorption;
    [SerializeField,Header("魂")]GameObject _soul;
    Transform Absorption => _absorption;


    public void Initialize(Transform lantern)
    {
        _absorption = lantern;
    }
    public void SpawnSoul(Vector2 position, int amount)
    {
        Soul soul = Instantiate(_soul, position, Quaternion.identity).GetComponent<Soul>();
        soul.Initialize(amount);
    }
}
