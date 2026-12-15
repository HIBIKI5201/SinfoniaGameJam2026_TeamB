using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// 特定の入力に対するイベントを設定するためのクラス
/// </summary>
[Serializable]
public class InputEvent
{
    #pragma warning disable 0414
    [SerializeField]
    private int _mapIndex = 0;
    [SerializeField]
    private int _actionIndex = 0;
    #pragma warning restore 0414

    [SerializeField]
    private InputType _inputType;

    [SerializeField]
    private UnityEvent<InputEventContext> _inputEvent;

    [SerializeField]
    private InputAction _action;

    public void Enable()
    {
        _action.Enable();
    }

    public void Update()
    {
        switch(_inputType)
        {
            case InputType.IsPressing when _action.IsPressed() :
            {
                FireEvent();
                break;
            }
            case InputType.Pressed when _action.WasPressedThisFrame() :
            {
                FireEvent();
                break;
            }
            case InputType.Releaced when _action.WasReleasedThisFrame() :
            {
                FireEvent();
                break;
            }
        }
    }

    private void FireEvent()
    {
        _inputEvent.Invoke(new(_action.ReadValueAsObject()));
    }

    public Type GetActionValueType()
    {
        switch(_action.expectedControlType)
        {
            case "Vector2":
            {
                return typeof(Vector2);
            }
            default :
            {
                return typeof(float);
            }
        }
    }
}

public enum InputType
{
    IsPressing,
    Pressed,
    Releaced
}