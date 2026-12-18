using System;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using Yamamoto.AudioTools;

namespace Yamamoto.Integration
{
    // タイトルとポーズから同じ操作で開く。シーン切り替え時は保存値から復元する。
    public sealed class GameOptions : MonoBehaviour
    {
        private const string Music = "Cantera.BGM";
        private const string Effects = "Cantera.SE";
        private const string Invert = "Cantera.InvertQE";
        public static bool InvertQE { get; private set; } = true;

        [SerializeField] private AudioMixer mixer;
        [SerializeField] private MenuNavigation menu;
        [SerializeField] private GameObject panel;
        [SerializeField] private Slider bgm, se;
        [SerializeField] private TMP_Text musicLevel, effectLevel, direction;
        [SerializeField] private Button reverse, back;
        private Action onBack;
        public bool IsOpen => panel.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LoadDirection() => InvertQE = PlayerPrefs.GetInt(Invert, 1) != 0;

        private void Start()
        {
            bgm.SetValueWithoutNotify(PlayerPrefs.GetInt(Music, 100));
            se.SetValueWithoutNotify(PlayerPrefs.GetInt(Effects, 100));
            Apply();
            bgm.onValueChanged.AddListener(_ => Change());
            se.onValueChanged.AddListener(_ => Change());
            reverse.onClick.AddListener(() =>
            {
                InvertQE = !InvertQE;
                Change();
            });
            back.onClick.AddListener(Close);
        }

        public void Open(Action returnToMenu)
        {
            onBack = returnToMenu;
            panel.SetActive(true);
            menu.ShowControls(0, bgm, se, reverse, back);
        }

        public void Close()
        {
            if (!IsOpen) return;
            PlayerPrefs.Save();
            panel.SetActive(false);
            onBack?.Invoke();
            onBack = null;
        }

        private void Change()
        {
            PlayerPrefs.SetInt(Music, (int)bgm.value);
            PlayerPrefs.SetInt(Effects, (int)se.value);
            PlayerPrefs.SetInt(Invert, InvertQE ? 1 : 0);
            Apply();
        }

        private void Apply()
        {
            GroupPlayback.SetVolumes(mixer, (int)bgm.value, (int)se.value);
            musicLevel.text = $"{bgm.value:0}%";
            effectLevel.text = $"{se.value:0}%";
            direction.text = InvertQE ? "Q / E 反転　 ON" : "Q / E 反転　 OFF";
        }
    }
}
