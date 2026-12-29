using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>1発分の支払い、直進、貫通を担当する。再使用時は命中履歴を消す。</summary>
    public sealed class SoulShot
    {
        /// <summary>最初の有効な敵へダメージを渡す直前にtrueになる。</summary>
        public bool HasHit { get; private set; }

        /// <summary>射撃側が発射条件を確認し、弾を有効化する前に1回だけ支払いを試みる。</summary>
        /// <param name="souls">初期化済みの魂管理。</param>
        /// <param name="soulCost">1発に必要な正の魂の量。</param>
        /// <param name="projectile">準備した弾の単一のTrigger。敵側のテスト用タグは併用しない。</param>
        /// <returns>消費が成立した時のみtrue。失敗時、再入時、再試行時はfalse。</returns>
        public bool TrySpend(SoulManager souls, int soulCost, Collider2D projectile)
        {
            return Spend(souls, soulCost, projectile, false);
        }

        private bool Spend(SoulManager souls, int soulCost, Collider2D projectile, bool allowFree)
        {
            if (_attempted) return false;
            _attempted = true;

            if (souls == null || soulCost < (allowFree ? 0 : 1) || projectile == null || !projectile.isTrigger)
                return false;

            // EnemyHitBoxのBullet用固定ダメージと弾側の処理が重なる構成では発射しない。
            if (projectile.CompareTag("Bullet")) return false;

            // OnSoulChangedから再入する可能性があるため、試行済みの確定は消費より先。
            _paid = souls.TryConsumeSoul(soulCost);
            return _paid;
        }

        /// <summary>非貫通の弾から、接触した敵の親子で共有するHPへ一度だけ渡す。</summary>
        /// <param name="contact">弾のOnTriggerEnter2Dに届いた相手のCollider。</param>
        /// <param name="damageAmount">正のHPダメージ。</param>
        /// <param name="combo">魂報酬用の非負の倍率。HPダメージには掛けない。</param>
        /// <returns>支払い済みで、生きた敵への初回の命中を受理した時のみtrue。</returns>
        public bool TryHit(Collider2D contact, int damageAmount, float combo)
        {
            if (!_paid || HasHit || contact == null || damageAmount <= 0 ||
                !float.IsFinite(combo) || combo < 0f)
                return false;

            var enemy = contact.GetComponentInParent<EnemyData>();
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || enemy.CurrentHP <= 0f)
                return false;

            HasHit = true;
            enemy.TakeDamage(damageAmount, combo);
            return true;
        }

        public bool Active { get; private set; }
        public bool Rosary { get; private set; }
        public Vector2 Direction { get; private set; }
        public Vector2 Position { get; private set; }
        public float Speed { get; private set; }
        public float Radius { get; private set; }
        public float Remaining { get; private set; }
        public float Power { get; private set; }
        public bool Ready => _shape != null && _shape.isTrigger && !_shape.enabled && !_shape.CompareTag("Bullet");

        private GameObject _view;
        private CircleCollider2D _shape;
        private TrailRenderer _trail;
        private PlayerShooter _owner;
        private SpriteRenderer _sprite;
        private Color _baseTint, _trailStart, _trailEnd;

        private Material _baseMaterial;
        private Vector3 _baseScale;

        internal void Tint(PlayerDamageVfx effects)
        {
            if (_trail == null || _sprite == null) return;
            if (effects == null || !effects.EnhanceShots)
            {
                _sprite.sharedMaterial = _baseMaterial;
                _sprite.transform.localScale = _baseScale;
                _sprite.color = _baseTint;
                _trail.startColor = _trailStart;
                _trail.endColor = _trailEnd;
                return;
            }

            var light = effects.ShotLight(Rosary, _sprite.sprite);
            if (light == null)
            {
                _sprite.sharedMaterial = _baseMaterial;
                _sprite.transform.localScale = _baseScale;
                OriginalTint(effects.Gold, effects.TrailGlow);
                return;
            }
            // 発光の余白だけ表示子を拡大。親の直径、軌跡の幅、Cast半径は変えない。
            _sprite.transform.localScale = _baseScale * PlayerDamageVfx.LightScale;
            _sprite.sharedMaterial = light;
            _sprite.color = Color.white;
            Color trail = effects.ShotTrail;
            trail.a = _trailStart.a * effects.TrailOpacity;
            _trail.startColor = trail;
            trail.a = _trailEnd.a * effects.TrailOpacity;
            _trail.endColor = trail;
        }

        private void OriginalTint(Color tint, float glow)
        {
            if (_trail == null) return;
            Color ink = Rosary ? Color.Lerp(tint, Color.white, 0.46f) : tint;
            ink *= 1f + glow;
            ink.a = 1f;
            _sprite.color = ink;
            _trail.startColor = new Color(ink.r, ink.g, ink.b, _trailStart.a);
            _trail.endColor = new Color(tint.r, tint.g, tint.b, _trailEnd.a);
        }
        private float _diameter;
        private readonly HashSet<EnemyData> _hit = new HashSet<EnemyData>();
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(8);

        // 旧テストでは表示なしで支払いと単発命中だけを利用する。
        public SoulShot() { }

        internal SoulShot(GameObject view, bool rosary, PlayerShooter owner)
        {
            _view = view;
            Rosary = rosary;
            _owner = owner;
            _shape = view.GetComponent<CircleCollider2D>();
            _trail = view.GetComponent<TrailRenderer>();
            _sprite = view.GetComponentInChildren<SpriteRenderer>(true);
            if (_sprite != null)
            {
                _baseTint = _sprite.color;
                _baseMaterial = _sprite.sharedMaterial;
                _baseScale = _sprite.transform.localScale;
            }
            _trailStart = _trail.startColor;
            _trailEnd = _trail.endColor;
            _view.SetActive(false);
        }

        internal bool Launch(SoulManager souls, int cost, Vector2 origin, Vector2 direction,
            float speed, float life, float power, float diameter, float scale, bool allowFree = false)
        {
            if (!Ready || Active || speed <= 0 || life <= 0 || power <= 0 || direction == Vector2.zero)
                return false;

            _paid = _attempted = HasHit = false;
            _hit.Clear();
            if (!Spend(souls, cost, _shape, allowFree) || _owner.Ended) return false;
            Direction = direction.normalized;
            Position = origin;
            Speed = speed;
            Power = power;
            Remaining = life;
            _diameter = diameter;
            _view.transform.position = origin;
            Resize(scale);
            _view.SetActive(true);
            _trail.Clear();
            Active = true;
            return true;
        }

        private void Resize(float scale)
        {
            // 表示子の円は直径1。無効なTriggerは形状定義だけに使い、命中通知はCastに統一。
            float size = _diameter * scale;
            _view.transform.localScale = Vector3.one * size;
            Radius = size * _shape.radius;
            _trail.startWidth = size * 0.72f;
        }

        internal void Step(float seconds)
        {
            if (!Active || seconds <= 0f) return;
            float distance = Mathf.Min(Remaining, seconds) * Speed;
            Remaining -= seconds;
            var filter = new ContactFilter2D { useTriggers = true };
            // 現在の敵はIgnore Raycast。デフォルトの問い合わせでは除外される。
            filter.SetLayerMask(Physics2D.AllLayers);
            while (distance > 0f && Active)
            {
                Physics2D.CircleCast(Position, Radius, Direction, filter, _hits, distance);
                float nearest = float.PositiveInfinity;
                EnemyData target = null;
                foreach (var hit in _hits)
                {
                    if (hit.distance > nearest) continue;
                    if (PlayerMovement.IsTerrain(hit.collider) && !hit.collider.isTrigger)
                    {
                        nearest = hit.distance;
                        target = null;
                        continue;
                    }
                    var enemy = hit.collider.GetComponentInParent<EnemyData>();
                    if (enemy == null || _hit.Contains(enemy) || enemy.IsDead ||
                        !enemy.isActiveAndEnabled || enemy.CurrentHP <= 0f || !_owner.IsEnemyOnScreen(enemy, hit.collider)) continue;
                    // 等距離は地形を優先。親子Colliderは同一のEnemyDataに集約。
                    if (hit.distance == nearest && (target == null ||
                        target.GetInstanceID() <= enemy.GetInstanceID())) continue;
                    nearest = hit.distance;
                    target = enemy;
                }

                if (float.IsPositiveInfinity(nearest))
                {
                    Position += Direction * distance;
                    break;
                }
                Position += Direction * nearest;
                distance -= nearest;
                if (target == null)
                {
                    _owner.OnImpact(this, null, 0, false);
                    Stop();
                    return;
                }

                _hit.Add(target);
                if (!target.TryApplyDamage(Power, _owner.RewardMultiplier, out float lost, out bool killed))
                    continue;

                Power -= lost;
                bool firstHit = !HasHit;
                HasHit = true;
                _owner.OnImpact(this, target, lost, killed, firstHit);
                if (!Rosary || !killed || lost <= 0f || Power <= 0f)
                {
                    Stop();
                    return;
                }
                // 命中した時点の弾中心から小さい半径でもう一度検索する。
                Resize(1f);
            }
            _view.transform.position = Position;
            // 2秒から0.02秒を100回引いたfloatの端数で、余分な判定を行わない。
            if (Remaining <= 0.00001f)
            {
                Remaining = 0f;
                Stop();
            }
        }

        internal void Stop()
        {
            Active = false;
            Tint(null);
            // Play終了時はプレイヤーより先に弾の表示が破棄される場合がある。
            if (_trail != null) _trail.Clear();
            if (_view != null) _view.SetActive(false);
            _hit.Clear();
        }

        internal void Dispose()
        {
            if (_view != null) Object.Destroy(_view);
        }

        private bool _attempted;
        private bool _paid;
    }
}
