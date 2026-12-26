using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>敵本体の物理と巡回方向を読み、子の見た目だけを更新する。</summary>
    [RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public sealed class SkeletonVisual : MonoBehaviour
    {
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Run = Animator.StringToHash("Base Layer.Run");

        private EnemyMovement _movement;
        private Rigidbody2D _body;
        private SpriteRenderer _direction;
        private SpriteRenderer _visual;
        private Animator _animator;
        private bool _walking;

        private void Awake()
        {
            var enemy = transform.parent;
            _movement = enemy.GetComponent<EnemyMovement>();
            _body = enemy.GetComponent<Rigidbody2D>();
            _direction = enemy.GetComponent<SpriteRenderer>();
            _visual = GetComponent<SpriteRenderer>();
            _animator = GetComponent<Animator>();
        }

        // 再出現時にControllerも初期状態のIdleへ戻る。
        private void OnEnable() => _walking = false;

        private void Update()
        {
            // 敵のローカル右軸への速度。落下だけでは歩行させない。
            float speed = Vector2.Dot(_body.linearVelocity, _movement.transform.right);
            bool moving = Mathf.Abs(speed) > 0.01f;
            bool walking = _movement._isGround && moving;
            if (_walking != walking)
            {
                _walking = walking;
                _animator.Play(walking ? Run : Idle, 0, 0f);
            }

            bool flip = speed < 0f;
            if (!moving)
            {
                // 本体のFlipXはワールドXまたはYの負方向。天井と左壁では絵の左右が逆になる。
                var gravity = _movement.GravityDirectionNameProp;
                bool reversed = gravity == EnemyMovement.GravityDirectionName.Up ||
                                gravity == EnemyMovement.GravityDirectionName.Left;
                flip = _direction.flipX != reversed;
            }
            if (_visual.flipX != flip) _visual.flipX = flip;
        }
    }
}
