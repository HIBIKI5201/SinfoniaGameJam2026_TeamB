using System;
using UnityEngine;
using UnityEngine.Audio;
using Yamamoto.AudioTools;

namespace Yamamoto.Integration
{
    // タイトルとポーズから同じ操作で開く。シーン切り替え時は保存値から復元する。
    // 画面は Resources/OptionsPanel.prefab を使うので、どのシーンでも同じものが出る。
    public sealed class GameOptions : MonoBehaviour
    {
        private const string Music = "Cantera.BGM";
        private const string Effects = "Cantera.SE";
        private const string Invert = "Cantera.InvertQE";
        private const string RouteKeys = "Cantera.RouteKeys";
        private const string ReserveTurns = "Cantera.ReserveTurn";
        /// <summary>重力方向の操作反転。初期はOFF。</summary>
        public static bool InvertQE { get; private set; }
        /// <summary>進路変更キー表示（WASD）。初期はON。</summary>
        public static bool ShowRouteKeys { get; private set; } = true;
        /// <summary>神の目の中でのQ/Eによる重力変更の予約。初期はON。</summary>
        public static bool ReserveTurn { get; private set; } = true;

        [SerializeField] private AudioMixer mixer;
        [SerializeField] private MenuNavigation menu;
        [SerializeField, Tooltip("以前の画面。表示はせず、共通の画面を出す位置を決めるためにだけ使う")]
        private GameObject panel;
        private OptionsView view;
        private Action onBack;
        public bool IsOpen => view != null && view.gameObject.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LoadSwitches()
        {
            InvertQE = PlayerPrefs.GetInt(Invert, 0) != 0;
            ShowRouteKeys = PlayerPrefs.GetInt(RouteKeys, 1) != 0;
            ReserveTurn = PlayerPrefs.GetInt(ReserveTurns, 1) != 0;
        }

        /// <summary>重力方向の操作反転を切り替えて保存する。</summary>
        public static void SetInvertQE(bool invert)
        {
            InvertQE = invert;
            SaveSwitch(Invert, invert);
        }

        /// <summary>進路変更キー表示を切り替えて保存する。使用中の神の目にもすぐ反映される。</summary>
        public static void SetShowRouteKeys(bool show)
        {
            ShowRouteKeys = show;
            SaveSwitch(RouteKeys, show);
        }

        /// <summary>重力変更の予約を切り替えて保存する。通常時の重力変更には影響しない。</summary>
        public static void SetReserveTurn(bool reserve)
        {
            ReserveTurn = reserve;
            SaveSwitch(ReserveTurns, reserve);
        }

        private static void SaveSwitch(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            PlayerPrefs.Save();
        }

        // ボタンの決定音はGameAudioControllerのStart（順番900）で登録されるので、その前に画面を作る。
        private void Start()
        {
            view = Instantiate(Resources.Load<OptionsView>("OptionsPanel"), panel.transform.parent, false);
            view.transform.SetSiblingIndex(panel.transform.GetSiblingIndex() + 1);
            view.gameObject.SetActive(false);

            view.Bgm.SetValueWithoutNotify(PlayerPrefs.GetInt(Music, 100));
            view.Se.SetValueWithoutNotify(PlayerPrefs.GetInt(Effects, 100));
            Apply();
            view.Bgm.onValueChanged.AddListener(_ => ChangeVolume());
            view.Se.onValueChanged.AddListener(_ =>
            {
                ChangeVolume();
                view.RequestPreview();
            });
            view.InvertButton.onClick.AddListener(() => Switch(SetInvertQE, !InvertQE));
            view.ReserveButton.onClick.AddListener(() => Switch(SetReserveTurn, !ReserveTurn));
            view.RouteKeysButton.onClick.AddListener(() => Switch(SetShowRouteKeys, !ShowRouteKeys));
            view.Back.onClick.AddListener(Close);
            menu.KeyUsed += view.Follow;
        }

        public void Open(Action returnToMenu)
        {
            onBack = returnToMenu;
            Apply();
            view.gameObject.SetActive(true);
            view.ScrollToTop();
            menu.ShowControls(0, view.Controls);
        }

        public void Close()
        {
            if (!IsOpen) return;
            PlayerPrefs.Save();
            view.gameObject.SetActive(false);
            onBack?.Invoke();
            onBack = null;
        }

        private void ChangeVolume()
        {
            PlayerPrefs.SetInt(Music, (int)view.Bgm.value);
            PlayerPrefs.SetInt(Effects, (int)view.Se.value);
            Apply();
        }

        private void Switch(Action<bool> set, bool on)
        {
            set(on);
            Apply();
        }

        private void Apply()
        {
            GroupPlayback.SetVolumes(mixer, (int)view.Bgm.value, (int)view.Se.value);
            view.Show(InvertQE, ReserveTurn, ShowRouteKeys);
        }

        private void OnDestroy()
        {
            if (menu != null && view != null) menu.KeyUsed -= view.Follow;
        }
    }
}
