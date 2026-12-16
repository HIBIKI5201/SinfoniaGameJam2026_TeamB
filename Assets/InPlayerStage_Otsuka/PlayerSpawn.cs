using UnityEngine;

public class PlayerSpawn : MonoBehaviour
{
    /// <summary>
    /// 呼び出すプレイヤー
    /// </summary>
    [SerializeField, Header("Player Prefab")]
    private GameObject _playerPrefab;

    public GameObject PlayerPrefab => _playerPrefab;
    /// <summary>
    /// プレイヤーをスポーン
    /// </summary>
    public void SpawnPlayer()
    {
        if (_playerPrefab != null)
        {
            Instantiate(_playerPrefab, transform.position + Vector3.up * 1f, Quaternion.identity);
        }
        else
        {
            Debug.LogError("プレイヤーを入れろ。話はそれからだ。");
        }
    }
}
