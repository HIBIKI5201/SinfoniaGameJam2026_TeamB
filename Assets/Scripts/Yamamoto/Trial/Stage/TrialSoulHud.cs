using TMPro;
using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第3〜6試練の所持ソウル表示。ノルマはまだ教えていないので出さない。
    /// 本編の SoulUI はノルマも一緒に出すので、試練ではこちらを使う。
    /// </summary>
    public sealed class TrialSoulHud : MonoBehaviour
    {
        [SerializeField] private SoulManager _souls;
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _text;

        private int _shown = -1;

        private void Awake() => Show(false);

        /// <summary>操作が始まったら出し、締めに入ったら隠す。</summary>
        public void Show(bool visible)
        {
            _panel.SetActive(visible);
            _text.gameObject.SetActive(visible);
        }

        private void LateUpdate()
        {
            if (_souls.CurrentSoul == _shown) return;
            _shown = _souls.CurrentSoul;
            _text.text = $"所持ソウル　{_shown:#,0}";
        }
    }
}
