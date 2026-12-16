using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Player
{
    /// <summary>画面座標の表示専用。クリックを遮らない。</summary>
    public sealed class RosaryCrosshair : MonoBehaviour
    {
        [SerializeField] private Image _outline;
        [SerializeField] private ChargeRing _gauge;
        private bool _hiddenByUs;

        public void Show(Vector2 pointer, int size, float progress, bool insufficient)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if (Cursor.visible && Application.isFocused)
            {
                Cursor.visible = false;
                _hiddenByUs = true;
            }
            _outline.rectTransform.position = pointer;
            _outline.rectTransform.sizeDelta = Vector2.one * size;
            _outline.color = insufficient ? new Color(1, 0.2f, 0.18f) : Color.white;
            _gauge.Set(progress, insufficient);
        }

        public void Hide() => gameObject.SetActive(false);

        private void OnDisable() => RestorePointer();

        internal void RestorePointer()
        {
            if (_hiddenByUs) Cursor.visible = true;
            _hiddenByUs = false;
        }
    }
}
