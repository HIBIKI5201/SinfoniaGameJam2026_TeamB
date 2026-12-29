using UnityEngine;

namespace Yamamoto.Player
{
    /// <summary>
    /// 蔦につかまっている間だけ、通常の絵を隠して背面の1枚絵を出す。
    /// 被弾の表示（210）が色を決めた後に、その色を引き継ぐ。
    /// </summary>
    [DefaultExecutionOrder(215)]
    [DisallowMultipleComponent]
    public sealed class VineGrabView : MonoBehaviour
    {
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private PlayerVineGrab _grab;
        private SpriteRenderer _normal, _pose;
        private Material _white;

        private void Awake()
        {
            _grab = GetComponent<PlayerVineGrab>();
            _normal = GetComponentInChildren<PlayerAnimationController>().GetComponent<SpriteRenderer>();
        }

        private void LateUpdate()
        {
            if (_grab == null) _grab = GetComponent<PlayerVineGrab>();
            bool show = _grab != null && _grab.Holding && _grab.Settings.pose != null;
            if (!show)
            {
                Hide();
                return;
            }

            if (_pose == null) CreatePose();
            _normal.enabled = false;
            _pose.enabled = true;
            Place();

            bool white = _grab.IsWhite(out bool warning) && _white != null;
            Color color = _normal.color;
            // 点滅期間中は、被弾後の半透明より時間切れの合図を優先する。
            if (warning) color.a = 1f;
            _pose.color = color;
            _pose.sharedMaterial = white ? _white : _normal.sharedMaterial;
        }

        private void Place()
        {
            float height = _grab.Settings.handHeight;
            Vector3 point;
            Quaternion rotation;
            if (_grab.Turning)
            {
                // 体の判定と重力は回るが、絵は蔦をつかんだ向きのまま動かさない。
                point = _grab.HandPoint;
                rotation = Quaternion.Euler(0f, 0f, _grab.BodyAngle);
            }
            else
            {
                rotation = transform.rotation;
                point = transform.position + rotation * Vector3.up * height;
            }
            point.z = _normal.transform.position.z;
            _pose.transform.SetPositionAndRotation(point, rotation);
        }

        private void CreatePose()
        {
            var child = new GameObject("VineGrabPose");
            child.layer = _normal.gameObject.layer;
            child.transform.SetParent(transform, false);
            _pose = child.AddComponent<SpriteRenderer>();
            _pose.sprite = _grab.Settings.pose;
            _pose.sortingLayerID = _normal.sortingLayerID;
            _pose.sortingOrder = _normal.sortingOrder;
            if (_grab.Settings.flashShader == null) return;
            _white = new Material(_grab.Settings.flashShader);
            _white.SetColor(FlashId, Color.white);
        }

        internal void Hide()
        {
            if (_pose == null || !_pose.enabled) return;
            _pose.enabled = false;
            _normal.enabled = true;
        }

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            if (_white != null) Destroy(_white);
        }
    }
}
