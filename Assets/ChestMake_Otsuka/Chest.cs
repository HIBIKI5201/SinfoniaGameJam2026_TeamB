using UnityEngine;
using UnityEngine.Events;

public class Chest : MonoBehaviour
{
    [SerializeField, Header("宝箱の獲得量")] int _chestSoulAmount;
    [SerializeField, Header("開けたときのイベント")] UnityEvent _openEvent;
    public int ChestSoulAmount => _chestSoulAmount;
    bool _isOpened = false;
    public bool IsOpened => _isOpened;
    /// <summary>
    /// 宝箱を開ける処理
    /// </summary>
    public void OpenChest()
    {
        if (!_isOpened)
        {
            _isOpened = true;
            Debug.Log($"宝箱を開けた！獲得魂量：{_chestSoulAmount}");
            _openEvent?.Invoke();
            //TODO: PR#10マージ後にコメント解除 
            //SoulSpawner.Instance.SpawnSoulObjectPool(transform.position, _chestSoulAmount);
        }
    }
    /// <summary>
    /// 宝箱の初期化
    /// </summary>
    public void Initialized()
    {
        _isOpened = false;
    }
    //以下テスト
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("PlayerTag"))
        {
            OpenChest();
        }
    }
}
