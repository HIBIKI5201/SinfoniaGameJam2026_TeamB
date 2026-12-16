using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;

public class SoulMovement : MonoBehaviour
{
    /// <summary>
    /// 魂の速さ
    /// </summary>
    [SerializeField, Header("速さ")]
    private float _speed;
    [SerializeField, Header("入ってなかったら入れる")] 
    private Soul _soul;
    /// <summary>
    /// 吸い込まれる目的地
    /// </summary>
    private Transform _absorption;
    private Vector2 _randomFloating;

    public float Speed => _speed;
    public Transform Absorption => _absorption;
    public Vector2 RandomFloating => _randomFloating;
    private void OnEnable()
    {
    }

    private void Update()
    {
        SoulChase();
    }

    /// <summary>
    /// 魂目的地の初期設定
    /// </summary>
    /// <param name="lanternTransform">目的地</param>
    public void Initialize(Transform lanternTransform)
    {
        _absorption = lanternTransform;
    }

    /// <summary>
    /// 魂を追従する処理
    /// </summary>
    public void SoulChase()
    {
        if(_soul.SoulStateEnum == Soul.SoulState.Floating)
        {
            // 魂の浮遊状態追従
            float distance = Vector2.Distance(transform.position, _randomFloating);
            if (distance >= 1)
            {
                transform.position = Vector2.MoveTowards(transform.position, _randomFloating, Speed / 5 * Time.deltaTime);
            }
            else
            {
                _soul.SetSoulState(Soul.SoulState.Absorption);
            }
        }
        else if(_soul.SoulStateEnum == Soul.SoulState.Absorption)
        {
            // 魂の吸収状態追従
            float distance = Vector2.Distance(transform.position, _absorption.position);
            if (distance >= 1)
            {
                transform.position = Vector2.MoveTowards(transform.position, _absorption.position, Speed * Time.deltaTime);
            }
            else
            {
                _soul.Disabled();
            }
        }
    }

    /// <summary>
    /// ランダムな浮遊位置を決めるメソッド
    /// </summary>
    public void SetRandomFloating()
    {
        _randomFloating = new Vector2(transform.position.x, transform.position.y) + new Vector2(Random.Range(-2f, 2f), Random.Range(-2f, 2f));
    }
}
