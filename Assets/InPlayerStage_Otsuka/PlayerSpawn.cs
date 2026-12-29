using UnityEngine;
using Yamamoto.Player;

public class PlayerSpawn : MonoBehaviour
{
    /// <summary>呼び出すプレイヤー </summary>
    [SerializeField, Header("Player Prefab")]
    private GameObject _playerPrefab;
    /// <summary>プレイヤーのスポーン位置のY座標オフセット</summary>
    [SerializeField, Header("プレイヤー出現座標")]
    private float _spawnYOffset = 1f;
    /// <summary>蔦につかまるための設定。空なら、つかまり機能を付けない</summary>
    [SerializeField, Header("蔦つかまりの設定")]
    private GrabVineSettings _grabVineSettings;

    public GameObject PlayerPrefab => _playerPrefab;
    public float SpawnYOffset => _spawnYOffset;

    /// <summary>
    /// プレイヤーをスポーン
    /// </summary>
    public void SpawnPlayer()
    {
        if (_playerPrefab != null)
        {
            var player = Instantiate(_playerPrefab, transform.position + Vector3.up * _spawnYOffset, Quaternion.identity);
            AddVineGrab(player);
        }
        else
        {
            Debug.LogError("プレイヤーを入れろ。話はそれからだ。");
        }
    }

    // 蔦につかまる機能を付ける。試練用など、最初から持っているプレイヤーには二重に付けない。
    // つかまった姿を表示する VineGrabView は、PlayerVineGrab と一緒に自動で付く。
    private void AddVineGrab(GameObject player)
    {
        if (_grabVineSettings == null || player.TryGetComponent<PlayerVineGrab>(out _)) return;
        player.AddComponent<PlayerVineGrab>().Configure(_grabVineSettings);
    }
}
