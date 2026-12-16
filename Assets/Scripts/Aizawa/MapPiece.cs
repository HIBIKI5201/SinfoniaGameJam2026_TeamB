using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// ピースを処理するコンポーネント
/// </summary>
public class MapPiece : MonoBehaviour
{
    [SerializeField]
    private PieceShape _shape;
    /// <summary> 4辺それぞれの出入り口の配置 </summary>
    [SerializeField]
    private PieceConnections _connections;

    public PieceShape Shape => _shape;
    /// <summary> 4辺それぞれの出入り口の配置 </summary>
    public PieceConnections Connections => _connections;

    /// <summary> 上側がどちらを向いているか </summary>
    private Direction _direction;
    /// <summary> 上側がどちらを向いているか </summary>
    public Direction Direction => _direction;

    /// <summary>
    /// ピースを特定の方向に向かせる
    /// </summary>
    /// <param name="dir">向かせる方向</param>
    public void RotTo(Direction dir)
    {
        _direction = dir;
        var rot = transform.localEulerAngles;
        rot.z = (int)dir * -90;
        transform.localEulerAngles = rot;
    }

    /// <summary>
    /// 4辺それぞれの出入り口配置
    /// </summary>
    [Serializable]
    public struct PieceConnections
    {
        [SerializeField]
        private PieceConnection _up;
        public readonly PieceConnection Up => _up;

        [SerializeField]
        private PieceConnection _right;
        public readonly PieceConnection Right => _right;

        [SerializeField]
        private PieceConnection _down;
        public readonly PieceConnection Down => _down;

        [SerializeField]
        private PieceConnection _left;
        public readonly PieceConnection Left => _left;

        /// <summary> 全ての配置をまとめた配列、Directionの番号と対応させた </summary>
        public readonly List<PieceConnection> All => new(){Up, Right, Down, Left};
    }
}
