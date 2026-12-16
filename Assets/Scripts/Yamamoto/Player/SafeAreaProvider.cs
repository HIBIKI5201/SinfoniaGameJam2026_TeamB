using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>カメラ追従後の通常視野を、状態のコピーを持たずに公開する。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CameraController))]
    public sealed class SafeAreaProvider : MonoBehaviour
    {
        /// <summary>中心のワールドXY。</summary>
        public Vector2 CenterPosition => _camera.NormalArea.CenterPosition;
        /// <summary>ワールドZ軸回りの角度（度）。</summary>
        public float RotationAngle => _camera.NormalArea.RotationAngle;
        /// <summary>通常視野の幅（ユニット）。</summary>
        public float Width => _camera.NormalArea.Width;
        /// <summary>通常視野の高さ（ユニット）。</summary>
        public float Height => _camera.NormalArea.Height;

        /// <summary>点が通常視野の中または境界上にあるか調べる。</summary>
        /// <param name="worldPosition">プレイヤーの中心などのワールドXY。</param>
        /// <returns>境界を含む内側ならtrue。</returns>
        public bool ContainsPoint(Vector2 worldPosition) => _camera.NormalArea.ContainsPoint(worldPosition);

        private CameraController _camera;
        private void Awake() => _camera = GetComponent<CameraController>();
    }
}
