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
}