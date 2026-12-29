using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Player;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// 幽霊の憑依の音。1体が憑依するたびに憑依音、最後の1体を倒して安全範囲が戻るときだけ解除音を鳴らす。
    /// 撃破の通知でだけ解除音を鳴らすので、憑依前の撃破・やり直し・シーンの終了では鳴らない。
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(GhostControler), typeof(EnemyData))]
    public sealed class GhostAudio : MonoBehaviour
    {
        [SerializeField, Tooltip("カンテラに憑依した瞬間")] private AudioGroup _attach;
        [SerializeField, Tooltip("憑依していた最後の1体を倒したとき")] private AudioGroup _release;

        private GhostControler _ghost;
        private EnemyData _data;
        private SafeAreaProvider _area; // 憑依している間だけ入る

        private void Awake()
        {
            _ghost = GetComponent<GhostControler>();
            _data = GetComponent<EnemyData>();
            _ghost.Attached += OnAttached;
            EnemyData.Died += OnDied;
        }

        // 倒されずに消えた幽霊が、また出てきたとき。憑依はやり直しになる。
        private void OnEnable() => _area = null;

        private void OnDestroy()
        {
            _ghost.Attached -= OnAttached;
            EnemyData.Died -= OnDied;
        }

        private void OnAttached(SafeAreaProvider area)
        {
            _area = area;
            EnemyAudio.Play(_attach);
        }

        // 倒された幽霊は、この通知より先に憑依の登録から外れている。
        private void OnDied(EnemyData enemy)
        {
            if (enemy != _data || !_area) return;
            bool last = _area.Ghosts.Count == 0;
            _area = null;
            if (last) EnemyAudio.Play(_release);
        }
    }
}
