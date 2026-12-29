using UnityEngine;
using UnityEngine.UI;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 台座が画面の右外にある間、その方向から漏れる光を画面の端に出す。
    /// 「あの灯り」が何を指すかと、進む方向を伝える。
    /// 穴に落ちて転移を始めた瞬間に、大きな光が一度だけ光り、その場で薄れて消える。
    /// </summary>
    [DefaultExecutionOrder(800)] // カメラが動いた後
    public sealed class DistantLight : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private Transform _target;
        [SerializeField, Tooltip("丸い光の絵を借りる相手")] private SpriteRenderer _source;
        [SerializeField] private Image _light;
        [SerializeField] private Color _color = new Color(1f, 0.78f, 0.35f);
        [SerializeField, Range(0f, 1f)] private float _strength = 0.45f;

        [Header("転移を始めた瞬間の光")]
        [SerializeField, Tooltip("いつもの光に重ねる、大きな光の絵")] private Image _flash;
        [SerializeField, Range(0f, 1f)] private float _flashStrength = 0.95f;
        [SerializeField, Min(0.01f), Tooltip("光ってから消えるまで（実際の秒数）。大きさは変えない")] private float _flashSeconds = 0.28f;

        /// <summary>ポーズ画面を開いている間はtrue。</summary>
        public bool Paused { get; set; }

        private PlayerRecovery _recovery;
        private bool _wasMoving;
        private float _flashLeft; // 1：光った瞬間　0：消えた

        private void Start() => _light.sprite = _flash.sprite = _source.sprite;

        /// <summary>転移を見張る相手を決め、いつもの光に戻す。</summary>
        public void Bind(PlayerRecovery recovery)
        {
            _recovery = recovery;
            _wasMoving = false;
            _flashLeft = 0f;
        }

        private void LateUpdate()
        {
            // 画面の右端を1として、台座がどれだけ外にあるか。近づくほど薄くして、本物の光に引き継ぐ。
            float outside = _camera.WorldToViewportPoint(_target.position).x - 1f;
            float wave = 1f + Mathf.Sin(Time.unscaledTime * 2f) * 0.12f;
            float normal = Mathf.Clamp01(outside * 3f) * _strength * wave;

            _color.a = normal;
            _light.color = _color;

            bool moving = _recovery != null && _recovery.Active;
            if (moving && !_wasMoving) _flashLeft = 1f; // 光るのは始めの1フレーム。1回の転移で1度だけ
            else if (!Paused) _flashLeft = Mathf.Max(0f, _flashLeft - Mathf.Min(Time.unscaledDeltaTime, 0.1f) / _flashSeconds);
            _wasMoving = moving;
            // 始めを速く、終わりをゆるやかに薄くする。
            _color.a = _flashStrength * _flashLeft * _flashLeft;
            _flash.color = _color;
            _flash.enabled = _flashLeft > 0f;
        }
    }
}
