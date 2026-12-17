using UnityEngine;

namespace Yamamoto.Player
{
    public enum ShotPalette { Original, White, HolyWhite }

    /// <summary>被弾と残機0の描画。スプライトの共有材質と画面上の瘴気の状態は変更しない。</summary>
    [DefaultExecutionOrder(210), DisallowMultipleComponent]
    public sealed class PlayerDamageVfx : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _visual;
        [SerializeField] private Shader _shader;
        [Header("被弾と無敵")]
        [SerializeField] private bool _flash = true, _edge = true;
        [SerializeField, Min(0.01f)] private float _hitSeconds = 0.2f;
        [SerializeField] private bool _blinkStart = true, _blinkHit = true;
        [SerializeField, Min(0.02f)] private float _blinkInterval = 0.09f;
        [SerializeField, Range(0.1f, 1)] private float _minAlpha = 0.46f;
        [Header("超強化・発動")]
        [SerializeField] private bool _ring = true, _spark = true, _pulse = true;
        [SerializeField, Min(0.01f)] private float _burstSeconds = 0.48f;
        [SerializeField, Min(0.1f), Tooltip("ワールド単位の最大半径")] private float _radius = 2.2f;
        [SerializeField, Range(1, 96)] private int _particles = 34;
        [Header("超強化・継続")]
        [SerializeField] private bool _halo = true, _outline = true, _shots = true;
        [SerializeField] private Color _gold = new Color(1, 0.68f, 0.12f);
        [SerializeField, Range(0, 2)] private float _glow = 0.95f;
        [SerializeField, Range(0, 1)] private float _aura = 0.35f;
        [SerializeField, Range(0, 2)] private float _trailGlow = 0.55f;

        [Header("超強化弾のみ（魔法陣・オーラは従来色）")]
        [SerializeField] private ShotPalette _palette = ShotPalette.HolyWhite;
        [SerializeField] private Shader _shotShader;
        [SerializeField, Tooltip("Holy Whiteの弾本体。中心は白")]
        private Color _shotColor = new Color32(255, 253, 245, 255);
        [SerializeField, Tooltip("Holy Whiteの外側の発光")]
        private Color _shotGlowColor = new Color32(255, 242, 205, 255);
        [SerializeField, Range(0f, 1f), Tooltip("White / Holy Whiteの発光の強さ")]
        private float _shotGlowStrength = 0.48f;
        [SerializeField, Tooltip("Holy Whiteの軌跡。透明度は下の項目で調整")]
        private Color _trailColor = new Color32(255, 251, 234, 255);
        [SerializeField, Range(0f, 1f)] private float _trailOpacity = 0.82f;

        internal const float LightScale = 1.85f;
        private Material _bootsLight, _rosaryLight;
        private bool _refreshShots;

        public ShotPalette Palette => _palette;
        internal Color ShotTrail => _palette == ShotPalette.White ? Color.white : _trailColor;
        internal float TrailOpacity => _trailOpacity;

        public void SelectPalette(ShotPalette palette)
        {
            if (_palette == palette) return;
            _palette = palette;
            RefreshLights();
        }

        // 種類ごとに共有。プール内の各弾でMaterialを複製しない。
        internal Material ShotLight(bool rosary, Sprite sprite)
        {
            if (_palette == ShotPalette.Original || _shotShader == null) return null;
            if (rosary)
            {
                if (_rosaryLight == null) _rosaryLight = CreateLight(sprite, true);
                return _rosaryLight;
            }
            if (_bootsLight == null) _bootsLight = CreateLight(sprite, false);
            return _bootsLight;
        }

        private Material CreateLight(Sprite sprite, bool rosary)
        {
            var light = new Material(_shotShader);
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            light.SetVector("_UV", new Vector4((uv.x + uv.z) * 0.5f, (uv.y + uv.w) * 0.5f,
                2f / (uv.z - uv.x), 2f / (uv.w - uv.y)));
            light.SetFloat("_Expand", LightScale);
            light.SetFloat("_Rosary", rosary ? 1f : 0f);
            SetLightColors(light);
            return light;
        }

        private void SetLightColors(Material light)
        {
            if (light == null) return;
            bool white = _palette == ShotPalette.White;
            light.SetColor("_Body", white ? Color.white : _shotColor);
            light.SetColor("_Outer", white ? Color.white : _shotGlowColor);
            light.SetFloat("_Intensity", _shotGlowStrength);
        }

        private void RefreshLights()
        {
            _refreshShots = false;
            SetLightColors(_bootsLight);
            SetLightColors(_rosaryLight);
            if (_shooter != null) _shooter.RefreshTint();
        }

        private void OnValidate() => _refreshShots = true;

