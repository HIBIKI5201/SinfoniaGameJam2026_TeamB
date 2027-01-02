using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>
    /// Web版を起動したときに1回だけ出す、黒い画面とカンテラ。
    /// ブラウザーはクリックされるまで音を出さないので、ここでクリックしてもらい、そこからタイトルの曲を始める。
    /// カンテラはタイトルと同じ場所に置くので、黒が消えるとそのままタイトルになる。
    /// </summary>
    public sealed class WebStartScreen : MonoBehaviour
    {
        private const float LightSeconds = 0.9f;
        private const float FadeSeconds = 0.8f;
        private static readonly Color Unlit = new Color(0.20f, 0.22f, 0.30f);
        private static readonly Color Ivory = new Color32(255, 247, 220, 255);

        private static bool _shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => _shown = false;

        /// <summary>この起動で、まだ出していないか。タイトルへ戻ったときはfalse。</summary>
        public static bool IsNeeded => WebPage.IsWeb && !_shown;

        private Image _black, _lantern, _titleLantern;
        private TMP_Text _label;
        private MenuNavigation _menu;
        private GameAudioController _music;

        /// <summary>タイトルのStartから呼ぶ。タイトルの曲はGameAudioControllerのStart（順番900）で始まるので、その前に止められる。</summary>
        public static void Show(Image titleLantern, TMP_FontAsset font, MenuNavigation menu)
        {
            _shown = true;
            var root = new GameObject("Web start screen", typeof(RectTransform));
            root.transform.SetParent(titleLantern.canvas.rootCanvas.transform, false);
            root.transform.SetAsLastSibling();
            root.AddComponent<WebStartScreen>().Build(titleLantern, font, menu);
        }

        private void Build(Image titleLantern, TMP_FontAsset font, MenuNavigation menu)
        {
            _titleLantern = titleLantern;
            _menu = menu;
            Stretch((RectTransform)transform);

            // 黒い画像がクリックを受け止めるので、後ろのボタンは押されない。
            _black = gameObject.AddComponent<Image>();
            _black.color = Color.black;

            _lantern = Instantiate(titleLantern, transform);
            var rect = _lantern.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = titleLantern.rectTransform.rect.size;
            rect.position = titleLantern.rectTransform.position;
            _lantern.color = Unlit;

            _label = new GameObject("Message", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            _label.rectTransform.SetParent(transform, false);
            _label.rectTransform.sizeDelta = new Vector2(1200, 100);
            _label.rectTransform.anchoredPosition = new Vector2(0, -20);
            _label.font = font;
            _label.fontSize = 44;
            _label.alignment = TextAlignmentOptions.Center;
            _label.raycastTarget = false;
            _label.text = "クリックして灯をともす";

            // キーで後ろのボタンが決定されないよう、終わるまで止めておく。
            _menu.enabled = false;
            _music = FindFirstObjectByType<GameAudioController>();
            if (_music)
            {
                _music.enabled = false;
                // 待っている間に曲を読み込み、クリックしてすぐ鳴るようにする。
                if (_music.Settings.Title && _music.Settings.Title.FixedClip) _music.Settings.Title.FixedClip.LoadAudioData();
            }
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            while (Pointer.current == null || !Pointer.current.press.wasPressedThisFrame)
            {
                // 文字だけをゆっくり明滅させる。
                SetLabel(0.65f + 0.35f * Mathf.Cos(Time.unscaledTime * 2.2f));
                yield return null;
            }

            for (float time = 0f; time < LightSeconds; time += Time.unscaledDeltaTime)
            {
                float t = time / LightSeconds;
                _lantern.color = Color.Lerp(Unlit, Color.white, Mathf.SmoothStep(0f, 1f, t));
                SetLabel(1f - t);
                yield return null;
            }
            _lantern.color = Color.white;
            SetLabel(0f);
            // ブラウザーの音は、クリックの少し後に使えるようになる。その前に曲を始めると途中から鳴るので、灯がともってから始める。
            if (_music) _music.enabled = true;
            for (float time = 0f; time < FadeSeconds; time += Time.unscaledDeltaTime)
            {
                _black.color = new Color(0f, 0f, 0f, 1f - time / FadeSeconds);
                yield return null;
            }
            _menu.enabled = true;
            Destroy(gameObject);
        }

        // 炎のコマはタイトルのカンテラに合わせる。ともすまでは同じ絵を暗く見せる。
        private void LateUpdate()
        {
            if (_lantern.color != Unlit) _lantern.sprite = _titleLantern.sprite;
        }

        private void SetLabel(float alpha) => _label.color = new Color(Ivory.r, Ivory.g, Ivory.b, alpha);

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
