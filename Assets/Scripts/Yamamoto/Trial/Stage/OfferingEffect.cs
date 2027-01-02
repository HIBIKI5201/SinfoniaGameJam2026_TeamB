using UnityEngine;
using Yamamoto.AudioTools;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 奉納の合図。カンテラが短く光り、奉納の音とともに水色の魂が天へ昇る。
    /// 第7、第8で同じものを使う。操作やカメラは止めないので、止めるかどうかは呼び出した側が決める。
    /// ゲームの時間で動くので、ポーズ中は止まる。
    /// </summary>
    public sealed class OfferingEffect : MonoBehaviour
    {
        [SerializeField] private Transform _lamp;
        [SerializeField] private PedestalLantern _glow;
        [SerializeField, Tooltip("画面の上を「天」とする")] private Camera _camera;
        [SerializeField, Tooltip("昇る魂の絵。1枚につき1つ。このオブジェクトの子に置く")] private SpriteRenderer[] _souls;
        [SerializeField] private Color _color = new Color(0.45f, 0.92f, 1f);
        [SerializeField] private GroupAudioPlayer _audio;
        [SerializeField] private AudioGroup _offerSe;
        [SerializeField, Min(0.01f), Tooltip("魂の大きさ（ユニット）")] private float _size = 0.2f;
        [SerializeField, Min(0f), Tooltip("昇る高さ（ユニット）")] private float _height = 4.5f;
        [SerializeField, Min(0f), Tooltip("左右への広がり（ユニット）")] private float _width = 1.1f;
        [SerializeField, Min(0.01f), Tooltip("1つが昇り切るまで（秒）")] private float _riseSeconds = 1.1f;
        [SerializeField, Min(0f), Tooltip("魂と魂の間（秒）")] private float _interval = 0.06f;

        // 丸い光は外側ほど薄く、小さく見えるので、その分だけ大きく描く。
        private const float Spread = 2.5f;

        public bool Playing { get; private set; }

        private float _time;

        private void Awake() => Clear();

        /// <summary>始める。もう一度呼ぶと最初から見せ直す。</summary>
        public void Play()
        {
            Clear();
            Playing = true;
            _glow.Flash();
            _audio.PlaySe(_offerSe);
        }

        /// <summary>途中の魂を消す。やり直しとスキップで呼ぶ。</summary>
        public void Clear()
        {
            Playing = false;
            _time = 0f;
            foreach (var soul in _souls) soul.enabled = false;
        }

        // カンテラとカメラが動いた後に位置を決める。
        private void LateUpdate()
        {
            if (!Playing) return;
            _time += Time.deltaTime;
            for (int i = 0; i < _souls.Length; i++) Draw(i, (_time - i * _interval) / _riseSeconds);
            if (_time >= _riseSeconds + _interval * (_souls.Length - 1)) Clear();
        }

        // amountが0で出発、1で昇り切る。
        private void Draw(int index, float amount)
        {
            var soul = _souls[index];
            soul.enabled = amount > 0f && amount < 1f;
            if (!soul.enabled) return;
            // 番号ごとに決まった左右の位置へ、細く揺れながら昇る。
            float side = Mathf.Sin(index * 2.4f) * _width * amount + Mathf.Sin(amount * 6f + index) * 0.08f;
            Vector3 up = _camera.transform.up, right = _camera.transform.right;
            Vector3 point = _lamp.position + up * (_height * amount * amount) + right * side;
            soul.transform.position = new Vector3(point.x, point.y, transform.position.z);
            soul.transform.rotation = _camera.transform.rotation;
            // 地形の魂と同じ四角ではなく、カンテラの光と同じ丸い絵にする。昇るほど細くなる。
            soul.sprite = _glow.RoundLight;
            float size = _size * Spread * (1f - 0.5f * amount);
            soul.transform.localScale = Vector3.one * (size / soul.sprite.bounds.size.x);
            _color.a = Mathf.Min(1f, amount * 6f) * Mathf.Min(1f, (1f - amount) * 2.5f);
            soul.color = _color;
        }
    }
}