        internal bool EnhanceShots => Powered && _shots;
        internal Color Gold => _gold;
        internal float TrailGlow => _trailGlow;
        private bool Powered => Visible && _boost.Active;
        private bool Visible => isActiveAndEnabled && _visible && _damage.Playing;
        private bool _visible = true;
        private Material _normal, _effect;
        private Color _original;
        private PlayerDamageController _damage;
        private PlayerLastStand _boost;
        private PlayerShooter _shooter;
        private double _hitAt, _burstAt, _blinkAt;
        private bool _wasHit, _showing;

        private void Awake()
        {
            _damage = GetComponent<PlayerDamageController>();
            _boost = GetComponent<PlayerLastStand>();
            _shooter = GetComponent<PlayerShooter>();
            _normal = _visual.sharedMaterial;
            _original = _visual.color;
            _effect = new Material(_shader);
            ResetView();
        }

        private void OnEnable()
        {
            _damage.Damaged += OnDamage;
            _damage.InvincibilityChanged += OnProtection;
            _boost.Changed += OnBoost;
        }

        private void OnDamage(PlayerDamageInfo info)
        {
            _hitAt = Time.timeAsDouble;
            _wasHit = true;
        }

        private void OnProtection(bool value)
        {
            if (value) _blinkAt = Time.timeAsDouble;
            if (!_damage.Playing) ResetView();
        }

        private void OnBoost(bool active)
        {
            _burstAt = active ? Time.timeAsDouble : double.NegativeInfinity;
            if (active && Visible && _spark) GetComponent<PlayerShootingVFX>().Burst(_gold, _particles);
            _shooter.RefreshTint();
            if (!active) RestoreSprite();
        }

        internal void ResetView()
        {
            _wasHit = _showing = false;
            _hitAt = _burstAt = double.NegativeInfinity;
            RestoreSprite();
        }

        internal void Show(bool visible)
        {
            _visible = visible;
            _shooter.RefreshTint();
            if (!visible) RestoreSprite();
        }

        private void RestoreSprite()
        {
            if (_visual == null) return;
            _visual.color = _original;
            _visual.sharedMaterial = _normal;
        }

        private float Hit => Visible ? Mathf.Clamp01(1f - (float)(Time.timeAsDouble - _hitAt) / _hitSeconds) : 0;
        private float Burst => Powered ? Mathf.Clamp01(1f - (float)(Time.timeAsDouble - _burstAt) / _burstSeconds) : 0;

        private void LateUpdate()
        {
            if (_refreshShots) RefreshLights();
            if (!Visible)
            {
                if (_showing) ResetView();
                return;
            }
            _showing = true;
            float hit = _flash ? Hit : 0f;
            float burst = _pulse ? Mathf.Max(0, 3 * Burst - 2) : 0;
            bool blink = _damage.Receiver.IsInvincible && (_wasHit ? _blinkHit : _blinkStart);
            bool faded = blink && hit < 0.1f && (int)((Time.timeAsDouble - _blinkAt) / _blinkInterval) % 2 == 1;
            Color color = _original;
            if (faded) color.a *= _minAlpha;
            _visual.color = color;
            _visual.sharedMaterial = Powered || hit > 0f ? _effect : _normal;
            Color flash = hit > 0.72f || hit == 0 ? Color.white : new Color(1, 0.05f, 0.02f);
            flash.a = Mathf.Clamp01(Mathf.Max(1.4f * hit, burst));
            _effect.SetColor("_Flash", flash);
            Color edge = _gold;
            edge.a = Powered && _outline ? _glow : 0;
            _effect.SetColor("_Aura", edge);
        }

        internal void Draw(Material panel, Vector2 center, float scale)
        {
            float glow = Powered && _halo ? _aura * (0.86f + 0.14f * Mathf.Sin(Time.time * 8f)) : 0;
            panel.SetVector("_Hero", new Vector4(center.x, center.y, scale, glow));
            panel.SetColor("_HeroGold", _gold);
            panel.SetVector("_Damage", new Vector4(_edge ? Hit : 0, _ring ? Burst : 0,
                _radius * scale, _pulse ? Mathf.Max(0, Burst * 3 - 2) : 0));
        }

        private void OnDisable()
        {
            _damage.Damaged -= OnDamage;
            _damage.InvincibilityChanged -= OnProtection;
            _boost.Changed -= OnBoost;
            ResetView();
            _shooter.RefreshTint();
        }

        private void OnDestroy()
        {
            Destroy(_effect);
            if (_bootsLight != null) Destroy(_bootsLight);
            if (_rosaryLight != null) Destroy(_rosaryLight);
        }
    }
}
