using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>ワールド上のカンテラに追従し、画面上では半径の変わらない光粒の輪を作る。</summary>
    internal sealed class CanteraAura
    {
        private readonly CanteraIndicatorSettings _tuning;
        private readonly bool _gravity;
        private readonly ParticleSystem _system;
        private readonly ParticleSystem.Particle[] _points = new ParticleSystem.Particle[96];
        private float _age, _flash, _visibility;
        private bool _started, _wasReady;

        public float OptionVisibility { get; private set; }
        public float RingOpacity { get; private set; }
        /// <summary>輪の現れ具合。0で見えず、1で出そろう。明滅は含まない。</summary>
        public float Visibility => _visibility;
        public float Pulse { get; private set; }

        public CanteraAura(Transform camera, CanteraIndicatorSettings settings, bool gravity = false)
        {
            _tuning = settings;
            _gravity = gravity;
            _system = new GameObject(gravity ? "Gravity | Aura" : "Cantera | Aura").AddComponent<ParticleSystem>();
            _system.transform.SetParent(camera, false);
            _system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _system.main;
            main.playOnAwake = false;
            main.maxParticles = _points.Length;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            // 粒子位置はカメラ追従後に更新。寿命と速度の自動進行は使わない。
            main.simulationSpeed = 0;
            var emission = _system.emission;
            emission.enabled = false;
            var shape = _system.shape;
            shape.enabled = false;
            _system.GetComponent<ParticleSystemRenderer>().sortingOrder = 11;
        }

        public void Bind(Material shared) => _system.GetComponent<ParticleSystemRenderer>().sharedMaterial = shared;

        public void Clear()
        {
            if (_system != null) _system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _started = _wasReady = false;
            _age = _flash = _visibility = OptionVisibility = RingOpacity = Pulse = 0;
        }

        private static float Fade(float value, bool show, float seconds, float dt)
        {
            float target = show ? 1 : 0;
            return seconds <= 0 ? target : Mathf.MoveTowards(value, target, dt / seconds);
        }

        public void Tick(Vector3 center, float pixel, bool ready, float dt)
        {
            if (!_started)
            {
                _started = true;
                _wasReady = ready;
                _visibility = OptionVisibility = ready ? 1 : 0;
            }
            float seconds = _gravity ? _tuning.gravityFlashSeconds : _tuning.readySeconds;
            if (ready && !_wasReady) _flash = seconds;
            if (!ready) _flash = 0;
            _wasReady = ready;

            _visibility = Fade(_visibility, ready, ready ? _tuning.appearSeconds : _tuning.vanishSeconds, dt);
            OptionVisibility = Fade(OptionVisibility, ready,
                ready ? _tuning.optionInSeconds : _tuning.optionOutSeconds, dt);
            Pulse = (_gravity ? _tuning.gravityBoost : _tuning.readyBoost) * _flash / Mathf.Max(0.001f, seconds);
            _flash = Mathf.Max(0, _flash - dt);
            if (_visibility <= 0)
            {
                if (_system.isPlaying) _system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                RingOpacity = 0;
                return;
            }

            _age += dt;
            _system.transform.position = center;
            float cycle = Mathf.PI * 2 * _age / Mathf.Max(0.1f, _tuning.breatheSeconds);
            float breath = 1 - _tuning.breatheStrength * (0.5f + 0.5f * Mathf.Cos(cycle));
            RingOpacity = _visibility * (_gravity ? _tuning.gravityOpacity : _tuning.auraOpacity) * breath;
            float baseRadius = _gravity ? _tuning.gravityRadius : _tuning.auraRadius;
            Color color = _gravity ? _tuning.gravityColor : _tuning.auraColor;
            int count = Mathf.Clamp(_tuning.auraCount, 1, _points.Length);
            float spin = _age * _tuning.spinSpeed;
            for (int i = 0; i < count; i++)
            {
                // 少数の粒だけを逆行させる。射撃用の乱数は進めない。
                float drift = _age * _tuning.moteSpeed * (i % 4 == 0 ? -1f : 1f);
                float angle = Mathf.Deg2Rad * (360f * i / count + spin + drift);
                float shimmer = 0.5f + 0.5f * Mathf.Sin(2 * cycle + i * 2.4f);
                float radius = baseRadius + 3.5f * Mathf.Sin(i * 4.1f + cycle);
                Color tint = Color.Lerp(color, Color.white, shimmer * 0.9f);
                tint.a = Mathf.Clamp01(RingOpacity * (0.74f + 0.6f * shimmer + Pulse));
                _points[i].position = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * pixel);
                _points[i].startSize = _tuning.moteSize * pixel * (0.58f + 0.59f * shimmer + Pulse * 0.55f);
                _points[i].startColor = tint;
                _points[i].remainingLifetime = _points[i].startLifetime = 1f;
            }
            if (!_system.isPlaying) _system.Play();
            _system.SetParticles(_points, count);
        }
    }
}
