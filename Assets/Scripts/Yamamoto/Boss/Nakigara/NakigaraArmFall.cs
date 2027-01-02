using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 壊れた腕の絵だけの写し。頭へ手を伸ばし、握ろうとしながら、上腕、前腕、手の順に崩れて消える。
    /// 判定はない。NakigaraLook が作り、終わると自分を消す。
    /// </summary>
    public sealed class NakigaraArmFall : MonoBehaviour
    {
        private const float Reach = 0.85f; // 頭の向きまで、どれだけ回すか

        private NakigaraEffects _effects;
        private Transform _fore, _head;
        private SpriteRenderer _upper, _lower;
        private SpriteRenderer[] _hands;
        private GameObject _open, _fist;
        private float _seconds, _elapsed, _turn;
        private Quaternion _from;
        private int _gone;

        /// <summary>腕の絵の写しに付けた直後に1回呼ぶ。fist は握った手の絵。</summary>
        internal void Play(NakigaraEffects effects, Transform head, GameObject fist, float seconds)
        {
            _effects = effects;
            _head = head;
            _seconds = seconds;
            _fore = transform.GetChild(0);
            _upper = GetComponent<SpriteRenderer>();
            _lower = _fore.GetComponent<SpriteRenderer>();
            _hands = new SpriteRenderer[_fore.childCount];
            for (int i = 0; i < _hands.Length; i++)
            {
                _hands[i] = _fore.GetChild(i).GetComponent<SpriteRenderer>();
                if (_hands[i].gameObject.activeSelf) _open = _hands[i].gameObject;
            }
            _fist = fist;
            _from = transform.localRotation;
            Vector2 hand = _open.transform.position - transform.position;
            Vector2 goal = head.position - transform.position;
            _turn = Mathf.Clamp(Vector2.SignedAngle(hand, goal) * Reach, -110f, 110f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float rate = Mathf.Clamp01(_elapsed / _seconds);
            float reach = Mathf.SmoothStep(0f, 1f, rate * 1.4f);
            transform.localRotation = _from * Quaternion.Euler(0f, 0f, _turn * reach);
            // 指が届きそうで届かないまま、細かく震える。
            _fore.localPosition += (Vector3)(Random.insideUnitCircle * (0.6f * Time.deltaTime));
            if (rate > 0.55f && _open != _fist && _open.activeSelf)
            {
                _open.SetActive(false);
                _fist.SetActive(true);
            }

            if (_gone == 0 && rate >= 0.3f) Crumble(_upper);
            if (_gone == 1 && rate >= 0.62f) Crumble(_lower);
            if (_gone < 2 || rate < 1f) return;
            foreach (var hand in _hands)
                if (hand.gameObject.activeSelf) Crumble(hand);
            Destroy(gameObject);
        }

        private void Crumble(SpriteRenderer picture)
        {
            _gone++;
            picture.enabled = false;
            _effects.Chips(picture.bounds.center, 12);
            _effects.Puff(picture.bounds.center, 6);
        }
    }
}
