using System.Collections.Generic;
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

    /// <summary>
    /// カメラ追従後の安全範囲を公開する。普段は通常視野と同じで、幽霊が憑依している間だけ縦横80％になる。
    /// 映る範囲（CameraController.NormalArea）は変えないので、攻撃が届く範囲は縮まない。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CameraController))]
    public sealed class SafeAreaProvider : MonoBehaviour
    {
        /// <summary>幽霊が1体以上憑依しているときの縦横の倍率。何体でも同じ。</summary>
        public const float GhostScale = 0.8f;
        /// <summary>憑依中の幽霊。憑依した順に並ぶ。</summary>
        public List<GhostControler> Ghosts { get; } = new List<GhostControler>();

        /// <summary>憑依した幽霊を登録する。同じ幽霊を二重に数えない。</summary>
        public void AttachGhost(GhostControler ghost)
        {
            if (!Ghosts.Contains(ghost)) Ghosts.Add(ghost);
        }

        /// <summary>倒された幽霊だけを外す。登録がなければ何もしない。</summary>
        public void DetachGhost(GhostControler ghost) => Ghosts.Remove(ghost);

        /// <summary>現在の安全範囲。場外判定・復帰先・危険予告・霧で共有する。</summary>
        public SafeArea ActivityArea
        {
            get
            {
                SafeArea view = _camera.NormalArea;
                if (Ghosts.Count == 0) return view;
                return new SafeArea(view.CenterPosition, new PlayerAxes(-_camera.transform.up),
                    view.Height * 0.5f * GhostScale, CameraController.GameAspect);
            }
        }

        public ActivityFrame Snapshot => new ActivityFrame(ActivityArea, _camera.Gravity);
        /// <summary>中心のワールドXY。</summary>
        public Vector2 CenterPosition => _camera.NormalArea.CenterPosition;
        /// <summary>ワールドZ軸回りの角度（度）。</summary>
        public float RotationAngle => _camera.NormalArea.RotationAngle;
        /// <summary>安全範囲の幅（ユニット）。</summary>
        public float Width => ActivityArea.Width;
        /// <summary>安全範囲の高さ（ユニット）。</summary>
        public float Height => ActivityArea.Height;

        /// <summary>回転中は開始時と現在の枠の和集合で調べる。</summary>
        /// <param name="worldPosition">プレイヤーの中心などのワールドXY。</param>
        /// <returns>境界を含む内側ならtrue。</returns>
        public bool ContainsPoint(Vector2 worldPosition) => Snapshot.Contains(worldPosition);

        private CameraController _camera;
        private void Awake() => _camera = GetComponent<CameraController>();
    }
}
