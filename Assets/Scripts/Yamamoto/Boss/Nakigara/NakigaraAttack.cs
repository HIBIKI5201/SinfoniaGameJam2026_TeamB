using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸の技1つ分の土台。噛みつきなどの技は、これを継承して作る。
    /// 順番（位置取り → 予兆 → 実行 → 後隙）は NakigaraBrain が進めるので、技は自分の動きだけを書く。
    /// 連続技も1つの技として扱い、Strike の中で全部の回を行う。
    /// </summary>
    public abstract class NakigaraAttack : MonoBehaviour
    {
        private const float Tolerance = 0.15f; // 位置取りの端で、わずかに届かないのを許す距離
        // 頭上に余裕がないとき、斜め横から始められる距離（シスターから）
        private const float NearestSide = 3f, FarthestSide = 7.5f;

        [SerializeField, Tooltip("画面や記録に出す名前")] private string _label;
        [SerializeField, Min(0f), Tooltip("選ばれやすさ。0なら選ばれない")] private float _weight = 1f;
        [SerializeField, Range(1, 3), Tooltip("この形態から使う")] private int _firstForm = 1;
        [SerializeField, Tooltip("使う場所。腕が1本でも壊れていたら選ばれない")] private NakigaraParts _parts = NakigaraParts.Head;
        [Header("始められる頭の位置（シスターから見て、ユニット）")]
        [SerializeField, Tooltip("左右の距離の最小と最大")] private Vector2 _sideWindow = new Vector2(0f, 4f);
        [SerializeField, Tooltip("上の距離の最小と最大")] private Vector2 _heightWindow = new Vector2(3f, 5.5f);
        [Header("時間（秒）")]
        [SerializeField, Min(0f)] private float _warningSeconds = 0.8f;
        [SerializeField, Min(0f), Tooltip("技が終わった後の、反撃できる隙")] private float _recoverySeconds = 0.8f;

        public string Label => _label;
        public float Weight => _weight;
        /// <summary>技の間、動かす場所。ここに入れた腕は、技が終わるまで漂わない。</summary>
        public virtual NakigaraParts Parts => _parts;
        /// <summary>予兆を始めるときに、画面に見えていないといけない場所。</summary>
        protected virtual NakigaraParts SeenParts => _parts;
        protected int FirstForm => _firstForm;
        public float WarningSeconds => _warningSeconds;
        public float RecoverySeconds => _recoverySeconds;
        /// <summary>今、当たり判定を出している場所。技の攻撃判定は、必ずこれを見てから当てる。</summary>
        public NakigaraParts Live { get; protected set; }

        /// <summary>腕で攻撃する技か。第3形態の選ばれやすさと、頭技への連携に使う。</summary>
        public virtual bool UsesArms => false;
        /// <summary>頭上に余裕がないとき、シスターの斜め横からでも始められる技か。</summary>
        protected virtual bool AllowsSide => false;
        /// <summary>腕が壊れても、苦しまずに最後まで続ける技か。壊れた腕の攻撃だけが止まる。</summary>
        public virtual bool KeepsGoing => false;
        /// <summary>第3形態で、腕の振り下ろしを重ねてよい頭の技か。</summary>
        public virtual bool AllowsPair => false;
        /// <summary>
        /// その場所にいると、最初の一撃に当たるか。margin は体の大きさの分。
        /// 腕を重ねる前に、逃げ道が残るかを調べるのに使う。Aim の後に呼ばれる。
        /// </summary>
        public virtual bool Threatens(Vector2 point, float margin) => true;

        /// <summary>点から、from と to を結ぶ線までの距離。</summary>
        internal static float DistanceTo(Vector2 point, Vector2 from, Vector2 to)
        {
            Vector2 line = to - from;
            float rate = line.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - from, line) / line.sqrMagnitude) : 0f;
            return Vector2.Distance(point, from + line * rate);
        }

        /// <summary>技が強くなる形態。強くならなければ0。</summary>
        protected virtual int StrongForm(NakigaraBrain boss) => 0;

        /// <summary>今の形態で新しく使えるか、強くなった技か。形態が進んだ後に優先して見せる。</summary>
        public bool IsFresh(NakigaraBrain boss) =>
            _firstForm == boss.Battle.Form || StrongForm(boss) == boss.Battle.Form;

        /// <summary>
        /// 目の予告の順番を order に入れる。左の腕は左目（LeftArm）、右の腕は右目（RightArm）、頭と両腕同時は両目（BothArms）。
        /// Aim の後に呼ばれるので、決まった腕や足場を使ってよい。
        /// </summary>
        public virtual void ListEyes(NakigaraBrain boss, List<NakigaraParts> order) => order.Add(NakigaraParts.BothArms);

        /// <summary>選ぶ条件。追加の条件があれば上書きする。</summary>
        public virtual bool IsUsable(NakigaraBrain boss) =>
            _weight > 0f && boss.Battle.Form >= _firstForm && boss.Working(_parts) == _parts;

        /// <summary>頭を head に置いて始めるときの準備。使う腕を選ぶ技だけが上書きする。</summary>
        protected virtual void Prepare(NakigaraBrain boss, Vector2 head) { }

        /// <summary>頭を head に置いて始めたとき、不発にならないか。口が石の中になる場所などを断る。</summary>
        protected virtual bool IsClear(NakigaraBrain boss, Vector2 head) => true;

        private bool _besides; // 斜め横から始めると決めたか

        /// <summary>今の位置からすぐに予兆へ進めるか。使う場所と顔（予兆の瞳）が、予兆の間ずっと通常視界に収まること。</summary>
        public virtual bool CanStartHere(NakigaraBrain boss)
        {
            Vector2 head = boss.Motion.Position;
            Prepare(boss, head);
            bool placed = IsAbove(boss, head) ||
                AllowsSide && (_besides || !boss.HasRoomAbove(_heightWindow.x, _warningSeconds)) && IsBeside(boss, head);
            return placed && boss.StaysVisible(SeenParts | NakigaraParts.Head, _warningSeconds) && IsClear(boss, head);
        }

        /// <summary>
        /// 位置取りで頭が向かう点を探す。見つからなければfalseで、この技は今は始められない。
        /// 今の場所に近い上空、それが無理なら上空のほかの場所、頭上に余裕がなければ斜め横の順に調べる。
        /// </summary>
        public bool FindStance(NakigaraBrain boss, out Vector2 point)
        {
            Vector2 local = boss.Motion.ToLocal(boss.Motion.Position);
            _besides = false;
            point = default;
            float best = float.MaxValue;
            if (boss.HasRoomAbove(_heightWindow.x, _warningSeconds))
            {
                float side = Mathf.Sign(local.x) * Mathf.Clamp(Mathf.Abs(local.x), _sideWindow.x, _sideWindow.y);
                if (Try(boss, new Vector2(side, Mathf.Clamp(local.y, _heightWindow.x, _heightWindow.y)), ref best, ref point)) return true;
                for (float x = -_sideWindow.y; x <= _sideWindow.y; x += 1f)
                    for (float y = _heightWindow.x; y <= _heightWindow.y; y += 0.8f) Try(boss, new Vector2(x, y), ref best, ref point);
                if (best < float.MaxValue) return true;
            }
            if (!AllowsSide) return false;
            _besides = true;
            for (int side = -1; side <= 1; side += 2)
                for (float x = 0f; x <= 2f; x += 1f)
                    for (float y = 0f; y >= -2f; y -= 1f)
                        Try(boss, boss.BesideSister(side, _warningSeconds) + new Vector2(side * x, y), ref best, ref point);
            return best < float.MaxValue;
        }

        // シスターから見た local に頭を置いて始められるなら、今の場所に一番近いものを覚える。
        private bool Try(NakigaraBrain boss, Vector2 local, ref float best, ref Vector2 point)
        {
            Vector2 wanted = boss.Motion.ToWorld(local);
            Prepare(boss, wanted);
            Vector2 head = boss.ClampToView(wanted, SeenParts | NakigaraParts.Head, _warningSeconds);
            float distance = Vector2.Distance(head, boss.Motion.Position);
            if (distance >= best || !(_besides ? IsBeside(boss, head) : IsAbove(boss, head)) || !IsClear(boss, head)) return false;
            best = distance;
            point = head;
            return true;
        }

        private bool IsAbove(NakigaraBrain boss, Vector2 head)
        {
            Vector2 local = boss.Motion.ToLocal(head);
            return IsInside(Mathf.Abs(local.x), _sideWindow) && IsInside(local.y, _heightWindow);
        }

        private bool IsBeside(NakigaraBrain boss, Vector2 head)
        {
            Vector2 local = boss.Motion.ToLocal(head);
            return local.y <= _heightWindow.x && local.magnitude >= NearestSide - Tolerance && local.magnitude <= FarthestSide;
        }

        /// <summary>
        /// 予兆の始まりに1回呼ばれる。狙いと軌道をワールド座標で決めて覚える。
        /// 途中で重力が変わっても呼ばれない。連続技だけは、次の回の前に自分で狙い直してよい。
        /// </summary>
        public abstract void Aim(NakigaraBrain boss);

        /// <summary>予兆の間、毎フレーム呼ばれる。rateは0から1。</summary>
        public virtual void Warn(NakigaraBrain boss, float rate) { }

        /// <summary>予兆の終わりに調べる。発射口や判定が壁の中ならtrueを返すと、不発になる。</summary>
        public virtual bool IsBlocked(NakigaraBrain boss) => false;

        /// <summary>実行中、毎フレーム呼ばれる。終わったらtrueを返す。</summary>
        public abstract bool Strike(NakigaraBrain boss, float elapsed);

        /// <summary>後隙の間、毎フレーム呼ばれる。疲れた様子などの見た目だけに使う。rateは0から1。</summary>
        public virtual void Recover(NakigaraBrain boss, float rate) { }

        /// <summary>壊れた腕の判定をすぐに止める。放った骨や残った瘴気は、それぞれの寿命で消えるので触らない。</summary>
        public virtual void StopParts(NakigaraParts parts) => Live &= ~parts;

        /// <summary>成功、不発、中断のどれでも、終わりに1回呼ばれる。</summary>
        public virtual void Finish() => Live = NakigaraParts.None;

        private static bool IsInside(float value, Vector2 range) =>
            value >= range.x - Tolerance && value <= range.y + Tolerance;
    }
}
