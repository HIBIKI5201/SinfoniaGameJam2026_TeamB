using UnityEngine;

/// <summary>
/// 入力値の保存と変換を行う構造体
/// </summary>
public readonly struct InputEventContext
{
    /// <summary> 変化前の入力値 </summary>
    private readonly object _value;

    public float ButtonValue => ConvertValue<float>();
    public Vector2 Vector2Value => ConvertValue<Vector2>();

    public InputEventContext(object value)
    {
        _value = value;
    }

    /// <summary>
    /// 入力値を変換する
    /// </summary>
    /// <typeparam name="T">変換先の型</typeparam>
    /// <returns>変換された入力値</returns>
    private readonly T ConvertValue<T>()
    {
        //中身と異なる型を指定されていたらエラー文を出す
        if(typeof(T) != _value.GetType())
        {
            Debug.Log("指定された型が異なるため値を読み取れません。");
            return default;
        }

        return (T)_value;
    }
}