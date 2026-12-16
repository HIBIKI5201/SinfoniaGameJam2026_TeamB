using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// マップを自動生成するコンポーネント
/// </summary>
public class MapGenerator : MonoBehaviour
{
    [SerializeField]
    private List<GameObject> _piecePrefabs;
    /// <summary> ピース間の距離 </summary>
    [SerializeField]
    private float _piecesSpace;
    /// <summary> マップ中心から端までの距離 </summary>
    [SerializeField]
    private int _halfSize;

    /// <summary> 形状ごとのピース一覧の辞書 </summary>
    private readonly Dictionary<PieceShape, List<MapPiece>> _shapeAndPieces = new()
    {
        {PieceShape.Cross, new()},
        {PieceShape.L, new()},
        {PieceShape.Straight, new()},
        {PieceShape.T, new()},
        {PieceShape.End, new()},
    };

    /// <summary> 出入り口配置とそれを含むピース一覧の辞書 </summary>
    private readonly Dictionary<PieceConnection, List<MapPiece>> _connectableMatches = new()
    {
        {PieceConnection.Centor, new()},
        {PieceConnection.Left, new()},
        {PieceConnection.Right, new()},
        {PieceConnection.LeftWide, new()},
        {PieceConnection.RightWide, new()},
        {PieceConnection.TwoWays, new()},
        {PieceConnection.All, new()},
    };
    
    void Start()
    {
        foreach(var p in _piecePrefabs)
        {
            var mapPiece = p.GetComponent<MapPiece>();
            _shapeAndPieces[mapPiece.Shape].Add(mapPiece);

            foreach(var c in mapPiece.Connections.All)
            {
                if(c != PieceConnection.None && !_connectableMatches[c].Contains(mapPiece))
                {
                    _connectableMatches[c].Add(mapPiece);
                }
            }
        }
    }

    /// <summary>
    /// マップを生成する
    /// </summary>
    public void Generate()
    {
        var size = _halfSize * 2 + 1;
        var grid = MazeGenerator.Generate(size);
        var mapGrid = new MapPiece[size, size];

        //x,yを網羅
        for(int x = -_halfSize; x <= _halfSize; x++)
        {
            for(int y = _halfSize; y >= -_halfSize; y--)
            {
                //ピース座標とグリッド上の座標を取る
                var pos = new Vector2(x + _halfSize, -y + _halfSize);
                var gridPos = pos * 2 + Vector2.one;

                //周囲4マスの壁を判定
                var aroundWall = new bool[]
                {
                    IsWall(grid, gridPos - Vector2.up),
                    IsWall(grid, gridPos + Vector2.right),
                    IsWall(grid, gridPos - Vector2.down),
                    IsWall(grid, gridPos + Vector2.left)
                };

                //ピース形状と向きを取得
                var shape = GetShape(aroundWall);
                var shapeDir = GetShapeDirection(aroundWall, shape);

                //ピースを生成
                var pieces = _shapeAndPieces[shape];
                var newPiece = Instantiate(pieces[Random.Range(0, pieces.Count)], new Vector2(x, y) * _piecesSpace, Quaternion.identity, transform).GetComponent<MapPiece>();
                newPiece.RotTo(shapeDir);
                mapGrid[(int)pos.x, (int)pos.y] = newPiece;
            }
        }
    }

    /// <summary>
    /// 特定のピース座標が有効か調べる
    /// </summary>
    /// <param name="pos">調べる座標</param>
    private bool IsInnerMap(Vector2 pos)
    {
        var size = _halfSize * 2 + 1;
        return pos.x >= 0 && pos.y >= 0 && pos.x < size && pos.y < size;
    }

    /// <summary>
    /// 特定の座標が壁かどうか
    /// </summary>
    /// <param name="grid">調べるマップ</param>
    /// <param name="pos">調べる座標</param>
    private bool IsWall(bool[,] grid, Vector2 pos)
    {
        return grid[(int)pos.x, (int)pos.y];
    }

    /// <summary>
    /// 周囲の地形情報からピースの形状を計算する
    /// </summary>
    /// <param name="aroundWall">周囲4マスの地形の配列</param>
    /// <returns>ピース形状</returns>
    private PieceShape GetShape(bool[] aroundWall)
    {
        return aroundWall.Count(w => w) switch
        {
            1 => PieceShape.T,
            3 => PieceShape.End,
            4 => PieceShape.Cross,
            2 when (!aroundWall[0] && !aroundWall[2]) || (!aroundWall[1] && !aroundWall[3]) => PieceShape.Straight,
            _ => PieceShape.L
        };
    }

    /// <summary>
    /// 周囲の地形情報とピース形状からピースの方向を調べる
    /// </summary>
    /// <param name="aroundWall">周囲4マスの地形の配列</param>
    /// <param name="shape">ピース形状</param>
    /// <returns>方向</returns>
    private Direction GetShapeDirection(bool[] aroundWall, PieceShape shape)
    {
        return shape switch
        {
            PieceShape.End => (Direction)((aroundWall.ToList().IndexOf(false) + 1) % 4),
            PieceShape.T => (Direction)aroundWall.ToList().IndexOf(true),
            PieceShape.Straight => aroundWall[0] ? Direction.Up : Direction.Right,
            PieceShape.L => GetLDirection(aroundWall[0], aroundWall[1]),
            _ => Direction.Up
        };
    }

    /// <summary>
    /// L字ピースの向きを調べる
    /// </summary>
    /// <param name="upWall">上に壁があるか</param>
    /// <param name="rightWall">右に壁があるか</param>
    /// <returns></returns>
    private Direction GetLDirection(bool upWall, bool rightWall)
    {
        if(upWall && rightWall)
        {
            return Direction.Down;
        }
        else if(!upWall && !rightWall)
        {
            return Direction.Up;
        }
        else if(upWall && !rightWall)
        {
            return Direction.Right;
        }
        else
        {
            return Direction.Left;
        }
    }
}
