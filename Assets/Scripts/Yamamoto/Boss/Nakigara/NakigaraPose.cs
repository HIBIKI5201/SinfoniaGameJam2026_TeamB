using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>手の形。左手には開いた手の絵がないので、いつもの手を使う。</summary>
    public enum NakigaraHand
    {
        Normal,
        Open,
        Fist
    }

    /// <summary>
    /// 泣骸の顔と手の見た目。技が「顎をどれだけ開くか」などを決め、ここがなめらかに動かす。
    /// 当たり判定は絵の部品に付いて動くので、弾が当たる場所も一緒に動く。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraMotion))]
    public sealed class NakigaraPose : MonoBehaviour
    {
        private const int HandLift = 8; // 手と前腕が、頭の絵の全部より手前になる分

        [SerializeField, Tooltip("頭の絵。顎は子に入っている")] private Transform _head;
        [SerializeField] private Transform _jaw;
        [SerializeField, Min(0f), Tooltip("いっぱいに開いたとき、顎が下がる距離")] private float _openDistance = 0.4f;
        [SerializeField, Min(0f), Tooltip("閉じたとき、顎が上がる距離")] private float _closeDistance = 0.4f;
        [SerializeField, Min(0.01f), Tooltip("顔の動きの遅れ（秒）")] private float _faceSeconds = 0.06f;
        [Header("いつもの顎（技の間は使わない）")]
        [SerializeField, Min(0f), Tooltip("元の絵より顎を上げておく距離")] private float _idleLift = 0.25f;
        [SerializeField, Tooltip("時々震えるときの揺れ幅の最小と最大")] private Vector2 _tremble = new Vector2(0.02f, 0.04f);
        [SerializeField, Tooltip("震えてから、次に震えるまでの秒数の最小と最大")] private Vector2 _trembleEvery = new Vector2(1.2f, 4f);
        [SerializeField, Tooltip("1回に震える秒数の最小と最大")] private Vector2 _trembleSeconds = new Vector2(0.25f, 0.6f);
        [Header("手の絵（左、右の順。ない絵は空）")]
        [SerializeField] private GameObject[] _normalHands = new GameObject[2];
        [SerializeField] private GameObject[] _openHands = new GameObject[2];
        [SerializeField] private GameObject[] _fists = new GameObject[2];
        [Header("口（頭の中心から見た位置）")]
        [SerializeField] private Vector2 _mouth = new Vector2(0f, -0.75f);
        [SerializeField, Tooltip("いつもの開き方での顎先")] private Vector2 _chin = new Vector2(0f, -1.7f);
        [Header("瘴気の粒")]
        [SerializeField, Tooltip("口に集まる")] private ParticleSystem _gather;
        [SerializeField, Tooltip("撃った後に口から漏れる")] private ParticleSystem _leak;
        [SerializeField, Tooltip("光線が壁に当たって散る")] private ParticleSystem _splash;

        /// <summary>顎の開き。-1で閉じ、0でいつもの絵、1でいっぱいに開く。</summary>
        public float Jaw { get; set; }
        /// <summary>漂っている間か。オンの間だけ、顎を少し上げて時々震わせる。</summary>
        public bool IsIdle { get; set; } = true;
        /// <summary>頭の傾き（度）。</summary>
        public float Tilt { get; set; }
        /// <summary>技の動きに足す、嘆く口の開き。0から1。両腕を失ったときに使う。</summary>
        public float Cry { get; set; }
        /// <summary>頭が垂れる距離。</summary>
        public float Drop { get; set; }
        public ParticleSystem Gather => _gather;
        public ParticleSystem Leak => _leak;
        public ParticleSystem Splash => _splash;
        /// <summary>予告や光線の板に使う、色だけを塗る素材。</summary>
        public Material PaintMaterial => _head.GetComponent<SpriteRenderer>().sharedMaterial;

        private NakigaraMotion _motion;
        private Vector3 _headRest, _jawRest;
        private bool _covers;
        private float _jawNow, _tiltNow, _dropNow, _jawSpeed, _tiltSpeed, _dropSpeed;
        private float _idleNow, _idleSpeed, _trembleAt, _trembleEnd, _trembleSize;

        private void Awake()
        {
            _motion = GetComponent<NakigaraMotion>();
            _headRest = _head.localPosition;
            _jawRest = _jaw.localPosition;
        }

        /// <summary>頭の中心が head にあるときの、口の中の場所。</summary>
        public Vector2 MouthAt(Vector2 head) => head + _motion.FaceRight * _mouth.x + _motion.FaceUp * _mouth.y;

        /// <summary>頭の中心が head にあり、顎をいっぱいに開いたときの、顎の先。</summary>
        public Vector2 ChinAt(Vector2 head) =>
            head + _motion.FaceRight * _chin.x + _motion.FaceUp * (_chin.y - _openDistance);

        /// <summary>頭の中心が head にあり、顎を閉じたときの、顎の先。</summary>
        public Vector2 ClosedChinAt(Vector2 head) =>
            head + _motion.FaceRight * _chin.x + _motion.FaceUp * (_chin.y + _closeDistance);

        public void SetHand(NakigaraParts arms, NakigaraHand hand)
        {
            if ((arms & NakigaraParts.LeftArm) != 0) SetHand(0, hand);
            if ((arms & NakigaraParts.RightArm) != 0) SetHand(1, hand);
        }

        private void SetHand(int side, NakigaraHand hand)
        {
            GameObject show = hand == NakigaraHand.Open ? _openHands[side] :
                hand == NakigaraHand.Fist ? _fists[side] : _normalHands[side];
            if (show == null) show = _normalHands[side];
            foreach (var hands in new[] { _normalHands, _openHands, _fists })
                if (hands[side] != null) hands[side].SetActive(hands[side] == show);
        }

        /// <summary>顔を手で覆う間だけ、手と前腕を頭より手前に描く。</summary>
        public void CoverFace(bool covers)
        {
            if (_covers == covers) return;
            _covers = covers;
            int move = covers ? HandLift : -HandLift;
            for (int side = 0; side < 2; side++)
            {
                _normalHands[side].transform.parent.GetComponent<SpriteRenderer>().sortingOrder += move;
                foreach (var hands in new[] { _normalHands, _openHands, _fists })
                    if (hands[side] != null) hands[side].GetComponent<SpriteRenderer>().sortingOrder += move;
            }
        }

        /// <summary>いつもの顔と手に戻す。</summary>
        public void Relax()
        {
            Jaw = Tilt = Drop = 0f;
            CoverFace(false);
            SetHand(NakigaraParts.LeftArm | NakigaraParts.RightArm, NakigaraHand.Normal);
            _gather.Stop();
            _leak.Stop();
            _splash.Stop();
        }

        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            _jawNow = Mathf.SmoothDamp(_jawNow, Jaw, ref _jawSpeed, _faceSeconds);
            _tiltNow = Mathf.SmoothDamp(_tiltNow, Tilt, ref _tiltSpeed, _faceSeconds);
            _dropNow = Mathf.SmoothDamp(_dropNow, Drop, ref _dropSpeed, _faceSeconds * 2f);
            _head.localPosition = _headRest + Vector3.down * _dropNow;
            _head.localRotation = Quaternion.Euler(0f, 0f, _tiltNow);
            if (Cry > 0f) _head.localRotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 55f) * 3f * Cry);
            float down = Cry * 0.6f * _openDistance + _jawNow * (_jawNow > 0f ? _openDistance : _closeDistance);
            _idleNow = Mathf.SmoothDamp(_idleNow, IsIdle ? 1f : 0f, ref _idleSpeed, _faceSeconds);
            _jaw.localPosition = _jawRest + Vector3.down * (down - (_idleLift + Tremble()) * _idleNow);
        }

        // 時々、不規則な間隔で、顎が細かく震える。
        private float Tremble()
        {
            if (Time.time >= _trembleEnd)
            {
                _trembleAt = Time.time + Random.Range(_trembleEvery.x, _trembleEvery.y);
                _trembleEnd = _trembleAt + Random.Range(_trembleSeconds.x, _trembleSeconds.y);
                _trembleSize = Random.Range(_tremble.x, _tremble.y);
            }
            return Time.time < _trembleAt ? 0f : Mathf.Sin((Time.time - _trembleAt) * 75f) * _trembleSize;
        }
    }
}
