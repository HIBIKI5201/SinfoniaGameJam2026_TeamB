using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// マップを自動生成するコンポーネント
/// </summary>
public class MapGenerator : MonoBehaviour
{
    #if UNITY_EDITOR
    [SerializeField]
    private DefaultAsset _folder;

    void OnValidate()
    {
        if(_folder == null)
        {
            return;
        }

        var path = AssetDatabase.GetAssetPath(_folder);

        if(!AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        _piecePrefabs.Clear();
        var guids = AssetDatabase.FindAssetGUIDs("t:Prefab", new[]{path});

        foreach(var guid in guids)
        {
            var prefab = AssetDatabase.LoadAssetByGUID<GameObject>(guid);
            if(prefab != null)
            {
                _piecePrefabs.Add(prefab);
            }
        }
    }
    #endif

    [SerializeField]
    private List<GameObject> _piecePrefabs = new();
    /// <summary> ピース間の距離 </summary>
    [SerializeField]
    private float _piecesSpace;
    /// <summary> マップ中心から端までの距離 </summary>
    [SerializeField]
    private int _halfSize;
    /// <summary> 壁破壊を行う回数 </summary>
    [SerializeField]
    private int _wallBrakeCount;

    /// <summary> 形状ごとのピース一覧の辞書 </summary>
    private readonly Dictionary<PieceShape, List<MapPiece>> _shapeAndPieces = new()
    {
        {PieceShape.Cross, new()},
        {PieceShape.L, new()},
        {PieceShape.Straight, new()},
        {PieceShape.T, new()},
        {PieceShape.End, new()},
    };
    
    private bool _registered;

    public void SetHalfSize(int value) => _halfSize = Mathf.Clamp(value, 2, 4);

    private void Start() => RegisterPieces();

    // 本編から先にGenerateが呼ばれても、Startとの二重登録を防ぐ。
    private void RegisterPieces()
    {
        if (_registered) return;
        _registered = true;
        foreach(var p in _piecePrefabs)
        {
            var mapPiece = p.GetComponent<MapPiece>();
            _shapeAndPieces[mapPiece.Shape].Add(mapPiece);
        }
    }

    /// <summary>
    /// マップを生成する
    /// </summary>
    public void Generate()
    {
        RegisterPieces();
        var size = _halfSize * 2 + 1;
        var grid = MazeGenerator.Generate(size);
        var mapGrid = new MapPiece[size, size];

        var centor = new Vector2(size, size);
        BreakWall(ref grid, centor - Vector2.up);
        BreakWall(ref grid, centor + Vector2.right);
        BreakWall(ref grid, centor - Vector2.down);
        BreakWall(ref grid, centor + Vector2.left);

        //ランダムな内側の壁を壊す
        for(int i = 0; i < 10; i++)
        {
            BreakWall(ref grid, new(Random.Range(1, size * 2), Random.Range(1, size * 2)));
        }

        MapPiece startPiece = null;

        //x,yを網羅
        for(int y = _halfSize; y >= -_halfSize; y--)
        {
            for(int x = -_halfSize; x <= _halfSize; x++)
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

                //ピース形状と向きを取得し、ピースの候補を得る
                var shape = GetShape(aroundWall);
                var shapeDir = GetShapeDirection(aroundWall, shape);
                var pieces = _shapeAndPieces[shape];

                //上と左に隣接しているピースとの接続形態を取得する
                var upConnection = GetConnection(mapGrid, pos - Vector2.up, Direction.Down);
                var leftConnection = GetConnection(mapGrid, pos + Vector2.left, Direction.Right);

                //上か左にピースがあるなら、それと繋がるピースのみ候補に残す
                if(upConnection != PieceConnection.None || leftConnection != PieceConnection.None)
                {
                    pieces = pieces.Where(p => 
                    {
                        var matchUp = upConnection == PieceConnection.None || p.Connections.All[((int)Direction.Up - (int)shapeDir + 4) % 4] == upConnection;
                        var matchLeft = leftConnection == PieceConnection.None || p.Connections.All[((int)Direction.Left - (int)shapeDir + 4) % 4] == leftConnection;

                        if(shape != PieceShape.Straight || matchUp && matchLeft)
                        {
                            return matchUp && matchLeft;
                        }
                        
                        shapeDir = (Direction)(((int)shapeDir + 2) % 4);

                        matchUp = upConnection == PieceConnection.None || p.Connections.All[((int)Direction.Up - (int)shapeDir + 4) % 4] == upConnection;
                        matchLeft = leftConnection == PieceConnection.None || p.Connections.All[((int)Direction.Left - (int)shapeDir + 4) % 4] == leftConnection;

                        if(matchUp && matchLeft)
                        {
                            return true;
                        }

                        shapeDir = (Direction)(((int)shapeDir + 2) % 4);
                        return false;
                    }).ToList();
                }

                if(pieces.Count == 0)
                {
                    Debug.Log($"次のピースが足りませんでした。形状:{shape} 向き:{shapeDir} 上接続:{upConnection} 左接続:{leftConnection}");
                }
                else
                {
                    //ピースを生成
                    var newPiece = Instantiate(pieces[Random.Range(0, pieces.Count)], new Vector2(x, y) * _piecesSpace, Quaternion.identity, transform).GetComponent<MapPiece>();
                    newPiece.RotTo(shapeDir);
                    newPiece.Initialize(gridPos == centor);
                    mapGrid[(int)pos.x, (int)pos.y] = newPiece;

                    if(gridPos == centor)
                    {
                        startPiece = newPiece;
                    }
                }
            }
        }

        if (startPiece)
        {
            startPiece.SpawnPlayer();
        }
    }

    /// <summary>
    /// 特定のピースの現在の向きを基準として任意の辺の出入り口配置を調べる
    /// </summary>
    /// <param name="grid">配置済みピースの二次元配列</param>
    /// <param name="pos">調べる座標</param>
    /// <param name="ownDir">調べる辺の方向</param>
    /// <returns></returns>
    private PieceConnection GetConnection(MapPiece[,] grid, Vector2 pos, Direction ownDir)
    {
        //マップ外か、ピース配置前なら無視として返す
        if(!IsInnerMap(pos) || grid[(int)pos.x, (int)pos.y] == null)
        {
            return PieceConnection.None;
        }

        //出入り口配置を取得する
        var piece = grid[(int)pos.x, (int)pos.y];
        var connection = piece.Connections.All[((int)ownDir - (int)piece.Direction + 4) % 4];

        //左右は反転させて返す
        return connection switch
        {
            PieceConnection.Left => PieceConnection.Right,
            PieceConnection.Right => PieceConnection.Left,
            PieceConnection.LeftWide => PieceConnection.RightWide,
            PieceConnection.RightWide => PieceConnection.LeftWide,
            _ => connection
        };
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
    /// 特定の座標の壁を破壊する
    /// </summary>
    /// <param name="grid">マップデータ</param>
    /// <param name="pos">破壊する座標</param>
    private void BreakWall(ref bool[,] grid, Vector2 pos)
    {
        grid[(int)pos.x, (int)pos.y] = false;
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
            0 => PieceShape.Cross,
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
