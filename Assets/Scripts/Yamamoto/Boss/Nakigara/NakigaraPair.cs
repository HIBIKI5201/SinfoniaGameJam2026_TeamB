using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 第3形態で、頭の技に重ねる腕の振り下ろし1回分。NakigaraBrain が使う。
    /// 両腕なら頭の技と同時に、片腕なら頭の技が終わってから時間差で行う。
    /// 腕の道が画面に入っていて、逃げ道が残るときだけ始める。
    /// </summary>
    public sealed class NakigaraPair
    {
        private enum Stage { None, Warn, Strike, Recover }

        private const float RecoverSeconds = 0.5f; // 振り終わってから、腕を垂らす秒数
        private const float SisterSize = 0.45f;    // シスターの体の大きさの余裕
        private const float JumpHeight = 1.4f;     // 普通のジャンプで体が上がる高さ
        private const float WalkSpeed = 5.5f;      // シスターが歩く速さ
        private const float ReactSeconds = 0.25f;  // 予兆を見てから動き出すまで

        /// <summary>腕を振り終えて、垂らし終わるまでの間か。</summary>
        public bool IsBusy => _stage != Stage.None && !(_stage == Stage.Recover && _elapsed >= RecoverSeconds);
        /// <summary>始めた回数。検証用。</summary>
        public int Count { get; private set; }

        private NakigaraSweep _sweep;
        private Stage _stage;
        private float _elapsed, _warnSeconds;

        /// <summary>始められればtrue。head は同時に行う頭の技で、狙いを決めた後に渡す。時間差のときはnull。</summary>
        internal bool TryBegin(NakigaraBrain boss, NakigaraSweep sweep, NakigaraAttack head, float warnSeconds)
        {
            Stop();
            warnSeconds = Mathf.Max(warnSeconds, sweep.WarningSeconds);
            if (!sweep.AimPair(boss, warnSeconds)) return false;
            if (head != null && !HasEscape(boss, sweep, head, warnSeconds)) return false;
            _sweep = sweep;
            _warnSeconds = warnSeconds;
            Count++;
            boss.Motion.HoldArms(sweep.Parts);
            sweep.Raise(boss);
            Change(Stage.Warn);
            return true;
        }

        // 歩いて届く床のどこかに、頭の技が当たらず、腕も当たらないか跳び越えられる場所があるか。
        private static bool HasEscape(NakigaraBrain boss, NakigaraSweep sweep, NakigaraAttack head, float warnSeconds)
        {
            Vector2 up = boss.Motion.Up;
            float reach = WalkSpeed * Mathf.Max(0f, warnSeconds - ReactSeconds);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 way = boss.Motion.Right * side;
                float clear = Mathf.Min(reach, boss.ClearLength(boss.Sister, way, 0.2f, reach + 1f) - SisterSize);
                for (float moved = 0f; moved <= clear; moved += 0.4f)
                {
                    Vector2 point = boss.Sister + way * moved;
                    if (head.Threatens(point, SisterSize) || !boss.StaysInView(point, warnSeconds)) continue;
                    if (!NakigaraJawDrop.FindFloor(boss, point, up, 2f, out _)) continue; // 穴の上は逃げ道に数えない
                    if (!sweep.Threatens(point, SisterSize)) return true;
                    bool canJump = boss.ClearLength(point, up, 0.2f, 3f) > JumpHeight + SisterSize;
                    if (canJump && !head.Threatens(point + up * JumpHeight, SisterSize)) return true;
                }
            }
            return false;
        }

        private void Change(Stage stage)
        {
            _stage = stage;
            _elapsed = 0f;
        }

        /// <summary>頭の技の処理の後に、毎フレーム呼ぶ。</summary>
        internal void Step(NakigaraBrain boss, float dt)
        {
            if (_stage == Stage.None) return;
            _elapsed += dt;
            switch (_stage)
            {
                case Stage.Warn:
                    _sweep.Warn(boss, Mathf.Clamp01(_elapsed / _warnSeconds));
                    if (_elapsed >= _warnSeconds) Change(Stage.Strike);
                    break;
                case Stage.Strike:
                    if (!_sweep.Strike(boss, _elapsed)) break;
                    _sweep.Finish();
                    Change(Stage.Recover);
                    break;
                case Stage.Recover:
                    _sweep.Recover(boss, Mathf.Clamp01(_elapsed / RecoverSeconds));
                    break;
            }
        }

        /// <summary>途中でも、判定と予告を消して終わる。</summary>
        internal void Stop()
        {
            if (_stage != Stage.None) _sweep.Finish();
            Change(Stage.None);
        }
    }
}
