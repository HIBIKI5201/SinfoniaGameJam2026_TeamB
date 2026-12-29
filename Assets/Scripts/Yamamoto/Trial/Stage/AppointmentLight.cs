using System.Collections;
using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 任命の光。天から金色の光が舞い降りてシスターを包み、最後にゆっくり消える。
    /// ゲームの時間で動くので、ポーズ中は止まる。
    /// </summary>
    public sealed class AppointmentLight : MonoBehaviour
    {
        [SerializeField, Tooltip("舞い降りる光の粒。このオブジェクトの子に置く")] private SpriteRenderer[] _lights;
        [SerializeField, Tooltip("シスターを包む光。このオブジェクトの子に置く")] private SpriteRenderer _halo;
        [SerializeField, Tooltip("丸い光の絵を借りる相手。カンテラの光（実行時に絵が作られる）")] private SpriteRenderer _glow;
        [SerializeField] private Color _color = new Color(1f, 0.84f, 0.45f);
        [SerializeField, Min(0.01f), Tooltip("粒の大きさ（ユニット）")] private float _size = 0.3f;
        [SerializeField, Min(0.01f), Tooltip("包む光の大きさ（ユニット）")] private float _haloSize = 2.6f;
        [SerializeField, Range(0f, 1f), Tooltip("包む光の濃さ。シスターの絵が見えるようにする")] private float _haloAlpha = 0.45f;
        [SerializeField, Min(0.1f), Tooltip("降り始める高さ（ユニット）")] private float _height = 4f;
        [SerializeField, Min(0.01f), Tooltip("1粒が降りる時間（秒）")] private float _fallSeconds = 1.6f;
        [SerializeField, Min(0f), Tooltip("粒と粒の間（秒）")] private float _interval = 0.12f;

        private Transform _target;

        private void Awake() => Clear();

        /// <summary>光をすぐに消す。やり直しとスキップで呼ぶ。</summary>
        public void Clear()
        {
            foreach (var picture in _lights) picture.enabled = false;
            _halo.enabled = false;
        }

        /// <summary>光を降ろし、包んだところで終わる。包む光はFadeかClearまで残る。</summary>
        public IEnumerator Descend(Transform target)
        {
            _target = target;
            float total = _fallSeconds + _interval * (_lights.Length - 1);
            for (float time = 0f; time < total; time += Time.deltaTime)
            {
                for (int i = 0; i < _lights.Length; i++) DrawLight(i, (time - i * _interval) / _fallSeconds);
                DrawHalo(Mathf.InverseLerp(_fallSeconds * 0.6f, total, time));
                yield return null;
            }
            foreach (var picture in _lights) picture.enabled = false;
            DrawHalo(1f);
        }

        /// <summary>包んでいた光をゆっくり消す。</summary>
        public IEnumerator Fade(float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.deltaTime)
            {
                DrawHalo(1f - time / seconds);
                yield return null;
            }
            Clear();
        }

        // amountは0で空の上、1でシスターの体。左右に揺れながら降りる。
        private void DrawLight(int index, float amount)
        {
            var picture = _lights[index];
            picture.enabled = amount > 0f && amount < 1f;
            if (!picture.enabled) return;
            float spread = (index % 5 - 2) * 0.3f * (1f - amount * 0.6f);
            float sway = Mathf.Sin(amount * Mathf.PI * 2f + index) * 0.15f;
            // 重力が横向きのまま契約が終わっても、画面の上から降りるようにする。
            Vector2 point = _target.position + _target.right * (spread + sway) + _target.up * (_height * (1f - amount));
            Show(picture, point, _size, Mathf.Sin(amount * Mathf.PI));
        }

        private void DrawHalo(float amount)
        {
            _halo.enabled = amount > 0f;
            if (_halo.enabled) Show(_halo, _target.position, _haloSize, _haloAlpha * amount);
        }

        private void Show(SpriteRenderer picture, Vector2 point, float size, float alpha)
        {
            picture.sprite = _glow.sprite;
            picture.transform.position = new Vector3(point.x, point.y, transform.position.z);
            picture.transform.localScale = Vector3.one * (size / _glow.sprite.bounds.size.x);
            picture.color = new Color(_color.r, _color.g, _color.b, alpha);
        }
    }
}
