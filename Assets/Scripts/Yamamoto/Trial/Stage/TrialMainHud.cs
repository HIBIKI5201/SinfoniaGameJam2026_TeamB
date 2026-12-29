using TMPro;
using UnityEngine;
using Yamamoto.Integration;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>第8で使う本編相当の表示。ライフ、コンボ、契約をまとめて出し入れする。</summary>
    public sealed class TrialMainHud : MonoBehaviour
    {
        [SerializeField, Tooltip("ライフと、もとのスコア。操作中だけ表示する")] private GameObject[] _parts;
        [SerializeField, Tooltip("上中央の試練名。操作中は刻限と横に並べる")] private GameObject _stageName;
        [SerializeField] private TrialContractHud _contract;
        [SerializeField] private LifeUI _life;
        [SerializeField] private ComboHud _combo;
        [SerializeField, Tooltip("もとのスコア。今は契約の表示が神の目の間だけ出すので、いつも隠す")] private TMP_Text _scoreText;

        /// <summary>プレイヤーの状態とつなぐ。TrialSession.Begin の後に呼ぶ。何度呼んでもよい。</summary>
        public void Bind(PlayerShooter player)
        {
            _life.Bind(player.GetComponent<PlayerLastStand>());
            _combo.Bind(player.GetComponent<ComboManager>());
        }

        /// <summary>操作中の表示。試練名は、隠さずに刻限と横に並べる。</summary>
        public void Show(bool visible)
        {
            foreach (var part in _parts) part.SetActive(visible);
            _scoreText.transform.parent.gameObject.SetActive(false);
            _combo.enabled = visible;
            _contract.Show(visible, (RectTransform)_stageName.transform);
            _stageName.SetActive(true);
        }

        /// <summary>試練名も含めて全部消す。任命から後で使う。</summary>
        public void Hide()
        {
            foreach (var part in _parts) part.SetActive(false);
            _combo.enabled = false;
            _contract.Show(false, (RectTransform)_stageName.transform);
            _stageName.SetActive(false);
        }
    }
}
