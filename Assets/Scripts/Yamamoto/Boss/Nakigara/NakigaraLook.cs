using System;
using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;
using Yamamoto.Integration;
using Random = UnityEngine.Random;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸の傷つき方。形態ごとの頭の欠け、欠けた骨を繋ぐ瘴気、HP半分の腕、腕の崩れ方、合体と撃破で使う絵の出し方。
    /// HPや判定は変えない。欠けた絵はすべて Inspector で差し替えられる。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain), typeof(NakigaraBoss), typeof(NakigaraEyes))]
    public sealed class NakigaraLook : MonoBehaviour
    {
        /// <summary>腕1本の絵。</summary>
        [Serializable]
        public sealed class ArmPictures
        {
            [Tooltip("上腕の絵")] public SpriteRenderer upper;
            [Tooltip("前腕の絵。手は子に入っている")] public SpriteRenderer fore;
            [Tooltip("握った手")] public GameObject fist;
            [Tooltip("HP半分からの上腕")] public Sprite upperHalf;
            [Tooltip("HP半分からの前腕")] public Sprite foreHalf;
            internal Sprite Upper, Fore; // 最初の絵
            internal bool IsHalf;
            internal float ShakeIn;
        }

        [Header("頭（欠けた絵は仮。差し替えてよい）")]
        [SerializeField] private SpriteRenderer _head;
        [SerializeField] private SpriteRenderer _jaw;
        [SerializeField, Tooltip("顎の奥の霧")] private SpriteRenderer _mist;
        [SerializeField, Tooltip("第2形態、第3形態の頭")] private Sprite[] _headForms = new Sprite[2];
        [SerializeField, Tooltip("撃破の最後に残る、眼窩と顎を含む中央")] private Sprite _headCore;
        [SerializeField, Tooltip("欠けた骨を繋ぐ瘴気。第2、第3、最後の順")] private Sprite[] _hazes = new Sprite[3];
        [SerializeField, Tooltip("形態が進んだとき、骨と子供が散る場所。頭の中心から見た位置。第2形態は最初の2つ、第3形態は残り")]
        private Vector2[] _breakPoints =
            { new Vector2(-0.66f, 1.3f), new Vector2(1.05f, -0.45f), new Vector2(-1.1f, 0.7f), new Vector2(1.1f, 0.9f), new Vector2(0f, 1.3f) };
        [Header("腕（欠けた絵は仮。差し替えてよい）")]
        [SerializeField] private ArmPictures _left;
        [SerializeField] private ArmPictures _right;
        [SerializeField, Range(0f, 1f), Tooltip("残りHPがこの割合以下で欠ける")] private float _halfRate = 0.5f;
        [SerializeField, Tooltip("欠けた腕が、次に震えるまでの秒数の最小と最大")] private Vector2 _armShakeEvery = new Vector2(1.4f, 3.2f);
        [Header("形態が進んだとき")]
        [SerializeField, Tooltip("離れる子供の人数の最小と最大。報酬もコンボもない")] private Vector2Int _formChildren = new Vector2Int(4, 6);
        [SerializeField, Min(0f), Tooltip("2段階を一度に越えたとき、次の姿を見せるまでの秒数")] private float _nextFormSeconds = 0.35f;
        [Header("腕が壊れたとき")]
        [SerializeField, Tooltip("離れる子供の人数の最小と最大")] private Vector2Int _armChildren = new Vector2Int(6, 9);
        [SerializeField, Min(0), Tooltip("全員分のソウルは、子供何体分か")] private int _armReward = 3;
        [SerializeField, Min(0f), Tooltip("ボスだけが止まる秒数")] private float _armStop = 0.1f;
        [SerializeField, Range(0.4f, 0.6f), Tooltip("腕が崩れきるまでの秒数")] private float _armFallSeconds = 0.5f;
        [SerializeField, Min(0f), Tooltip("両腕を失って嘆くとき、波紋とゆがみが広がる秒数")] private float _crySeconds = 1.1f;
        [Header("戦っている間（第2・第3形態）")]
        [SerializeField, Tooltip("欠けた所から瘴気が漏れる間隔（秒）")] private float[] _leakSeconds = { 0.5f, 0.16f };
        [SerializeField, Tooltip("欠けを繋ぐ瘴気の大きさ")] private float[] _hazeSizes = { 1.06f, 1.16f };
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("骨が欠けたとき")] private AudioGroup _crackSe;
        [SerializeField, Tooltip("腕が壊れたとき")] private AudioGroup _armSe;
        [SerializeField, Tooltip("両腕を失って嘆くとき")] private AudioGroup _crySe;

        /// <summary>今、見せている形態。</summary>
        public int ShownForm { get; private set; } = 1;
        public NakigaraEyes Eyes { get; private set; }
        /// <summary>絵全体の震えの大きさ（ユニット）。撃破の演出で使う。</summary>
        public float Tremble { get; set; }
        /// <summary>最後に腕から出したソウルの合計。検証用。</summary>
        public int LastArmReward { get; private set; }

        private NakigaraBrain _boss;
        private NakigaraBoss _view;
        private SpriteRenderer _haze;
        private Sprite _headWhole, _jawWhole;
        private readonly Dictionary<SpriteRenderer, Sprite> _cuts = new Dictionary<SpriteRenderer, Sprite>(); // 途中まで見せる絵
        private readonly List<GameObject> _falls = new List<GameObject>();
        private float _nextForm, _nextLeak, _alpha = 1f, _shade = 1f;
        private bool _assembling;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            _view = GetComponent<NakigaraBoss>();
            Eyes = GetComponent<NakigaraEyes>();
            _headWhole = _head.sprite;
            _jawWhole = _jaw.sprite;
            foreach (var arm in Arms)
            {
                arm.Upper = arm.upper.sprite;
                arm.Fore = arm.fore.sprite;
            }
            _haze = new GameObject("欠けを繋ぐ瘴気").AddComponent<SpriteRenderer>();
            _haze.transform.SetParent(_head.transform, false);
            _haze.sharedMaterial = _head.sharedMaterial;
            _haze.sortingOrder = _head.sortingOrder - 1;

            var battle = GetComponent<BossBattle>();
            battle.StateChanged += OnStateChanged;
            battle.PartBroken += OnPartBroken;
        }

        private IEnumerable<ArmPictures> Arms
        {
            get
            {
                yield return _left;
                yield return _right;
            }
        }

        private void Start()
        {
            if (!_assembling) Restore(); // 合体の前に隠した姿を、ここで戻さない
        }

        private void OnStateChanged(BossState state)
        {
            if (state == BossState.Waiting) Restore();
            _boss.Pose.Cry = 0f;
        }

        // 欠けのない第1形態に戻す。
        private void Restore()
        {
            foreach (var fall in _falls)
                if (fall != null) Destroy(fall);
            _falls.Clear();
            Tremble = 0f;
            SetAlpha(1f);
            ShowAll();
            foreach (var arm in Arms)
            {
                arm.IsHalf = false;
                arm.upper.sprite = arm.Upper;
                arm.fore.sprite = arm.Fore;
            }
            ShowForm(1);
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            _haze.color = new Color(1f, 1f, 1f, _head.color.a * (0.82f + 0.18f * Mathf.Sin(Time.time * 3.2f)));
            if (_boss.Battle.State != BossState.Fighting) return;
            FollowForm();
            CheckArm(_left, _boss.Motion.LeftArm.Part);
            CheckArm(_right, _boss.Motion.RightArm.Part);
            LeakFromCracks();
            Suffer();
        }

        // 腕が壊れて攻撃できない間、口を開けて震える。終わりに近づくと収まる。
        private void Suffer()
        {
            float left = _boss.PainLeft;
            _boss.Pose.Cry = Mathf.Clamp01(left / 0.3f) * (_boss.ArmsLeft == 0 ? 1f : 0.6f);
            if (left > 0.15f && !_boss.Motion.IsShaking) _boss.Motion.Shake(_boss.Battle.Body, 0.15f);
        }

        // 欠けた所から、形態が進むほど絶えず瘴気が漏れる。
        private void LeakFromCracks()
        {
            float size = 1f;
            if (ShownForm >= 2)
            {
                int step = Mathf.Min(ShownForm - 2, _leakSeconds.Length - 1);
                size = _hazeSizes[step] + 0.03f * Mathf.Sin(Time.time * 4.1f);
                _nextLeak -= _boss.Delta;
                if (_nextLeak <= 0f)
                {
                    _nextLeak = _leakSeconds[step];
                    int spots = ShownForm == 2 ? 2 : _breakPoints.Length;
                    _boss.Effects.Puff(_head.transform.TransformPoint(_breakPoints[Random.Range(0, spots)]), 1);
                }
            }
            _haze.transform.localScale = Vector3.one * size;
        }

        private void LateUpdate()
        {
            if (Time.deltaTime > 0f) _view.View.localPosition = Random.insideUnitCircle * Tremble;
        }

        // 形態が進んだら、すぐに姿を変える。2段階分なら短い間をあけて順に見せる。
        private void FollowForm()
        {
            _nextForm -= Time.deltaTime;
            int form = _boss.Battle.Form;
            if (form == ShownForm) return;
            // 検証用に形態を固定したときは、姿だけを合わせる。
            if (_boss.Battle.FixedForm > 0 || form < ShownForm)
            {
                ShowForm(form);
                return;
            }
            if (_nextForm > 0f) return;
            _nextForm = _nextFormSeconds;
            ShowForm(ShownForm + 1);
            Scatter();
        }

        // 欠けた場所を震わせ、骨片と子供を散らす。
        private void Scatter()
        {
            _boss.Motion.Shake(_boss.Battle.Body, 0.6f);
            _boss.Quake.Shake(0.14f, 0.3f);
            _boss.Waves.Warp.AddPulse(_boss.Motion.Position, 3.4f, 0.5f, 1.4f);
            EnemyAudio.Play(_crackSe);
            int from = ShownForm == 2 ? 0 : 2, to = ShownForm == 2 ? 2 : _breakPoints.Length;
            int children = Random.Range(_formChildren.x, _formChildren.y + 1), spots = to - from;
            for (int i = from; i < to; i++)
            {
                Vector2 point = _head.transform.TransformPoint(_breakPoints[i]);
                _boss.Effects.Chips(point, 26);
                _boss.Effects.Puff(point, 16);
                _boss.Counter.LeaveBody(point, 0.3f, children / spots + (i - from < children % spots ? 1 : 0), 0);
            }
        }

        /// <summary>その形態の頭と、眼窩の瘴気と涙にする。</summary>
        public void ShowForm(int form)
        {
            ShownForm = form;
            _head.sprite = form <= 1 ? _headWhole : _headForms[Mathf.Min(form - 2, _headForms.Length - 1)];
            _haze.sprite = form <= 1 ? null : _hazes[Mathf.Min(form - 2, 1)];
            Eyes.ShowForm(form);
        }

        /// <summary>眼窩と顎を含む中央だけを残す。</summary>
        public void ShowCore()
        {
            _head.sprite = _headCore;
            _haze.sprite = _hazes[2];
        }

        private void CheckArm(ArmPictures arm, BossPart part)
        {
            if (part.IsBroken) return;
            if (!arm.IsHalf)
            {
                if (part.HP > part.MaxHP * _halfRate) return;
                arm.IsHalf = true;
                arm.upper.sprite = arm.upperHalf;
                arm.fore.sprite = arm.foreHalf;
                arm.ShakeIn = Random.Range(_armShakeEvery.x, _armShakeEvery.y);
                _boss.Effects.Chips(arm.upper.bounds.center, 9);
                _boss.Effects.Chips(arm.fore.bounds.center, 9);
                EnemyAudio.Play(_crackSe);
                return;
            }
            arm.ShakeIn -= _boss.Delta;
            if (arm.ShakeIn > 0f || _boss.Motion.IsShaking) return;
            _boss.Motion.Shake(part, 0.22f);
            arm.ShakeIn = Random.Range(_armShakeEvery.x, _armShakeEvery.y);
        }

        // 弾や反撃で実際に壊れた腕。撃破と同じ物理更新で壊れた腕も、ここへ来る。
        private void OnPartBroken(BossPart part)
        {
            _boss.Freeze(_armStop);
            // 魂の数え方は、子供スケルトンの壁と同じ。
            LastArmReward = _boss.Balance == null ? 0 : _armReward * ComboManager.Reward(
                _boss.Balance.Current.enemyReward, _boss.Combo != null ? _boss.Combo.Multiplier : 1f);
            DropArm(part, LastArmReward);
            if (_boss.Battle.State != BossState.Fighting) return;
            if (!_boss.Motion.LeftArm.Part.IsBroken || !_boss.Motion.RightArm.Part.IsBroken) return;
            // 両腕を失うと嘆く。波紋は咆哮と同じものだが、トゲにヒビは入れない。苦しむ秒数は NakigaraBrain が決める。
            GetComponent<NakigaraShout>().Play(_crySeconds);
            _boss.Sound.Play(_crySe);
        }

        /// <summary>腕を崩す。もう崩れていれば何もしない。souls は離れる子供全員分の合計。</summary>
        public void DropArm(BossPart part, int souls)
        {
            GameObject view = _view.ArmViewOf(part);
            if (!view.activeSelf) return;
            ArmPictures arm = part == _boss.Motion.LeftArm.Part ? _left : _right;
            // 写しを頭と一緒に動かす。元の腕はすぐに隠す。
            GameObject copy = Instantiate(view, _view.View, true);
            copy.name = "崩れる腕";
            view.SetActive(false);
            Transform fist = null;
            foreach (Transform hand in copy.transform.GetChild(0))
                if (hand.name == arm.fist.name) fist = hand;
            copy.AddComponent<NakigaraArmFall>().Play(_boss.Effects, _head.transform, fist.gameObject, _armFallSeconds);
            _falls.Add(copy);
            _boss.Counter.LeaveBody(arm.fore.transform.position, 0.6f, Random.Range(_armChildren.x, _armChildren.y + 1), souls);
            EnemyAudio.Play(_armSe);
        }

        // ---- 合体 ----

        /// <summary>全部の絵を隠し、眼窩を空にする。Reveal で少しずつ見せる。</summary>
        public void HideAll()
        {
            _assembling = true;
            foreach (var picture in Pictures()) picture.enabled = false;
            _mist.enabled = _haze.enabled = false;
            Eyes.Empty();
            Eyes.Show(false);
        }

        /// <summary>全部の絵を最後まで見せる。</summary>
        public void ShowAll()
        {
            _assembling = false;
            foreach (var picture in new List<SpriteRenderer>(_cuts.Keys)) Reveal(picture, 1f, false);
            foreach (var picture in Pictures()) picture.enabled = true;
            _mist.enabled = _haze.enabled = true;
            Eyes.Show(true);
        }

        /// <summary>頭を、上から rate の割合まで見せる。</summary>
        public void RevealHead(float rate)
        {
            Reveal(_head, rate, true);
            if (rate < 1f || !_assembling) return;
            _mist.enabled = true;
            Eyes.Show(true);
        }

        public void RevealJaw(float rate) => Reveal(_jaw, rate, false);

        /// <summary>両腕を同時に、手、前腕、上腕の順に見せる。</summary>
        public void RevealArms(float rate)
        {
            foreach (var arm in Arms)
            {
                foreach (Transform hand in arm.fore.transform) Reveal(hand.GetComponent<SpriteRenderer>(), rate * 3f, false);
                Reveal(arm.fore, rate * 3f - 1f, false);
                Reveal(arm.upper, rate * 3f - 2f, false);
            }
        }

        // 絵を上か下から rate の割合だけ切り出して見せる。
        private void Reveal(SpriteRenderer picture, float rate, bool fromTop)
        {
            bool cut = _cuts.TryGetValue(picture, out Sprite whole);
            if (!cut) whole = picture.sprite;
            if (cut && picture.sprite != whole) Destroy(picture.sprite);
            picture.enabled = rate > 0f;
            if (rate >= 1f || rate <= 0f)
            {
                picture.sprite = whole;
                _cuts.Remove(picture);
                return;
            }
            _cuts[picture] = whole;
            Rect rect = whole.rect;
            float height = Mathf.Clamp(Mathf.Ceil(rect.height * rate), 1f, rect.height);
            float bottom = fromTop ? rect.height - height : 0f;
            picture.sprite = Sprite.Create(whole.texture, new Rect(rect.x, rect.y + bottom, rect.width, height),
                new Vector2(whole.pivot.x / rect.width, (whole.pivot.y - bottom) / height), whole.pixelsPerUnit, 0,
                SpriteMeshType.FullRect);
        }

        private IEnumerable<SpriteRenderer> Pictures()
        {
            yield return _head;
            yield return _jaw;
            foreach (var arm in Arms)
            {
                yield return arm.upper;
                yield return arm.fore;
                foreach (Transform hand in arm.fore.transform) yield return hand.GetComponent<SpriteRenderer>();
            }
        }

        /// <summary>全部の絵の濃さ。1で元のまま、0で見えない。</summary>
        public void SetAlpha(float alpha)
        {
            _alpha = alpha;
            Paint();
            Eyes.Fade(alpha);
        }

        /// <summary>体の明るさ。1で元のまま。目の予告が光る瞬間だけ下げる。</summary>
        public float Shade
        {
            set
            {
                _shade = value;
                Paint();
            }
        }

        private void Paint()
        {
            var color = new Color(_shade, _shade, _shade, _alpha);
            foreach (var picture in Pictures()) picture.color = color;
            _mist.color = color;
        }
    }
}
