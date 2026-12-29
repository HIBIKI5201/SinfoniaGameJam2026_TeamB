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
        private double _started;
        private bool _fromJump;

        /// <summary>反動の強さ。0が空中の初弾、1が通常の連射。発射間隔に左右されないよう経過時間で決める。</summary>
        public float Strength(double now, float rampSeconds)
        {
            // ジャンプからの長押しは既に上昇中なので、最初から通常の強さでつなぐ。
            if (_fromJump) return 1f;
            if (!Repeating) return 0f;
            return rampSeconds <= 0f ? 1f : (float)Math.Min(1.0, (now - _started) / rampSeconds);
        }

        public bool Ready(PlayerCommands input, bool grounded, bool jumped, double now, HolyBootsSettings settings)
        {
            if (grounded || !input.BootsHeld) Cancel();
            if (input.BootsPressed && (!grounded || (jumped && input.BootsHeld)))
            {
                _armed = true;
                _fromJump = jumped;
                Repeating = Sustained = false;
                _due = Math.Max(_cooldown, now + (jumped ? settings.jumpDelay : 0));
            }
            return !grounded && _armed && now + 0.0001 >= _due;
        }

        public void Fired(double now, double interval)
        {
            // 0.25秒は物理12.5刻み。遅れを次の期限に累積させず、一度に複数発も出さない。
            if (!Repeating) _started = now;
            _cooldown = now + interval;
            _due = now - _due >= interval ? _cooldown : _due + interval;
            Sustained = Repeating;
            Repeating = true;
        }

        public void Insufficient(double now)
        {
            Repeating = Sustained = false;
            _fromJump = false;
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
