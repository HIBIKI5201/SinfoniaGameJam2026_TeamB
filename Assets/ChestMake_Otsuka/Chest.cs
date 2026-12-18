using UnityEngine;
using UnityEngine.Events;
using Yamamoto.Player;

public class Chest : MonoBehaviour
{
    [SerializeField, Header("宝箱から出る魂の獲得量")] float _chestSoulAmount;
    [SerializeField, Header("宝箱から出る魂の個数")] int _chestSoulCount;
    [SerializeField, Header("開けたときのイベント")] UnityEvent _openEvent;
    public float ChestSoulAmount => _chestSoulAmount;
    public int ChestSoulCount => _chestSoulCount;
    bool _isOpened = false;
    private int _totalReward = -1;
    public void ConfigureReward(int total, int count)
    {
        _totalReward = Mathf.Max(0, total);
        _chestSoulCount = Mathf.Max(1, count);
        _chestSoulAmount = _totalReward / (float)_chestSoulCount;
    }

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
            if (SoulSpawner.Instance == null) return;
            if (_totalReward >= 0)
            {
                SoulSpawner.Instance.SpawnReward(transform.position, Mathf.FloorToInt(_totalReward * combo), _chestSoulCount);
                if (TryGetComponent<SpriteRenderer>(out var sprite)) sprite.color *= new Color(0.45f, 0.45f, 0.45f);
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
    }
    //以下テスト
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player") && collision.GetComponent<PlayerMovement>().IsGrounded)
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
