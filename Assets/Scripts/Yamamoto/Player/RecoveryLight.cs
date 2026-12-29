using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>場外復帰の黄金の光。表示だけを行い、当たり判定や魂の加算は持たない。</summary>
    internal sealed class RecoveryLight
    {
        // 最後の粒が動き出すまでの遅れ。残りの時間で全ての粒が移動する。
        private const float LastDelay = 0.35f;
        private const int SortingOrder = 22; // 瘴気の霧（20）より手前

        private readonly RecoverySettings _settings;
        private readonly Transform _root;
        private readonly SpriteRenderer[] _lights;
        private readonly Vector2[] _from, _bend, _to;

        internal RecoveryLight(RecoverySettings settings)
        {
            _settings = settings;
            int count = settings.lightCount;
            _root = new GameObject("RecoveryLight").transform;
            _lights = new SpriteRenderer[count];
            _from = new Vector2[count];
            _bend = new Vector2[count];
            _to = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                var item = new GameObject("Light");
                item.transform.SetParent(_root, false);
                _lights[i] = item.AddComponent<SpriteRenderer>();
                _lights[i].sprite = settings.lightSprite;
                _lights[i].color = settings.lightColor;
                _lights[i].sortingOrder = SortingOrder;
            }
            Hide();
        }

        /// <param name="start">分解する体の中心。</param>
        /// <param name="end">再構築する体の中心。</param>
        /// <param name="right">体の中心から右端まで。</param>
        /// <param name="up">体の中心から頭まで。</param>
        internal void Show(Vector2 start, Vector2 end, Vector2 right, Vector2 up)
        {
            Vector2 path = end - start;
            // 現在の重力で上側にふくらむ弧にする。
            Vector2 side = new Vector2(-path.y, path.x) * _settings.arc;
            if (Vector2.Dot(side, up) < 0f) side = -side;
            for (int i = 0; i < _lights.Length; i++)
            {
                // 黄金角で散らし、射撃や敵が使う乱数を進めない。
                float angle = i * 2.399963f;
                float radius = Mathf.Sqrt((i + 0.5f) / _lights.Length);
                Vector2 spread = right * (Mathf.Cos(angle) * radius) + up * (Mathf.Sin(angle) * radius);
                _from[i] = start + spread;
                _to[i] = end + spread;
                // 2次ベジェ曲線の中間点。粒ごとにずらして帯状に広げる。
                _bend[i] = (start + end) * 0.5f + side * 2f + spread * 1.6f;
            }
            _root.gameObject.SetActive(true);
            Move(0f);
        }

        /// <param name="progress">分解の開始が0、再構築の完了が1。</param>
        internal void Move(float progress)
        {
            for (int i = 0; i < _lights.Length; i++)
            {
                float delay = LastDelay * i / _lights.Length;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((progress - delay) / (1f - LastDelay)));
                Vector2 point = Vector2.Lerp(Vector2.Lerp(_from[i], _bend[i], t), Vector2.Lerp(_bend[i], _to[i], t), t);
                _lights[i].transform.position = point;
                // 飛んでいる間は少し小さくして、両端で体の形にまとまって見えるようにする。
                float size = Mathf.Lerp(1.5f, 0.8f, Mathf.Sin(t * Mathf.PI));
                _lights[i].transform.localScale = Vector3.one * (_settings.lightScale * size);
            }
        }

        internal void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        internal void Dispose()
        {
            if (_root != null) Object.Destroy(_root.gameObject);
        }
    }
}
