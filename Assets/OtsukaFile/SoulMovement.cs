using UnityEngine;
using UnityEngine.Rendering;

public class SoulMovement : MonoBehaviour
{
    /// <summary>
    /// 魂の速さ
    /// </summary>
    [SerializeField,Header("速さ")] float _speed;
    [SerializeField, Header("魂スクリプト")] Soul _soul;
    /// <summary>
    /// 吸い込まれる目的地
    /// </summary>
    Transform _absorption;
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
        float distance = Vector3.Distance(transform.position, _absorption.position);
        if(distance >= 1)
        {
            transform.position = Vector3.MoveTowards(transform.position, _absorption.position, _speed * Time.deltaTime);
        }
        else
        {
            _soul.Disabled();
        }
    }
}
