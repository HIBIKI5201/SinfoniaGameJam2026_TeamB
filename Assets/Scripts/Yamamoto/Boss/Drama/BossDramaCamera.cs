using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 演出の間だけ、いつもの「灯を中心に映すカメラ」の結果を上書きする。
    /// 終わって手放すと、次のフレームからいつもの映し方に戻る。
    /// </summary>
    [DefaultExecutionOrder(205)] // CameraController（200）が場所を決めた後
    [DisallowMultipleComponent]
    public sealed class BossDramaCamera : MonoBehaviour
    {
        /// <summary>今、演出が映す場所を決めているか。</summary>
        public bool IsTaken { get; private set; }
        public Vector2 Position { get; private set; }
        public float Size { get; private set; }
        public float Angle { get; private set; }
        /// <summary>画面の横の長さが、縦の何倍か。</summary>
        public float Aspect => _camera.aspect;

        private CameraController _follow;
        private Camera _camera;
        private CanteraController _lamp;
        private Vector2 _fromPosition, _toPosition;
        private float _fromSize, _toSize, _elapsed, _seconds;
        private bool _ownAngle; // trueなら、重力に合わせずに自分で傾きを決める
        private float _fromAngle, _toAngle, _turned, _turnSeconds;

        public void Bind(CameraController follow, CanteraController lamp)
        {
            _follow = follow;
            _camera = follow.GetComponent<Camera>();
            _lamp = lamp;
        }

        /// <summary>今映っている場所と広さのまま、演出が受け持つ。神の目で広がっていても飛ばない。</summary>
        public void Take()
        {
            IsTaken = true;
            _ownAngle = false;
            Position = _follow.transform.position;
            Size = _camera.orthographicSize;
            Angle = _follow.transform.eulerAngles.z;
            MoveTo(Position, Size, 0f);
        }

        /// <summary>seconds 秒かけて動かす。0ならすぐに移る。</summary>
        public void MoveTo(Vector2 position, float size, float seconds)
        {
            _fromPosition = Position;
            _fromSize = Size;
            _toPosition = position;
            _toSize = size;
            _elapsed = 0f;
            _seconds = seconds;
        }

        /// <summary>動いている途中で、行き先だけを変える。</summary>
        public void Aim(Vector2 position, float size)
        {
            _toPosition = position;
            _toSize = size;
        }

        /// <summary>重力の向きとは別に、画面の傾きだけを動かす。</summary>
        public void TurnTo(float angle, float seconds)
        {
            _ownAngle = true;
            _fromAngle = Angle;
            _toAngle = angle;
            _turned = 0f;
            _turnSeconds = seconds;
        }

        /// <summary>画面の傾きを、いつものように重力に合わせる。</summary>
        public void FollowAngle() => _ownAngle = false;

        /// <summary>いつもの映し方に戻す。</summary>
        public void Release() => IsTaken = false;

        private void LateUpdate()
        {
            if (!IsTaken) return;
            _elapsed += Time.deltaTime;
            _turned += Time.deltaTime;
            float rate = RateOf(_elapsed, _seconds);
            Position = Vector2.Lerp(_fromPosition, _toPosition, rate);
            Size = Mathf.Lerp(_fromSize, _toSize, rate);
            // CameraController が先に動いているので、そこに今の重力の傾きが入っている。
            Angle = _ownAngle ? Mathf.LerpAngle(_fromAngle, _toAngle, RateOf(_turned, _turnSeconds)) :
                _follow.transform.eulerAngles.z;

            Quaternion rotation = Quaternion.Euler(0f, 0f, Angle);
            _follow.transform.SetPositionAndRotation(
                new Vector3(Position.x, Position.y, _follow.transform.position.z), rotation);
            _camera.orthographicSize = Size;
            _lamp.AlignVisual(rotation);
        }

        private static float RateOf(float elapsed, float seconds) =>
            seconds > 0f ? Mathf.SmoothStep(0f, 1f, elapsed / seconds) : 1f;
    }
}
