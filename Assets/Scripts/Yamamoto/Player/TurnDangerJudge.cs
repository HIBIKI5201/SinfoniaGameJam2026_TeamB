using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>重力を変えた後に起きる危険。両方が同時に付くこともある。</summary>
    [Flags]
    public enum TurnDanger
    {
        None = 0,
        /// <summary>何も操作しないと、画面内のどの足場にも着地できない。</summary>
        NoFloor = 1,
        /// <summary>回転が終わってすぐ、体が画面の外へ出る。</summary>
        OutOfArea = 2
    }

    /// <summary>1つの向きについての予測結果。</summary>
    public readonly struct TurnForecast
    {
        public TurnDanger Danger { get; }
        /// <summary>着地したときの体の中心。着地しないときはnull。</summary>
        public Vector2? Landing { get; }

        public TurnForecast(TurnDanger danger, Vector2? landing)
        {
            Danger = danger;
            Landing = landing;
        }
    }

    /// <summary>
    /// 「今この向きに重力を変え、その後は何も操作しなかったら」を、物理と同じ時間刻みで先に計算する。
    /// 判定だけを行い、プレイヤーやカンテラは動かさない。表示と通知も知らない。
    /// </summary>
    internal sealed class TurnDangerJudge
    {
        private const float LongestFall = 3f; // これ以上は先を調べない（秒）
        private const float SoonSeconds = 0.5f; // 回転後この秒数以内に画面外へ出たら「すぐ場外」
        private const float Gap = 0.01f; // 地形に食い込まないように残す隙間

        private readonly BoxCollider2D _box;
        private readonly Rigidbody2D _body;
        private readonly PlayerMovement _movement;
        private readonly GravityController _gravity;
        private readonly CanteraController _lamp;
        private readonly SafeAreaProvider _safeArea;
        private readonly float _grace;
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(8);
        private readonly List<Collider2D> _overlaps = new List<Collider2D>(8);
        private ContactFilter2D _solid = new ContactFilter2D { useTriggers = false };

        private Vector2 _point, _velocity;
        private Vector2 _half; // 角の丸みを含む体の半分の大きさ

        /// <param name="grace">場外と確定するまでの秒数。</param>
        internal TurnDangerJudge(BoxCollider2D box, CanteraController lamp, CameraController camera, float grace)
        {
            _box = box;
            _body = box.attachedRigidbody;
            _movement = box.GetComponent<PlayerMovement>();
            _gravity = box.GetComponent<GravityController>();
            _lamp = lamp;
            _safeArea = camera.GetComponent<SafeAreaProvider>();
            _grace = grace;
        }

        /// <param name="quarterTurns">90度単位の回転数。プラスが反時計回り。</param>
        internal TurnForecast Judge(int quarterTurns)
        {
            Vector2 scale = _box.transform.lossyScale;
            _half = new Vector2(Mathf.Abs(scale.x) * _box.size.x, Mathf.Abs(scale.y) * _box.size.y) * 0.5f
                + Vector2.one * _box.edgeRadius;
            _point = _body.position;
            _velocity = _body.linearVelocity;

            SafeArea before = _safeArea.ActivityArea;
            float from = _gravity.Axes.RotationAngle;
            float to = from + quarterTurns * 90f;
            float turnSeconds = _gravity.TurnSeconds(quarterTurns);
            PlayerAxes axes = AxesAt(to);
            Vector2 lamp = _lamp.transform.position;
            Vector2 scroll = _lamp.IsScrolling ? _lamp.MoveDirection * _lamp.MoveSpeed : Vector2.zero;
            float dt = Time.fixedDeltaTime;

            // 1. 回転中。蔦につかまっているときは、回り終わるまで動かない。
            for (float time = dt; time < turnSeconds + dt * 0.5f; time += dt)
            {
                lamp += scroll * dt;
                if (_movement.Hanging) continue;
                Fall(AxesAt(Mathf.Lerp(from, to, time / turnSeconds)), dt, turning: true, boxFits: false);
            }
            if (_movement.Hanging) _velocity = Vector2.zero;

            // 2. 回転直後に、カンテラがプレイヤーを画面内へ入れ直す分も本番と同じ式で足す。
            if (before.Overlaps(_box)) lamp += _lamp.TurnOffset(lamp, _box, _point, _velocity, before, axes);

            // 3. 着地するか、画面の外に出るまで落とす。
            bool boxFits = PushOut(axes);
            float outside = 0f, firstOutside = -1f;
            for (float time = 0f; time < LongestFall; time += dt)
            {
                bool landed = Fall(axes, dt, turning: false, boxFits);
                lamp += scroll * dt;
                bool inside = new SafeArea(lamp, axes, before.Height * 0.5f, CameraController.GameAspect).Overlaps(
                    _point, axes.RightDirection * _half.x, axes.UpDirection * _half.y);
                if (landed && inside) return new TurnForecast(TurnDanger.None, _point);

                outside = inside ? 0f : outside + dt;
                if (inside) firstOutside = -1f;
                else if (firstOutside < 0f) firstOutside = time;
                if (landed || outside >= _grace) break;
            }
            bool soon = firstOutside >= 0f && firstOutside <= SoonSeconds;
            return new TurnForecast(soon ? TurnDanger.NoFloor | TurnDanger.OutOfArea : TurnDanger.NoFloor, null);
        }

        // 1回分の物理更新。床に着いたらtrue。壁や天井に当たったら、その向きの速さだけを失う。
        private bool Fall(PlayerAxes axes, float dt, bool turning, bool boxFits)
        {
            Vector2 right = axes.RightDirection, up = axes.UpDirection;
            float side = Vector2.Dot(_velocity, right);
            _velocity += right * (Mathf.MoveTowards(side, 0f, _movement.AirDeceleration * dt) - side);
            _velocity -= up * (_movement.GravityAcceleration * dt);

            Vector2 left = _velocity * dt;
            // 角で2つの面に当たることがあるので、残りの移動を2回まで調べ直す。
            for (int i = 0; i < 3 && left.sqrMagnitude > 0.0000001f; i++)
            {
                if (!Cast(axes, left, boxFits, out RaycastHit2D hit))
                {
                    _point += left;
                    return false;
                }
                float length = left.magnitude;
                float moved = Mathf.Max(0f, Mathf.Min(length, hit.distance) - Gap);
                _point += left / length * moved;
                if (!turning && Vector2.Dot(hit.normal, up) > 0.7f) return true;
                left *= 1f - moved / length;
                left -= hit.normal * Mathf.Min(0f, Vector2.Dot(left, hit.normal));
                _velocity -= hit.normal * Mathf.Min(0f, Vector2.Dot(_velocity, hit.normal));
            }
            return false;
        }

        // 回転中と、箱が壁に重なる場所では、体の幅の円で代用する。
        private bool Cast(PlayerAxes axes, Vector2 move, bool boxFits, out RaycastHit2D nearest)
        {
            float length = move.magnitude;
            if (boxFits)
                Physics2D.BoxCast(_point, (_half - Vector2.one * Gap) * 2f, axes.RotationAngle, move, _solid, _hits, length + Gap);
            else
                Physics2D.CircleCast(_point, Mathf.Min(_half.x, _half.y) - Gap, move, _solid, _hits, length + Gap);

            nearest = default;
            foreach (var hit in _hits)
            {
                // 敵は動くので足場にも壁にも数えない。離れていく面は当たりとして扱わない。
                if (!PlayerMovement.IsTerrain(hit.collider) || Vector2.Dot(hit.normal, move) >= 0f) continue;
                if (!nearest || hit.distance < nearest.distance) nearest = hit;
            }
            return nearest;
        }

        // 本番の回転は、壁や床に当たる体を最大0.65ずらして収める。同じように、一番近い空きへずらす。
        private bool PushOut(PlayerAxes axes)
        {
            if (BoxFits(_point, axes)) return true;
            for (float distance = 0.05f; distance <= 0.65f; distance += 0.05f)
            {
                foreach (var side in new[] { axes.UpDirection, axes.RightDirection, -axes.RightDirection, -axes.UpDirection })
                {
                    if (!BoxFits(_point + side * distance, axes)) continue;
                    _point += side * distance;
                    return true;
                }
            }
            return false;
        }

        private bool BoxFits(Vector2 center, PlayerAxes axes)
        {
            Physics2D.OverlapBox(center, (_half - Vector2.one * Gap) * 2f, axes.RotationAngle, _solid, _overlaps);
            foreach (var other in _overlaps)
                if (PlayerMovement.IsTerrain(other)) return false;
            return true;
        }

        private static PlayerAxes AxesAt(float angle) =>
            new PlayerAxes(Quaternion.Euler(0f, 0f, angle) * Vector2.down);
    }
}
