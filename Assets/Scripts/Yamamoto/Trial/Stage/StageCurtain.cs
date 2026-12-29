using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Trial
{
    /// <summary>画面全体の暗転と夢の枠、開始時の「第1試練｜はじめの一歩」。</summary>
    public sealed class StageCurtain : MonoBehaviour
    {
        [SerializeField] private Image _black;
        [SerializeField] private TMP_Text _title;
        [SerializeField, Tooltip("夢の中を表す枠。動かさない")] private Image _dream;
        [SerializeField, Range(0f, 1f), Tooltip("導入中の夢の枠の濃さ")] private float _dreamAlpha = 0.4f;

        /// <summary>trueの間は、暗転と文字の動きを止める。</summary>
        public bool Paused { get; set; }

        private void Awake() => Close();

        /// <summary>すぐに真っ暗にする。明けたときに夢の枠が見えるようにしておく。</summary>
        public void Close()
        {
            SetBlack(1f);
            SetDream(_dreamAlpha);
            _title.alpha = 0f;
        }

        /// <summary>夢の枠を消す。</summary>
        public IEnumerator FadeDream(float seconds)
        {
            float from = _dream.color.a;
            for (float t = 0f; t < 1f; t += Step(seconds))
            {
                SetDream(Mathf.Lerp(from, 0f, t));
                yield return null;
            }
            SetDream(0f);
        }

        /// <summary>ポーズ画面を開いている間は、題名を隠す。</summary>
        public void ShowTitle(bool visible) => _title.enabled = visible;

        public IEnumerator FadeTitle(float to, float seconds)
        {
            float from = _title.alpha;
            for (float t = 0f; t < 1f; t += Step(seconds))
            {
                _title.alpha = Mathf.Lerp(from, to, t);
                yield return null;
            }
            _title.alpha = to;
        }

        public IEnumerator FadeBlack(float to, float seconds)
        {
            float from = _black.color.a;
            for (float t = 0f; t < 1f; t += Step(seconds))
            {
                SetBlack(Mathf.Lerp(from, to, t));
                yield return null;
            }
            SetBlack(to);
        }

        public IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < 1f; t += Step(seconds)) yield return null;
        }

        private float Step(float seconds) =>
            Paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.1f) / Mathf.Max(0.01f, seconds);

        private void SetDream(float alpha)
        {
            _dream.color = new Color(1f, 1f, 1f, alpha);
            _dream.enabled = alpha > 0f;
        }

        private void SetBlack(float alpha)
        {
            _black.color = new Color(0f, 0f, 0f, alpha);
            _black.enabled = alpha > 0f;
        }
    }
}
