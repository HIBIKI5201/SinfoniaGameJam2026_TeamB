using UnityEngine;

namespace Yamamoto.Player
{
    public sealed class RosaryShooter
    {
        public bool Charging { get; private set; }
        public float Progress { get; private set; }
        private double _start;
        private Vector2 _lastAim;

        public bool Ready(PlayerCommands input, double now, bool enough, float seconds)
        {
            if (!Charging && enough && (input.RosaryPressed || input.RosaryHeld))
            {
                Charging = true;
                _start = now;
            }
            Progress = Charging ? Mathf.Clamp01((float)(now - _start) / seconds) : 0f;
            return Charging && now + 0.0001 >= _start + seconds;
        }

        public void Complete(double now, bool restart, double duration)
        {
            Charging = restart;
            Progress = 0f;
            _start = now - _start >= duration * 2 ? now : _start + duration;
        }

        public Vector2 Aim(Camera camera, Vector2 mouse, Vector3 origin, Vector2 forward)
        {
            if (camera != null)
            {
                Ray ray = camera.ScreenPointToRay(mouse);
                if (Mathf.Abs(ray.direction.z) > 0.00001f)
                {
                    Vector2 delta = ray.GetPoint((origin.z - ray.origin.z) / ray.direction.z) - origin;
                    if (delta.sqrMagnitude > 0.0001f) _lastAim = delta.normalized;
                }
            }
            return _lastAim == Vector2.zero ? forward : _lastAim;
        }

        public void Cancel(bool clearAim = false)
        {
            Charging = false;
            Progress = 0f;
            if (clearAim) _lastAim = Vector2.zero;
        }
    }
}
