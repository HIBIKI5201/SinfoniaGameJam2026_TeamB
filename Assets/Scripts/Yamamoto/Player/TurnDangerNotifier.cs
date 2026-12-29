using System;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>
    /// 重力変更の危険を調べ続け、結果が変わったときだけ知らせる。警告だけで、操作は止めない。
    /// Playerに付けるだけで動く。見た目は持たないので、表示側はChangedとGetを使う。
    /// </summary>
    [DefaultExecutionOrder(230)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(GravityController), typeof(PlayerMovement), typeof(BoxCollider2D))]
    public sealed class TurnDangerNotifier : MonoBehaviour
    {
        // 調べる向き。Q（左が下）、E（右が下）、長押し（反転）の順。
        private static readonly int[] Turns = { -1, 1, 2 };
        private const float Interval = 0.05f; // 1回に1方向ずつ調べる間隔（実際の秒数）
        private const int SafeCount = 2; // この回数続けて安全なら警告を消す。ちらつきを防ぐ

        /// <summary>falseにすると計算と通知を止め、すべて安全に戻す。</summary>
        public bool Watching
        {
            get => _watching;
            set
            {
                _watching = value;
                if (!value) Clear();
            }
        }

        /// <summary>どれかの向きの危険が変わったとき。</summary>
        public event Action<TurnDangerNotifier> Changed;

        private readonly TurnForecast[] _results = new TurnForecast[3];
        private readonly int[] _safe = new int[3];
        private TurnDangerJudge _judge;
        private GravityController _gravity;
        private PlayerRecovery _recovery;
        private MiasmaDetector _area;
        private bool _watching = true;
        private float _wait;
        private int _next;

        /// <summary>その向きに回したときの危険。</summary>
        /// <param name="quarterTurns">-1：Q（左が下になる）、+1：E（右が下になる）、±2：反転。</param>
        public TurnDanger Get(int quarterTurns) => _results[IndexOf(quarterTurns)].Danger;

        /// <summary>そのまま落ちたときに着地する位置（体の中心）。着地しないならnull。</summary>
        public Vector2? LandingPoint(int quarterTurns) => _results[IndexOf(quarterTurns)].Landing;

        private static int IndexOf(int quarterTurns)
        {
            int turn = ((quarterTurns % 4) + 4) % 4;
            if (turn == 0) throw new ArgumentOutOfRangeException(nameof(quarterTurns), "0以外の回転数が必要です。");
            return turn == 3 ? 0 : turn;
        }

        private void Awake() => _gravity = GetComponent<GravityController>();

        private void Start()
        {
            var lamp = FindFirstObjectByType<CanteraController>();
            var view = FindFirstObjectByType<CameraController>();
            if (lamp == null || view == null || !view.TryGetComponent(out _area)) return;
            _judge = new TurnDangerJudge(GetComponent<BoxCollider2D>(), lamp, view, _area.Settings.graceSeconds);
        }

        // カメラの追従（200）と場外判定（210）が終わった後の位置で調べる。
        private void LateUpdate()
        {
            if (!_watching || _judge == null) return;
            if (_recovery == null) TryGetComponent(out _recovery);
            if (!_area.Running || (_recovery != null && (_recovery.Active || _recovery.Waiting)))
            {
                Clear();
                return;
            }
            if (Time.timeScale <= 0f || _gravity.IsRotating) return;
            _wait -= Time.unscaledDeltaTime;
            if (_wait > 0f) return;
            _wait = Interval;
            Check(_next);
            _next = (_next + 1) % Turns.Length;
        }

        private void Check(int index)
        {
            TurnForecast result = _judge.Judge(Turns[index]);
            _safe[index] = result.Danger == TurnDanger.None ? _safe[index] + 1 : 0;
            bool clearing = result.Danger == TurnDanger.None && _results[index].Danger != TurnDanger.None;
            if (clearing && _safe[index] < SafeCount) return;
            bool changed = result.Danger != _results[index].Danger;
            _results[index] = result;
            if (changed) Changed?.Invoke(this);
        }

        private void Clear()
        {
            bool changed = false;
            for (int i = 0; i < _results.Length; i++)
            {
                changed |= _results[i].Danger != TurnDanger.None;
                _results[i] = default;
                _safe[i] = 0;
            }
            if (changed) Changed?.Invoke(this);
        }

        private void OnDisable() => Clear();
    }
}
