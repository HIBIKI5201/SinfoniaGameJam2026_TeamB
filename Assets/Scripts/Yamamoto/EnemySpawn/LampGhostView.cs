using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// 幽霊が1体でも憑依している間、カンテラの絵を一番暗いコマで止める。最後の1体が離れたら、そこから動かして再点灯に見せる。
    /// 憑依の数（SafeAreaProvider.Ghosts）を見て絵だけを変える。移動・回転・安全範囲・音には触らない。
    /// 幽霊が出るステージでだけ GhostSpawner が付けるので、共有の Prefab とアニメーションは変えない。
    /// </summary>
    [DefaultExecutionOrder(230)] // 憑依が決まる幽霊の LateUpdate（0）の後。同じフレームの絵に間に合わせる
    [DisallowMultipleComponent, RequireComponent(typeof(CanteraController))]
    public sealed class LampGhostView : MonoBehaviour
    {
        private Animator _animator;
        private SafeAreaProvider _area;
        private float _normalSpeed;

        /// <summary>憑依されて、暗いコマで止まっているか。</summary>
        public bool IsDark { get; private set; }

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>(true);
            _normalSpeed = _animator.speed;
        }

        private void Start() => _area = FindFirstObjectByType<SafeAreaProvider>();

        private void LateUpdate()
        {
            bool possessed = _area && _area.Ghosts.Count > 0;
            // 変わった瞬間だけ切り替える。2体目の憑依や、1体を残した撃破では何もしない。
            if (possessed == IsDark) return;
            if (possessed) Darken();
            else Relight();
        }

        // カンテラが途中で非表示になっても、止めたままにしない。
        private void OnDisable()
        {
            if (IsDark) Relight();
        }

        // Cantera.anim は最初のコマが一番暗いので、先頭に戻して止める。
        private void Darken()
        {
            IsDark = true;
            _animator.speed = 0f;
            _animator.Play(0, 0, 0f); // 1つ目の 0 は「今のステートのまま」
            _animator.Update(0f);     // このフレームの絵にすぐ反映する
        }

        private void Relight()
        {
            IsDark = false;
            _animator.speed = _normalSpeed;
        }
    }
}
