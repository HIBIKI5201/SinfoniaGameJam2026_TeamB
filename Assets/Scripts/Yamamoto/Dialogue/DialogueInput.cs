using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Yamamoto.Dialogue
{
    /// <summary>会話を送る入力。Tutorialの試作 TrialNormalInput を元にした。</summary>
    public static class DialogueInput
    {
        /// <summary>全体スキップのキー。ボタンのクリックと同じ働き。</summary>
        public const Key SkipKey = Key.Tab;

        public static bool SkipPressed() => Keyboard.current != null && Keyboard.current[SkipKey].wasPressedThisFrame;

        /// <summary>通常のキーかボタンが押されたか。Escと特殊キー、スキップの操作は含めない。</summary>
        /// <param name="otherButtons">ポーズなど、押しても台詞を送らないボタン。</param>
        public static bool AdvancePressed(Button skipButton, Button[] otherButtons)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            {
                foreach (var key in keyboard.allKeys)
                    if (key != null && key.wasPressedThisFrame && IsNormal(key.keyCode)) return true;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame && !IsOver(skipButton, mouse.position.ReadValue()) &&
                    !Array.Exists(otherButtons, b => IsOver(b, mouse.position.ReadValue()))) return true;
                if (mouse.rightButton.wasPressedThisFrame) return true;
            }

            var pad = Gamepad.current;
            return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame);
        }

        /// <summary>このフレームで、ボタンの上で左クリックを押し始めたか。</summary>
        public static bool PressedOn(Button button) =>
            Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
            IsOver(button, Mouse.current.position.ReadValue());

        private static bool IsNormal(Key key)
        {
            switch (key)
            {
                case Key.Escape:
                case SkipKey:
                case Key.LeftCtrl:
                case Key.RightCtrl:
                case Key.LeftAlt:
                case Key.RightAlt:
                case Key.LeftMeta:
                case Key.RightMeta:
                case Key.PrintScreen:
                    return false;
                default:
                    return key < Key.F1 || key > Key.F12;
            }
        }

        // ボタンのクリックで、同時に台詞が進まないようにする。
        private static bool IsOver(Button button, Vector2 point) =>
            button != null && button.isActiveAndEnabled &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, point);
    }
}
