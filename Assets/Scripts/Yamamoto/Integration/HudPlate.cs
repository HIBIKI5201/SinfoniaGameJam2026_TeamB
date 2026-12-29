using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 画面の上に出す、濃紺地と金縁の札。見た目は Resources/HudPlate.prefab にあり、試練名の札と同じ絵を使う。
    /// 刻限、所持ソウル、契約の詳細、スコアは、本編も試練もこの札で作る。
    /// </summary>
    public sealed class HudPlate : MonoBehaviour
    {
        /// <summary>1段目（刻限や試練名）の上端と、1段の高さ（1920×1080基準）。絵の縁の外に余白があるので、段はすき間なしで並べる。</summary>
        public const float Top = 14f, RowHeight = 72f;

        [SerializeField] private TMP_Text _text;

        public TMP_Text Text => _text;
        public RectTransform Rect => (RectTransform)transform;

        /// <param name="corner">画面のどこを基準にするか。(0.5, 1)で上中央、(1, 1)で右上。</param>
        public static HudPlate Create(Transform hud, string label, TMP_FontAsset font, Vector2 corner,
            Vector2 position, Vector2 size, float fontSize)
        {
            var plate = Instantiate(Resources.Load<HudPlate>("HudPlate"), hud, false);
            plate.name = label;
            plate.Rect.anchorMin = plate.Rect.anchorMax = plate.Rect.pivot = corner;
            plate.Rect.anchoredPosition = position;
            plate.Rect.sizeDelta = size;
            plate._text.font = font;
            plate._text.fontSize = fontSize;
            return plate;
        }

        public void SetWidth(float width) => Rect.sizeDelta = new Vector2(width, Rect.sizeDelta.y);
    }
}
