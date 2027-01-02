using TMPro;
using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 上中央の2段目に出す所持ソウル。本編（ContractHud）と第3〜8試練で同じものを使う。
    /// 数字の色は「次の1発を撃てるか」だけを表し、契約のノルマに足りないこととは関係しない。
    /// </summary>
    public sealed class SoulPlate : MonoBehaviour
    {
        /// <summary>札の下端。次の段はここから始める。</summary>
        public const float Bottom = Top + HudPlate.RowHeight;

        private const float Top = HudPlate.Top + HudPlate.RowHeight;
        private const float FontSize = 32f;
        private const float Width = 420f, WideWidth = 540f; // ノルマも並べるときは広げる
        private const float FlashSeconds = 0.3f;
        private const float GlowAlpha = 0.6f; // 強すぎると数字が読めない

        private static readonly Color Enough = Color.white;
        private static readonly Color Short = new Color32(255, 96, 100, 255);
        private static readonly Color Gained = new Color32(105, 215, 255, 255);
        private static readonly Color Spent = new Color32(255, 60, 64, 255);

        private HudPlate _plate;
        private TMP_Text _glow; // 数字の後ろのぼんやりした光
        private Material _glowMaterial;
        private SoulManager _souls;
        private PlayerShooter _player;
        private Color _flashColor;
        private float _flash; // 1で光り始め、0で消える
        private int _shown = -1;
        private bool _changed;

        public static SoulPlate Create(Transform hud, TMP_FontAsset font, SoulManager souls)
        {
            var plate = HudPlate.Create(hud, "Souls", font, new Vector2(0.5f, 1f),
                new Vector2(0f, -Top), new Vector2(Width, HudPlate.RowHeight), FontSize);
            var view = plate.gameObject.AddComponent<SoulPlate>();
            view._plate = plate;
            view._souls = souls;
            view._glowMaterial = ComboPopup.GlowMaterial(font);
            view._glow = Instantiate(plate.Text, plate.transform);
            view._glow.name = "Glow";
            view._glow.transform.SetSiblingIndex(plate.Text.transform.GetSiblingIndex());
            view._glow.fontSharedMaterial = view._glowMaterial;
            view._glow.alpha = 0f;
            souls.OnSoulChanged += view.OnSoulChanged;
            return view;
        }

        // 出し直したときは、隠れている間の増減で光らせない。
        private void OnEnable()
        {
            _shown = -1;
            _changed = false;
            _flash = 0f;
        }

        // 始めの所持数を決めたときや巻き戻したときは呼ばれないので、増減と区別できる。
        private void OnSoulChanged(int now) => _changed = true;

        /// <summary>毎フレーム呼ぶ。</summary>
        /// <param name="need">並べて出すノルマ。0なら所持数だけを出す。</param>
        /// <param name="paying">奉納で数字が減る演出の間か。</param>
        /// <param name="tail">後ろに並べる文字。ボス戦の経過時間に使う。</param>
        public void Show(int have, int need, bool paying = false, string tail = "")
        {
            if (_shown >= 0 && have != _shown && (_changed || paying))
            {
                _flash = 1f;
                _flashColor = have > _shown ? Gained : Spent;
            }
            // ポーズ中は止め、神の目で遅くなっている間は同じ速さで消す。
            else if (Time.timeScale > 0f) _flash = Mathf.Max(0f, _flash - Time.unscaledDeltaTime / FlashSeconds);
            _changed = false;
            _shown = have;

            // プレイヤーは地形と一緒に後から作られるので、見つかるまで探す。
            if (!_player) _player = FindFirstObjectByType<PlayerShooter>();
            bool canShoot = !_player || have >= _player.NextCost;
            Color color = Color.Lerp(canShoot ? Enough : Short, _flashColor, _flash);

            string title = need > 0 ? "所持：" : "所持ソウル：";
            string quota = need > 0 ? $"　ノルマ：{need:#,0}" : tail;
            _plate.SetWidth(quota != "" ? WideWidth : Width);
            _plate.Text.text = $"{title}<color=#{ColorUtility.ToHtmlStringRGB(color)}>{have:#,0}</color>{quota}";
            // 光は数字だけに付ける。位置を合わせるため、ほかの文字も透明にして並べる。
            _glow.text = $"<alpha=#00>{title}<alpha=#FF>{have:#,0}<alpha=#00>{quota}";
            _glow.color = new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flash * GlowAlpha);
        }

        private void OnDestroy()
        {
            if (_souls) _souls.OnSoulChanged -= OnSoulChanged;
            Destroy(_glowMaterial);
        }
    }
}
