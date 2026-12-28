using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Trial
{
    /// <summary>試練選択のカード1枚。番号・名称・操作・絵はSceneに書いておき、ここでは見せ方だけを変える。</summary>
    public sealed class TrialCard : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _frame;
        [SerializeField, Tooltip("名称・習得操作・絵の親。未解禁の間は隠す")] private GameObject _details;
        [SerializeField, Tooltip("未解禁の鍵")] private GameObject _lock;
        [SerializeField, Tooltip("クリア済みのチェック")] private GameObject _check;
        [SerializeField] private TMP_Text _number;
        [SerializeField] private Color _normalColor = new Color32(22, 39, 56, 255);
        [SerializeField] private Color _selectedColor = new Color32(120, 84, 48, 255);
        [SerializeField] private Color _lockedColor = new Color32(24, 26, 32, 255);

        public Button Button => _button;
        public bool Unlocked { get; private set; }

        public void Show(bool unlocked, bool cleared)
        {
            Unlocked = unlocked;
            _button.interactable = unlocked;
            _details.SetActive(unlocked);
            _lock.SetActive(!unlocked);
            _check.SetActive(cleared);
            _number.alpha = unlocked ? 1f : 0.5f;
            Highlight(false);
        }

        public void Highlight(bool selected) =>
            _frame.color = !Unlocked ? _lockedColor : selected ? _selectedColor : _normalColor;
    }
}
