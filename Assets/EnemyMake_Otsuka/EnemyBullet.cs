using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Player;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class EnemyBullet : MonoBehaviour
{
    private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(8);
    private Rigidbody2D _body;
    private GameManager _game;
    private Vector2 _origin, _previous, _velocity, _size;
    private float _remaining;
    private bool _flying;
    private bool _preview;
    private bool CanFly => _preview || (_game && _game.CurrentState == GameState.Playing);

    public void Launch(Vector3 position, Vector2 velocity, float life, GameManager game, bool preview = false)
    {
        if (!_body) _body = GetComponent<Rigidbody2D>();
        _game = game;
        _preview = preview;
        _origin = _previous = position;
        _velocity = velocity;
        _remaining = life;
        transform.SetPositionAndRotation(position, Quaternion.identity);
        gameObject.SetActive(true);
        _body.position = _origin;
        _body.rotation = 0f;
        _body.gravityScale = 0f;
        _body.linearDamping = 0f;
        _body.angularVelocity = 0f;
        _body.linearVelocity = velocity;
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        box.isTrigger = true;
        _size = box.bounds.size;
        _flying = true;
    }

    private void FixedUpdate()
    {
        if (!_flying || Time.timeScale <= 0f) return;
        if (!CanFly)
        {
            Recycle();
            return;
        }
        if (Sweep()) return;
        _remaining -= Time.fixedDeltaTime;
        if (_remaining <= 0.00001f) Recycle();
    }

    // Sweep the distance actually travelled, including the first simulation step.
    private bool Sweep()
    {
        Vector2 delta = _body.position - _previous;
        float distance = delta.magnitude;
        if (distance <= 0f) return false;
        var filter = new ContactFilter2D { useTriggers = false };
        Physics2D.BoxCast(_previous, _size, 0f, delta / distance, filter, _hits, distance);
        _previous = _body.position;
        foreach (var hit in _hits)
            if (Hit(hit.collider)) return true;
        return false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!_flying || other.isTrigger || !CanFly
            || Time.timeScale <= 0f) return;
        if (!Sweep()) Hit(other);
    }

    /// <summary>弾の当たり判定の大きさ。まだ出していない Prefab でも使える。</summary>
    public Vector2 HitSize => Vector2.Scale(GetComponent<BoxCollider2D>().size, transform.lossyScale);

    /// <summary>弾が当たって消える地形か。</summary>
    public static bool IsWall(Collider2D other) => PlayerMovement.IsTerrain(other) || other.CompareTag("Stage");

    private bool Hit(Collider2D other)
    {
        if (IsWall(other))
        {
            Recycle();
            return true;
        }
        if (_preview)
        {
            if (!other.CompareTag("Player")) return false;
            Recycle();
            return true;
        }
        if (!other.TryGetComponent<PlayerDamageController>(out var damage)) return false;
        _flying = false;
        damage.TryProjectile(_origin, _velocity);
        Recycle();
        return true;
    }

    public void Recycle()
    {
        _flying = false;
        _game = null;
        _preview = false;
        _remaining = 0f;
        if (!gameObject.activeSelf) return;
        if (_body)
        {
            _body.linearVelocity = Vector2.zero;
            _body.angularVelocity = 0f;
        }
        gameObject.SetActive(false);
    }
}
