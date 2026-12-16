using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>カンテラ中心で表示し、重力と同じ角度を補間せず適用する。</summary>
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class CameraController : MonoBehaviour
    {
        /// <summary>通常視野の高さの半分（ユニット）。</summary>
        public float NormalOrthographicSize => _normalSize;
        /// <summary>一時的な拡大縮小を含む表示の高さの半分（ユニット）。</summary>
        public float CurrentOrthographicSize => _camera.orthographicSize;
        /// <summary>ズームの補間中のみtrue。現段階では即時に倍率を適用する。</summary>
        public bool IsZooming => false;
        /// <summary>回転を無効化した場合も含む表示の方向基準。</summary>
        public PlayerAxes ScreenAxes => _rotate && _gravity != null ? _gravity.Axes : new PlayerAxes(Vector2.down);
        /// <summary>現在表示している通常視野の長方形。ズーム倍率には影響されない。</summary>
        public SafeArea NormalArea => new SafeArea(transform.position,
            new PlayerAxes(-transform.up), _normalSize, _camera.aspect);

        /// <summary>配置したカンテラとプレイヤーの重力を参照する。</summary>
        /// <param name="cantera">追従先。</param>
        /// <param name="gravity">重力方向の管理元。</param>
        public void Bind(CanteraController cantera, GravityController gravity)
        {
            _cantera = cantera;
            _gravity = gravity;
        }

        /// <summary>通常視野を変更する。非正値・非有限値を無視する。</summary>
        /// <param name="size">通常視野の高さの半分（ユニット）。</param>
        public void SetNormalOrthographicSize(float size)
        {
            if (!float.IsFinite(size) || size <= 0f || !float.IsFinite(size * _zoomFactor)) return;
            _normalSize = size;
            ApplySize();
        }

        /// <summary>表示だけを切り替える接続口。神の目の操作・演出は扱わない。</summary>
        /// <param name="isZoomedOut">trueで一時的な広角表示。</param>
        public void SetDivineEyeZoom(bool isZoomedOut)
        {
            _wideView = isZoomedOut;
            ApplySize();
        }

        /// <summary>回転同期の切り分け用。無効時はワールド上を画面上にする。</summary>
        /// <param name="enabled">trueで通常の重力同期。</param>
        public void SetRotationEnabled(bool enabled) => _rotate = enabled;

        [SerializeField] private CanteraController _cantera;
        [SerializeField] private GravityController _gravity;
        [SerializeField, Min(0.1f)] private float _normalSize = 4f;
        [SerializeField, Min(1f)] private float _zoomFactor = 1.5f;

        private Camera _camera;
        private bool _rotate = true;
        private bool _wideView;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            ApplySize();
        }

        private void LateUpdate()
        {
            ApplySize();
            if (_cantera == null || !_cantera.IsInitialized) return;
            Vector3 position = _cantera.transform.position;
            position.z = transform.position.z;
            Quaternion rotation = Quaternion.Euler(0f, 0f, ScreenAxes.RotationAngle);
            transform.SetPositionAndRotation(position, rotation);
            _cantera.AlignVisual(rotation);
        }

        private void ApplySize()
        {
            if (_camera != null) _camera.orthographicSize = _normalSize * (_wideView ? _zoomFactor : 1f);
        }
    }
}
