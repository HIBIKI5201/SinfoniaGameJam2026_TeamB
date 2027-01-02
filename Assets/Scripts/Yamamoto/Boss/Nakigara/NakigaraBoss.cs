using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 「彷徨える泣骸」の絵全体の出し入れ。欠けた姿や涙は NakigaraLook、攻撃の目の予告は NakigaraCue が受け持つ。
    /// 左右は画面から見た向き。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossBattle))]
    public sealed class NakigaraBoss : MonoBehaviour
    {
        [SerializeField, Tooltip("絵全体の親")] private GameObject _view;
        [Header("腕（部位と、上腕の絵）")]
        [SerializeField] private BossPart _leftArm;
        [SerializeField] private GameObject _leftArmView;
        [SerializeField] private BossPart _rightArm;
        [SerializeField] private GameObject _rightArmView;
        [Header("以前の予兆の瞳（光り続ける絵。目の予告に替えたので隠す）")]
        [SerializeField] private GameObject _cue;
        [SerializeField] private GameObject _eyeCue;

        /// <summary>撃破の後も絵を残すか。撃破の演出を行うときだけtrueにする。falseなら倒した瞬間に消える。</summary>
        public bool StaysAfterDefeat { get; set; }
        public Transform View => _view.transform;
        public BossPart LeftArm => _leftArm;
        public BossPart RightArm => _rightArm;

        private BossBattle _battle;

        private void Awake()
        {
            _battle = GetComponent<BossBattle>();
            _battle.StateChanged += OnStateChanged;
            _cue.SetActive(false);
            _eyeCue.SetActive(false);
        }

        private void OnStateChanged(BossState state)
        {
            _view.SetActive(state != BossState.Defeated || StaysAfterDefeat);
            if (state != BossState.Waiting) return;
            _leftArmView.SetActive(true);
            _rightArmView.SetActive(true);
        }

        /// <summary>その腕の上腕の絵。前腕と手は子なので、隠すと腕全体が消える。</summary>
        public GameObject ArmViewOf(BossPart arm) => arm == _leftArm ? _leftArmView : _rightArmView;
    }
}
