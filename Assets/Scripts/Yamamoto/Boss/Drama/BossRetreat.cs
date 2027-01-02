using System;
using System.Collections;
using UnityEngine;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 撤退の演出。灯がシスターのもとへ急行し、黄金のバリアと瘴気で包んで連れ帰る。
    /// ボスは欠けた姿のまま、シスターを見下ろすように浮かぶ。どのボスから逃げるときも同じ流れになる。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossRetreat : MonoBehaviour
    {
        [Header("始まりからの秒数")]
        [SerializeField, Min(0f), Tooltip("灯が動き出す")] private float _lampAt = 0.3f;
        [SerializeField, Min(0f), Tooltip("黄金のバリア")] private float _barrierAt = 1f;
        [SerializeField, Min(0f), Tooltip("瘴気が寄せる")] private float _coverAt = 1.5f;
        [SerializeField, Min(0f), Tooltip("灯が光る")] private float _glowAt = 2.5f;
        [SerializeField, Min(0f), Tooltip("暗転しきる")] private float _blackAt = 3f;
        [Header("動き")]
        [SerializeField, Min(0.01f), Tooltip("灯が着くまでの秒数")] private float _lampSeconds = 0.6f;
        [SerializeField, Min(0.01f)] private float _barrierSeconds = 0.4f;
        [SerializeField, Min(0.01f)] private float _coverSeconds = 1f;
        [SerializeField, Min(0.01f)] private float _blackSeconds = 0.25f;
        [SerializeField, Min(0f), Tooltip("被弾の光を見せておく秒数")] private float _damageLightSeconds = 0.6f;
        [SerializeField, Tooltip("シスターから見た、ボスが浮かぶ横と上の距離")] private Vector2 _bossPlace = new Vector2(2.2f, 4.2f);
        [SerializeField, Tooltip("見下ろす頭の傾き（度）")] private float _bossTilt = 9f;
        [SerializeField, Tooltip("見下ろす頭の下がり")] private float _bossDrop = 0.25f;
        [SerializeField, Min(1f), Tooltip("ボスが寄ってくる速さ。戦いの何倍か。瘴気に隠れる前に着くようにする")] private float _bossRush = 2.5f;

        /// <summary>始まってからの秒数。検証用。</summary>
        public float Clock { get; private set; }

        private BossDrama _drama;
        private bool _plays;
        private float _side;

        internal void Play(BossDrama drama, bool lost, Vector2 safePoint)
        {
            _drama = drama;
            _plays = true;
            Clock = 0f;
            StartCoroutine(Run(lost, safePoint));
        }

        internal void Stop()
        {
            StopAllCoroutines();
            if (!_plays) return;
            _plays = false;
            SetSister(1f); // 途中で飛ばしても、透明のまま残さない
        }

        private void Update()
        {
            if (!_plays || Time.deltaTime <= 0f) return;
            Clock += Time.deltaTime;
            LookDown();
        }

        // 攻撃はもう止まっているので、ボスの動きだけをここで進める。
        private void LookDown()
        {
            NakigaraBrain boss = _drama.Boss;
            Vector2 up = _drama.Gravity.UpDirection, right = _drama.Gravity.RightDirection;
            if (_side == 0f) _side = Vector2.Dot(boss.Motion.Position - _drama.Sister, right) < 0f ? -1f : 1f;
            boss.Motion.FollowsSister = true;
            float bob = 0.15f * Mathf.Sin(Clock * 2.5f);
            boss.Motion.GoTo(_drama.Sister + right * (_bossPlace.x * _side) + up * (_bossPlace.y + bob));
            boss.Pose.Drop = _bossDrop;
            boss.Pose.Tilt = -_bossTilt * _side;
            boss.Motion.Step(Mathf.Min(Time.deltaTime * _bossRush, 0.1f));
        }

        private IEnumerator At(float second)
        {
            while (Clock < second) yield return null;
        }

        private void Over(float seconds, Action<float> draw) => StartCoroutine(Draw(seconds, draw));

        private static IEnumerator Draw(float seconds, Action<float> draw)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                draw(t / seconds);
                yield return null;
            }
            draw(1f);
        }

        private IEnumerator Run(bool lost, Vector2 safePoint)
        {
            _side = 0f;
            _drama.Body.linearVelocity = Vector2.zero;
            _drama.Body.simulated = false; // その場で止める
            if (lost)
            {
                SetSister(0f);
                _drama.Movement.PlaceAt(safePoint);
            }

            yield return At(_lampAt);
            StartCoroutine(BringLamp());
            Vector2 center = _drama.Sister + _drama.Gravity.UpDirection * _drama.BarrierHeight;
            _drama.Camera.MoveTo(center, _drama.NormalSize, _lampSeconds);
            yield return At(_damageLightSeconds);
            _drama.ShowDamageLight(false);
            // 瘴気に飲まれていたときは、着いた灯の光の中に現れる。
            yield return At(_lampAt + _lampSeconds);
            if (lost) Over(0.3f, SetSister);

            yield return At(_barrierAt);
            Over(_barrierSeconds, t => _drama.Veil.Barrier = t);
            yield return At(_coverAt);
            Over(_coverSeconds, t => _drama.Veil.Cover = t);
            yield return At(_glowAt);
            Over(_blackAt - _glowAt, t => _drama.Veil.Glow = 2.4f * t);
            yield return At(_blackAt - _blackSeconds);
            yield return _drama.View.FadeBlack(1f, _blackSeconds);
            Stop();
            _drama.BeginReturn();
        }

        private void SetSister(float alpha)
        {
            Color color = _drama.SisterPicture.color;
            color.a = alpha;
            _drama.SisterPicture.color = color;
        }

        private IEnumerator BringLamp()
        {
            Transform lamp = _drama.Lamp.transform;
            Vector2 from = lamp.position;
            for (float t = 0f; ; t += Time.deltaTime / _lampSeconds)
            {
                Vector2 point = Vector2.Lerp(from, _drama.AboveSister, Mathf.SmoothStep(0f, 1f, t));
                lamp.position = new Vector3(point.x, point.y, lamp.position.z);
                yield return null;
            }
        }
    }
}
