using UnityEngine;
using UnityEngine.Rendering;
using Yamamoto.Player;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 短い画面の振動。描く直前だけカメラをずらし、描き終わったら戻す。
    /// カメラの位置は照準や場外の判定にも使われるので、ゲームの処理からはずれが見えないようにしている。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraQuake : MonoBehaviour
    {
        private NakigaraBrain _boss;
        private Camera _camera;
        private float _size, _seconds, _left;
        private Vector3 _keep;
        private bool _moved;

        private void Awake() => _boss = GetComponent<NakigaraBrain>();

        internal void Bind(CameraController view) => _camera = view.GetComponent<Camera>();

        /// <summary>size ユニットの揺れを、seconds 秒かけて小さくする。</summary>
        public void Shake(float size, float seconds)
        {
            _size = size;
            _seconds = _left = seconds;
        }

        private void Update() => _left = Mathf.Max(0f, _left - Time.deltaTime);

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Before;
            RenderPipelineManager.endCameraRendering += After;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Before;
            RenderPipelineManager.endCameraRendering -= After;
        }

        private void Before(ScriptableRenderContext context, Camera view)
        {
            // 神の目で狙いを決めている間は揺らさない。
            if (view != _camera || _left <= 0f || Time.timeScale <= 0f || _boss.Battle.State != BossState.Fighting) return;
            if (_boss.Battle.Eye != null && _boss.Battle.Eye.IsDivineEyeActive) return;
            _keep = view.transform.position;
            _moved = true;
            view.transform.position = _keep + (Vector3)(Random.insideUnitCircle * (_size * _left / _seconds));
        }

        private void After(ScriptableRenderContext context, Camera view)
        {
            if (view != _camera || !_moved) return;
            _moved = false;
            view.transform.position = _keep;
        }
    }
}
