using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 契約の状況。第7と第8のどちらも、HUDはここから同じ形で読める。
    /// 第7の「揃ったら短い時間を数え、足りなくなったら止める」処理もここで行う。第8はGameTimerに任せる。
    /// </summary>
    public sealed class TrialContract
    {
        /// <summary>契約に必要なソウル。</summary>
        public int Need { get; private set; }
        public int Have => _souls.CurrentSoul;
        public float Remaining => _timer != null ? _timer.UntilNext : _left;
        /// <summary>時間が進んでいるか。</summary>
        public bool Counting { get; internal set; }
        public bool Paid { get; internal set; }

        private readonly SoulManager _souls;
        private GameTimer _timer;
        private float _left;
        private bool _ready;

        internal enum Change { None, Started, Stopped, Finished }

        internal TrialContract(SoulManager souls) => _souls = souls;

        /// <param name="timer">第8だけ渡す。第7ではnull。</param>
        internal void Begin(int need, float seconds, GameTimer timer)
        {
            Need = need;
            _left = seconds;
            _timer = timer;
            Counting = timer != null;
            Paid = _ready = false;
        }

        /// <summary>始めに持っている分だけで数え始めないよう、一度足りなくなるか、魂を集めるまで待つ。</summary>
        internal void MarkGathered() => _ready = true;

        /// <summary>練習地点へ戻ったとき。残り時間は最初から数え直す。</summary>
        internal void Rewind(float seconds)
        {
            if (_timer != null) return; // 第8の時間はGameTimerが持つ
            _left = seconds;
            Counting = _ready = false;
        }

        /// <summary>第7だけ毎フレーム呼ぶ。</summary>
        internal Change Step(float seconds)
        {
            bool enough = Have >= Need;
            if (!enough) _ready = true;
            if (Counting != (enough && _ready))
            {
                Counting = !Counting;
                return Counting ? Change.Started : Change.Stopped;
            }
            if (!Counting) return Change.None;
            _left = Mathf.Max(0f, _left - seconds);
            if (_left > 0f) return Change.None;
            Counting = false;
            return Change.Finished;
        }
    }
}
