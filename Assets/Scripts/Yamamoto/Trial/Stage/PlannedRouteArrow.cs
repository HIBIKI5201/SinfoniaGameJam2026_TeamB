using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 進路と重力変更を同時に選んだとき、金の矢印を、灯が実際に進む向きへ合わせる。試練だけで使う。
    /// 進路は回転した後の画面の向きで決まるので、そのままの矢印は結果とずれる。
    /// 矢印は共通のMiasmaRenderer（220）が先に描く。ここでは、その値の向きだけを上書きする。
    /// </summary>
    [DefaultExecutionOrder(460)]
    public sealed class PlannedRouteArrow : MonoBehaviour
    {
        private CameraController _camera;
        private DivineEyeController _eye;
        private GravityController _gravity;
        private Material _screen; // 矢印が描かれている板
        private Vector2 _way; // 予約どおりに回った後、灯が進むワールドの向き

        public void Bind(CameraController view)
        {
            _camera = view;
            _eye = GetComponent<DivineEyeController>();
            _gravity = GetComponent<GravityController>();
            _screen = view.transform.Find("Activity area").GetComponent<MeshRenderer>().sharedMaterial;
        }

        private void LateUpdate()
        {
            PlayerAxes axes = _camera.ScreenAxes;
            if (_eye.IsDivineEyeActive)
                _way = Quaternion.Euler(0f, 0f, 90f * _eye.PlannedTurns) * axes.ScreenToWorld(_eye.RoutePreview);
            else if (!_gravity.IsRotating) _way = Vector2.zero;
            if (_way == Vector2.zero) return; // 進路を選んでいないときは、元の矢印のまま

            Vector4 arrow = _screen.GetVector("_Arrow");
            arrow.x = Vector2.Dot(_way, axes.RightDirection);
            arrow.y = Vector2.Dot(_way, axes.UpDirection);
            _screen.SetVector("_Arrow", arrow);
        }
    }
}
