using UnityEngine;

public class Soul : MonoBehaviour
{
    [SerializeField, Header("魂一個の獲得量")] int _amount;
    public int Amount => _amount;
    private void Awake()
    {
        Initialize(_amount);
    }
    public void Initialize(int amount)
    {
        _amount = amount;
    }
}
