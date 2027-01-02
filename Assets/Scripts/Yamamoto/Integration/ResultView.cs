using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 本編リザルトの画面。ResultDataの内容を並べるだけで、記録の登録はしない。
    /// 画面は Resources/ResultView.prefab。ボタンの移動先はResultUIが決める。
    /// </summary>
    public sealed class ResultView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _heading, _message;
        [SerializeField] private TMP_Text _difficulty, _score, _time, _contracts, _rank;
        [SerializeField, Tooltip("ランキングに入ったときだけ見せる行")] private GameObject _rankRow;
        [SerializeField, Tooltip("自己ベストを更新したときだけ見せる行")] private GameObject _bestRow;
        [SerializeField, Tooltip("クリアのときだけ見せる金色の粒子")] private GameObject _sparks;
        [SerializeField] private RectTransform _board;
        [SerializeField] private Button _retry, _title;
        [SerializeField, Tooltip("ボスと戦ったときだけ、羊皮紙の代わりに見せる")] private BossResultBoard _bossBoard;

        [Header("見出しの色")]
        [SerializeField] private Color _clearColor = new Color32(255, 222, 147, 255);
        [SerializeField] private Color _defeatColor = new Color32(206, 212, 226, 255);

        [Header("羊皮紙の高さ")]
        [SerializeField] private float _plainHeight = 340;
        [SerializeField] private float _rankHeight = 402;
        [SerializeField] private float _bestHeight = 464;

        public Button Retry => _retry;
        public Button Title => _title;
        public BossResultBoard BossBoard => _bossBoard;

        public void Show()
        {
            _heading.text = ResultData.IsClear ? "GAME CLEAR!" : "GAME OVER";
            _heading.color = ResultData.IsClear ? _clearColor : _defeatColor;
            _message.text = Message();
            _sparks.SetActive(ResultData.IsClear);

            int seconds = Mathf.FloorToInt(ResultData.ElapsedTime);
            _difficulty.text = ResultData.Difficulty.ToString().ToUpperInvariant();
            _score.text = ResultData.TotalScore.ToString("#,0");
            _time.text = $"{seconds / 60:00}:{seconds % 60:00}";
            _contracts.text = $"{ResultData.ContractSuccessCount} / {ResultData.RequiredContracts}";

            bool ranked = ResultData.Rank > 0;
            bool best = ranked && ResultData.IsNewRecord;
            _rank.text = $"第{ResultData.Rank}位";
            _rankRow.SetActive(ranked);
            _bestRow.SetActive(best);
            float height = best ? _bestHeight : ranked ? _rankHeight : _plainHeight;
            _board.sizeDelta = new Vector2(_board.sizeDelta.x, height);

            bool boss = ResultData.Boss != null;
            _board.gameObject.SetActive(!boss);
            _bossBoard.gameObject.SetActive(boss);
            if (boss) _bossBoard.Show();
        }

        // 1行目は結果、2行目は次に向けた一言。
        private static string Message()
        {
            if (ResultData.Boss != null)
                return ResultData.Boss.IsSlain
                    ? TwoLines("救済完了", "契約を果たし、囚われた魂を救いました")
                    : TwoLines("契約完了", "契約を果たし、無事に帰還しました");
            if (ResultData.IsClear) return "すべての契約を果たしました";
            switch (ResultData.Reason)
            {
                case DefeatReason.Life:
                    return TwoLines("力尽きてしまいました", "敵の攻撃を避けながら進みましょう");
                case DefeatReason.Miasma:
                    return TwoLines("瘴気に飲み込まれました", "カンテラの光から離れすぎないようにしましょう");
                case DefeatReason.Contract:
                    return TwoLines("契約を果たせませんでした", $"あと{ResultData.Shortage:#,0}ソウルでした");
                default:
                    return "";
            }
        }

        private static string TwoLines(string result, string advice) => $"{result}\n<size=80%>{advice}</size>";
    }
}
