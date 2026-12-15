using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 各種入力に対するイベントを設定するためのコンポーネント
/// </summary>
public class InputObserver : MonoBehaviour
{
    /// <summary> 入力とイベントのリスト </summary>
    [SerializeField]
    private List<InputEvent> _events;

    void Start()
    {
        //最初に全部アクティブにする
        foreach(var e in _events)
        {
            e.Enable();
        }
    }

    void Update()
    {
        //毎フレーム検知する
        //TODO: ずっと動くの嫌だからオンオフは作る
        foreach(var e in _events)
        {
            e.Update();
        }
    }
}
