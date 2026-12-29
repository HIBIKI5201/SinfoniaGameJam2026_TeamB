using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>撃破された敵の見た目の複製に、EnemyVisual が実行時に付ける。演出が終わると自分を消す。</summary>
    public sealed class EnemyDeathEffect : MonoBehaviour
    {
        private Animator _animator;
        private SpriteRenderer _sprite;
        private string _stateName;
        private float _clipSeconds, _fadeSeconds, _time, _alpha;

        /// <summary>clipSeconds が 0 なら死亡クリップなしとして、今の絵を fadeSeconds で薄くする。</summary>
        internal void Play(string stateName, float clipSeconds, float fadeSeconds)
        {
            _animator = GetComponent<Animator>();
            _sprite = GetComponent<SpriteRenderer>();
            _stateName = stateName;
            _clipSeconds = clipSeconds;
            _fadeSeconds = fadeSeconds;
            _alpha = _sprite.color.a;
            if (_clipSeconds > 0f) EnemyVisual.PlayAt(_animator, _stateName, 0f);
            else _animator.enabled = false; // 今のコマで止める
        }

        private void Update()
        {
            _time += Time.deltaTime;
            float progress = _time / (_clipSeconds > 0f ? _clipSeconds : _fadeSeconds);
            if (progress >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            if (_clipSeconds > 0f)
            {
                EnemyVisual.PlayAt(_animator, _stateName, progress);
                return;
            }
            var color = _sprite.color;
            color.a = _alpha * (1f - progress);
            _sprite.color = color;
        }
    }
}
