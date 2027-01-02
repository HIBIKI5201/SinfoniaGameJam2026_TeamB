using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 目の予告。技の最初の一撃の前に、これから来る攻撃の順番を、目の短い発光でまとめて見せる。
    /// 画面で左の腕は左目、右の腕は右目、頭の技と両腕同時は両目。順番は技（NakigaraAttack.ListEyes）が決める。
    /// 光る瞬間だけ、ボスの体を暗くする。
    /// </summary>
    [DefaultExecutionOrder(245)] // 頭の絵と、神の目の赤い光が決まった後
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraCue : MonoBehaviour
    {
        private const int SortingOrder = 20;     // 神の目の赤い光（19）より手前
        private const float ShortestStep = 0.17f; // これより詰めると、同じ目の2回が1回に見える

        [Header("時間（秒）")]
        [SerializeField, Min(0f), Tooltip("予兆が始まってから、最初に光るまで")] private float _delay = 0.05f;
        [SerializeField, Min(0.03f), Tooltip("1回光る長さ")] private float _lightSeconds = 0.14f;
        [SerializeField, Min(0.03f), Tooltip("次に光るまで消えている長さ")] private float _gapSeconds = 0.11f;
        [Header("見た目")]
        [SerializeField, Range(0f, 1f), Tooltip("光る瞬間に体を暗くする強さ")] private float _darkness = 0.7f;
        [SerializeField, Min(0.05f), Tooltip("赤い光の半径（ユニット）")] private float _radius = 0.62f;
        [SerializeField, Min(0.1f), Tooltip("横へ伸びる光の、片側の長さ（ユニット）")] private float _streak = 1.15f;
        [SerializeField] private Color _red = new Color(1f, 0.06f, 0.08f, 0.95f);
        [SerializeField] private Color _white = new Color(1f, 0.97f, 0.94f, 1f);
        [Header("SE（AudioGroup。音源がなければ鳴らない）")]
        [SerializeField, Tooltip("光るたびに鳴る、短く鋭い魔力の音。専用音源の素材待ち")] private AudioGroup _flashSe;

        /// <summary>今の予告の順番。</summary>
        public IReadOnlyList<NakigaraParts> Order => _order;
        /// <summary>もう光らせた回数。</summary>
        public int Shown { get; private set; }
        /// <summary>今光っている目。光っていなければNone。</summary>
        public NakigaraParts Lit { get; private set; }
        /// <summary>全部光り終わる時刻。予兆の始まりからの秒数。</summary>
        public float EndTime => _order.Count == 0 ? 0f : _from + _step * (_order.Count - 1) + _lightNow;

        private readonly List<NakigaraParts> _order = new List<NakigaraParts>();
        private readonly Vector2[] _line = new Vector2[9];
        private NakigaraBrain _boss;
        private NakigaraLook _look;
        private NakigaraMark _mark;
        private float _from, _step, _lightNow, _clock, _strength;
        private bool _drawn, _isPreview;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            _look = GetComponent<NakigaraLook>();
        }

        private void Start() => _mark = NakigaraMark.Create("目の予告", _boss.Pose.PaintMaterial, SortingOrder);

        /// <summary>予兆の始まりに呼ぶ。技の狙いが決まった後にする。</summary>
        internal void Begin(NakigaraAttack attack)
        {
            _isPreview = false;
            _order.Clear();
            attack.ListEyes(_boss, _order);
            StartFrom(_delay, attack.WarningSeconds);
        }

        /// <summary>同時に出す腕の予告を、今の順番の後に足す。</summary>
        internal void Add(NakigaraAttack attack, float limit)
        {
            attack.ListEyes(_boss, _order);
            StartFrom(_delay, limit);
        }

        /// <summary>技の途中で、次の攻撃の順番を見せる。seconds 秒の間に自分で光り終わる。</summary>
        internal void Flash(NakigaraAttack attack, float seconds)
        {
            Begin(attack);
            StartFrom(_delay, seconds);
            _isPreview = true;
        }

        // 予兆の時間に全部の発光が入るように、間隔を決める。
        private void StartFrom(float from, float limit)
        {
            Shown = 0;
            _from = from;
            _clock = 0f;
            _step = _lightSeconds + _gapSeconds;
            if (_order.Count > 0) _step = Mathf.Clamp((limit - from) / _order.Count, ShortestStep, _step);
            _lightNow = Mathf.Min(_lightSeconds, _step * 0.6f);
            Lit = NakigaraParts.None;
        }

        /// <summary>予兆の間、毎フレーム呼ぶ。clock は予兆の始まりからの秒数で、時間が止まれば光も止まる。</summary>
        internal void Step(float clock)
        {
            _clock = clock;
            Lit = NakigaraParts.None;
            int index = Mathf.FloorToInt((clock - _from) / _step);
            if (index < 0 || index >= _order.Count) return;
            float rate = (clock - _from - index * _step) / _lightNow;
            if (rate >= 1f) return;
            Lit = _order[index];
            _strength = Mathf.Clamp01(rate * 6f + 0.3f) * (1f - Mathf.SmoothStep(0f, 1f, (rate - 0.55f) / 0.45f));
            if (index < Shown) return;
            Shown = index + 1;
            EnemyAudio.Play(_flashSe);
        }

        /// <summary>予告を消す。</summary>
        internal void End()
        {
            _isPreview = false;
            Lit = NakigaraParts.None;
        }

        /// <summary>検証用。技とは関係なく、左、右、両目の順に光らせる。</summary>
        public void Preview()
        {
            if (_boss.Phase == NakigaraPhase.Warning) return;
            _order.Clear();
            _order.AddRange(new[] { NakigaraParts.LeftArm, NakigaraParts.RightArm, NakigaraParts.BothArms });
            StartFrom(_delay, 1f);
            _isPreview = true;
        }

        private void Update()
        {
            if (!_isPreview) return;
            Step(_clock + _boss.Delta);
            if (_clock > EndTime) End();
        }

        // 神の目や一時停止で時間が止まっても、今の姿のまま描き続ける。
        private void LateUpdate()
        {
            if (Lit == NakigaraParts.None)
            {
                if (_drawn) Hide();
                return;
            }
            _drawn = true;
            _look.Shade = 1f - _darkness * _strength;
            _mark.Clear();
            if ((Lit & NakigaraParts.LeftArm) != 0) DrawEye(_look.Eyes.EyeCenter(true));
            if ((Lit & NakigaraParts.RightArm) != 0) DrawEye(_look.Eyes.EyeCenter(false));
            _mark.Apply();
        }

        private void DrawEye(Vector2 center)
        {
            float size = Mathf.Lerp(1f, _boss.Zoom, 0.6f); // 神の目で引いて見ても分かる大きさにする
            float radius = _radius * size * (0.75f + 0.25f * _strength);
            _mark.Disc(center, radius, NakigaraMark.Fade(_red, _strength), NakigaraMark.Fade(_red, 0f));
            Vector2 right = _boss.Motion.FaceRight * (_streak * size);
            DrawStreak(center, right, 0.2f * size, _red);
            DrawStreak(center, right * 0.75f, 0.08f * size, _white);
            _mark.Disc(center, radius * 0.45f, NakigaraMark.Fade(_white, _strength), NakigaraMark.Fade(_red, 0f));
            _mark.Disc(center, radius * 0.2f, NakigaraMark.Fade(_white, _strength), NakigaraMark.Fade(_white, _strength));
        }

        // 端へ行くほど細く薄くなる、横の光。
        private void DrawStreak(Vector2 center, Vector2 half, float width, Color color)
        {
            for (int i = 0; i < _line.Length; i++) _line[i] = center + half * (i * 2f / (_line.Length - 1) - 1f);
            for (int i = 0; i < _line.Length; i++)
            {
                float near = 1f - Mathf.Abs(i * 2f / (_line.Length - 1) - 1f);
                _mark.Rib(_line, i, width * near, NakigaraMark.Fade(color, _strength * near));
            }
        }

        private void Hide()
        {
            _drawn = false;
            _look.Shade = 1f;
            _mark.Hide();
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
