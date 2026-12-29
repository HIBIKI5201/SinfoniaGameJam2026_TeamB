using TMPro;
using UnityEngine;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>第8で使う本編相当の表示。ライフ、スコア、コンボ、契約をまとめて出し入れする。</summary>
    public sealed class TrialMainHud : MonoBehaviour
    {
        [SerializeField, Tooltip("ライフとスコア。操作中だけ表示する")] private GameObject[] _parts;
        [SerializeField, Tooltip("操作中は契約の表示と入れ替える、上中央の試練名")] private GameObject _stageName;
        [SerializeField] private TrialContractHud _contract;
        [SerializeField] private LifeUI _life;
        [SerializeField] private ComboHud _combo;
        [SerializeField] private ScoreManager _score;
        [SerializeField] private TMP_Text _scoreText;

        private int _shown = -1;

        /// <summary>プレイヤーの状態とつなぐ。TrialSession.Begin の後に呼ぶ。何度呼んでもよい。</summary>
        public void Bind(PlayerShooter player)
        {
            _life.Bind(player.GetComponent<PlayerLastStand>());
            _combo.Bind(player.GetComponent<ComboManager>());
        }

        /// <summary>操作中の表示。試練名は、契約ゲージに場所をゆずる。</summary>
        public void Show(bool visible)
        {
            foreach (var part in _parts) part.SetActive(visible);
            _combo.enabled = visible;
            _contract.Show(visible);
            _stageName.SetActive(!visible);
        }

        /// <summary>試練名も含めて全部消す。任命から後で使う。</summary>
        public void Hide()
        {
            foreach (var part in _parts) part.SetActive(false);
            _combo.enabled = false;
            _contract.Show(false);
            _stageName.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_shown == _score.TotalScore) return;
            _shown = _score.TotalScore;
            _scoreText.text = $"スコア　{_shown:#,0}";
        }
    }
}
