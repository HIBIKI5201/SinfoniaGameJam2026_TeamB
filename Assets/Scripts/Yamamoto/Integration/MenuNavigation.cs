using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    // クリックは既存のInputSystemUIInputModuleに任せ、キーボード決定を1か所にまとめる。
    [RequireComponent(typeof(EventSystem))]
    public sealed class MenuNavigation : MonoBehaviour
    {
        internal event System.Action BackAccepted;
        internal event System.Action Hidden;
        /// <summary>キーで項目を選んだとき、または選択中の項目をキーで操作したとき。</summary>
        internal event System.Action<Selectable> KeyUsed;

        private EventSystem events;
        private MenuButtonStyle style;
        private Selectable[] buttons;
        private int index;
        private int openedFrame;
        private bool sideOnly;

        private void Awake()
        {
            events = GetComponent<EventSystem>();
            events.sendNavigationEvents = false;
        }

        public void Show(int first, params Button[] items) => ShowControls(first, items);

        /// <summary>横に並べたボタン用。上下のキーをスクロールに使えるよう、左右のキーだけで選ぶ。</summary>
        public void ShowSideBySide(int first, params Button[] items)
        {
            ShowControls(first, items);
            sideOnly = true;
        }

        public void ShowControls(int first, params Selectable[] items)
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) BackAccepted?.Invoke();
            buttons = items;
            sideOnly = false;
            style ??= new MenuButtonStyle();
            style.Apply(items);
            openedFrame = Time.frameCount;
            Select(first);
        }

        public void Hide()
        {
            Hidden?.Invoke();
            buttons = null;
            events.SetSelectedGameObject(null);
        }

        private void Select(int target)
        {
            index = target;
            style.HighlightCard(buttons[index]);
            events.SetSelectedGameObject(buttons[index].gameObject);
        }

        private void Update()
        {
            if (buttons == null || Time.frameCount == openedFrame) return;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame ||
                (!mouse.leftButton.isPressed && mouse.delta.ReadValue() != Vector2.zero)))
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    if (buttons[i].IsInteractable() && IsUnder(buttons[i], mouse.position.ReadValue()))
                        Select(i);
                }
            }
            if (events.currentSelectedGameObject == null) Select(index);

            var k = Keyboard.current;
            if (k == null || k.escapeKey.wasPressedThisFrame) return;
            if (buttons[index] is Slider slider)
            {
                int step = (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame ? 5 : 0)
                    - (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame ? 5 : 0);
                if (step != 0)
                {
                    slider.value += step;
                    KeyUsed?.Invoke(slider);
                    return;
                }
            }
            int move = 0;
            bool up = k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame;
            bool down = k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame;
            if (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame || (up && !sideOnly)) move = -1;
            if (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame || (down && !sideOnly)) move = 1;
            if (move != 0)
            {
                for (int i = 1; i <= buttons.Length; i++)
                {
                    int next = (index + i * move + buttons.Length) % buttons.Length;
                    if (!buttons[next].IsInteractable()) continue;
                    Select(next);
                    KeyUsed?.Invoke(buttons[next]);
                    break;
                }
            }
            else if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame ||
                     k.spaceKey.wasPressedThisFrame)
            {
                KeyUsed?.Invoke(buttons[index]);
                ExecuteEvents.Execute(buttons[index].gameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
            }
        }

        // スクロールで一覧の外に隠れている部分は、マウスで選ばない。
        private static bool IsUnder(Selectable item, Vector2 point)
        {
            var mask = item.GetComponentInParent<RectMask2D>();
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)item.transform, point) &&
                (mask == null || RectTransformUtility.RectangleContainsScreenPoint(mask.rectTransform, point));
        }

        public static string Summary(Difficulty difficulty, int score, float elapsed, int done, int total)
        {
            int time = Mathf.FloorToInt(elapsed);
            return $"難易度<pos=55%>{difficulty.ToString().ToUpperInvariant()}\n" +
                   $"総合スコア<pos=55%>{score:#,0}\n" +
                   $"プレイ時間<pos=55%>{time / 60:00}:{time % 60:00}\n" +
                   $"契約成功回数<pos=55%>{done} / {total}";
        }
    }
}
