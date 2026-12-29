using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練の上部UI。小さい画面では、左上のボタンだけを読める大きさまで広げる。
    /// 試練名とスキップの大きさは変えない。
    /// </summary>
    public sealed class TrialTopBar : MonoBehaviour
    {
        [SerializeField, Tooltip("ポーズと操作説明をまとめた親。左上を軸に広げる")] private RectTransform _buttons;
        [SerializeField, Min(1f), Tooltip("1920×1080でのボタンの一辺")] private float _buttonSize = 76f;
        [SerializeField, Min(0f), Tooltip("画面が小さくても、これより小さくしない（実際のピクセル）")] private float _minPixels = 34f;
        [SerializeField, Min(1f), Tooltip("広げる倍率の上限")] private float _maxScale = 1.5f;

        private void LateUpdate()
        {
            float pixels = _buttonSize * transform.lossyScale.x;
            if (pixels <= 0f) return;
            float scale = Mathf.Clamp(_minPixels / pixels, 1f, _maxScale);
            _buttons.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
