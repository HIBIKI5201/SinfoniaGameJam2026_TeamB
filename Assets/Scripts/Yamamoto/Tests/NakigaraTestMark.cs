using UnityEngine;
using Yamamoto.Boss;

namespace Yamamoto.Tests
{
    /// <summary>
    /// 模擬行動が投げる、無害な印。ボスの子にはせず、自分の寿命で消える。
    /// 投げた腕が壊れても残り、やり直しと撃破では消える。骨や瘴気を作るときの見本にする。
    /// </summary>
    public sealed class NakigaraTestMark : MonoBehaviour
    {
        private const float Speed = 5f, Life = 3f;

        private static Sprite _sprite;
        private BossBattle _battle;
        private Vector2 _direction;
        private float _age;

        public static void Create(BossBattle battle, Vector2 point, Vector2 direction)
        {
            if (_sprite == null)
                _sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f, 10f);
            var mark = new GameObject("模擬の印").AddComponent<NakigaraTestMark>();
            mark.transform.position = point;
            mark._battle = battle;
            mark._direction = direction;
            var picture = mark.gameObject.AddComponent<SpriteRenderer>();
            picture.sprite = _sprite;
            picture.color = new Color(0.4f, 1f, 0.9f);
            picture.sortingOrder = 4;
            battle.StateChanged += mark.OnStateChanged;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            transform.position += (Vector3)(_direction * (Speed * Time.deltaTime));
            if (_age >= Life) Destroy(gameObject);
        }

        private void OnStateChanged(BossState state) => Destroy(gameObject);

        private void OnDestroy()
        {
            if (_battle != null) _battle.StateChanged -= OnStateChanged;
        }
    }
}
