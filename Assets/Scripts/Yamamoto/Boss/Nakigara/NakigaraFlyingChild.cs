using System.Collections.Generic;
using UnityEngine;
using Yamamoto.EnemySpawn;
using Yamamoto.Player;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸が吐き出した子供スケルトンが、着地するまでの動き。本編の子供のPrefabに、飛んでいる間だけ付ける。
    /// 今の重力で曲がりながら回転して飛び、壁では軽く跳ね返る。床に着くとその重力のまま歩き出し、この部品は消える。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NakigaraFlyingChild : MonoBehaviour
    {
        private const float Floor = 0.7f; // 面の向きがこれより重力の反対に近ければ、床とみなす

        private readonly List<ContactPoint2D> _contacts = new List<ContactPoint2D>();
        private NakigaraBrain _boss;
        private NakigaraVomit _settings;
        private EnemyMovement _movement;
        private EnemyBody _shape;
        private Rigidbody2D _body;
        private BoxCollider2D _box;
        private SpriteRenderer _picture;
        private Vector3 _pictureRest;
        private Vector2 _velocity, _middle; // middle は体の中心（根から見た位置）
        private float _spin, _angle, _seconds;
        private Animator _animator;
        private AnimatorCullingMode _culling;
        private bool _harmless;

        /// <summary>生成した直後に1回呼ぶ。point は体の中心。</summary>
        internal void Launch(NakigaraBrain boss, Vector2 point, Vector2 velocity, float spin)
        {
            _boss = boss;
            _settings = boss.GetComponent<NakigaraVomit>();
            _movement = GetComponent<EnemyMovement>();
            _movement.enabled = false; // 歩くのと落ちるのは、着地するまで止める
            _shape = GetComponent<EnemyBody>();
            _body = GetComponent<Rigidbody2D>();
            _box = GetComponent<BoxCollider2D>();
            _animator = GetComponentInChildren<Animator>();
            // 画面に初めて映るときに Animator が普段の絵へ書き直すので、飛んでいる間は休ませない。
            _culling = _animator.cullingMode;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _picture = _animator.GetComponent<SpriteRenderer>();
            _pictureRest = _picture.transform.localPosition;
            _middle = _box.offset;
            _velocity = velocity;
            _spin = spin;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            transform.position = point - _middle;
            _body.position = point - _middle;
            _body.linearVelocity = velocity;
            SetHarmless(true);
            Show();
        }

        // 飛び出した直後だけ、シスターの体とぶつからない。弾はすぐに当たる。
        private void SetHarmless(bool harmless)
        {
            _harmless = harmless;
            int sister = 1 << _boss.SisterLayer;
            if (harmless) _box.excludeLayers |= sister;
            else if (_boss.Battle.State == BossState.Fighting) _box.excludeLayers &= ~sister;
        }

        // 撃破や撤退の後は、その場で止まって魂になるのを待つ。
        private bool IsOver => _boss.Battle.State.IsOver();

        private void FixedUpdate()
        {
            if (IsOver)
            {
                _body.linearVelocity = Vector2.zero;
                return;
            }
            _seconds += Time.fixedDeltaTime;
            if (_harmless && _seconds >= _settings.SafeSeconds) SetHarmless(false);

            Vector2 normal = TouchedSurface();
            if (normal != Vector2.zero)
            {
                if (Vector2.Dot(normal, -_boss.Gravity) > Floor && !_boss.IsTurning && Vector2.Dot(_velocity, normal) <= 0.01f)
                {
                    Land(normal);
                    return;
                }
                // 向かっていく面でだけ跳ね返る。離れていく途中の接触では変えない。
                if (Vector2.Dot(_velocity, normal) < 0f)
                {
                    _velocity = Vector2.Reflect(_velocity, normal);
                    _velocity -= normal * (Vector2.Dot(_velocity, normal) * (1f - _settings.Bounce));
                    _spin = -_spin;
                }
            }
            _velocity = Vector2.ClampMagnitude(
                _velocity + _boss.Gravity * (_settings.Acceleration * Time.fixedDeltaTime), _settings.MaxSpeed);
            _body.linearVelocity = _velocity;
        }

        // 触れている地形の面の向き。床があれば床を優先する。何にも触れていなければゼロ。
        private Vector2 TouchedSurface()
        {
            _body.GetContacts(_contacts);
            Vector2 found = Vector2.zero;
            foreach (var contact in _contacts)
            {
                if (!PlayerMovement.IsTerrain(contact.collider)) continue;
                if (found == Vector2.zero || Vector2.Dot(contact.normal, -_boss.Gravity) > Vector2.Dot(found, -_boss.Gravity))
                    found = contact.normal;
            }
            return found;
        }

        // 着いた床の向きに重力を決める。この後でシスターが重力を変えても、もう変わらない。
        private void Land(Vector2 normal)
        {
            Vector2 up = Mathf.Abs(normal.x) > Mathf.Abs(normal.y) ?
                new Vector2(Mathf.Sign(normal.x), 0f) : new Vector2(0f, Mathf.Sign(normal.y));
            Vector2 middle = (Vector2)transform.position + _middle;
            if (_boss.FindWall(middle, -up, 1f, out Vector2 floor, out _)) middle = floor;
            _picture.transform.localPosition = _pictureRest;
            _picture.transform.localRotation = Quaternion.identity;
            _movement.SetGravityEnum(NakigaraSummons.GravityOf(-up));
            transform.position = middle + up * _shape.PivotHeight;
            _body.position = transform.position;
            _body.linearVelocity = Vector2.zero;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Discrete;
            if (_harmless) SetHarmless(false);
            _animator.cullingMode = _culling;
            // 飛んできた向きへ歩き出す。
            GetComponent<SpriteRenderer>().flipX = Mathf.Abs(up.y) > 0.5f ? _velocity.x < 0f : _velocity.y < 0f;
            _movement.enabled = true;
            enabled = false;
            Destroy(this);
        }

        // 絵だけを差し替え、体の中心の周りで回す。EnemyVisual が絵を決めた後に行う。
        private void LateUpdate()
        {
            if (!IsOver) _angle += _spin * Time.deltaTime;
            Show();
        }

        private void Show()
        {
            _picture.sprite = _settings.FlySprite;
            Quaternion turn = Quaternion.Euler(0f, 0f, _angle);
            Vector3 middle = _middle;
            _picture.transform.localRotation = turn;
            _picture.transform.localPosition = middle + turn * (_pictureRest - middle);
        }
    }
}
