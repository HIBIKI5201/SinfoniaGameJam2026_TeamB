using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 契約ゲージ。所持と必要なソウル、過不足、残り時間を画面上部に出す。第7と第8で同じものを使う。
    /// 数値は TrialSession.Contract から読むだけで、契約の判定はしない。
    /// </summary>
    [DefaultExecutionOrder(470)] // TrialSessionと進行の後
    public sealed class TrialContractHud : MonoBehaviour
    {
        [SerializeField] private TrialSession _session;
        [SerializeField] private SoulManager _souls;
        [SerializeField] private GameObject _panel;
        [SerializeField, Tooltip("Image Typeは Filled（Horizontal）")] private Image _fill;
        [SerializeField] private TMP_Text _amount, _state, _time;
        [SerializeField, Tooltip("過不足の文字の下に敷く板")] private GameObject _statePlate;
        [SerializeField, Tooltip("ゲージの下の一言。第7だけで使う")] private GameObject _notePlate;
        [SerializeField] private TMP_Text _note;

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

        private int _last, _beforePay; // 直前の所持数と、奉納する直前の所持数
        private int _shown;
        private bool _gathered, _counted;

        private void Awake()
        {
            _session.Noticed += OnNotice;
            _souls.OnSoulAcquired += OnGathered;
            _souls.OnSoulChanged += OnSoulChanged;
            Show(false);
        }

        public void Show(bool visible) => _panel.SetActive(visible);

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

            _amount.text = $"所持 {_shown:#,0}／必要 {contract.Need:#,0}";
            _fill.fillAmount = Mathf.Clamp01((float)_shown / contract.Need);
            if (contract.Paid) Draw(_countColor, "奉納", "契約成立", "");
            else if (_session.Stage.IsPractice) DrawPractice(contract);
            else Draw(_countColor, StateText(contract), $"刻限 {ClockText(contract.Remaining)}", "");
        }

        // 第7。初めから300あっても、魂を集めるまでは「達成」と見せない。
        private void DrawPractice(TrialContract contract)
        {
            string left = $"{contract.Remaining:0.0}秒";
            if (contract.Counting) Draw(_countColor, StateText(contract), $"奉納まで {left}", "");
            else if (_counted) Draw(_stopColor, StateText(contract), $"停止中 残り{left}", _stoppedNote);
            else
            {
                string state = contract.Have < contract.Need ? StateText(contract) : "";
                Draw(_waitColor, state, "刻限 待機中", _gathered ? "" : _gatherNote);
            }
        }

        private static string StateText(TrialContract contract)
        {
            int rest = contract.Have - contract.Need;
            if (rest < 0) return $"あと {-rest:#,0}";
            return rest == 0 ? "達成" : $"達成　余り {rest:#,0}";
        }

        private static string ClockText(float seconds)
        {
            int left = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"{left / 60}:{left % 60:00}";
        }

        private void Draw(Color color, string state, string time, string note)
        {
            _fill.color = _time.color = color;
            _statePlate.SetActive(state.Length > 0);
            _state.text = state;
            _time.text = time;
            _notePlate.SetActive(note.Length > 0);
            _note.text = note;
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
