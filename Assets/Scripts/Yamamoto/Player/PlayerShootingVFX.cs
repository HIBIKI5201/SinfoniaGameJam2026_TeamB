using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>見た目だけを担当。ゲーム内時間に従い、集光粒子は胸元に追従させる。</summary>
    public sealed class PlayerShootingVFX : MonoBehaviour
    {
        [SerializeField] private Transform _charge;
        [SerializeField] private Transform _bootFlash;
        [SerializeField] private SpriteRenderer _ring;
        [SerializeField] private Sprite[] _frames;
        [SerializeField] private SpriteRenderer _cross;
        [SerializeField] private GameObject _temporaryCross;
        [SerializeField] private Sprite _crossSprite;
        [SerializeField] private float _crossWidth = 0.09f;

        public int Frame { get; private set; }
        public float Opacity { get; private set; }
        private ParticleSystem _glow, _flash, _impacts;
        private float _clock, _burst, _particles;
        private static readonly Color Ice = new Color(0.45f, 0.94f, 1f);
        private static readonly Color WhiteBlue = new Color(0.78f, 0.9f, 1f);

        private PlayerDamageVfx _damage;
        private bool Powered => _damage != null && _damage.EnhanceShots;

        internal void Burst(Color gold, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i * 2.4f;
                Vector2 v = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (1.3f + i % 5 * 0.6f);
                Emit(_impacts, transform.position, v, 0.35f + i % 4 * 0.08f, 0.045f,
                    i % 3 == 0 ? Color.white : gold);
            }
        }

        private void Awake()
        {
            _damage = GetComponent<PlayerDamageVfx>();
            _temporaryCross.SetActive(_crossSprite == null);
            if (_crossSprite != null)
            {
                _cross.sprite = _crossSprite;
                _cross.transform.localScale = Vector3.one * (_crossWidth / _crossSprite.bounds.size.x);
            }
            _glow = CreateEmitter(_charge.gameObject, false);
            _flash = CreateEmitter(_bootFlash.gameObject, false);
            _impacts = CreateEmitter(gameObject, true);
            Clear();
        }

        private ParticleSystem CreateEmitter(GameObject host, bool world)
        {
            var system = host.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = world ? 256 : 96;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var fade = system.sizeOverLifetime;
            fade.enabled = true;
            fade.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _ring.sharedMaterial;
            renderer.sortingOrder = 9;
            return system;
        }

        private static void Emit(ParticleSystem ps, Vector2 start, Vector2 velocity, float time, float size, Color color)
        {
            if (!ps.isPlaying) ps.Play(false);
            ps.Emit(new ParticleSystem.EmitParams {
                position = start, velocity = velocity, startLifetime = time, startSize = size, startColor = color
            }, 1);
        }

        public void Tick(float progress, bool firing, float width)
        {
            float dt = Time.deltaTime;
            if (progress > 0f)
            {
                bool peak = progress >= 0.8f;
                _particles += (peak ? 105f : 34f) * dt;
                while (_particles >= 1f)
                {
                    _particles--;
                    Vector2 start = Random.insideUnitCircle.normalized * Random.Range(0.16f, 0.42f);
                    float life = peak ? 0.095f : 0.22f;
                    Emit(_glow, start, -start / life, life, peak ? 0.05f : 0.03f,
                        peak ? Color.white : Powered ? _damage.Gold : new Color(0.61f, 0.82f, 1f, 0.65f));
                }
            }
            else _particles = 0;

            if (firing) Opacity = 1f;
            else if (_burst < 0.08f) Opacity = Mathf.Max(0, Opacity - dt / 0.15f);
            _burst = Mathf.Max(0, _burst - dt);
            _ring.enabled = Opacity > 0f;
            if (!_ring.enabled) { _clock = 0f; return; }
            Frame = Mathf.FloorToInt(_clock * 12f + 0.0001f) % _frames.Length;
            _clock += dt;
            _ring.sprite = _frames[Frame];
            _ring.transform.localScale = Vector3.one * (40f / 64f * width);
            Color ring = Powered ? _damage.Gold * (1f + _damage.TrailGlow) : Color.white;
            ring.a = Opacity * Mathf.Lerp(0.75f, 1f, _burst / 0.08f);
            _ring.color = ring;
        }

        public void Flash(bool rosary)
        {
            if (!rosary) { _burst = 0.08f; Opacity = 1f; }
            var system = rosary ? _glow : _flash;
            Emit(system, Vector2.zero, Vector2.zero, 0.09f, 0.16f, Color.white);
            for (int i = 0; i < 12; i++)
                Emit(system, Vector2.zero, Random.insideUnitCircle * 2.5f, 0.13f, 0.04f, Powered ? _damage.Gold : rosary ? WhiteBlue : Ice);
        }

        public void Impact(Vector2 position, bool enemy)
        {
            Emit(_impacts, position, Vector2.zero, 0.1f, enemy ? 0.13f : 0.09f, WhiteBlue);
            if (!enemy) return;
            for (int i = 0; i < 12; i++)
                Emit(_impacts, position, Random.insideUnitCircle * 2.8f, 0.2f, 0.035f, Ice);
        }

        /// <summary>体に付けたロザリオの絵を出し入れする。絵がないときは仮の十字を使う。</summary>
        internal void ShowRosary(bool visible)
        {
            _cross.enabled = visible;
            _temporaryCross.SetActive(visible && _crossSprite == null);
        }

        public void StopCasting()
        {
            _clock = _particles = Opacity = _burst = 0f;
            Frame = 0;
            if (_ring != null) _ring.enabled = false;
            if (_glow != null) _glow.Clear(false);
            if (_flash != null) _flash.Clear(false);
        }

        public void Clear()
        {
            StopCasting();
            if (_impacts != null) _impacts.Clear(false);
        }
    }
}
