using UnityEngine;
using UnityEngine.SceneManagement;
using Yamamoto.Player;

namespace Yamamoto.Integration
{
    /// <summary>本編のカメラに遺跡を固定し、神の目の拡縮に合わせて画面を覆う。</summary>
    [DefaultExecutionOrder(210)]
    public sealed class TempleBackground : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer[] layers;
        [SerializeField, Range(0f, 1f)] private float brightness = 0.546f;
        [SerializeField] private Color tint = new Color(0.59f, 0.62f, 1f);

        private static readonly Color Night = new Color32(90, 91, 133, 255);
        private Camera view;
        private Vector2 imageSize;
        private Color lastColor;
        private float lastScale;

        // Domain Reload 無効の連続Playでも一度だけ登録する。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= Show;
            SceneManager.sceneLoaded += Show;
        }

        private static void Show(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "GameScene" || mode == LoadSceneMode.Additive) return;
            var camera = FindFirstObjectByType<CameraController>();
            if (!camera || camera.gameObject.scene != scene) return;

            var prefab = Resources.Load<GameObject>("TempleBackground");
            if (prefab) Instantiate(prefab, camera.transform, false);
            else camera.GetComponent<Camera>().backgroundColor = Night;
        }

        private void Awake()
        {
            view = GetComponentInParent<Camera>();
            if (!view)
            {
                enabled = false;
                return;
            }

            // 最奥が欠けたら、暗い敵の輪郭を見分けられる青紫を下地にする。
            if (layers == null || layers.Length == 0 || !layers[0] || !layers[0].sprite)
                view.backgroundColor = Night;

            // 遺跡の4枚は同じ寸法。手前の画像だけある場合もズームに追従させる。
            if (layers != null)
            {
                foreach (var layer in layers)
                {
                    if (!layer || !layer.sprite) continue;
                    imageSize = layer.sprite.bounds.size;
                    LateUpdate();
                    return;
                }
            }
            enabled = false;
        }

        private void LateUpdate()
        {
            // CameraController（順序200）の更新後に、縦横比を保って広い方に合わせる。
            float height = 2f * view.orthographicSize;
            float scale = Mathf.Max(height / imageSize.y, height * view.aspect / imageSize.x);
            if (scale != lastScale)
            {
                transform.localScale = new Vector3(scale, scale, 1f);
                lastScale = scale;
            }

            Color color = tint * brightness;
            color.a = 1f;
            if (color == lastColor) return;
            lastColor = color;
            // 手前の柱は透明度を残し、暗い敵の輪郭が隠れないようにする。
            foreach (var layer in layers)
            {
                if (!layer || !layer.sprite) continue;
                color.a = layer.color.a;
                layer.color = color;
            }
        }
    }
}
