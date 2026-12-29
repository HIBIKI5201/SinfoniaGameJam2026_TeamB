using UnityEngine;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// 幽霊の見た目。浮遊中は淡い藤色、カンテラに憑依すると濃い紫に変わり、倒されると紫の粒子になって消える。
    /// 結果を読んで見た目だけを変える。憑依・当たり判定・報酬・音には触らない。
    /// 地上の敵の EnemyVisual は EnemyMovement が必要なので、動きが違う幽霊には使わない。
    /// </summary>
    [DefaultExecutionOrder(230)] // カメラが重力に合わせて回った（200）後に、絵の向きを合わせる
    [DisallowMultipleComponent, RequireComponent(typeof(GhostControler), typeof(EnemyData))]
    public sealed class GhostVisual : MonoBehaviour
    {
        [Header("部品（子の Visual。当たり判定は付けない）")]
        [SerializeField] private SpriteRenderer _sprite;
        [SerializeField, Tooltip("撃破したときに出す紫の粒子")] private ParticleSystem _particles;
        [SerializeField, Tooltip("撃破したときのクリップ。長さだけを使う")] private AnimationClip _death;

        [Header("色（絵の色に掛ける。A は不透明度）")]
        [SerializeField, Tooltip("浮遊中。白なら絵の藤色のまま")]
        private Color _floatColor = new Color(1f, 1f, 1f, 0.85f);
        [SerializeField, Tooltip("カンテラに憑依している間")]
        private Color _attachedColor = new Color(0.68f, 0.38f, 0.96f, 0.85f);
        [SerializeField, Min(0.01f), Tooltip("憑依したときに色が変わり切るまでの秒数")]
        private float _changeSeconds = 0.25f;

        private GhostControler _ghost;
        private EnemyData _data;
        private Transform _camera;
        private float _attached; // 0 = 浮遊の色、1 = 憑依の色

        private void Awake()
        {
            _ghost = GetComponent<GhostControler>();
            _data = GetComponent<EnemyData>();
            EnemyData.Died += OnDied;
        }

        private void Start()
        {
            if (Camera.main) _camera = Camera.main.transform;
        }

        // 倒されずに消えた幽霊が、また出てきたときは浮遊の色から始める。
        private void OnEnable()
        {
            _attached = 0f;
            _sprite.color = _floatColor;
        }

        private void OnDestroy() => EnemyData.Died -= OnDied;

        // Animator が絵を変えた後に、色と向きを決める。
        private void LateUpdate()
        {
            _attached = Mathf.MoveTowards(_attached, _ghost.IsChase ? 1f : 0f, Time.deltaTime / _changeSeconds);
            _sprite.color = Color.Lerp(_floatColor, _attachedColor, _attached);
            // 重力で画面が回っても顔が正面を向くように、絵だけをカメラに合わせる。当たり判定は回さない。
            if (_camera) _sprite.transform.rotation = _camera.rotation;
        }

        // 本体は撃破と同時に非表示になるので、絵と粒子だけを複製して最後まで見せる。複製に判定はない。
        private void OnDied(EnemyData enemy)
        {
            if (enemy != _data || !gameObject.scene.isLoaded) return;
            var copy = Instantiate(_sprite, _sprite.transform.position, _sprite.transform.rotation);
            copy.gameObject.AddComponent<EnemyDeathEffect>().Play("Death", _death.length, 0f);
            // 粒子は複製の子なので、絵と一緒に消える。
            copy.transform.Find(_particles.name).GetComponent<ParticleSystem>().Play();
        }
    }
}
