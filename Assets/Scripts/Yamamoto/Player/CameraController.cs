using UnityEngine;
using UnityEngine.UI;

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
        /// <summary>ズームの補間中のみtrue。</summary>
        public bool IsZooming => _elapsed < _duration;
        public float Zoom => _zoom;
        /// <summary>神の目を最後まで開いたときの、表示の高さの半分（ユニット）。</summary>
        public float EyeOrthographicSize => _normalSize * (_eye != null && _eye.Settings != null ? _eye.Settings.zoomFactor : 3f);
        public const float GameAspect = 16f / 9f;
        public Rect GamePixels { get; private set; }
        /// <summary>回転を無効化した場合も含む表示の方向基準。</summary>
        public PlayerAxes ScreenAxes => _rotate && _gravity != null ? _gravity.Axes : new PlayerAxes(Vector2.down);
        /// <summary>現在表示している通常視野の長方形。ズーム倍率には影響されない。</summary>
        public SafeArea NormalArea => new SafeArea(transform.position,
            new PlayerAxes(-transform.up), _normalSize, GameAspect);

        /// <summary>配置したカンテラとプレイヤーの重力を参照する。</summary>
        /// <param name="cantera">追従先。</param>
        /// <param name="gravity">重力方向の管理元。</param>
        public void Bind(CanteraController cantera, GravityController gravity)
        {
            if (_eye != null) _eye.OnDivineEyeStateChanged -= SetDivineEyeZoom;
            _eye = gravity != null ? gravity.GetComponent<DivineEyeController>() : null;
            if (_eye != null)
            {
                _eye.Bind(cantera, this);
                _eye.OnDivineEyeStateChanged += SetDivineEyeZoom;
            }
            _cantera = cantera;
            _gravity = gravity;
            if (TryGetComponent<MiasmaRenderer>(out var effects)) effects.Bind(_eye, cantera);
            // 本編と試練で同じ発光を使い、カメラのPrefabは変えない。
            if (!TryGetComponent<EnemyGlow>(out var glow)) glow = gameObject.AddComponent<EnemyGlow>();
            glow.Bind(_eye);
            if (TryGetComponent<MiasmaDetector>(out var detector) && gravity != null)
                detector.BeginPlay(gravity.GetComponent<BoxCollider2D>(), cantera);
        }

        /// <summary>通常視野を変更する。非正値・非有限値を無視する。</summary>
        /// <param name="size">通常視野の高さの半分（ユニット）。</param>
        public void SetNormalOrthographicSize(float size)
        {
            if (!float.IsFinite(size) || size <= 0f || !float.IsFinite(size * _zoom)) return;
            _normalSize = size;
            ApplySize();
        }

        /// <summary>表示だけを切り替える接続口。神の目の操作・演出は扱わない。</summary>
        /// <param name="isZoomedOut">trueで一時的な広角表示。</param>
        public void SetDivineEyeZoom(bool isZoomedOut)
        {
            var settings = _eye != null ? _eye.Settings : null;
            float maximum = settings != null ? settings.zoomFactor : 3f;
            float seconds = settings == null ? 0f : isZoomedOut ? settings.zoomOutSeconds : settings.zoomInSeconds;
            _fromZoom = _zoom;
            _toZoom = isZoomedOut ? maximum : 1f;
            _elapsed = 0f;
            _duration = seconds * Mathf.Abs(_toZoom - _fromZoom) / Mathf.Max(0.0001f, maximum - 1f);
            if (_duration <= 0f) _zoom = _toZoom;
            ApplySize();
        }

        public void ResetView()
        {
            if (TryGetComponent<MiasmaRenderer>(out var effects)) effects.ClearEffects();
            _zoom = _toZoom = _fromZoom = 1f;
            _elapsed = _duration = 0f;
            ApplySize();
        }

        /// <summary>回転同期の切り分け用。無効時はワールド上を画面上にする。</summary>
        /// <param name="enabled">trueで通常の重力同期。</param>
        public void SetRotationEnabled(bool enabled) => _rotate = enabled;

        [SerializeField] private CanteraController _cantera;
        [SerializeField] private GravityController _gravity;
        [SerializeField, Min(0.1f)] private float _normalSize = 4f;

        internal GravityController Gravity => _rotate ? _gravity : null;
        private DivineEyeController _eye;
        private void OnDestroy()
        {
            if (_eye != null) _eye.OnDivineEyeStateChanged -= SetDivineEyeZoom;
        }

        private Camera _camera;
        private bool _rotate = true;
        private float _zoom = 1f, _fromZoom = 1f, _toZoom = 1f, _elapsed, _duration;
        private RectTransform _firstBar, _secondBar;
        private int _width, _height;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            FitViewport();
            ApplySize();
        }

        private void LateUpdate()
        {
            FitViewport();
            if (IsZooming && (_eye != null ? _eye.ViewMoves : Time.timeScale > 0f))
            {
                _elapsed = Mathf.Min(_duration, _elapsed + Time.unscaledDeltaTime);
                if (_elapsed + 0.00001f >= _duration) _elapsed = _duration;
                _zoom = IsZooming ? Mathf.SmoothStep(_fromZoom, _toZoom, _elapsed / _duration) : _toZoom;
            }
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
            if (_camera != null) _camera.orthographicSize = _normalSize * _zoom;
        }

        // 画面外のOSポインターは動かさず、照準と射線で同じ点を共有する。
        public Vector2 ClampAim(Vector2 point)
        {
            Rect r = GamePixels;
            return new Vector2(Mathf.Clamp(point.x, r.xMin, r.xMax - 1f),
                Mathf.Clamp(point.y, r.yMin, r.yMax - 1f));
        }

        public static Rect ViewportPixels(int width, int height)
        {
            float w = Mathf.Min(width, height * GameAspect);
            float h = w / GameAspect;
            return new Rect((width - w) * 0.5f, (height - h) * 0.5f, w, h);
        }

        private void FitViewport()
        {
            var target = _camera.targetTexture;
            int width = target != null ? target.width : Screen.width;
            int height = target != null ? target.height : Screen.height;
            if (width <= 0 || height <= 0 || (_width == width && _height == height)) return;
            _width = width;
            _height = height;
            GamePixels = ViewportPixels(width, height);
            Rect r = new Rect(GamePixels.x / width, GamePixels.y / height,
                GamePixels.width / width, GamePixels.height / height);
            _camera.rect = r;
            _camera.aspect = GameAspect;

            if (_firstBar == null)
            {
                var canvas = new GameObject("Viewport bars", typeof(Canvas)).GetComponent<Canvas>();
                canvas.transform.SetParent(transform, false);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30;
                _firstBar = Bar(canvas);
                _secondBar = Bar(canvas);
            }
            bool sides = r.x > 0f;
            _firstBar.anchorMax = sides ? new Vector2(r.x, 1f) : new Vector2(1f, r.y);
            _secondBar.anchorMin = sides ? new Vector2(r.xMax, 0f) : new Vector2(0f, r.yMax);
        }

        private static RectTransform Bar(Canvas canvas)
        {
            var image = new GameObject("Black bar", typeof(Image)).GetComponent<Image>();
            image.raycastTarget = false;
            image.color = Color.black;
            var rect = image.rectTransform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
