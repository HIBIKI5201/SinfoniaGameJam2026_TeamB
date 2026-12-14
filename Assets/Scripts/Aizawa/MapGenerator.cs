using UnityEngine;

/// <summary>
/// マップを自動生成するコンポーネント
/// </summary>
public class MapGenerator : MonoBehaviour
{
    [SerializeField]
    private GameObject _piecePrefab;
    /// <summary> ピース間の距離 </summary>
    [SerializeField]
    private float _piecesSpace;
    /// <summary> マップの1辺の長さ </summary>
    [SerializeField]
    private int _mapSize;
    
    void Start()
    {
        var _mapSideSize = _mapSize / 2;
        for(int x = -_mapSideSize; x <= _mapSideSize; x++)
        {
            for(int y = -_mapSideSize; y <= _mapSideSize; y++)
            {
                Instantiate(_piecePrefab, new(_piecesSpace * x, _piecesSpace * y), Quaternion.identity, transform);
            }
        }
    }
}
