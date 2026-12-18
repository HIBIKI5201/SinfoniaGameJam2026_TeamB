using UnityEngine;

namespace Yamamoto.Player
{
    public sealed class RosaryShooter
    {
        public bool Charging { get; private set; }
        public float Progress { get; private set; }
        private double _start = double.NegativeInfinity;
        private Vector2 _lastAim;

        public bool Ready(PlayerCommands input, double now, bool enough, float seconds)
        {
            // 基準は最後に支払いが成功した時刻。持ち替えやボタン解放で短絡させない。
            Progress = Mathf.Clamp01((float)(now - _start) / Mathf.Max(0.001f, seconds));
            Charging = now + 0.00001 < _start + seconds;
            return !Charging && enough && (input.RosaryPressed || input.RosaryHeld);
        }

        public void Complete(double now, bool success, double duration)
        {
            if (!success) return;
            Charging = duration > 0;
            Progress = 0f;
            _start = now;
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
            if (!clearAim) return;
            Charging = false;
            Progress = 1f;
            _start = double.NegativeInfinity;
            _lastAim = Vector2.zero;
        }
    }
}
