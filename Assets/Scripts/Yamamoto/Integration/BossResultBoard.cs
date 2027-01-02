using TMPro;
using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>
    /// ボスと戦った後のリザルト。左に戦いの記録、右に得点の内訳を出す。
    /// 得点は「道中 → 部位 → 討伐報酬」の順に足し、総合スコアも一緒に増える。
    /// </summary>
    public sealed class BossResultBoard : MonoBehaviour
    {
        [Header("戦いの記録")]
        [SerializeField] private TMP_Text _boss;
        [SerializeField] private TMP_Text _result, _time, _parts, _rate, _difficulty;
        [Header("得点")]
        [SerializeField] private TMP_Text _road;
        [SerializeField] private TMP_Text _partScore, _killScore, _total, _rank;
        [SerializeField, Tooltip("自己ベストを更新したときだけ見せる行")] private GameObject _best;
        [SerializeField, Min(0.01f), Tooltip("得点を足し終わるまでの秒数")] private float _countSeconds = 1.5f;

        /// <summary>得点を足している途中か。</summary>
        public bool IsCounting { get; private set; }

        private float _elapsed;

        /// <summary>記録を並べる。得点は0のまま待つ。</summary>
        public void Show()
        {
            BossRecord boss = ResultData.Boss;
            int seconds = Mathf.FloorToInt(boss.Seconds);
            _boss.text = boss.Name;
            _result.text = boss.IsSlain ? "討伐成功" : "撤退";
            _time.text = boss.IsSlain ? $"{seconds / 60:00}:{seconds % 60:00}" : "―";
            _parts.text = $"{boss.BrokenParts} / {boss.PartCount}";
            _rate.text = boss.IsSlain ? $"×{boss.TimeRate:0.00}" : "―";
            _difficulty.text = ResultData.Difficulty.ToString().ToUpperInvariant();
            Draw(0f);
        }

        public void Play()
        {
            _elapsed = 0f;
            IsCounting = true;
        }

        /// <summary>途中を飛ばして、最後の得点を見せる。</summary>
        public void Finish()
        {
            IsCounting = false;
            Draw(3f);
        }

        private void Update()
        {
            if (!IsCounting) return;
            _elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_elapsed >= _countSeconds) Finish();
            else Draw(_elapsed / _countSeconds * 3f);
        }

        // step は0から3。1増えるごとに、次の得点へ進む。
        private void Draw(float step)
        {
            BossRecord boss = ResultData.Boss;
            int road = Part(boss.RoadScore, step), parts = Part(boss.PartScore, step - 1f), kill = Part(boss.KillScore, step - 2f);
            bool over = step >= 3f;
            _road.text = road.ToString("#,0");
            _partScore.text = parts.ToString("#,0");
            _killScore.text = kill.ToString("#,0");
            _total.text = (over ? ResultData.TotalScore : Mathf.Min(road + parts + kill, ScoreManager.MaxScore)).ToString("#,0");
            _rank.text = !over ? "" : ResultData.Rank > 0 ? $"第{ResultData.Rank}位" : "圏外";
            _best.SetActive(over && ResultData.Rank > 0 && ResultData.IsNewRecord);
        }

        private static int Part(int score, float rate) => Mathf.FloorToInt(score * Mathf.Clamp01(rate));
    }
}
