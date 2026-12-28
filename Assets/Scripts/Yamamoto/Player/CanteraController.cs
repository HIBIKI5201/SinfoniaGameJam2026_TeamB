using System;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>初期配置を受け取り、指定されたワールド方向にカンテラを等速で進める。</summary>
    [DisallowMultipleComponent]
    public sealed class CanteraController : MonoBehaviour
    {
        /// <summary>保持しているワールドXYの進行方向。初期化前はゼロ。</summary>
        public Vector2 MoveDirection { get; private set; }
        /// <summary>移動速度（ユニット/秒）。</summary>
        public float MoveSpeed => _moveSpeed;
        /// <summary>初期配置を受け取ったか。</summary>
        public bool IsInitialized { get; private set; }
        /// <summary>スクロールを有効にした状態か。速度0でも開始状態を保持する。</summary>
        public bool IsScrolling { get; private set; }
        /// <summary>ワールド進行方向が変わったとき、新しい単位ベクトルを通知。</summary>
        public event Action<Vector2> OnMoveDirectionChanged;
        /// <summary>速度が変わったとき、新しいユニット/秒を通知。</summary>
        public event Action<float> OnMoveSpeedChanged;

        /// <summary>指定位置に配置して停止する。成功後にSetScrollingEnabledで開始する。</summary>
        /// <param name="position">カンテラのワールドXY位置。</param>
        /// <param name="worldDirection">出入口等に向かうゼロ以外の方向。</param>
        /// <returns>座標・方向が有効ならtrue。失敗時も移動を止める。</returns>
        public bool Initialize(Vector2 position, Vector2 worldDirection)
        {
            _resumeAt = 0;
            IsScrolling = false;
            IsInitialized = false;
            if (!Finite(position) || !ValidDirection(worldDirection)) return false;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            IsInitialized = true;
            return TrySetMoveDirection(worldDirection);
        }

        /// <summary>プレイヤー基準で仮配置する。右向きで開始待ちになる。</summary>
        /// <param name="position">プレイヤーの中心（ワールドXY）。</param>
        /// <param name="axes">開始時の方向基準。</param>
        /// <returns>配置成功でtrue。</returns>
        public bool InitializeAbove(Vector2 position, PlayerAxes axes)
        {
            return Initialize(position + axes.ScreenToWorld(_initialOffset), axes.RightDirection);
        }

        /// <summary>速度を変えず、ワールド方向を設定する。</summary>
        /// <param name="worldMoveDirection">非ゼロのワールドXY方向。内部で正規化する。</param>
        /// <returns>同方向も成功。未配置・不正値はfalse。</returns>
        public bool TrySetMoveDirection(Vector2 worldMoveDirection)
        {
            if (!IsInitialized || !ValidDirection(worldMoveDirection)) return false;
            Vector2 next = worldMoveDirection.normalized;
            if (next == MoveDirection) return true;
            MoveDirection = next;
            OnMoveDirectionChanged?.Invoke(next);
            return true;
        }

        /// <summary>指定した瞬間の画面方向だけを変換する。その後の回転には追従しない。</summary>
        /// <param name="screenDirection">画面上下左右の単位ベクトル。</param>
        /// <param name="screenAxes">その時点で表示しているカメラの方向基準。</param>
        /// <returns>有効な方向を受け付けたときtrue。</returns>
        public bool TrySetScreenDirection(Vector2 screenDirection, PlayerAxes screenAxes)
        {
            if (screenDirection != Vector2.up && screenDirection != Vector2.down &&
                screenDirection != Vector2.left && screenDirection != Vector2.right) return false;
            return TrySetMoveDirection(screenAxes.ScreenToWorld(screenDirection));
        }

        /// <summary>実行中にも速度を変更する。負数・非有限値は無視する。</summary>
        /// <param name="moveSpeed">ユニット/秒。</param>
        public void SetMoveSpeed(float moveSpeed)
        {
            if (!float.IsFinite(moveSpeed) || moveSpeed < 0f || moveSpeed == _moveSpeed) return;
            _moveSpeed = moveSpeed;
            OnMoveSpeedChanged?.Invoke(moveSpeed);
        }

        /// <summary>初期配置の完了後にスクロールを許可する。</summary>
        /// <param name="isEnabled">trueで開始、falseで停止。</param>
        public void SetScrollingEnabled(bool isEnabled)
        {
            IsScrolling = IsInitialized && isEnabled;
        }

        /// <summary>進行方向を維持したまま、絵の上をカメラの上に合わせる。</summary>
        /// <param name="rotation">表示中のカメラのワールド回転。</param>
        public void AlignVisual(Quaternion rotation)
        {
            _visual.rotation = rotation;
        }

        [SerializeField] private Transform _visual;
        [SerializeField] private Vector2 _initialOffset = new Vector2(0f, 1.35f);
        [SerializeField, Min(0f)] private float _moveSpeed = 1f;

        [SerializeField, Min(0f), Tooltip("進路変更時だけ自動移動を止める秒数")]
        private float _turnPause = 0.15f;
        private double _resumeAt;
        internal void PauseScroll() => _resumeAt = Time.timeAsDouble + _turnPause;

        // 奇数回転で縦の短辺が新たにプレイヤーを切る場合だけ、全身が入る位置まで一度動かす。
        internal void CorrectTurn(BoxCollider2D box, SafeArea before, PlayerAxes axes)
        {
            transform.position += (Vector3)TurnOffset(transform.position, box, box.bounds.center,
                box.attachedRigidbody.linearVelocity, before, axes);
        }

        // 上の補正で動かす量。危険予告も同じ式で先に計算するので、位置と速度は引数で受け取る。
        internal Vector2 TurnOffset(Vector2 origin, BoxCollider2D box, Vector2 point, Vector2 velocity,
            SafeArea before, PlayerAxes axes)
        {
            if (Mathf.Abs(Mathf.DeltaAngle(before.RotationAngle, axes.RotationAngle)) % 180f < 1f) return Vector2.zero;
            var oldAxes = new PlayerAxes(Quaternion.Euler(0, 0, before.RotationAngle) * Vector2.down);
            var unturned = new SafeArea(origin, oldAxes, before.Height * 0.5f, CameraController.GameAspect);
            Vector2 scale = box.transform.lossyScale;
            float hx = Mathf.Abs(scale.x) * box.size.x * 0.5f;
            float hy = Mathf.Abs(scale.y) * box.size.y * 0.5f;
            if (!unturned.Overlaps(point, oldAxes.RightDirection * hx, oldAxes.UpDirection * hy, box.edgeRadius)) return Vector2.zero;
            float offset = Vector2.Dot(point - origin, axes.UpDirection);
            float half = hy + box.edgeRadius;
            float edge = Mathf.Abs(offset) - before.Height * 0.5f;
            if (edge <= half) return Vector2.zero; // 一部が残っている場合は補正対象外。

            // 外向きの慣性で即座に再退出しないように、次の物理1ステップ分だけ余白を取る。
            Vector2 outward = axes.UpDirection * Mathf.Sign(offset);
            float speed = Mathf.Max(0f, Vector2.Dot(velocity, outward));
            float margin = Mathf.Min(0.2f, speed * Time.fixedDeltaTime + 2f * Physics2D.defaultContactOffset);
            return outward * (edge + half + margin);
        }

        private void Update()
        {
            if (IsScrolling && Time.timeAsDouble >= _resumeAt)
                transform.position += (Vector3)(MoveDirection * (_moveSpeed * Time.deltaTime));
        }

        private static bool Finite(Vector2 value) => float.IsFinite(value.x) && float.IsFinite(value.y);

        private static bool ValidDirection(Vector2 value)
        {
            return Finite(value) && float.IsFinite(value.sqrMagnitude) && value.normalized != Vector2.zero;
        }
    }
}
