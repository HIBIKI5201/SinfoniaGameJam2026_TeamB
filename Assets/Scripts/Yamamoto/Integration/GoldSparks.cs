using UnityEngine;
using UnityEngine.UI;

namespace Yamamoto.Integration
{
    /// <summary>クリア画面の金色の粒子。小さな絵をゆっくり上へ流し、またたかせるだけの飾り。</summary>
    public sealed class GoldSparks : MonoBehaviour
    {
        [SerializeField] private Sprite _sprite;
        [SerializeField, Range(1, 100)] private int _count = 48;
        [SerializeField] private Color _color = new Color(1f, 0.82f, 0.4f);
        [SerializeField, Tooltip("粒の大きさの最小と最大")] private Vector2 _size = new Vector2(5f, 15f);
        [SerializeField, Tooltip("1秒に昇る距離の最小と最大")] private Vector2 _speed = new Vector2(35f, 110f);

        private Image[] _sparks;
        private float[] _speeds;
        private Rect _area;

        private void Awake()
        {
            _area = ((RectTransform)transform).rect;
            _sparks = new Image[_count];
            _speeds = new float[_count];
            for (int i = 0; i < _count; i++)
            {
                var spark = new GameObject("Spark", typeof(RectTransform)).AddComponent<Image>();
                spark.gameObject.layer = gameObject.layer;
                spark.transform.SetParent(transform, false);
                spark.sprite = _sprite;
                spark.raycastTarget = false;
                spark.rectTransform.sizeDelta = Vector2.one * Random.Range(_size.x, _size.y);
                spark.rectTransform.anchoredPosition =
                    new Vector2(Random.Range(_area.xMin, _area.xMax), Random.Range(_area.yMin, _area.yMax));
                _sparks[i] = spark;
                _speeds[i] = Random.Range(_speed.x, _speed.y);
            }
        }

        private void Update()
        {
            for (int i = 0; i < _count; i++)
            {
                var rect = _sparks[i].rectTransform;
                var position = rect.anchoredPosition;
                position.x += Mathf.Sin(Time.unscaledTime + i) * 12f * Time.unscaledDeltaTime;
                position.y += _speeds[i] * Time.unscaledDeltaTime;
                // 上まで昇ったら、下から出し直す。
                if (position.y > _area.yMax)
                    position = new Vector2(Random.Range(_area.xMin, _area.xMax), _area.yMin);
                rect.anchoredPosition = position;

                var color = _color;
                color.a = 0.5f + 0.4f * Mathf.Sin(Time.unscaledTime * 2.5f + i * 1.7f);
                _sparks[i].color = color;
            }
        }
    }
}
