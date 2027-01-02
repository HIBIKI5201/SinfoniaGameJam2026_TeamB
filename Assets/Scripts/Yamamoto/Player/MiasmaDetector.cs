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
        /// <summary>今回の場外で、体が外へ出た瞬間に無敵だったか。猶予中に無敵が切れても残す。</summary>
        public bool ProtectedAtExit { get; private set; }
        /// <summary>そのときの無敵が、場外復帰で付いたものだったか。</summary>
        public bool RecoveryProtectedAtExit { get; private set; }
        internal CanteraController Lamp => _lamp;
        /// <summary>場外と確定するまでの猶予の倍率。本編で難易度ごとに変える。</summary>
        internal float GraceRate { get; set; } = 1f;

        private SafeAreaProvider _area;
        private BoxCollider2D _player;
        private CanteraController _lamp;
        private PlayerDamageReceiver _receiver;
        private bool _exited;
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
            _receiver = player != null ? player.GetComponent<PlayerDamageReceiver>() : null;
            Rearm();
            IsInside = true;
            DangerAfterTurn = false;
            Running = true;
        }

        public void EndPlay() => Running = false;

        /// <summary>復帰の後に、次の場外をもう一度通知できるようにする。</summary>
        internal void Rearm()
        {
            Notified = false;
            ResetExit();
        }

        private void ResetExit()
        {
            _outside = 0f;
            _exited = ProtectedAtExit = RecoveryProtectedAtExit = false;
        }

        private void RecordExit()
        {
            if (_exited) return;
            _exited = true;
            if (_receiver == null) return;
            ProtectedAtExit = _receiver.IsInvincible;
            RecoveryProtectedAtExit = _receiver.IsRecoveryProtection;
        }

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
            // 重力の回転中は数えず、完了してから0秒で数え直す。
            if (IsInside || Frame.Turning) { ResetExit(); return; }
            RecordExit();
            _outside += Time.deltaTime;
            if (_outside + 0.000001f < _settings.graceSeconds * GraceRate) return;
            Notified = true;
            OutOfBoundsRequested?.Invoke(this);
        }

        private void OnDestroy() => Destroy(_settings);
    }
}
