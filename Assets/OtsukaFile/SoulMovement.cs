using UnityEngine;
using UnityEngine.Rendering;

public class SoulMovement : MonoBehaviour
{
    [SerializeField, Header("入ってなかったら入れる")] Soul _soul;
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
        //_soul.Absorption = lanternTransform;
    }
    /// <summary>
    /// 魂を追従する処理
    /// </summary>
    public void SoulChase()
    {
        //float distance = Vector3.Distance(transform.position, _soul._absorption.position);
        //if(distance >= 1)
        //{
        //    transform.position = Vector3.MoveTowards(transform.position, _absorption.position, _soul.Speed * Time.deltaTime);
        //}
        //else
        //{
        //    _soul.Disabled();
        //}
    }
}
