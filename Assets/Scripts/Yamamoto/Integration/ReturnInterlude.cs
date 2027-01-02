using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yamamoto.Dialogue;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 本編クリアの帰還演出。暗転した中に灯と神の声を出し、消えてから次の画面を読み込んで明るくする。
    /// 画面は Resources/ReturnInterlude.prefab。Sceneをまたいで残り、終わると自分を消す。
    /// </summary>
    public sealed class ReturnInterlude : MonoBehaviour
    {
        [SerializeField, Tooltip("画面全体の黒。クリックを受けるので、明けるまでボタンは押せない")] private Image _black;
        [SerializeField, Tooltip("第8試練の目覚めと同じ灯")] private Image _lantern;
        [SerializeField, Tooltip("第8試練の目覚めと同じコマ")] private Sprite[] _frames;
        [SerializeField, Min(1f)] private float _frameRate = 14f;
        [SerializeField] private TMP_Text _text;
        [SerializeField] private string[] _lines = { "よろしい。", "帰還して休むがよい。" };

        [Header("秒（合計で3～4秒）")]
        [SerializeField, Min(0f), Tooltip("暗転")] private float _darkenSeconds = 0.5f;
        [SerializeField, Min(0f), Tooltip("灯が現れるまで")] private float _lanternSeconds = 0.3f;
        [SerializeField, Min(0f), Tooltip("文字の出入り")] private float _textFadeSeconds = 0.15f;
        [SerializeField, Tooltip("文字を見せる時間。_linesと同じ数だけ並べる")] private float[] _textSeconds = { 0.6f, 0.95f };
        [SerializeField, Min(0f), Tooltip("明転")] private float _brightenSeconds = 0.5f;

        private bool _finished;

        /// <summary>演出を始め、終わりにnextSceneを読み込む。</summary>
        /// <param name="alreadyBlack">画面がもう暗いとき。声は出さず、読み込んで明るくするだけにする。</param>
        public static void Play(string nextScene, bool alreadyBlack = false)
        {
            var interlude = Instantiate(Resources.Load<ReturnInterlude>("ReturnInterlude"));
            DontDestroyOnLoad(interlude.gameObject);
            interlude.StartCoroutine(interlude.Run(nextScene, alreadyBlack));
        }

        private IEnumerator Run(string nextScene, bool alreadyBlack)
        {
            if (!alreadyBlack)
            {
                var voice = StartCoroutine(ShowVoice());
                while (!_finished && !DialogueInput.SkipPressed()) yield return null;
                StopCoroutine(voice);
            }
            // 飛ばしたときは、途中の灯と文字を残さず真っ暗にする。
            SetAlpha(_black, 1f);
            SetAlpha(_lantern, 0f);
            _text.alpha = 0f;

            // 次の画面の曲は読み込みと同時に始まるので、真っ暗なうちに移って明転とそろえる。
            yield return SceneManager.LoadSceneAsync(nextScene);
            yield return null;
            yield return Fade(_brightenSeconds, a => SetAlpha(_black, 1f - a));
            Destroy(gameObject);
        }

        // 暗転し、灯の下に神の声を順に出して、最後の文字と一緒に灯を消す。
        private IEnumerator ShowVoice()
        {
            SetAlpha(_lantern, 0f);
            _text.alpha = 0f;
            yield return Fade(_darkenSeconds, a => SetAlpha(_black, a));
            yield return Fade(_lanternSeconds, a => SetAlpha(_lantern, a));
            for (int i = 0; i < _lines.Length; i++)
            {
                _text.text = _lines[i];
                bool last = i == _lines.Length - 1;
                yield return Fade(_textFadeSeconds, a => _text.alpha = a);
                yield return new WaitForSecondsRealtime(_textSeconds[i]);
                yield return Fade(_textFadeSeconds, a =>
                {
                    _text.alpha = 1f - a;
                    if (last) SetAlpha(_lantern, 1f - a);
                });
            }
            _finished = true;
        }

        private void Update()
        {
            _lantern.sprite = _frames[(int)(Time.unscaledTime * _frameRate) % _frames.Length];
        }

        // drawには0から1へ増える値を渡す。
        private static IEnumerator Fade(float seconds, Action<float> draw)
        {
            for (float t = 0f; t < seconds; t += Step())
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
