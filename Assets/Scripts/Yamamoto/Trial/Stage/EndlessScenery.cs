using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 第8試練の、道からずっと離れた所の地形。見えるだけで、当たり判定はない。
    /// 灯はどの向きへも進めるので、同じピースを画面のまわりへ並べ直して、どこまでも続いて見せる。
    /// </summary>
    [DefaultExecutionOrder(211)] // CameraControllerが灯を追い、CameraPanが動かした後
    public sealed class EndlessScenery : MonoBehaviour
    {
        private const float PieceSize = 14f;
        private const int Across = 5; // 神の目の最大視野（42.7×24）は、向きを変えても5×5に収まる

        [SerializeField] private Transform _camera;
        [SerializeField, Tooltip("並べ直すピース。5×5の25個。全部同じもの")] private Transform[] _pieces;
        [SerializeField, Tooltip("Sceneに置いてある地形の範囲（マス）。ここには並べない")] private RectInt _placed;

        private void LateUpdate()
        {
            int left = Mathf.RoundToInt(_camera.position.x / PieceSize) - Across / 2;
            int bottom = Mathf.RoundToInt(_camera.position.y / PieceSize) - Across / 2;
            for (int i = 0; i < _pieces.Length; i++)
            {
                var cell = new Vector2Int(left + i % Across, bottom + i / Across);
                _pieces[i].position = new Vector3(cell.x * PieceSize, cell.y * PieceSize, 0f);
                _pieces[i].gameObject.SetActive(!_placed.Contains(cell));
            }
        }
    }
}
