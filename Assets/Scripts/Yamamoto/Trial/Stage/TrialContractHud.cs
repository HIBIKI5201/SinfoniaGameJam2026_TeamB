using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yamamoto.Integration;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第7と第8の契約の表示。見た目は本編と共通の ContractHud で、ここでは試練の状況を文字にして渡す。
    /// 数値は TrialSession.Contract から読むだけで、契約の判定はしない。
    /// </summary>
    [DefaultExecutionOrder(470)] // TrialSessionと進行の後
    public sealed class TrialContractHud : MonoBehaviour
    {
        [SerializeField] private TrialSession _session;
        [SerializeField] private SoulManager _souls;
        [SerializeField, Tooltip("もとの板。今は、出しているかどうかの印としてだけ使う")] private GameObject _panel;
        [SerializeField, Tooltip("もとの横ゲージ。今は隠す")] private Image _fill;
        [SerializeField, Tooltip("もとの文字。今は隠す")] private TMP_Text _amount, _time;
        [SerializeField, Tooltip("もとの一言。今は隠す")] private GameObject _notePlate;

        [Header("文字")]
        [SerializeField] private string _gatherNote = "まずは魂を集めよう";
        [SerializeField] private string _stoppedNote = "ソウルが足りない間は、刻限が止まる";

        [Header("色")]
        [SerializeField] private Color _waitColor = new Color(0.62f, 0.66f, 0.76f);
        [SerializeField] private Color _countColor = new Color(1f, 0.85f, 0.42f);
        [SerializeField] private Color _stopColor = new Color(1f, 0.58f, 0.36f);

        [Header("奉納で数字が減る演出（秒）")]
        [SerializeField, Min(0.01f)] private float _paySeconds = 0.9f;
        [SerializeField, Min(0f), Tooltip("必要数を納めてから、もう一度減るまで")] private float _restSeconds = 0.6f;
        [SerializeField, Min(0.01f)] private float _carrySeconds = 0.7f;

        /// <summary>奉納した後に余ったソウル。繰り越しで減る前の数。</summary>
        public int Surplus => Mathf.Max(0, _beforePay - _session.Contract.Need);

        private ContractHud _view;
        private int _last, _beforePay; // 直前の所持数と、奉納する直前の所持数
        private int _shown;
        private bool _gathered, _counted;

        private void Awake()
        {
            _session.Noticed += OnNotice;
            _souls.OnSoulAcquired += OnGathered;
            _souls.OnSoulChanged += OnSoulChanged;
            BuildView();
            _panel.SetActive(false);
            _view.SetVisible(false);
        }

        /// <param name="stageName">試練名の札。出す間は刻限と横に並べ、隠すと中央に戻す。</param>
        public void Show(bool visible, RectTransform stageName)
        {
            _panel.SetActive(visible);
            _view.SetVisible(visible);
            if (visible) _view.PlaceClockBeside(stageName);
            else stageName.anchoredPosition = new Vector2(0f, stageName.anchoredPosition.y);
        }

        // もとのゲージを隠し、同じHUDの中に共通の表示を作る。
        private void BuildView()
        {
            _panel.GetComponent<Image>().enabled = false;
            _amount.gameObject.SetActive(false);
            _time.gameObject.SetActive(false);
            _fill.transform.parent.gameObject.SetActive(false);
            _notePlate.SetActive(false);
            _view = ContractHud.Create(_panel.transform.parent.parent, _souls);
        }

        private void OnNotice(TrialNotice notice)
        {
            if (notice.Kind == TrialNoticeKind.StageStarted || notice.Kind == TrialNoticeKind.Rewound)
            {
                _last = _beforePay = _souls.CurrentSoul;
                _gathered = _counted = false;
            }
            else if (notice.Kind == TrialNoticeKind.CountdownStarted) _counted = true;
            // 演出が始まるまで、奉納する前の数を見せておく。
            else if (notice.Kind == TrialNoticeKind.ContractPaid) _shown = _beforePay;
        }

        private void OnGathered(int amount) => _gathered = true;

        // 奉納では1回だけ呼ばれるので、そのときの1つ前が奉納する直前の数になる。
        private void OnSoulChanged(int now)
        {
            _beforePay = _last;
            _last = now;
        }

        /// <summary>奉納で数字が減る様子を見せる。余りがあるときだけ、繰り越す分までもう一度減る。</summary>
        public IEnumerator ShowPayment()
        {
            int surplus = Surplus;
            yield return Count(_beforePay, surplus, _paySeconds);
            if (surplus == 0) yield break;
            yield return new WaitForSeconds(_restSeconds);
            yield return Count(surplus, _souls.CurrentSoul, _carrySeconds);
        }

        private IEnumerator Count(int from, int to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _shown = Mathf.RoundToInt(Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            _shown = to;
        }

        private void LateUpdate()
        {
            var contract = _session.Contract;
            if (!_panel.activeInHierarchy || contract == null || contract.Need <= 0) return;
            if (!contract.Paid) _shown = contract.Have;

            if (contract.Paid) Draw(contract, _countColor, "契約成立", "", "奉納");
            else if (_session.Stage.IsPractice) DrawPractice(contract);
            else
            {
                Color color = ContractHud.ClockColor(contract.Remaining, contract.Have >= contract.Need);
                Draw(contract, color, ContractHud.ClockText(contract.Remaining), "");
            }
        }

        // 第7。初めから300あっても、魂を集めるまでは刻限を数えない。
        private void DrawPractice(TrialContract contract)
        {
            string left = $"{contract.Remaining:0.0}秒";
            if (contract.Counting) Draw(contract, _countColor, $"奉納まで　{left}", "");
            else if (_counted) Draw(contract, _stopColor, $"停止中　残り{left}", _stoppedNote);
            else Draw(contract, _waitColor, "刻限　待機中", _gathered ? "" : _gatherNote);
        }

        private void Draw(TrialContract contract, Color color, string clock, string note, string state = null)
        {
            _view.Show(new ContractHud.Values
            {
                Have = _shown,
                Need = contract.Need,
                Left = contract.Paid ? 0 : 1, // 試練の契約は1回だけ
                Clock = clock,
                ClockColor = color,
                State = state,
                Paying = contract.Paid, // 奉納で数字が減る様子を見せる
                Note = note,
                HasScore = !_session.Stage.IsPractice
            });
        }

        private void OnDestroy()
        {
            if (_session != null) _session.Noticed -= OnNotice;
            if (_souls == null) return;
            _souls.OnSoulAcquired -= OnGathered;
            _souls.OnSoulChanged -= OnSoulChanged;
        }
    }
}
