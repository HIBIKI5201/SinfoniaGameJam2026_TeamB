using UnityEngine;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Integration
{
    /// <summary>既存の敵の当たり判定と重力を維持し、表示と効果音だけを切り替える。</summary>
    [DisallowMultipleComponent]
    public sealed class CrowVisual : MonoBehaviour
    {
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Fly = Animator.StringToHash("Base Layer.Fly");
        private static readonly int Say = Animator.StringToHash("Base Layer.Say");
        private static readonly int Death = Animator.StringToHash("Base Layer.Death");
        private const float Scale = 1.56f;
        private const float GroundOffset = Scale * 2f - 0.5f;
        private const float HitDuration = 0.16f;

        [Header("Prefab に見た目を置いておく場合だけ設定（実行時に Configure する敵では空）")]
        [SerializeField, Tooltip("カラスの絵と Animator を持つ子")] private SpriteRenderer _sprite;
        [SerializeField, Tooltip("撃破時に出す演出用のカラスの絵")] private GameObject _prefab;
        [SerializeField] private AudioClip _damaged, _death, _say;

        private EnemyData _data;
        private EnemyMovement _movement;
        private EnemyShooting _shooting;
        private Rigidbody2D _body;
        private SpriteRenderer _direction;
        private Animator _animator;
        private bool _bound;
        private Vector3 _basePosition;
        private float _baseScale;
        private int _state;
        private float _hitUntil, _sayUntil;
        public AudioClip DeathClip => _death;

        public void Configure(GameObject crowPrefab, AudioClip damaged, AudioClip death, AudioClip say)
        {
            _death = death;
            _damaged = damaged;
            _say = say;
            if (_sprite || !crowPrefab || TryGetComponent<EnemyVisual>(out _)) return;

            _direction = GetComponent<SpriteRenderer>();
            var skeleton = GetComponentInChildren<SkeletonVisual>(true);
            if (skeleton) skeleton.gameObject.SetActive(false);
            if (_direction) _direction.enabled = false;
            var hitBox = GetComponentInChildren<EnemyHitBox>(true);
            if (hitBox && hitBox.TryGetComponent<SpriteRenderer>(out var debugSprite))
                debugSprite.enabled = false;

            _prefab = crowPrefab;
            var model = Instantiate(crowPrefab, transform, false);
            model.transform.localPosition = Vector3.up * GroundOffset;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * Scale;
            _sprite = model.GetComponent<SpriteRenderer>();
            _sprite.sortingOrder = 4;
            Bind();
        }

        // Prefab に置いた見た目は EnemyBody が Awake で位置と大きさを決めるので、その後に読む。
        private void Start()
        {
            if (_sprite) Bind();
        }

        /// <summary>見た目の基準とイベントを一度だけ登録する。再出現では呼び直さない。</summary>
        private void Bind()
        {
            // EnemyVisual を持つ敵では、絵も音も新方式だけが受け持つ。
            if (_bound || TryGetComponent<EnemyVisual>(out _)) return;
            _bound = true;
            _data = GetComponent<EnemyData>();
            _movement = GetComponent<EnemyMovement>();
            _shooting = GetComponent<EnemyShooting>();
            _body = GetComponent<Rigidbody2D>();
            _direction = GetComponent<SpriteRenderer>();
            _animator = _sprite.GetComponent<Animator>();
            _basePosition = _sprite.transform.localPosition;
            _baseScale = _sprite.transform.localScale.x;
            _data.Damaged += OnDamaged;
            if (_shooting) _shooting.Fired += OnFired;
        }

        private void OnEnable()
        {
            _state = 0;
            _hitUntil = _sayUntil = 0f;
        }

        private void OnDamaged()
        {
            if (_hitUntil <= Time.time && _damaged) GameAudioController.PlayCrow(_damaged);
            _hitUntil = Time.time + HitDuration;
        }

        private void OnFired()
        {
            if (_sayUntil <= Time.time && _say) GameAudioController.PlayCrow(_say);
            _sayUntil = Time.time + 0.42f;
        }

        private void Update()
        {
            if (!_bound) return;
            float speed = Vector2.Dot(_body.linearVelocity, transform.right);
            bool moving = Mathf.Abs(speed) > 0.01f;
            var gravity = _movement.GravityDirectionNameProp;
            bool reversed = gravity == EnemyMovement.GravityDirectionName.Up ||
                            gravity == EnemyMovement.GravityDirectionName.Left;
            _sprite.flipX = moving ? speed < 0f : _direction && _direction.flipX != reversed;

            bool flying = _body.simulated && (moving || !_movement._isGround);
            int state = Time.time < _sayUntil ? Say : flying ? Fly : Idle;
            if (_state != state)
            {
                // Fly の胴体は他のクリップより約5px上にある。羽の動きと床の当たり判定を揃える。
                _sprite.transform.localPosition = _basePosition - Vector3.up * (state == Fly ? 4f * _baseScale / 8f : 0f);
                _animator.Play(state, 0, 0f);
                _state = state;
            }

            float hit = Mathf.Clamp01((_hitUntil - Time.time) / HitDuration);
            _sprite.color = Color.Lerp(Color.white, new Color(1f, 0.32f, 0.22f, 0.38f), hit);
            _sprite.transform.localScale = Vector3.one * (_baseScale * (1f + hit * 0.14f));
        }

        private void OnDisable()
        {
            // 撃破と同時に本体が非表示になるため、演出専用の子なしモデルを一度だけ再生。
            if (!_bound || !_prefab || !_sprite || !_data.IsDead || !gameObject.scene.isLoaded) return;
            var effect = Instantiate(_prefab, _sprite.transform.position, _sprite.transform.rotation);
            effect.transform.localScale = transform.lossyScale * _baseScale;
            var sprite = effect.GetComponent<SpriteRenderer>();
            sprite.flipX = _sprite.flipX;
            sprite.sortingOrder = _sprite.sortingOrder;
            effect.GetComponent<Animator>().Play(Death, 0, 0f);
            Destroy(effect, 1.14f);
        }

        private void OnDestroy()
        {
            if (_data) _data.Damaged -= OnDamaged;
            if (_shooting) _shooting.Fired -= OnFired;
        }
    }
}
