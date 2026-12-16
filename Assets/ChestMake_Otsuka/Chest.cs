using UnityEngine;
using UnityEngine.Events;

public class Chest : MonoBehaviour
{
    [SerializeField, Header("宝箱から出る魂の獲得量")] float _chestSoulAmount;
    [SerializeField, Header("宝箱から出る魂の個数")] int _chestSoulCount;
    [SerializeField, Header("開けたときのイベント")] UnityEvent _openEvent;
    public float ChestSoulAmount => _chestSoulAmount;
    public int ChestSoulCount => _chestSoulCount;
    bool _isOpened = false;
    public bool IsOpened => _isOpened;
    /// <summary>
    /// 宝箱を開ける処理
    /// </summary>
    public void OpenChest(float combo)
    {
        if (!_isOpened)
        {
            _isOpened = true;
            Debug.Log($"宝箱を開けた！獲得魂量：{ReturnSoulAmount(combo)}魂個数：{_chestSoulCount}");
            _openEvent?.Invoke();
            SoulSpawner.Instance.SpawnSoulsObjectPool(transform.position, ReturnSoulAmount(combo), _chestSoulCount);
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
        if (collision.CompareTag("Player"))
        {
            //ここでコンボを参照する必要がある。
            //例：float combo = collision.GetComponent<Player>().Combo;

            //TODO:Player関係がマージされたら、ReturnSoulAmountの()内にコンボ変数を入れる。
            //ここではコンボを1fとして扱う。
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
