using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Yamamoto.Dialogue;

namespace Yamamoto.Trial
{
    /// <summary>
    /// カメラだけを見せたい場所へ動かし、少し留めてから元へ戻す。どの試練でも使える。
    /// 戻る先は、いつものカメラが毎フレーム決める位置。シスターとカンテラは動かさない。
    /// 操作を止めるのは、呼び出した側が行う。
    /// </summary>
    [DefaultExecutionOrder(210)] // CameraControllerの後、画面の表示（800）の前
    public sealed class CameraPan : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField, Tooltip("見せている間だけ出すスキップボタン")] private Button _skipButton;
        [SerializeField, Min(0f), Tooltip("見せる場所へ動く時間（実際の秒数）")] private float _goSeconds = 2.2f;
        [SerializeField, Min(0f), Tooltip("見せる場所で留まる時間")] private float _staySeconds = 1.1f;
        [SerializeField, Min(0f), Tooltip("元へ戻る時間")] private float _backSeconds = 1.8f;
        [SerializeField, Min(0f), Tooltip("スキップしたときに元へ戻る時間")] private float _skipSeconds = 0.3f;

        public bool Playing { get; private set; }
        /// <summary>ポーズ画面を開いている間はtrue。</summary>
        public bool Paused { get; set; }
        /// <summary>trueの間は、見せる場所に留まり続ける。心の声を読み終わるまで待つときに使う。</summary>
        public bool Holding { get; set; }
        /// <summary>見せる場所に着いているか。</summary>
        public bool Arrived => Playing && _amount >= 1f;

        private Vector2 _point;
        private float _amount; // 0：いつもの位置　1：見せる場所
        private int _openedFrame;
        private bool _skipped;

        private void Awake()
        {
            _skipButton.onClick.AddListener(Skip);
            Stop();
        }

        /// <summary>見せて、戻り終わるまで待つ。</summary>
        public IEnumerator Show(Vector2 point)
        {
            _point = point;
            _skipped = false;
            _openedFrame = Time.frameCount;
            Playing = true;
            yield return Move(1f, _goSeconds, true);
            for (float t = 0f; (Holding || t < _staySeconds) && !_skipped; t += Step()) yield return null;
            yield return Move(0f, _backSeconds, true);
            if (_skipped) yield return Move(0f, _skipSeconds, false);
            Stop();
        }

        public void Skip()
        {
            if (Playing && !Paused) _skipped = true;
        }

        /// <summary>やり直しや退出で打ち切り、すぐに元の位置へ戻す。</summary>
        public void Stop()
        {
            Playing = false;
            Holding = false;
            _skipped = false;
            _amount = 0f;
            _skipButton.gameObject.SetActive(false);
        }

        // 動き出しと止まる前をゆるやかにする。canSkipなら、スキップされた所でやめる。
        private IEnumerator Move(float to, float seconds, bool canSkip)
        {
            float from = _amount;
            for (float t = 0f; t < seconds; t += Step())
            {
                if (canSkip && _skipped) yield break;
                _amount = Mathf.SmoothStep(from, to, t / seconds);
                yield return null;
            }
            _amount = to;
        }

        private float Step() => Paused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        private void Update()
        {
            _skipButton.gameObject.SetActive(Playing && !Paused);
            // 会話を閉じた入力を、そのままスキップにしない。
            if (Playing && Time.frameCount > _openedFrame && DialogueInput.SkipPressed()) Skip();
        }

        private void LateUpdate()
        {
            if (_amount <= 0f) return;
            Vector3 now = _camera.transform.position;
            Vector2 shown = Vector2.Lerp(now, _point, _amount);
            _camera.transform.position = new Vector3(shown.x, shown.y, now.z);
        }
    }
}
