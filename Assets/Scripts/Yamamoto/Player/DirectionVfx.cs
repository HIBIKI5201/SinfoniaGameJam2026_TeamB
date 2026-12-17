using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>既存の画面用マテリアルに、成立した変更だけを描く。時間はポーズで止まる。</summary>
    internal sealed class DirectionVfx
    {
        // Unityのフレーム時刻の丸めで、出現や消去が1フレーム遅れるのを防ぐ。
        private const float TimeTolerance = 0.00001f;
        private readonly Material _panel;
        private readonly CanteraIndicatorSettings _settings;
        private double _turnStart, _routeStart;
        private int _sign;
        private Vector2 _direction;
        private int _changes;

        public DirectionVfx(Material panel, CanteraIndicatorSettings settings)
        {
            _panel = panel;
            _settings = settings;
        }

        public void Turn(int sign)
        {
            _sign = _settings.turn.enabled ? sign : 0;
            if (_sign == 0) _panel.SetVector("_Turn", Vector4.zero);
            _turnStart = Time.timeAsDouble;
        }

        public void Confirm(Vector2 direction, int changes)
        {
            // 同方向の確定でも既存の金色の矢印は光る。山形の再生は実変更だけ。
            if (_changes == changes) return;
            _changes = changes;
            if (!_settings.route.enabled) return;
            _direction = direction;
            _routeStart = Time.timeAsDouble;
        }

        public void Clear(int changes)
        {
            _changes = changes;
            _sign = 0;
            _direction = Vector2.zero;
            _panel.SetVector("_Turn", Vector4.zero);
            _panel.SetVector("_Route", Vector4.zero);
        }

        public void Draw(PlayerAxes axes, Vector2 playerFromLamp, float playerHeight, float pixelsPerUnit)
        {
            if (_sign != 0)
            {
                Vector2 center = Project(playerFromLamp, axes) * pixelsPerUnit;
                DrawTurn(center, playerHeight * pixelsPerUnit);
            }
            if (_direction != Vector2.zero) DrawRoute(Project(_direction, axes));
        }

        private static Vector2 Project(Vector2 world, PlayerAxes axes) =>
            new Vector2(Vector2.Dot(world, axes.RightDirection), Vector2.Dot(world, axes.UpDirection));

        private static float Ease(float progress, float power) =>
            1f - Mathf.Pow(1f - Mathf.Clamp01(progress), power);

        private static float Fade(float remaining, float seconds) =>
            seconds > 0f ? Mathf.Clamp01(remaining / seconds) : 1f;

        private void DrawTurn(Vector2 center, float height)
        {
            var s = _settings.turn;
            float t = (float)(Time.timeAsDouble - _turnStart);
            if (!s.enabled || t + TimeTolerance >= s.seconds)
            {
                _sign = 0;
                _panel.SetVector("_Turn", Vector4.zero);
                return;
            }

            // 中心だけを投影する。画面上の角度にカメラの回転を足さない。
            float angle = _sign * s.degrees * Mathf.Deg2Rad * Ease(t / s.seconds, s.easing);
            float radius = height * s.diameter * 0.5f;
            float head = s.head * radius;
            float ring = Mathf.Max(1, radius - head * 0.6f - s.colors.width);
            float gap = s.gap * Mathf.Deg2Rad + Mathf.Atan2(head * 0.45f, ring);
            float alpha = Fade(t, s.fadeIn) * Fade(s.seconds - t, s.fadeOut);
            _panel.SetVector("_Turn", new Vector4(center.x, center.y, ring, alpha));
            _panel.SetVector("_TurnAxis", new Vector4(Mathf.Cos(angle), Mathf.Sin(angle), _sign, head));
            _panel.SetVector("_TurnArc", new Vector4(Mathf.Sin(gap), -Mathf.Cos(gap),
                radius * s.thickness * 0.5f, s.colors.width));
            Tint("_TurnInk", s.colors.fill);
            Tint("_TurnRim", s.colors.outline);
            Tint("_TurnLight", s.colors.glow, s.colors.intensity);
        }

        private void DrawRoute(Vector2 axis)
        {
            var s = _settings.route;
            float t = (float)(Time.timeAsDouble - _routeStart);
            if (!s.enabled || t + TimeTolerance >= s.seconds)
            {
                _direction = Vector2.zero;
                _panel.SetVector("_Route", Vector4.zero);
                return;
            }

            float alpha = Fade(s.seconds - t, s.fadeOut);
            _panel.SetVector("_Route", new Vector4(axis.x, axis.y, alpha, s.colors.width));
            Tint("_RouteInk", s.colors.fill);
            Tint("_RouteRim", s.colors.outline);
            Tint("_RouteLight", s.colors.glow, s.colors.intensity);

            // 金色の現在方向と、先に動き始めた山形に重ならないよう間隔を確保する。
            float edge = _settings.offset + Mathf.Max(_settings.size, _settings.enlargedSize) * 0.5f;
            float start = Mathf.Max(s.offset, edge + s.gap + s.sizes.x * 0.5f);
            float delay = Mathf.Min(s.stagger, s.seconds / 3f);
            for (int i = 0; i < 3; i++)
            {
                float age = t - i * delay;
                float size = Mathf.Max(8f, s.sizes[i]);
                float offset = start + s.travel * Ease(age / (s.seconds - i * delay), s.easing);
                offset = Mathf.Max(offset, edge + s.gap + size * 0.5f);
                _panel.SetVector(i == 0 ? "_NearMark" : i == 1 ? "_MidMark" : "_FarMark",
                    new Vector4(offset, size, age >= -TimeTolerance ? 1f : 0f, 0));
                edge = offset + size * 0.5f;
                if (i < 2)
                {
                    // 次が出るまでの先行分を確保し、各山形を別々の時刻から動かす。
                    float lead = s.travel * Ease(delay / (s.seconds - i * delay), s.easing);
                    start += (size + Mathf.Max(8f, s.sizes[i + 1])) * 0.5f + s.gap + lead;
                }
            }
        }

        private void Tint(string property, Color color, float intensity = 1f)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear;
            _panel.SetVector(property, new Vector4(color.r, color.g, color.b, color.a * intensity));
        }
    }
}
