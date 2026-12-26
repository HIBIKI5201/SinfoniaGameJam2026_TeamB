using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>本編のライフ表示直下に、現在の連続撃破数・報酬倍率・残り時間を表示する。</summary>
    public sealed class ComboHud : MonoBehaviour
    {
        private ComboManager combo;
        private RectTransform panel;
        private TMP_Text count, rate;
        private Image gauge;
        private int previousCount = -1;
        private float previousRate = -1f;

        public void Bind(ComboManager source)
        {
            combo = source;
            if (panel) return;

            Transform hud = null;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "Canvas" && (hud = root.transform.Find("HUD"))) break;
            }
            if (!hud) return;
            var life = hud.Find("LifeText Panel") as RectTransform;
            var soul = hud.Find("Soul Text");
            if (!life || !soul || !soul.TryGetComponent(out TMP_Text template)) return;

            panel = Instantiate(life, hud);
            panel.name = "ComboPanel";
            panel.gameObject.SetActive(false);
            panel.anchoredPosition = life.anchoredPosition - new Vector2(0, life.sizeDelta.y + 12);
            panel.GetComponent<Image>().color = new Color32(11, 18, 35, 182);

            var gold = new Color32(255, 219, 133, 255);
            count = Label("ComboCount", template.font, 26, 46, 40, new Color32(255, 250, 230, 255));
            rate = Label("ComboRate", template.font, -14, 34, 28, gold);
            var track = Bar("ComboTrack", panel, new Color32(255, 239, 190, 55));
            track.rectTransform.anchoredPosition = new Vector2(0, -40);
            track.rectTransform.sizeDelta = new Vector2(224, 7);
            gauge = Bar("ComboGauge", track.transform, gold);
            gauge.type = Image.Type.Filled;
            gauge.fillMethod = Image.FillMethod.Horizontal;
            gauge.rectTransform.anchorMin = Vector2.zero;
            gauge.rectTransform.anchorMax = Vector2.one;
            gauge.rectTransform.sizeDelta = Vector2.zero;
        }

        private TMP_Text Label(string label, TMP_FontAsset font, float y, float height, float size, Color color)
        {
            var text = new GameObject(label, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(panel, false);
            text.rectTransform.anchoredPosition = new Vector2(0, y);
            text.rectTransform.sizeDelta = new Vector2(246, height);
            text.raycastTarget = false;
            text.font = font;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.fontSizeMax = text.fontSize = size;
            text.fontSizeMin = size * 0.72f;
            text.enableAutoSizing = true;
            text.color = color;
            return text;
        }

        private static Image Bar(string label, Transform parent, Color color)
        {
            var image = new GameObject(label, typeof(RectTransform)).AddComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        private void LateUpdate()
        {
            if (!panel) return;
            bool visible = combo && combo.ComboCount >= combo.HudThreshold && combo.ComboCount > 0;
            if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
            if (!visible) return;

            if (previousCount != combo.ComboCount)
            {
                previousCount = combo.ComboCount;
                count.text = $"{previousCount} COMBO";
            }
            if (previousRate != combo.Multiplier)
            {
                previousRate = combo.Multiplier;
                rate.text = "SOUL ×" + previousRate.ToString("0.0", CultureInfo.InvariantCulture);
            }
            float remaining = Mathf.Clamp01(1f - combo.ComboTimer / Mathf.Max(0.001f, combo.ComboMaxTimer));
            gauge.fillAmount = remaining;
            // Sprite なしの Image は塗りつぶし量が反映されないので右端も合わせる。
            gauge.rectTransform.anchorMax = new Vector2(remaining, 1f);
        }

        private void OnDisable()
        {
            if (panel) panel.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (panel) Destroy(panel.gameObject);
        }
    }
}
