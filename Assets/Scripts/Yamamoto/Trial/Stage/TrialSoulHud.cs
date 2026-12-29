using TMPro;
using UnityEngine;
using Yamamoto.Integration;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第3〜6試練の所持ソウル表示。ノルマはまだ教えていないので出さない。
    /// 札は本編と共通の SoulPlate で、試練名のすぐ下に出す。
    /// </summary>
    public sealed class TrialSoulHud : MonoBehaviour
    {
        [SerializeField] private SoulManager _souls;
        [SerializeField, Tooltip("もとの表示。今は隠す")] private GameObject _panel;
        [SerializeField, Tooltip("もとの文字。書体の見本にして、自分は隠れる")] private TMP_Text _text;

        private SoulPlate _view;

        private void Awake()
        {
            _panel.SetActive(false);
            _text.gameObject.SetActive(false);
            _view = SoulPlate.Create(_text.transform.parent, _text.font, _souls);
            Show(false);
        }

        /// <summary>操作が始まったら出し、締めに入ったら隠す。</summary>
        public void Show(bool visible) => _view.gameObject.SetActive(visible);

        private void LateUpdate()
        {
            if (_view.gameObject.activeSelf) _view.Show(_souls.CurrentSoul, 0);
        }
    }
}
