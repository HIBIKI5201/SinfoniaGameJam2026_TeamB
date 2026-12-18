using System;
using UnityEngine;

namespace Yamamoto.Player
{
    public enum LastStandPreset { A, B, C }

    [Serializable]
    internal sealed class LastStandProfile
    {
        [Min(1)] public int powerMultiplier;
        [Min(0.02f)] public float bootsInterval;
        [Min(0.02f)] public float rosaryCharge;
        [Min(0.02f)] public float lifetime;
        [Min(0), Tooltip("0なら所持魂0でも発射可能")] public int bootsCost;
        [Min(1), Tooltip("最初に支払った魂で撃てる発数")] public int shotsPerPayment = 2;
        [Min(1)] public int rosaryCost;

        public LastStandProfile(int power, float interval, float charge, float life, int boots, int rosary)
        {
            powerMultiplier = power;
            bootsInterval = interval;
            rosaryCharge = charge;
            lifetime = life;
            bootsCost = boots;
            rosaryCost = rosary;
        }
    }

    [DisallowMultipleComponent, RequireComponent(typeof(PlayerShooter), typeof(DivineEyeController))]
    public sealed class PlayerLastStand : MonoBehaviour
    {
        [Header("残機0の射撃性能")]
        [SerializeField] private bool _enableBoost = true;
        [SerializeField] private LastStandPreset _preset = LastStandPreset.B;
        [SerializeField, Tooltip("発動時に一度だけ進路・重力変更の待ち時間を解除")]
        private bool _restoreDirection = true;
        [SerializeField] private LastStandProfile _a = new LastStandProfile(2, 0.08f, 0.8f, 2f, 1, 5);
        [SerializeField] private LastStandProfile _b = new LastStandProfile(1, 0.04f, 0.12f, 4f, 1, 5);
        [SerializeField] private LastStandProfile _c = new LastStandProfile(1, 0.04f, 0.12f, 4f, 0, 2);

        public bool Active { get; private set; }
        public LastStandPreset Preset => _preset;
        public event Action<bool> Changed;

        private PlayerShooter _shooter;
        private DivineEyeController _eye;
        private LastStandProfile Selected => _preset == LastStandPreset.A ? _a :
            _preset == LastStandPreset.B ? _b : _c;

        private void Awake()
        {
            _shooter = GetComponent<PlayerShooter>();
            _eye = GetComponent<DivineEyeController>();
        }

        public void Select(LastStandPreset preset)
        {
            if (_preset == preset) return;
            _preset = preset;
            if (Active) _shooter.SetProfile(Selected);
        }

        internal void SetActive(bool value)
        {
            value &= _enableBoost && isActiveAndEnabled;
            if (Active == value) return;
            Active = value;
            _shooter.SetProfile(value ? Selected : null);
            if (value && _restoreDirection) _eye.RestoreDirection();
            Changed?.Invoke(value);
        }

        private void OnDisable() => SetActive(false);
    }
}
