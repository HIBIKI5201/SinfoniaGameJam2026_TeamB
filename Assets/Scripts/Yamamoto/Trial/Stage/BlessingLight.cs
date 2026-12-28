using System.Collections;
using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 神の加護。カンテラから出た金色の光が相手に集まり、一瞬強く輝いて消える。
    /// 第3は胸元（ロザリオ）、第4は両足（聖靴）に使う。ゲームの時間で動くので、ポーズ中は止まる。
    /// </summary>
    public sealed class BlessingLight : MonoBehaviour
    {
        [SerializeField, Tooltip("光の絵。1枚につき1粒。このオブジェクトの子に置く")] private SpriteRenderer[] _lights;
        [SerializeField, Tooltip("丸い光の絵を借りる相手。カンテラの光（実行時に絵が作られる）")] private SpriteRenderer _glow;
        [SerializeField] private Color _color = new Color(1f, 0.82f, 0.4f);
        [SerializeField, Min(0.01f), Tooltip("粒の大きさ（ユニット）")] private float _size = 0.45f;
        [SerializeField, Min(0.01f), Tooltip("輝く瞬間の大きさ（ユニット）")] private float _flashSize = 1.6f;
        [SerializeField, Min(0.01f), Tooltip("1粒が届くまで（秒）")] private float _travelSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("粒と粒の間（秒）")] private float _interval = 0.08f;
        [SerializeField, Min(0.01f), Tooltip("輝いて消えるまで（秒）")] private float _flashSeconds = 0.45f;

        private void Awake() => Clear();

        /// <summary>途中の光を消す。やり直しとスキップで呼ぶ。</summary>
        public void Clear()
        {
            foreach (var picture in _lights) picture.enabled = false;
        }

        /// <summary>fromからtargetへ光を集め、輝かせる。targetが動いても付いて行く。</summary>
        public IEnumerator Play(Transform from, Transform target)
        {
            float total = _travelSeconds + _interval * (_lights.Length - 1);
            for (float time = 0f; time < total; time += Time.deltaTime)
            {
                for (int i = 0; i < _lights.Length; i++)
                    Draw(i, (time - i * _interval) / _travelSeconds, from.position, target.position);
                yield return null;
            }
            Clear();
            for (float time = 0f; time < _flashSeconds; time += Time.deltaTime)
            {
                float left = 1f - time / _flashSeconds;
                Show(_lights[0], target.position, _flashSize * (0.7f + 0.3f * left), left);
                yield return null;
            }
            Clear();
        }

        // amountが0で出発、1で到着。粒ごとに左右へふくらませて、束に見せる。
        private void Draw(int index, float amount, Vector2 from, Vector2 to)
        {
            if (amount <= 0f || amount >= 1f)
            {
                _lights[index].enabled = false;
                return;
            }
            float moved = amount * amount; // だんだん速く集まる
            Vector2 side = Vector2.Perpendicular(to - from).normalized * (index % 2 == 0 ? 0.5f : -0.5f);
            Vector2 point = Vector2.Lerp(from, to, moved) + side * Mathf.Sin(amount * Mathf.PI);
            Show(_lights[index], point, _size, Mathf.Min(1f, amount * 4f));
        }

        private void Show(SpriteRenderer picture, Vector2 point, float size, float alpha)
        {
            picture.sprite = _glow.sprite;
            picture.enabled = true;
            picture.transform.position = new Vector3(point.x, point.y, transform.position.z);
            picture.transform.localScale = Vector3.one * (size / picture.sprite.bounds.size.x);
            picture.color = new Color(_color.r, _color.g, _color.b, alpha);
        }
    }
}
