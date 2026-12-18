using System;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>カメラ追従後、射撃精算前に一度だけ判定。勝敗確定は受信側に任せる。</summary>
    [DefaultExecutionOrder(210)]
    [RequireComponent(typeof(SafeAreaProvider), typeof(CameraController))]
    [DisallowMultipleComponent]
    public sealed class MiasmaDetector : MonoBehaviour
    {
        [SerializeField] private ActivityAreaSettings _settings;
        public ActivityAreaSettings Settings => _settings;
        public ActivityFrame Frame { get; private set; }
        public Vector2 PlayerCenter { get; private set; }
        public Vector4 Distances { get; private set; }
        public bool IsInside { get; private set; }
        public bool DangerAfterTurn { get; private set; }
        public bool Notified { get; private set; }
        public bool Running { get; private set; }
        public event Action<MiasmaDetector> OutOfBoundsRequested;

        private SafeAreaProvider _area;
        private BoxCollider2D _player;
        private CanteraController _lamp;
        private float _outside;

        private void Awake()
        {
            _area = GetComponent<SafeAreaProvider>();
            _settings = _settings != null ? Instantiate(_settings) : ScriptableObject.CreateInstance<ActivityAreaSettings>();
        }

        public void BeginPlay(BoxCollider2D player, CanteraController lamp)
        {
            _player = player;
            _lamp = lamp;
            Notified = false;
            _outside = 0f;
            IsInside = true;
            DangerAfterTurn = false;
            Running = true;
        }

        public void EndPlay() => Running = false;

        private void LateUpdate()
        {
            if (!Running || Time.timeScale <= 0f || _lamp == null || !_lamp.IsInitialized ||
                _player == null || !_player.isActiveAndEnabled) return;

            Frame = _area.Snapshot;
            PlayerCenter = _player.bounds.center;
            Distances = Frame.Current.Margins(PlayerCenter);
            IsInside = Frame.Current.Overlaps(_player) || (Frame.Turning && Frame.Previous.Overlaps(_player));
            DangerAfterTurn = Frame.Turning && !Frame.Target.Overlaps(_player);
            if (Notified) return;
            if (IsInside) { _outside = 0f; return; }
            _outside += Time.deltaTime;
            if (_outside + 0.000001f < _settings.graceSeconds) return;
            Notified = true;
            OutOfBoundsRequested?.Invoke(this);
        }

        private void OnDestroy() => Destroy(_settings);
    }
}
