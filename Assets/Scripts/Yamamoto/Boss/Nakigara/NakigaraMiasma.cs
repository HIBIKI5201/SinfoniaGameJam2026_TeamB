using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 第3形態の腕が通った跡に、短い間だけ残る瘴気。
    /// 残した腕が壊れても寿命までは消えない。撃破の後は当たらなくなり、やり直しでは消える。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraMiasma : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("残る秒数")] private float _seconds = 0.2f;
        [SerializeField, Range(1, 3), Tooltip("この形態から残す")] private int _firstForm = 3;
        [SerializeField, Min(0.1f), Tooltip("跡を残す間隔（ユニット）")] private float _spacing = 0.35f;
        [SerializeField] private Color _core = new Color(0.45f, 0.1f, 0.7f, 0.55f);
        [SerializeField] private Color _edge = new Color(0.1f, 0f, 0.16f, 0f);

        private struct Puff
        {
            public Vector2 Point;
            public float Radius, Left;
            public NakigaraBlow Blow;
        }

        private readonly List<Puff> _puffs = new List<Puff>();
        private NakigaraBrain _boss;
        private NakigaraMark _mark;

        /// <summary>今、残っている数。</summary>
        public int Count => _puffs.Count;

        private void Start()
        {
            _boss = GetComponent<NakigaraBrain>();
            _mark = NakigaraMark.Create("泣骸の残る瘴気", _boss.Pose.PaintMaterial, 14);
            _boss.Battle.StateChanged += OnStateChanged;
        }

        /// <summary>腕が from から to へ通った跡を残す。やさしい難易度と、壁の中では残さない。</summary>
        public void Leave(NakigaraBlow blow, Vector2 from, Vector2 to, float radius)
        {
            if (_boss.IsEasy || _boss.SkillForm < _firstForm) return;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / _spacing));
            for (int i = 1; i <= steps; i++)
            {
                Vector2 point = Vector2.Lerp(from, to, i / (float)steps);
                if (!IsNearLast(blow, point) && !_boss.IsWall(point))
                    _puffs.Add(new Puff { Point = point, Radius = radius, Left = _seconds, Blow = blow });
            }
        }

        // 同じ打撃が残した一番新しい瘴気に近すぎるか。間隔をあけて、数が増えすぎないようにする。
        private bool IsNearLast(NakigaraBlow blow, Vector2 point)
        {
            for (int i = _puffs.Count - 1; i >= 0; i--)
                if (_puffs[i].Blow == blow) return Vector2.Distance(_puffs[i].Point, point) < _spacing;
            return false;
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f || _mark == null) return;
            _mark.Clear();
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                Puff puff = _puffs[i];
                puff.Left -= Time.deltaTime;
                if (puff.Left <= 0f)
                {
                    _puffs.RemoveAt(i);
                    continue;
                }
                _puffs[i] = puff;
                // 撃破の後は、薄くなるのを見せるだけ。
                if (_boss.Battle.State == BossState.Fighting) _boss.Hit(puff.Blow, puff.Point, puff.Point, puff.Radius);
                float rate = puff.Left / _seconds;
                _mark.Disc(puff.Point, puff.Radius * 1.15f, NakigaraMark.Fade(_core, rate), _edge);
            }
            _mark.Apply();
        }

        private void OnStateChanged(BossState state)
        {
            if (state.IsOver()) return; // 寿命まで薄くなって消える
            _puffs.Clear();
            _mark.Hide();
        }

        private void OnDestroy()
        {
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
