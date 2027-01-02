using TMPro;
using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 契約の表示。本編（TimerUI）と第7・第8試練（TrialContractHud）で同じものを使う。
    /// いつもは上中央に刻限と所持ソウルを出す。神の目の間だけ、所持ソウルの行にノルマを並べ、
    /// その下に残り契約と達成状況、右上に総合スコアを出す。
    /// 数値は毎フレーム受け取るだけで、契約の判定はしない。
    /// </summary>
    public sealed class ContractHud : MonoBehaviour
    {
        /// <summary>表示する内容。</summary>
        public struct Values
        {
            public int Have, Need;
            /// <summary>残りの契約回数。</summary>
            public int Left;
            public string Clock;
            public Color ClockColor;
            /// <summary>空なら、所持と必要の差から「あと」「達成」を作る。</summary>
            public string State;
            /// <summary>奉納の演出中か。神の目を使っていなくても数値を出す。</summary>
            public bool Paying;
            /// <summary>一番下に出す一言。空なら出さない。第7だけで使う。</summary>
            public string Note;
            /// <summary>神の目の間に総合スコアも出すか。</summary>
            public bool HasScore;
        }

        public static readonly Color Gold = new Color32(255, 210, 95, 255);
        public static readonly Color Water = new Color32(105, 215, 255, 255);
        private static readonly Color Red = new Color32(255, 100, 107, 255);

        private const float GoldSeconds = 10f, RedSeconds = 5f;
        // 大きさ（1920×1080基準）
        private const float Margin = 24f; // 画面の右端との間
        private const float ClockWidth = 420f;
        private const float DetailsTop = SoulPlate.Bottom, DetailsHeight = 120f;

        private HudPlate _clockPlate, _details, _score, _note;
        private SoulPlate _souls;
        private LampSoulLevel _level;
        private DivineEyeController _eye;

        /// <summary>HUDの中に作る。書体は、HUDにもとからある「TimerText」に合わせる。</summary>
        public static ContractHud Create(Transform hud, SoulManager souls)
        {
            var font = hud.Find("TimerText").GetComponent<TMP_Text>().font;
            var view = new GameObject("Contract View", typeof(RectTransform)).AddComponent<ContractHud>();
            var area = (RectTransform)view.transform;
            area.SetParent(hud, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.sizeDelta = Vector2.zero;
            view.Build(font, souls);
            return view;
        }

        /// <summary>契約の刻限の色。足りないときだけ、残り10秒で金、5秒で赤。足りていれば金のまま。</summary>
        public static Color ClockColor(float seconds, bool achieved)
        {
            // 画面の数字と同じ、切り上げた秒で比べる。
            int left = Mathf.CeilToInt(seconds);
            if (left > GoldSeconds) return Color.white;
            return left <= RedSeconds && !achieved ? Red : Gold;
        }

        public static string ClockText(float seconds)
        {
            int left = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"刻限　{left / 60:00}:{left % 60:00}";
        }

        /// <summary>試練名の札と刻限を、1段目の中央に横に並べる。</summary>
        public void PlaceClockBeside(RectTransform stageName)
        {
            stageName.anchoredPosition = new Vector2(-stageName.sizeDelta.x * 0.5f, stageName.anchoredPosition.y);
            _clockPlate.Rect.anchoredPosition = new Vector2(ClockWidth * 0.5f, -HudPlate.Top);
        }

        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            if (!visible && _level) _level.Hide();
        }

        public void Show(Values values)
        {
            bool achieved = values.Have >= values.Need;
            _clockPlate.Text.text = values.Clock;
            _clockPlate.Text.color = values.ClockColor;

            // プレイヤーは地形と一緒に後から作られるので、見つかるまで探す。
            if (!_eye) _eye = FindFirstObjectByType<DivineEyeController>();
            bool looking = _eye && _eye.IsDivineEyeActive;
            bool details = looking || values.Paying;
            _souls.Show(values.Have, details ? values.Need : 0, values.Paying);

            _details.gameObject.SetActive(details);
            if (details)
            {
                bool custom = !string.IsNullOrEmpty(values.State);
                string state = custom ? values.State : StateText(values.Have - values.Need);
                string color = ColorUtility.ToHtmlStringRGB(achieved || custom ? Gold : Water);
                _details.Text.text = $"残り契約　{values.Left}回\n<color=#{color}>{state}</color>";
            }

            bool score = looking && values.HasScore && ScoreManager.Instance;
            _score.gameObject.SetActive(score);
            if (score) _score.Text.text = $"総合スコア　{ScoreManager.Instance.TotalScore:#,0}";

            bool note = !string.IsNullOrEmpty(values.Note);
            _note.gameObject.SetActive(note);
            if (note)
            {
                float y = details ? DetailsTop + DetailsHeight : SoulPlate.Bottom;
                _note.Rect.anchoredPosition = new Vector2(0f, -y);
                _note.Text.text = values.Note;
            }

            if (!_level) _level = LampSoulLevel.Create();
            if (_level) _level.Set(values.Have, values.Need);
        }

        /// <summary>ボス戦の表示。刻限とノルマはなく、所持ソウルを上中央に出す。神の目の間だけ、経過時間を並べる。</summary>
        public void ShowBoss(int have, float seconds)
        {
            _clockPlate.gameObject.SetActive(false);
            _details.gameObject.SetActive(false);
            _score.gameObject.SetActive(false);
            _note.gameObject.SetActive(false);
            if (_level) _level.Hide();
            if (!_eye) _eye = FindFirstObjectByType<DivineEyeController>();
            int time = Mathf.FloorToInt(seconds);
            string tail = _eye && _eye.IsDivineEyeActive ? $"　経過：{time / 60:00}:{time % 60:00}" : "";
            _souls.Show(have, 0, false, tail);
            ((RectTransform)_souls.transform).anchoredPosition = new Vector2(0f, -HudPlate.Top);
        }

        private static string StateText(int rest)
        {
            if (rest < 0) return $"あと {-rest:#,0}";
            return rest == 0 ? "達成" : $"達成　余り {rest:#,0}";
        }

        // ---- 組み立て ----

        private void Build(TMP_FontAsset font, SoulManager souls)
        {
            var top = new Vector2(0.5f, 1f);
            _clockPlate = HudPlate.Create(transform, "Clock", font, top,
                new Vector2(0f, -HudPlate.Top), new Vector2(ClockWidth, HudPlate.RowHeight), 34f);
            _souls = SoulPlate.Create(transform, font, souls);
            _details = HudPlate.Create(transform, "Details", font, top,
                new Vector2(0f, -DetailsTop), new Vector2(420f, DetailsHeight), 30f);
            _score = HudPlate.Create(transform, "Total Score", font, Vector2.one,
                new Vector2(-Margin, -HudPlate.Top), new Vector2(430f, HudPlate.RowHeight), 30f);
            _note = HudPlate.Create(transform, "Note", font, top, Vector2.zero, new Vector2(660f, HudPlate.RowHeight), 28f);
            _details.Text.lineSpacing = 20f; // 本編の明朝体は行の間が狭い

            _details.gameObject.SetActive(false);
            _score.gameObject.SetActive(false);
            _note.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_level) Destroy(_level.gameObject);
        }
    }
}
