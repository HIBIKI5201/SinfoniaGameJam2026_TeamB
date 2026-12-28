using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yamamoto.Dialogue;
using Yamamoto.Integration;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 夢からの目覚め。真っ暗な中に灯と神の声だけを出し、その裏でタイトルへ移って周りを明るくする。
    /// Sceneをまたいで残るのは、この演出の間だけ。最後に自分を消し、タイトルには何も残さない。
    /// 最前面のCanvasの一番上の親に付け、始めは非表示にしておく。
    /// </summary>
    public sealed class DreamAwakening : MonoBehaviour
    {
        [SerializeField, Tooltip("画面全体の黒。クリックを受けるので、明けるまでメニューは押せない")] private Image _black;
        [SerializeField, Tooltip("タイトルと同じ位置・大きさの灯")] private Image _lantern;
        [SerializeField, Tooltip("タイトルと同じコマ")] private Sprite[] _frames;
        [SerializeField, Min(1f), Tooltip("タイトルと同じ速さ")] private float _frameRate = 14f;
        [SerializeField] private TMP_Text _text;
        [SerializeField] private string[] _lines = { "目覚めよ。", "哀れな子羊たちを導くのだ。" };
        [SerializeField] private string _titleScene = "TitleScene";

        [Header("秒")]
        [SerializeField, Min(0f)] private float _darkSeconds = 0.6f;
        [SerializeField, Min(0f)] private float _lanternFadeSeconds = 1f;
        [SerializeField, Min(0f)] private float _textFadeSeconds = 0.5f;
        [SerializeField, Min(0f)] private float _textSeconds = 2f;
        [SerializeField, Min(0f)] private float _afterTextSeconds = 0.8f;
        [SerializeField, Min(0f)] private float _brightenSeconds = 1.6f;

        private MenuNavigation _menu;
        private bool _loaded, _skipped;

        /// <summary>画面が真っ暗になってから呼ぶ。</summary>
        /// <param name="leave">試練を片付けてタイトルを読み込む処理。文字が消えた後に1回だけ呼ぶ。</param>
        public void Begin(Action leave)
        {
            gameObject.SetActive(true);
            DontDestroyOnLoad(gameObject);
            SetAlpha(_black, 1f);
            SetAlpha(_lantern, 0f);
            _text.alpha = 0f;
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartCoroutine(Play(leave));
        }

        private IEnumerator Play(Action leave)
        {
            yield return Wait(_darkSeconds);
            yield return Fade(_lanternFadeSeconds, a => SetAlpha(_lantern, a));
            foreach (string line in _lines)
            {
                _text.text = line;
                yield return Fade(_textFadeSeconds, a => _text.alpha = a);
                yield return Wait(_textSeconds);
                yield return Fade(_textFadeSeconds, a => _text.alpha = 1f - a);
            }
            _text.alpha = 0f;
            SetAlpha(_lantern, 1f);
            yield return Wait(_afterTextSeconds);

            leave();
            while (!_loaded) yield return null;
            // タイトルのStartと最初の描画を済ませてから明るくする。
            yield return null;
            yield return null;
            _skipped = false;
            yield return Fade(_brightenSeconds, a => SetAlpha(_black, 1f - a));
            Destroy(gameObject);
        }

        // Startより前に届くので、キーボードの決定が一度も効かないうちに止められる。
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != _titleScene) return;
            _loaded = true;
            _menu = FindFirstObjectByType<MenuNavigation>();
            if (_menu != null) _menu.enabled = false;
        }

        private void Update()
        {
            // Tabで飛ばすのは神の声まで。タイトルが明るくなる動きは残す。
            if (!_loaded && DialogueInput.SkipPressed()) _skipped = true;
            // タイトルと同じ式なので、裏の灯と炎の形がいつも揃う。
            _lantern.sprite = _frames[(int)(Time.unscaledTime * _frameRate) % _frames.Length];
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_menu != null) _menu.enabled = true;
        }

        private IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds && !_skipped; t += Step()) yield return null;
        }

        // drawには0から1へ増える値を渡す。
        private IEnumerator Fade(float seconds, Action<float> draw)
        {
            for (float t = 0f; t < seconds && !_skipped; t += Step())
            {
                draw(t / seconds);
                yield return null;
            }
            draw(1f);
        }

        // Sceneの読み込みで1フレームが長くなっても、演出を飛ばさない。
        private static float Step() => Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        private static void SetAlpha(Graphic picture, float alpha)
        {
            var color = picture.color;
            color.a = alpha;
            picture.color = color;
        }
    }
}
