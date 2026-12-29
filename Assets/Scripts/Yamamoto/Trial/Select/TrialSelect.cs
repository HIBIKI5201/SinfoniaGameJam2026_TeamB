using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練選択。横4列×縦2行のカードから、着いたことのある試練を選んですぐ始める。
    /// まだ一度も始めていない人には、画面を見せずに第1試練へ進む。
    /// </summary>
    public sealed class TrialSelect : MonoBehaviour
    {
        private const int Columns = 4;

        [SerializeField, Tooltip("第1から順に8枚")] private TrialCard[] _cards;
        [SerializeField] private Button _back;
        [SerializeField] private Image _backFrame;
        [SerializeField] private Color _backNormal = new Color32(22, 39, 56, 255);
        [SerializeField] private Color _backSelected = new Color32(120, 84, 48, 255);
        [SerializeField, Tooltip("選択画面全体。始めは隠しておく")] private GameObject _view;
        [SerializeField] private EventSystem _events;

        private int _selected; // カードの番号。「戻る」は _cards.Length
        private int _openedFrame;
        private bool _leaving;

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.visible = true;
            if (TrialProgress.Reached == 0)
            {
                Leave(1);
                return;
            }

            // キーの選択はこのクラスで行う。二重に決定させない。
            _events.sendNavigationEvents = false;
            _view.SetActive(true);
            _openedFrame = Time.frameCount;
            for (int i = 0; i < _cards.Length; i++)
            {
                int stage = i + 1;
                _cards[i].Show(stage <= TrialProgress.Reached, TrialProgress.IsCleared(stage));
                _cards[i].Button.onClick.AddListener(() => Leave(stage));
            }
            _back.onClick.AddListener(() => Leave(0));
            Select(TrialProgress.Reached - 1);
        }

        private void Update()
        {
            // 前の画面で押したキーを、ここでの決定に使わない。
            if (_leaving || Time.frameCount == _openedFrame) return;
            SelectByMouse();
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.escapeKey.wasPressedThisFrame) Leave(0);
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                     keyboard.spaceKey.wasPressedThisFrame) Leave(_selected < _cards.Length ? _selected + 1 : 0);
            else if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) Move(-1, 0);
            else if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) Move(1, 0);
            else if (keyboard.wKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame) Move(0, -1);
            else if (keyboard.sKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) Move(0, 1);
        }

        private void Move(int x, int y)
        {
            int target;
            if (_selected == _cards.Length)
            {
                // 「戻る」からは、上だけで最後に着いた試練へ戻る。
                if (y >= 0) return;
                target = TrialProgress.Reached - 1;
            }
            else
            {
                int column = _selected % Columns + x;
                if (column < 0 || column >= Columns) return;
                target = _selected + x + y * Columns;
                if (target < 0) return;
                // 下に選べるカードがなければ「戻る」へ。
                if (y > 0 && (target >= _cards.Length || !_cards[target].Unlocked)) target = _cards.Length;
            }
            if (target == _cards.Length || _cards[target].Unlocked) Select(target);
        }

        // マウスを動かしたときだけ選び直す。置いたままのカーソルがキーの選択を奪わない。
        private void SelectByMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || mouse.delta.ReadValue() == Vector2.zero) return;
            Vector2 point = mouse.position.ReadValue();
            for (int i = 0; i < _cards.Length; i++)
                if (_cards[i].Unlocked && IsOver(_cards[i].Button, point)) Select(i);
            if (IsOver(_back, point)) Select(_cards.Length);
        }

        private static bool IsOver(Button button, Vector2 point) =>
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, point);

        private void Select(int target)
        {
            _selected = target;
            for (int i = 0; i < _cards.Length; i++) _cards[i].Highlight(i == target);
            _backFrame.color = target == _cards.Length ? _backSelected : _backNormal;
        }

        // 0はタイトル。連打やクリックとキーの同時入力でも、移動は一度だけ。
        private void Leave(int stage)
        {
            if (_leaving) return;
            _leaving = true;
            if (stage == 0) TrialEntrance.ReturnToTitle();
            else TrialEntrance.StartStage(stage);
        }
    }
}
