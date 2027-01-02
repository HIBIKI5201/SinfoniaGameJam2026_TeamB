using System.Collections;
using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第3試練の子供スケルトンを、画面の外で待たせてから順に歩いて入らせる。
    /// 入った後は、灯が止まっている間に見えなくならないように、右端で引き返させる。
    /// </summary>
    public sealed class SkeletonEntrance : MonoBehaviour
    {
        [SerializeField, Tooltip("入ってくる順。始めは画面の右の外に置く")] private EnemyMovement[] _enemies;
        [SerializeField, Tooltip("ここより右へは戻らない")] private Transform _rightEnd;
        [SerializeField, Min(0f), Tooltip("次の1体が入るまで（秒）")] private float _interval = 0.5f;
        [SerializeField, Min(0f), Tooltip("導入を飛ばしたときに、敵と敵の間をあける距離")] private float _skipSpacing = 1.2f;

        private bool[] _inside;

        public bool AllDefeated => System.Array.TrueForAll(_enemies, e => e.GetComponent<EnemyData>().IsDead);

        /// <summary>全員を画面の外で止める。</summary>
        public void Hold()
        {
            StopAllCoroutines();
            _inside = new bool[_enemies.Length];
            foreach (var enemy in _enemies) SetMoving(enemy, false);
        }

        /// <summary>1体ずつ動かす。</summary>
        public void Enter() => StartCoroutine(EnterInOrder());

        /// <summary>
        /// 操作の始めに、全員がそろうようにする。通常の導入の後なら、もう中にいるので何も変わらない。
        /// 導入を飛ばしてまだ画面の外にいる敵は、すぐ狙えるように、右端の近くへ間隔をあけて置く。
        /// </summary>
        public void EnterAll()
        {
            StopAllCoroutines();
            float right = _rightEnd.position.x;
            // 後から入る敵を右に置くために、最後の敵から順に決める。
            for (int i = _enemies.Length - 1; i >= 0; i--)
            {
                var enemy = _enemies[i];
                if (!_inside[i] && enemy.transform.position.x > right + 1f)
                {
                    float x = right - 0.5f;
                    while (IsCrowded(x)) x -= _skipSpacing;
                    enemy.transform.position = new Vector2(x, enemy.transform.position.y);
                    _inside[i] = true;
                }
                SetMoving(enemy, true);
            }
        }

        private bool IsCrowded(float x) =>
            System.Array.Exists(_enemies, e => Mathf.Abs(e.transform.position.x - x) < _skipSpacing * 0.8f);

        private IEnumerator EnterInOrder()
        {
            foreach (var enemy in _enemies)
            {
                SetMoving(enemy, true);
                yield return new WaitForSeconds(_interval);
            }
        }

        private static void SetMoving(EnemyMovement enemy, bool moving)
        {
            enemy.enabled = moving;
            enemy.GetComponent<Rigidbody2D>().simulated = moving;
        }

        private void FixedUpdate()
        {
            if (_inside == null) return;
            float right = _rightEnd.position.x;
            for (int i = 0; i < _enemies.Length; i++)
            {
                float x = _enemies[i].transform.position.x;
                if (x < right - 0.1f) _inside[i] = true;
                else if (x > right + 1f) _inside[i] = false; // 元の位置へ戻された。もう一度歩いて入る
                bool goingRight = !_enemies[i].GetComponent<SpriteRenderer>().flipX;
                if (_inside[i] && x > right && goingRight) _enemies[i].FlipX();
            }
        }
    }
}
