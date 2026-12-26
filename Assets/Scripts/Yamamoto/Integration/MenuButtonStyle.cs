using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    // シーンの Button とクリック範囲はそのまま、開いたメニューの表示だけを差し替える。
    internal sealed class MenuButtonStyle
    {
        private readonly Sprite normal = Resources.Load<Sprite>("CanteraUI/004");
        private readonly Sprite focus = Resources.Load<Sprite>("CanteraUI/001_hover");
        private readonly Sprite press = Resources.Load<Sprite>("CanteraUI/001_click");
        private readonly Dictionary<Button, Image> cards = new Dictionary<Button, Image>();
        private static readonly Color Ivory = new Color32(255, 247, 220, 255);

        public void Apply(Selectable[] items)
        {
            // ローカル素材を入れていない環境では元の色とレイアウトを使う。
            if (!normal || !focus || !press)
            {
                // マウスもキーも Select に合流するため、以前の選択色を残さない。
                foreach (var item in items)
                {
                    if (!(item is Button button) || !button.image) continue;
                    var colors = button.colors;
                    colors.fadeDuration = 0f;
                    colors.highlightedColor = colors.normalColor;
                    button.colors = colors;
                }
                return;
            }
            foreach (var item in items)
            {
                if (!(item is Button button) || !button.image) continue;
                if (button.image.sprite != normal)
                {
                    var label = button.GetComponentInChildren<TMP_Text>();
                    if (!label || button.image.sprite) continue;
                    button.transition = Selectable.Transition.SpriteSwap;
                    button.image.CrossFadeColor(Color.white, 0, true, true);
                    if (button.transform.Find("Values")) PrepareCard(button);
                    else label.alignment = TextAlignmentOptions.Midline;

                    var image = button.image;
                    image.sprite = normal;
                    image.type = Image.Type.Sliced;
                    // 左右の飾りを高さと同じ比率で縮小し、中央だけを横に伸ばす。
                    image.pixelsPerUnitMultiplier = normal.rect.height / image.rectTransform.rect.height;
                    // マウスも MenuNavigation.Select に合流する。カーソルを残して
                    // キーで移動した時、Highlighted と Selected を同時に光らせない。
                    button.spriteState = new SpriteState { selectedSprite = focus, pressedSprite = press };
                }
                // 「前へ」「次へ」の操作可否はページをめくるたび変わる。
                bool enabled = button.IsInteractable();
                button.image.color = enabled ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.8f);
                if (!cards.ContainsKey(button))
                    button.GetComponentInChildren<TMP_Text>().color = enabled ? Ivory : new Color32(152, 151, 146, 255);
            }
        }

        // 縦長の難易度カードは説明・数値を下段に残し、見出しだけに装飾を使う。
        private void PrepareCard(Button button)
        {
            cards.Add(button, button.image);
            var root = button.transform;
            var header = new GameObject("Header", typeof(RectTransform)).AddComponent<Image>();
            header.gameObject.layer = button.gameObject.layer;
            header.raycastTarget = false;
            header.rectTransform.SetParent(root, false);
            header.rectTransform.SetAsFirstSibling();
            header.rectTransform.sizeDelta = new Vector2(516, 116);
            header.rectTransform.anchoredPosition = new Vector2(0, 165);
            button.targetGraphic = header;

            var title = root.Find("Label").GetComponent<TMP_Text>();
            title.rectTransform.anchoredPosition = header.rectTransform.anchoredPosition;
            title.alignment = TextAlignmentOptions.Midline;
            title.color = Ivory;
            var description = root.Find("Description").GetComponent<TMP_Text>();
            description.rectTransform.anchoredPosition = new Vector2(0, 68);
            description.color = new Color32(245, 216, 164, 255);
            root.Find("Values").GetComponent<TMP_Text>().color = Ivory;
            root.Find("Rule").GetComponent<Image>().color = new Color32(231, 188, 128, 155);
        }

        public void HighlightCard(Selectable selected)
        {
            foreach (var card in cards)
                card.Value.color = card.Key == selected ? new Color32(69, 48, 38, 255) : new Color32(22, 39, 56, 255);
        }
    }
}
