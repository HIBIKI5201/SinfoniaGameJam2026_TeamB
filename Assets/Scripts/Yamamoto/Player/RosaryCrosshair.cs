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
        private Canvas _canvas;

        private void Awake() => _canvas = GetComponent<Canvas>();

        public void Show(Vector2 pointer, int size, float progress, bool insufficient)
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            _canvas.enabled = true;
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

        /// <summary>絵だけを隠す。OSのカーソルは出さない。次のShowで元に戻る。</summary>
        internal void Conceal()
        {
            if (gameObject.activeSelf) _canvas.enabled = false;
        }

        private void OnDisable() => RestorePointer();

        internal void RestorePointer()
        {
            if (_hiddenByUs) Cursor.visible = true;
            _hiddenByUs = false;
        }
    }
}
