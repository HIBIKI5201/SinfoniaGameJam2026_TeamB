using System;
using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// 敵の行動に合わせて絵を切り替える共通部品。素材は Inspector に登録するだけでよい。
    /// 移動・射撃・HP の処理には触らず、結果を読んで見た目だけを変える。
    /// 優先順位は 死亡 > 被弾 > 攻撃 > 移動 > 待機。クリップが未設定の行動は、下の順位の絵を続ける。
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(EnemyData), typeof(EnemyMovement))]
    public sealed class EnemyVisual : MonoBehaviour
    {
        public enum MoveStyle
        {
            [InspectorName("地上（接地して動くときだけ移動の絵）")] Ground,
            [InspectorName("飛行（空中でも移動の絵）")] Fly
        }

        public enum Facing
        {
            [InspectorName("右向き")] Right,
            [InspectorName("左向き")] Left
        }

        // 共通 Controller のステート名・仮クリップ名と同じにする。
        private enum State { None, Idle, Move, Attack, Hit, Death }

        [Header("部品（EnemyBase で設定済み。変えない）")]
        [SerializeField] private SpriteRenderer _sprite;
        [SerializeField] private Animator _animator;

        [Header("絵の基本")]
        [SerializeField, Tooltip("最初に出す絵。待機クリップがないときはこの絵のまま止まる")]
        private Sprite _initialSprite;
        [SerializeField, Tooltip("素材の絵がもともと向いている方向")]
        private Facing _initialFacing = Facing.Right;
        [SerializeField, Tooltip("オン: 進む向きに合わせて左右を反転する")]
        private bool _flip = true;
        [SerializeField] private MoveStyle _moveStyle = MoveStyle.Ground;

        [Header("アニメーション（ない行動は空のままでよい）")]
        [SerializeField] private AnimationClip _idle;
        [SerializeField] private AnimationClip _move;
        [SerializeField] private AnimationClip _attack;
        [SerializeField] private AnimationClip _hit;
        [SerializeField] private AnimationClip _death;
        [SerializeField, Min(0f), Tooltip("攻撃の絵を出す秒数。0 ならクリップの最後まで")]
        private float _attackSeconds;
        [SerializeField, Tooltip("移動の絵だけ位置がずれる素材の補正。見た目の倍率 1 のときの距離")]
        private Vector2 _moveOffset;

        [Header("被弾の反応")]
        [SerializeField, Min(0.01f), Tooltip("色と拡大が元に戻るまでの秒数")]
        private float _hitSeconds = 0.16f;
        [SerializeField, Tooltip("オン: 被弾したときに色を変える")]
        private bool _useHitColor = true;
        [SerializeField] private Color _hitColor = new Color(1f, 0.32f, 0.22f, 0.38f);
        [SerializeField, Tooltip("オン: 被弾したときに大きさを変える")]
        private bool _useHitScale = true;
        [SerializeField, Min(0.01f), Tooltip("被弾した瞬間の大きさ。1 で変化なし")]
        private float _hitScale = 1.14f;

        [Header("死亡")]
        [SerializeField, Min(0.01f), Tooltip("死亡クリップの再生速度。1 で元の速さ")]
        private float _deathSpeed = 1f;
        [SerializeField, Min(0.01f), Tooltip("死亡クリップがないときに、消えるまでの秒数")]
        private float _fadeSeconds = 0.25f;

        private EnemyData _data;
        private EnemyMovement _movement;
        private EnemyShooting _shooting;
        private Rigidbody2D _body;
        private SpriteRenderer _direction;
        private Vector3 _basePosition, _baseScale;
        private Color _baseColor;
        private State _state;
        private float _attackAt, _hitAt;
        private bool _ready, _flashing;

        /// <summary>攻撃した瞬間の通知。EnemyAudio も同じ通知で音を鳴らす。</summary>
        public event Action Attacked;

        /// <summary>移動中か。移動の絵と移動の音で同じ判断を使う。</summary>
        public bool IsMoving { get; private set; }

        public bool IsOnScreen => _sprite && _sprite.isVisible;

        /// <summary>
        /// 攻撃したことを伝える。射撃は EnemyShooting.Fired から自動で呼ばれる。
        /// 近接攻撃などを作ったときは、攻撃した瞬間にこれを1回呼ぶ。
        /// </summary>
        public void NotifyAttack()
        {
            if (!isActiveAndEnabled || _data.IsDead) return;
            _attackAt = Time.time;
            Attacked?.Invoke();
        }

        private void Awake()
        {
            _data = GetComponent<EnemyData>();
            _movement = GetComponent<EnemyMovement>();
            _shooting = GetComponent<EnemyShooting>();
            _body = GetComponent<Rigidbody2D>();
            _direction = GetComponent<SpriteRenderer>();
            ResetView();
            _data.Damaged += OnDamaged;
            EnemyData.Died += OnDied;
            if (_shooting) _shooting.Fired += NotifyAttack;
        }

        private void OnDestroy()
        {
            _data.Damaged -= OnDamaged;
            EnemyData.Died -= OnDied;
            if (_shooting) _shooting.Fired -= NotifyAttack;
        }

        // 見た目の位置と大きさは EnemyBody が Awake で決めるので、その後に読む。
        private void Start()
        {
            if (!_sprite || !_animator || !_animator.runtimeAnimatorController)
            {
                Debug.LogWarning($"EnemyVisual: {name} の部品か共通 Controller が未設定です。", this);
                enabled = false;
                return;
            }

            _basePosition = _sprite.transform.localPosition;
            _baseScale = _sprite.transform.localScale;
            _baseColor = _sprite.color;
            // Animator は Controller を入れたときの絵を「初期値」として覚えるので、先に絵を入れる。
            if (_initialSprite) _sprite.sprite = _initialSprite;

            // 撃破の演出が使い終わる前に敵が消えることがあるため、ここで作ったものは手動では破棄しない。
            // シーンを切り替えたときに Unity が片付ける。
            var clips = new AnimatorOverrideController(_animator.runtimeAnimatorController);
            foreach (State state in Enum.GetValues(typeof(State)))
            {
                var clip = ClipOf(state);
                if (clip) clips[state.ToString()] = clip;
            }
            _animator.runtimeAnimatorController = clips;
            _ready = true;
        }

        // 再出現のときに、前回の被弾や攻撃の続きを残さない。
        private void OnEnable() => ResetView();

        private void OnDisable() => IsMoving = false;

        private void ResetView()
        {
            _state = State.None;
            _attackAt = _hitAt = float.NegativeInfinity;
            if (!_ready) return;
            _flashing = false;
            _sprite.color = _baseColor;
            _sprite.transform.localScale = _baseScale;
        }

        private void OnDamaged() => _hitAt = Time.time;

        private void Update()
        {
            // 敵の右軸への速度。落下だけでは移動とみなさない。重力が4方向のどれでも同じ式で済む。
            float speed = Vector2.Dot(_body.linearVelocity, transform.right);
            bool walking = _body.simulated && Mathf.Abs(speed) > 0.01f;
            IsMoving = _moveStyle == MoveStyle.Fly
                ? _body.simulated && (walking || !_movement._isGround)
                : walking && _movement._isGround;

            if (_flip) _sprite.flipX = LooksLeft(walking, speed) != (_initialFacing == Facing.Left);
            Show(ChooseState());
        }

        private bool LooksLeft(bool walking, float speed)
        {
            if (walking) return speed < 0f;
            // 止まっているときは本体の FlipX（ワールドの X か Y の負方向）を使う。天井と左の壁では左右が逆になる。
            var gravity = _movement.GravityDirectionNameProp;
            bool reversed = gravity == EnemyMovement.GravityDirectionName.Up ||
                            gravity == EnemyMovement.GravityDirectionName.Left;
            return _direction && _direction.flipX != reversed;
        }

        private State ChooseState()
        {
            // 死亡は本体が消えるため、EnemyDeathEffect が受け持つ。
            if (_hit && Time.time - _hitAt < _hit.length) return State.Hit;
            if (_attack && Time.time - _attackAt < AttackSeconds) return State.Attack;
            if (_move && IsMoving) return State.Move;
            return State.Idle;
        }

        private float AttackSeconds => _attackSeconds > 0f ? _attackSeconds : _attack.length;

        private void Show(State next)
        {
            bool changed = _state != next;
            _state = next;
            if (changed) _sprite.transform.localPosition = PositionOf(next);

            if (next == State.Attack || next == State.Hit)
            {
                // 素材にループ設定があっても1回で終わるよう、経過時間からコマを決める。
                float started = next == State.Attack ? _attackAt : _hitAt;
                PlayAt(_animator, next.ToString(), (Time.time - started) / ClipOf(next).length);
            }
            else if (changed)
            {
                _animator.speed = 1f;
                _animator.Play(next.ToString(), 0, 0f);
            }
        }

        /// <summary>指定した位置（0〜1）のコマで止めて見せる。</summary>
        internal static void PlayAt(Animator animator, string state, float progress)
        {
            animator.speed = 0f;
            animator.Play(state, 0, Mathf.Clamp(progress, 0f, 0.999f));
        }

        private Vector3 PositionOf(State state) => state == State.Move
            ? _basePosition + Vector3.Scale(_moveOffset, _baseScale)
            : _basePosition;

        private AnimationClip ClipOf(State state)
        {
            switch (state)
            {
                case State.Idle: return _idle;
                case State.Move: return _move;
                case State.Attack: return _attack;
                case State.Hit: return _hit;
                case State.Death: return _death;
                default: return null;
            }
        }

        // Animator が色を動かすクリップもあるので、その後の LateUpdate で上書きする。
        private void LateUpdate()
        {
            float hit = Mathf.Clamp01(1f - (Time.time - _hitAt) / _hitSeconds);
            if (hit <= 0f && !_flashing) return;
            _flashing = hit > 0f;
            if (_useHitColor) _sprite.color = Color.Lerp(_baseColor, _hitColor, hit);
            if (_useHitScale) _sprite.transform.localScale = _baseScale * Mathf.Lerp(1f, _hitScale, hit);
        }

        // 撃破と同時に本体が非表示になるため、見た目だけを複製して最後まで見せる。通知は1体につき1回。
        private void OnDied(EnemyData enemy)
        {
            if (enemy != _data || !_ready || !gameObject.scene.isLoaded) return;
            // クリップがなければ今の絵を消すので、移動の絵の補正もそのまま使う。
            Vector3 position = _death ? _basePosition : _sprite.transform.localPosition;
            var copy = Instantiate(_sprite, transform.TransformPoint(position), _sprite.transform.rotation);
            copy.transform.localScale = Vector3.Scale(transform.lossyScale, _baseScale);
            copy.color = _baseColor;
            copy.gameObject.AddComponent<EnemyDeathEffect>()
                .Play(State.Death.ToString(), _death ? _death.length / _deathSpeed : 0f, _fadeSeconds);
        }

#if UNITY_EDITOR
        /// <summary>再生しなくても、初期画像を Prefab 上で確かめられるようにする。</summary>
        [ContextMenu("初期画像を表示に反映")]
        private void ApplyInitialSprite()
        {
            if (!_sprite) return;
            UnityEditor.Undo.RecordObject(_sprite, "初期画像を表示に反映"); // Prefab に保存されるようにする
            _sprite.sprite = _initialSprite;
        }
#endif
    }
}
