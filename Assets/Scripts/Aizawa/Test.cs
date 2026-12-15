using System;
using System.Text;
using UnityEngine;

public class Test : MonoBehaviour
{
    [SerializeField]
    private MapPiece piece;
    [SerializeField]
    private Direction from;
    [SerializeField]
    private Direction to;

    public void TestConnect()
    {
        piece.Connect(to, from);
    }

    public void TestGetConnectable()
    {
        foreach(var a in piece.GetConnections(PieceConnection.None))
        {
            Debug.Log(a);
        }
    }
    
    public void TestMaze()
    {
        var grid = MazeGenerator.Generate(3);
        var s = new StringBuilder();
        var size = Math.Sqrt(grid.Length);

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