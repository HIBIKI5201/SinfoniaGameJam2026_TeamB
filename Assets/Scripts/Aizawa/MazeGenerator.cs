using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// マップを自動生成するコンポーネント
/// </summary>
public static class MazeGenerator
{
    /// <summary> 0~3の時計回り方向をx座標に直すための配列 </summary>
    private static readonly int[] DIR_TO_X = new int[]{0, 1, 0, -1};
    /// <summary> 0~3の時計回り方向をy座標に直すための配列 </summary>
    private static readonly int[] DIR_TO_Y = new int[]{1, 0, -1, 0};

    /// <summary>
    /// 迷路のデータを生成する
    /// </summary>
    /// <param name="size">迷路の大きさ</param>
    /// <returns>迷路の二次元データ</returns>
    public static bool[,] Generate(int size)
    {
        var gridSize = size * 2 + 1;
        var grid = new bool[gridSize, gridSize];
        var wallPoints = new List<Vector2>();

        //四辺を壁にする
        for(int i = 0; i < 2; i++)
        {
            for(int j = 0; j < gridSize; j++)
            {
                grid[i * (gridSize - 1), j] = true;
                grid[j, i * (gridSize - 1)] = true;
            }
        }

        //壁伸ばし法を基に、伸ばす始点をまとめる
        for(int x = 2; x < gridSize - 2; x += 2)
        {
            for(int y = 2; y < gridSize - 2; y += 2)
            {
                wallPoints.Add(new(x, y));
            }
        }

        //壁を伸ばす
        var maxLoop = wallPoints.Count;
        for(int i = 0; i < maxLoop; i++)
        {
            CreateLoot(grid, ref wallPoints);

            //全ての始点を伸ばし終えたらループを抜ける
            if(wallPoints.Count == 0)
            {
                break;
            }
        }

        return grid;
    }

    /// <summary>
    /// 1つの始点から壁を伸ばす
    /// </summary>
    /// <param name="grid">迷路データ</param>
    /// <param name="wallPoints">壁の始点リスト</param>
    private static void CreateLoot(bool[,] grid, ref List<Vector2> wallPoints)
    {
        var basePoint = wallPoints[0];
        var currentPoints = new List<Vector2>{basePoint};
        grid[(int)basePoint.x, (int)basePoint.y] = true;

        //限界まで壁を伸ばす
        for(int i = 0; i < grid.Length; i++)
        {
            //始点からどの方向を最初に見るか
            var checkingDir = Random.Range(0, 4);

            //最悪4方向全部見る
            for(int j = 0; j < 4; j++)
            {
                //見る先の座標を取る
                var offset = new Vector2(DIR_TO_X[checkingDir], DIR_TO_Y[checkingDir]) * 2;
                var checkingPos = basePoint + offset;

                //現在伸ばし中の壁に当たると空間が閉じてしまうため除く
                if(!currentPoints.Contains(checkingPos))
                {
                    //壁判定を記録する
                    currentPoints.Add(checkingPos);
                    grid[(int)(basePoint + offset / 2).x, (int)(basePoint + offset / 2).y] = true;
                    grid[(int)checkingPos.x, (int)checkingPos.y] = true;

                    //始点候補だったならそこから続きを伸ばす
                    if(wallPoints.Contains(checkingPos))
                    {
                        basePoint = checkingPos;
                    }
                    else
                    {
                        wallPoints = wallPoints.Except(currentPoints).ToList();
                        currentPoints.Clear();
                    }

                    break;
                }
                //全方向行けないならここで止める
                else if(j == 3)
                {
                    wallPoints = wallPoints.Except(currentPoints).ToList();
                    currentPoints.Clear();
                    break;
                }

                checkingDir = (checkingDir + 1) % 4;
            }

            //伸ばし終わっていたらループを抜ける
            if(currentPoints.Count == 0)
            {
                break;
            }
        }
    }

    /// <summary>
    /// 迷路データをログに出す用
    /// </summary>
    /// <param name="grid">迷路データ</param>
    public static void LogMaze(bool[,] grid)
    {
        var size = System.Math.Sqrt(grid.Length);
        var s = new StringBuilder();

        for(int i = 0; i < size; i++)
        {
            for(int j = 0; j < size; j++)
            {
                s.Append(grid[j, i] ? "■" : "□");
            }
            s.AppendLine();
        }

        Debug.Log(s.ToString());
    }
}
