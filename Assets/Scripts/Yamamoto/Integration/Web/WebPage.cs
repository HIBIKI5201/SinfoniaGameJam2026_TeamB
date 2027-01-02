using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>ブラウザーで動いているときだけ必要な処理をまとめる。Windows版とエディターでは何も起きない。</summary>
    internal sealed class WebPage
    {
        public static bool IsWeb => Application.platform == RuntimePlatform.WebGLPlayer;

        private bool _wasFullscreen;

        // ゲームの外にある全画面ボタンを押すと、フォーカスが外れる。そこで描画まで止まると画面が黒いままになり、
        // 戻る最初のクリックも違うボタンに当たる。Webでは描画を続け、ゲームの進行はポーズで止める。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void KeepDrawing()
        {
            if (IsWeb) Application.runInBackground = true;
        }

        /// <summary>
        /// 自動でポーズするべきか。毎フレーム1回呼ぶ。
        /// ・フォーカスがない間（開始の合図の間に外れたときは、始まった瞬間に止まる）
        /// ・全画面が解除された瞬間（全画面中のEscはブラウザーが解除に使い、ゲームには届かない）
        /// </summary>
        public bool NeedsPause()
        {
            if (!IsWeb) return false;
            bool leftFullscreen = _wasFullscreen && !Screen.fullScreen;
            _wasFullscreen = Screen.fullScreen;
            return leftFullscreen || !Application.isFocused;
        }
    }
}
