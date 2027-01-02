using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Boss;

namespace Yamamoto.Tests
{
    /// <summary>攻撃判定を実際に調べた場所を、緑の丸や形で重ねて見せる。検証シーンだけで使う。</summary>
    [DefaultExecutionOrder(300)]
    public sealed class NakigaraHitView : MonoBehaviour
    {
        private readonly List<Vector3> _checks = new List<Vector3>(); // x・yが場所、zが半径
        private readonly List<Vector2> _corners = new List<Vector2>(); // 角が4つの形を、4点ずつ並べる
        private readonly Vector2[] _shape = new Vector2[4];
        private NakigaraBrain _boss;
        private NakigaraMark _mark;

        public void Watch(NakigaraBrain boss)
        {
            _boss = boss;
            _mark = NakigaraMark.Create("攻撃判定の表示", boss.GetComponent<NakigaraPose>().PaintMaterial, 18);
            _boss.HitChecked += OnHitChecked;
            _boss.ShapeChecked += OnShapeChecked;
        }

        private void OnShapeChecked(IReadOnlyList<Vector2> shape)
        {
            if (enabled) _corners.AddRange(shape);
        }

        private void OnHitChecked(Vector2 point, float radius)
        {
            if (enabled) _checks.Add(new Vector3(point.x, point.y, radius));
        }

        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return; // 止めている間は、最後の判定を残して見せる
            var green = new Color(0.2f, 1f, 0.3f, 0.35f);
            _mark.Clear();
            foreach (var check in _checks) _mark.Disc(check, check.z, green, green);
            for (int i = 0; i < _corners.Count; i += 4)
            {
                _corners.CopyTo(i, _shape, 0, 4);
                _mark.Fan((_shape[0] + _shape[2]) * 0.5f, new[] { _shape[0], _shape[1], _shape[2], _shape[3], _shape[0] }, green);
            }
            _mark.Apply();
            _checks.Clear();
            _corners.Clear();
        }

        private void OnDisable()
        {
            _checks.Clear();
            _corners.Clear();
            if (_mark != null) _mark.Hide();
        }

        private void OnDestroy()
        {
            if (_boss != null)
            {
                _boss.HitChecked -= OnHitChecked;
                _boss.ShapeChecked -= OnShapeChecked;
            }
            if (_mark != null) Destroy(_mark.gameObject);
        }
    }
}
