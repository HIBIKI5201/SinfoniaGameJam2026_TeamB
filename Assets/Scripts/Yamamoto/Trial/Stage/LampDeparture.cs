using System.Collections;
using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 手元のカンテラが光り、瘴気が退き、手を離れて先へ進むまでの動き。
    /// カメラはいつもどおりカンテラを追うので、ここではカンテラの位置、視野の広さ、画面の縁の霧だけを変える。
    /// 進める順番は、呼び出した側が決める。ゲームの時間で動くので、ポーズ中は止まる。
    /// </summary>
    public sealed class LampDeparture : MonoBehaviour
    {
        [SerializeField] private CanteraController _lamp;
        [SerializeField] private CameraController _camera;
        [SerializeField] private MiasmaRenderer _miasma;

        [Header("カンテラの通り道")]
        [SerializeField, Tooltip("シスターの手元")] private Transform _hand;
        [SerializeField, Tooltip("シスターの頭上")] private Transform _above;
        [SerializeField, Tooltip("手を離れてから一度止まる場所")] private Transform _ahead;

        [Header("始めの見え方")]
        [SerializeField, Min(0.1f), Tooltip("視野の高さの半分。通常は6")] private float _nearView = 2.2f;
        [SerializeField, Range(0f, 0.5f), Tooltip("霧が画面の端から入り込む割合")] private float _nearFogWidth = 0.45f;
        [SerializeField, Range(0f, 1f)] private float _nearFogOpacity = 0.8f;

        [Header("時間（秒）")]
        [SerializeField, Min(0.01f), Tooltip("カメラが引き、瘴気が退く")] private float _revealSeconds = 0.8f;
        [SerializeField, Min(0.01f), Tooltip("手元から頭上へ")] private float _riseSeconds = 0.4f;
        [SerializeField, Min(0.01f), Tooltip("頭上から先へ")] private float _leaveSeconds = 0.7f;
        [SerializeField, Min(0.01f), Tooltip("さらに少し先へ")] private float _goSeconds = 0.4f;
        [SerializeField, Min(0.01f), Tooltip("飛ばしたときに、最後の位置へ移る")] private float _settleSeconds = 0.35f;

        private float _view, _fogWidth, _fogOpacity, _fogMax; // いつもの値

        /// <summary>いつもの視野と霧を覚える。始めに1回だけ呼ぶ。</summary>
        public void Setup()
        {
            _view = _camera.NormalOrthographicSize;
            _fogWidth = _miasma.Mist.edgeFogWidth;
            _fogOpacity = _miasma.Mist.edgeFogOpacity;
            _fogMax = _miasma.Mist.edgeFogMaxOpacity;
        }

        /// <summary>カンテラを手元に置き、近くから濃い霧に囲まれて見せる。</summary>
        public void HoldInHand()
        {
            Place(_hand.position);
            Look(_nearView, _nearFogWidth, _nearFogOpacity, _nearFogOpacity);
        }

        /// <summary>カメラが引き、瘴気が画面の縁まで退く。</summary>
        public IEnumerator Reveal() => Change(_lamp.transform.position, _revealSeconds);

        /// <summary>手を離れて頭上へ上がり、右へ進む。</summary>
        public IEnumerator Leave()
        {
            yield return Change(_above.position, _riseSeconds);
            yield return Change(_ahead.position, _leaveSeconds);
        }

        /// <summary>歩き始める位置まで、もう少し先へ進む。</summary>
        public IEnumerator GoAhead(Vector2 point) => Change(point, _goSeconds);

        /// <summary>途中で飛ばしたとき、今の位置から最後の形へ短く移る。</summary>
        public IEnumerator Settle(Vector2 point) => Change(point, _settleSeconds);

        /// <summary>視野と霧を、すぐにいつもの値へ戻す。</summary>
        public void Restore() => Look(_view, _fogWidth, _fogOpacity, _fogMax);

        // カンテラをpointへ動かしながら、視野と霧をいつもの値へ近づける。
        private IEnumerator Change(Vector2 point, float seconds)
        {
            Vector2 from = _lamp.transform.position;
            var mist = _miasma.Mist;
            float view = _camera.NormalOrthographicSize;
            float width = mist.edgeFogWidth, opacity = mist.edgeFogOpacity, max = mist.edgeFogMaxOpacity;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float amount = Mathf.SmoothStep(0f, 1f, t / seconds);
                Place(Vector2.Lerp(from, point, amount));
                Look(Mathf.Lerp(view, _view, amount), Mathf.Lerp(width, _fogWidth, amount),
                    Mathf.Lerp(opacity, _fogOpacity, amount), Mathf.Lerp(max, _fogMax, amount));
                yield return null;
            }
            Place(point);
            Restore();
        }

        private void Place(Vector2 point) =>
            _lamp.transform.position = new Vector3(point.x, point.y, _lamp.transform.position.z);

        private void Look(float view, float width, float opacity, float max)
        {
            _camera.SetNormalOrthographicSize(view);
            // Mistは実行中だけの写しなので、設定ファイルは変わらない。
            _miasma.Mist.edgeFogWidth = width;
            _miasma.Mist.edgeFogOpacity = opacity;
            _miasma.Mist.edgeFogMaxOpacity = max;
        }
    }
}
