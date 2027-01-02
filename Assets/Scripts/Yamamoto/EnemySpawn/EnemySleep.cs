using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// 神の目を開いても見えない遠くの敵を、EnemySpawner に休ませる。敵の数は変えない。
    /// 始めの状態は EnemySpawnSettings の sleepFarEnemies で決める。
    /// 再生中は Hierarchy の SpawnedEnemies にあるこの部品の SleepFar で切り替えられ、設定ファイルには残らない。
    /// </summary>
    [DefaultExecutionOrder(250)] // カメラ（200）が動いた後に、同じフレームの画面の範囲で調べる
    public sealed class EnemySleep : MonoBehaviour
    {
        // 起こす境目より休ませる境目を遠くして、境目での切り替えのくり返しを防ぐ（ユニット）。
        private const float WakeMargin = 4f;
        private const float SleepMargin = 6f;

        [Tooltip("オン: 遠い敵を休ませる。オフ: 今までどおり全部動かす")] public bool SleepFar;

        /// <summary>今休んでいる敵の数（確認用）。</summary>
        public int Sleeping { get; private set; }

        private EnemySpawner _spawner;
        private CameraController _camera;

        internal void Bind(EnemySpawner spawner, EnemySpawnSettings settings)
        {
            _spawner = spawner;
            SleepFar = settings.sleepFarEnemies;
        }

        private void LateUpdate()
        {
            if (!_camera) _camera = FindFirstObjectByType<CameraController>();
            if (!_camera) return;
            Sleeping = _spawner.UpdateSleep(this);
        }

        /// <summary>休ませてよいか。asleep は今休んでいるか。</summary>
        internal bool ShouldSleep(Vector2 position, bool asleep)
        {
            if (!SleepFar) return false;
            // 目を閉じている間も、いつ開いてもよいように神の目の広さで調べる。
            float margin = asleep ? WakeMargin : SleepMargin;
            float height = _camera.EyeOrthographicSize;
            Vector2 local = _camera.transform.InverseTransformPoint(position); // 画面の回転に合わせた位置
            return Mathf.Abs(local.y) > height + margin ||
                Mathf.Abs(local.x) > height * CameraController.GameAspect + margin;
        }
    }
}
