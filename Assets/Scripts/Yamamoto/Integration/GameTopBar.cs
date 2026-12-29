using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 本編の左上のボタンと操作説明の画面。Resources/GameTopBar.prefab に付いている。
    /// ボタンは試練と同じ TrialTopBar.prefab を使う。開閉はPauseMenuが行う。
    /// </summary>
    public sealed class GameTopBar : MonoBehaviour
    {
        [SerializeField] private GameObject _buttons, _helpPanel;
        [SerializeField] private Button _pause, _help, _helpBack;
        [SerializeField] private TMP_Text _helpText;

        public GameObject Buttons => _buttons;
        public GameObject HelpPanel => _helpPanel;
        public Button Pause => _pause;
        public Button Help => _help;
        public Button HelpBack => _helpBack;

        /// <summary>HUDのすぐ後ろに作る。ポーズ画面とオプション画面は、この手前に出る。</summary>
        public static GameTopBar Create(Transform hud, TMP_FontAsset font)
        {
            var bar = Instantiate(Resources.Load<GameTopBar>("GameTopBar"), hud.parent, false);
            bar.transform.SetSiblingIndex(hud.GetSiblingIndex() + 1);
            foreach (var text in bar.GetComponentsInChildren<TMP_Text>(true)) text.font = font;
            // 本編の明朝体は行の間が狭いので、説明文だけ行間を足す。
            bar._helpText.lineSpacing = 50f;
            return bar;
        }

        public void SetHelp(string text) => _helpText.text = text;
    }
}
