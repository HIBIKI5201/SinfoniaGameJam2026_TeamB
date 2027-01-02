using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Yamamoto.Emotion
{
    /// <summary>
    /// キャラクターの頭上に出す感情アイコン。敵・ボス・会話のどこからでも、次の1行で呼べる。
    /// <code>EmotionIcon.Show(EmotionKind.Question, boss.transform, new Vector2(0f, 1.5f), 1f);</code>
    /// 見せるだけで、ゲームの進行は止めない。対象が消えたときと、シーンを読み直したときは一緒に消える。
    /// </summary>
    [DefaultExecutionOrder(560)] // 対象とカメラが動いた後
    [DisallowMultipleComponent]
    public sealed class EmotionIcon : MonoBehaviour
    {
        // 動き（秒）
        private const float PopSeconds = 0.08f, HopSeconds = 0.24f, FadeSeconds = 0.2f;
        private const float StartScale = 0.6f;
        private const float HopDots = 5f; // はずむ高さ（絵のドット数）
        // 1080pの通常の視野で、絵の1ドットを画面の何ピクセルにするか
        private const float DotPixels = 2f;
        // 瘴気（20）、危険の印（21）、進路のキーとコンボ（22〜24）より手前。敵の弾（60〜63）より奥。
        private const int SortingOrder = 25;

        private static readonly List<EmotionIcon> Icons = new List<EmotionIcon>();
        private static EmotionIconSet _set;

        /// <summary>今、出ている数。</summary>
        public static int Count => Icons.Count;

        private SpriteRenderer _picture;
        private Transform _target;
        private Vector2 _offset;
        private float _seconds, _time;
        private bool _duringStop;
        private Camera _camera;
        private CameraView _view;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetIcons() => Icons.Clear();

        /// <summary>対象の頭上に出す。同じ対象に出ているアイコンは、新しいものに替わる。</summary>
        /// <param name="kind">種類。</param>
        /// <param name="target">付いていく相手。</param>
        /// <param name="offset">対象の中心から絵の下の端まで（ワールドの長さ）。xは画面の右、yは画面の上。</param>
        /// <param name="seconds">見せる秒数。この後、短くフェードして消える。</param>
        /// <param name="duringStop">会話などで時間が止まっている間も動かすか。falseなら止まっている間は一緒に止まる。</param>
        public static EmotionIcon Show(EmotionKind kind, Transform target, Vector2 offset,
            float seconds = 0.5f, bool duringStop = false)
        {
            if (!target || !target.gameObject.activeInHierarchy) return null;
            if (!_set) _set = Resources.Load<EmotionIconSet>("EmotionIcons");
            Sprite sprite = _set ? _set.Get(kind) : null;
            if (!sprite)
            {
                Debug.LogWarning($"EmotionIcon: {kind} の絵が Resources/EmotionIcons にありません。");
                return null;
            }

            Clear(target);
            var icon = new GameObject("Emotion " + kind).AddComponent<EmotionIcon>();
            // 対象の子にすると、対象の向きや大きさの影響を受ける。同じシーンに置いて、位置だけを追う。
            SceneManager.MoveGameObjectToScene(icon.gameObject, target.gameObject.scene);
            icon._picture = icon.gameObject.AddComponent<SpriteRenderer>();
            icon._picture.sprite = sprite;
            icon._picture.sortingOrder = SortingOrder;
            icon._target = target;
            icon._offset = offset;
            icon._seconds = Mathf.Max(0f, seconds);
            icon._duringStop = duringStop;
            Icons.Add(icon);
            icon.Place();
            return icon;
        }

        /// <summary>この対象に出ているアイコンを、すぐに消す。</summary>
        public static void Clear(Transform target)
        {
            for (int i = Icons.Count - 1; i >= 0; i--)
                if (Icons[i]._target == target) Icons[i].Remove();
        }

        /// <summary>全部すぐに消す。シーンを読み直さないやり直しで使う。</summary>
        public static void ClearAll()
        {
            for (int i = Icons.Count - 1; i >= 0; i--) Icons[i].Remove();
        }

        private void LateUpdate()
        {
            // 神の目で遅くなっている間も同じ速さで動かす。
            if (_duringStop || Time.timeScale > 0f) _time += Time.unscaledDeltaTime;
            if (!_target || !_target.gameObject.activeInHierarchy || _time >= _seconds + FadeSeconds) Remove();
            else Place();
        }

        private void Place()
        {
            if (!_camera)
            {
                _camera = Camera.main;
                if (!_camera) return;
                _view = new CameraView(_camera);
            }
            // カメラと同じ向きにすると、重力の回転中もいつも画面に正立する。
            Transform screen = _camera.transform;
            float dot = _view.DotSize(DotPixels);
            float height = _picture.sprite.rect.height * dot;
            float hop = Mathf.Sin(Mathf.Clamp01(_time / HopSeconds) * Mathf.PI) * HopDots * dot;
            Vector3 position = _target.position + screen.right * _offset.x +
                screen.up * (_offset.y + height * 0.5f + hop);
            position.z = _target.position.z;
            transform.SetPositionAndRotation(position, screen.rotation);

            float pop = Mathf.Lerp(StartScale, 1f, _time / PopSeconds);
            transform.localScale = Vector3.one * (dot * _picture.sprite.pixelsPerUnit * pop);
            Color color = _picture.color;
            color.a = 1f - Mathf.Clamp01((_time - _seconds) / FadeSeconds);
            _picture.color = color;
        }

        private void Remove()
        {
            Icons.Remove(this);
            Destroy(gameObject);
        }

        private void OnDestroy() => Icons.Remove(this);

        /// <summary>画面のピクセルとワールドの長さの換算。</summary>
        private readonly struct CameraView
        {
            private readonly Camera _camera;
            private readonly Player.CameraController _controller;

            public CameraView(Camera camera)
            {
                _camera = camera;
                camera.TryGetComponent(out _controller);
            }

            // 絵の1ドットの、ワールドでの長さ。画面のピクセルの整数倍にして、ドットの大きさをそろえる。
            public float DotSize(float pixelsAt1080)
            {
                float zoom = _controller ? Mathf.Max(1f, _controller.Zoom) : 1f;
                // 神の目では対象が小さく映るので、アイコンも控えめにする。ただし1ピクセルより細くはしない。
                float wanted = pixelsAt1080 * _camera.pixelHeight / 1080f / Mathf.Sqrt(zoom);
                return Mathf.Max(1f, Mathf.Round(wanted)) * 2f * _camera.orthographicSize / _camera.pixelHeight;
            }
        }
    }
}
