using System;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>現在の重力に合わせたワールドXYの上下左右。速度や進行方向は保持しない。</summary>
    public readonly struct PlayerAxes
    {
        public Vector2 GravityDirection { get; }
        public Vector2 UpDirection => -GravityDirection;
        public Vector2 RightDirection => new Vector2(-GravityDirection.y, GravityDirection.x);
        /// <summary>カメラと姿勢が共有するワールドZ軸まわりの角度（度）。</summary>
        public float RotationAngle => Mathf.Atan2(RightDirection.y, RightDirection.x) * Mathf.Rad2Deg;

        /// <summary>ワールドXYの重力方向を正規化する。正規化できない値は受け付けない。</summary>
        public PlayerAxes(Vector2 gravityDirection)
        {
            GravityDirection = gravityDirection.normalized;
            if (!(GravityDirection.sqrMagnitude > 0f))
                throw new ArgumentException("有効な重力方向が必要です。", nameof(gravityDirection));
        }

        /// <summary>画面基準の方向をワールドXYへ変換する。カンテラは指定時の結果を保持する。</summary>
        public Vector2 ScreenToWorld(Vector2 screenDirection)
        {
            return RightDirection * screenDirection.x + UpDirection * screenDirection.y;
        }
    }

    /// <summary>カメラ更新後に描画と瘴気判定で共有する通常視野。長さはUnityユニット。</summary>
    public readonly struct SafeArea
    {
        public Vector2 CenterPosition { get; }
        public float RotationAngle => _axes.RotationAngle;
        public float Width { get; }
        public float Height { get; }

        /// <param name="centerPosition">カンテラに追従したカメラ中心のワールドXY。</param>
        /// <param name="axes">表示中のカメラと同時点の座標軸。</param>
        /// <param name="normalOrthographicSize">ズーム前の通常視野の高さの半分。</param>
        /// <param name="aspect">表示幅÷高さ。</param>
        public SafeArea(Vector2 centerPosition, PlayerAxes axes, float normalOrthographicSize, float aspect)
        {
            if (axes.GravityDirection.sqrMagnitude == 0f)
                throw new ArgumentException("座標軸が未設定です。", nameof(axes));
            if (!float.IsFinite(centerPosition.x) || !float.IsFinite(centerPosition.y))
                throw new ArgumentException("中心座標が不正です。", nameof(centerPosition));

            CenterPosition = centerPosition;
            _axes = axes;
            Height = normalOrthographicSize * 2f;
            Width = Height * aspect;
            if (!float.IsFinite(Height) || Height <= 0f)
                throw new ArgumentOutOfRangeException(nameof(normalOrthographicSize));
            if (!float.IsFinite(Width) || Width <= 0f)
                throw new ArgumentOutOfRangeException(nameof(aspect));

            // 原点から遠いほどfloatの位置の刻みが粗くなる。座標の加減算と回転の丸め分を許容する。
            const float floatPrecision = 1.1920929e-7f; // 1fとその次のfloat値の差
            _roundingMargin = floatPrecision *
                (Mathf.Abs(centerPosition.x) + Mathf.Abs(centerPosition.y) + Width + Height);
        }

        /// <summary>ワールドXYの点を画面の2軸に投影し、境界を含む矩形内ならtrue。</summary>
        public bool ContainsPoint(Vector2 worldPosition)
        {
            Vector2 offset = worldPosition - CenterPosition;
            return Width > 0f &&
                Mathf.Abs(Vector2.Dot(offset, _axes.RightDirection)) <= Width * 0.5f + _roundingMargin &&
                Mathf.Abs(Vector2.Dot(offset, _axes.UpDirection)) <= Height * 0.5f + _roundingMargin;
        }

        /// <summary>左・右・下・上への距離。負値はその辺を越えた長さの符号反転。</summary>
        public Vector4 Margins(Vector2 worldPosition)
        {
            Vector2 delta = worldPosition - CenterPosition;
            float x = Vector2.Dot(delta, _axes.RightDirection);
            float y = Vector2.Dot(delta, _axes.UpDirection);
            return new Vector4(Width * 0.5f + x, Width * 0.5f - x,
                Height * 0.5f + y, Height * 0.5f - y);
        }

        // 分離軸は活動範囲の2辺と対象の2辺。画面の回転中もワールドAABBに拡大しない。
        internal bool Overlaps(Vector2 center, Vector2 halfX, Vector2 halfY, float radius = 0f)
        {
            var delta = center - CenterPosition;
            return IntersectsOn(_axes.RightDirection, delta, halfX, halfY, radius) &&
                   IntersectsOn(_axes.UpDirection, delta, halfX, halfY, radius) &&
                   IntersectsOn(halfX.normalized, delta, halfX, halfY, radius) &&
                   IntersectsOn(halfY.normalized, delta, halfX, halfY, radius);
        }

        private bool IntersectsOn(Vector2 axis, Vector2 delta, Vector2 x, Vector2 y, float radius)
        {
            float limit = Mathf.Abs(Vector2.Dot(axis, _axes.RightDirection)) * Width * 0.5f +
                          Mathf.Abs(Vector2.Dot(axis, _axes.UpDirection)) * Height * 0.5f +
                          Mathf.Abs(Vector2.Dot(axis, x)) + Mathf.Abs(Vector2.Dot(axis, y));
            return Mathf.Abs(Vector2.Dot(delta, axis)) <= limit + radius + _roundingMargin;
        }

        internal bool Overlaps(BoxCollider2D box)
        {
            var t = box.transform;
            return Overlaps(box.bounds.center, t.TransformVector(Vector2.right * (box.size.x * 0.5f)),
                t.TransformVector(Vector2.up * (box.size.y * 0.5f)), box.edgeRadius);
        }

        private readonly PlayerAxes _axes;
        private readonly float _roundingMargin;
    }
}
