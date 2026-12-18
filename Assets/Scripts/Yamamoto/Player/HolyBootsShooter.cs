using System;

namespace Yamamoto.Player
{
    /// <summary>押し直しで初弾に戻す。着地しても前弾の間隔は維持する。</summary>
    public sealed class HolyBootsShooter
    {
        public bool Repeating { get; private set; }
        private bool _armed;
        public bool Sustained { get; private set; }
        private double _due;
        private double _cooldown;

        public bool Ready(PlayerCommands input, bool grounded, bool jumped, double now, HolyBootsSettings settings)
        {
            if (grounded || !input.BootsHeld) Cancel();
            if (input.BootsPressed && (!grounded || (jumped && input.BootsHeld)))
            {
                _armed = true;
                Repeating = Sustained = false;
                _due = Math.Max(_cooldown, now + (jumped ? settings.jumpDelay : 0));
            }
            return !grounded && _armed && now + 0.0001 >= _due;
        }

        public void Fired(double now, double interval)
        {
            // 0.25秒は物理12.5刻み。遅れを次の期限に累積させず、一度に複数発も出さない。
            _cooldown = now + interval;
            _due = now - _due >= interval ? _cooldown : _due + interval;
            Sustained = Repeating;
            Repeating = true;
        }

        public void Insufficient(double now)
        {
            Repeating = Sustained = false;
            _due = now;
        }

        public void Cancel()
        {
            _armed = false;
            Repeating = Sustained = false;
        }

        public void Reset()
        {
            Cancel();
            _cooldown = 0;
        }
    }
}
