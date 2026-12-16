using UnityEngine;

public class PlayerSpawn : MonoBehaviour
{
    /// <summary>呼び出すプレイヤー </summary>
    [SerializeField, Header("Player Prefab")]
    private GameObject _playerPrefab;
    /// <summary>プレイヤーのスポーン位置のY座標オフセット</summary>
    [SerializeField, Header("プレイヤー出現座標")]
    private float _spawnYOffset = 1f;

    public GameObject PlayerPrefab => _playerPrefab;
    public float SpawnYOffset => _spawnYOffset;

    /// <summary>
    /// プレイヤーをスポーン
    /// </summary>
    public void SpawnPlayer()
    {
        if (_playerPrefab != null)
        {
            Instantiate(_playerPrefab, transform.position + Vector3.up * _spawnYOffset, Quaternion.identity);
        }
        else
        {
            Debug.LogError("プレイヤーを入れろ。話はそれからだ。");
        }
    }
}
