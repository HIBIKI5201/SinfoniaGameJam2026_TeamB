using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>現在のカンテラ中心を共有する3つの通常視野。先読み枠は警告専用。</summary>
    public readonly struct ActivityFrame
    {
        public SafeArea Current { get; }
        public SafeArea Previous { get; }
        public SafeArea Target { get; }
        public bool Turning { get; }

        public ActivityFrame(SafeArea current, GravityController gravity)
        {
            Current = Previous = Target = current;
            Turning = gravity != null && gravity.IsRotating;
            if (!Turning) return;
            Previous = At(current, gravity.StartAngle);
            Target = At(current, gravity.TargetAngle);
        }

        private static SafeArea At(SafeArea area, float angle)
        {
            Vector2 down = Quaternion.Euler(0, 0, angle) * Vector2.down;
            return new SafeArea(area.CenterPosition, new PlayerAxes(down),
                area.Height * 0.5f, CameraController.GameAspect);
        }

        public bool Contains(Vector2 point) => Current.ContainsPoint(point) ||
            (Turning && Previous.ContainsPoint(point));
    }

    /// <summary>カメラ追従後の通常視野を、状態のコピーを持たずに公開する。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CameraController))]
    public sealed class SafeAreaProvider : MonoBehaviour
    {
        public ActivityFrame Snapshot => new ActivityFrame(_camera.NormalArea, _camera.Gravity);
        /// <summary>中心のワールドXY。</summary>
        public Vector2 CenterPosition => _camera.NormalArea.CenterPosition;
        /// <summary>ワールドZ軸回りの角度（度）。</summary>
        public float RotationAngle => _camera.NormalArea.RotationAngle;
        /// <summary>通常視野の幅（ユニット）。</summary>
        public float Width => _camera.NormalArea.Width;
        /// <summary>通常視野の高さ（ユニット）。</summary>
        public float Height => _camera.NormalArea.Height;

        /// <summary>回転中は開始時と現在の枠の和集合で調べる。</summary>
        /// <param name="worldPosition">プレイヤーの中心などのワールドXY。</param>
        /// <returns>境界を含む内側ならtrue。</returns>
        public bool ContainsPoint(Vector2 worldPosition) => Snapshot.Contains(worldPosition);

        private CameraController _camera;
        private void Awake() => _camera = GetComponent<CameraController>();
    }
}
