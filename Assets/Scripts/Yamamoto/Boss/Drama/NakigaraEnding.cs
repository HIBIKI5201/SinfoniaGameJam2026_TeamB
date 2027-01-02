using System;
using System.Collections;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Dialogue;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸の撃破。崩れ落ち、囚われていた子供たちが魂になって灯へ還り、祈りの後に暗転し、救済の絵を見せるまで。
    /// 得点もコンボも増えない。戦闘の判定は、始まる前に BossBattle が全部止めている。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NakigaraEnding : MonoBehaviour
    {
        [SerializeField, Tooltip("「……」「……どうか、安息を得られますように。」")] private DialogueScript _prayer;
        [Header("カメラ")]
        [SerializeField, Tooltip("両者を収める広さの最小と最大")] private Vector2 _sizes = new Vector2(6f, 12f);
        [SerializeField, Tooltip("両者の外側に空ける横と縦の距離")] private Vector2 _margin = new Vector2(3f, 3f);
        [Header("音（空なら鳴らない）")]
        [SerializeField, Tooltip("大きく崩れるたび")] private AudioGroup _burstSe;
        [SerializeField, Tooltip("骨が欠けるたび")] private AudioGroup _boneSe;
        [SerializeField, Tooltip("魂が離れる")] private AudioGroup _soulSe;
        [SerializeField, Tooltip("魂が灯に入る")] private AudioGroup _absorbSe;
        [SerializeField, Tooltip("祈りの間の環境音。繰り返す")] private AudioGroup _windSe;

        /// <summary>崩れ始めてからの秒数。検証用。</summary>
        public float Clock { get; private set; }

        private BossDrama _drama;
        private float _glow;

        internal void Play(BossDrama drama)
        {
            _drama = drama;
            _glow = 0f;
            _drama.Crowd.SoulArrived += OnSoulArrived;
            StartCoroutine(Run());
        }

        internal void Stop()
        {
            StopAllCoroutines();
            if (_drama != null) _drama.Crowd.SoulArrived -= OnSoulArrived;
        }

        internal void StopLoops(GroupAudioPlayer audio)
        {
            if (_windSe != null) audio.StopLoopSe(_windSe, 0.5f);
        }

        private void Update() => Clock += Time.deltaTime;

        private void OnSoulArrived(int left)
        {
            _glow += 0.03f;
            EnemyAudio.Play(_absorbSe);
        }

        private IEnumerator At(float second)
        {
            while (Clock < second) yield return null;
        }

        private IEnumerator Run()
        {
            NakigaraBrain boss = _drama.Boss;
            NakigaraLook look = _drama.Look;
            BossDramaCrowd crowd = _drama.Crowd;
            Vector2 up = _drama.Gravity.UpDirection;
            Vector2 head = boss.Motion.Position;

            // ---- 0.2秒の停止、短い揺れ、灯と黄金のバリア ----
            boss.Pose.Relax();
            boss.Pose.IsIdle = false;
            yield return new WaitForSeconds(0.2f);
            _drama.Face(head);
            EnemyAudio.Play(_burstSe);
            boss.Effects.Chips(head, 14);
            _drama.Camera.MoveTo(_drama.Camera.Position, _drama.Camera.Size, 0.8f);
            StartCoroutine(KeepBothInView(head));
            StartCoroutine(BringLamp(0.6f));
            StartCoroutine(Fade(0.25f, t => look.Tremble = 0.12f * (1f - t)));
            // 黄金バリアの絵は出さない。被弾を防ぐ処理は続いている。
            yield return new WaitForSeconds(0.35f);

            // ---- 残った腕から崩れる ----
            foreach (BossPart arm in new[] { boss.Motion.LeftArm.Part, boss.Motion.RightArm.Part })
            {
                if (arm.IsBroken) continue;
                look.DropArm(arm, 0);
                yield return new WaitForSeconds(0.3f);
            }
            yield return new WaitForSeconds(0.35f);

            // ---- 頭が崩れ、囚われていた子供たちが飛び出す ----
            Clock = 0f;
            yield return At(0.3f);
            look.Tremble = 0.05f;
            boss.Pose.Jaw = 0.5f;
            yield return At(0.7f);
            Burst(head, up, 3, false);
            yield return At(1.3f);
            Burst(head, up, 4, false);
            for (int i = 0; i < 5; i++)
            {
                yield return At(1.8f + i * 0.14f);
                Burst(head, up, 4, i % 2 == 1);
            }
            yield return At(2.6f);
            look.ShowCore();
            look.Tremble = 0f;
            boss.Pose.Jaw = 0f;
            boss.Effects.Chips(head, 26);
            boss.Effects.Puff(head, 16);

            // ---- 片側だけの、最後の涙 ----
            yield return At(3f);
            look.Eyes.ShedLastTear(1f);
            while (!look.Eyes.IsLastTearOver) yield return null;
            yield return new WaitForSeconds(0.15f);

            // ---- 骨がほどけ、縋り合っていた2体が最後に魂になる ----
            crowd.ShowPair(head, up);
            boss.Effects.Chips(head, 18);
            EnemyAudio.Play(_boneSe);
            StartCoroutine(Fade(1f, t => look.SetAlpha(1f - t)));
            yield return new WaitForSeconds(1.5f);
            crowd.ReleasePair();
            while (crowd.Bodies > 0) yield return null;
            EnemyAudio.Play(_soulSe);
            yield return new WaitForSeconds(0.45f);

            // ---- 魂が順に灯へ還り、灯が大きく光って戻る ----
            StartCoroutine(Glow());
            crowd.Absorb(1.7f);
            while (crowd.Count > 0) yield return null;
            yield return Fade(0.18f, t => _glow = Mathf.Lerp(0.9f, 2.4f, t));
            StartCoroutine(Fade(0.9f, t => _glow = Mathf.Lerp(2.4f, 0f, t)));
            yield return new WaitForSeconds(0.5f);

            // ---- 祈り。残った敵も、1体ずつ崩れてから魂になる ----
            if (_drama.Audio != null && _windSe != null) _drama.Audio.PlayLoopSe(_windSe, 0.6f);
            _drama.Say(_prayer);
            yield return new WaitForSeconds(0.9f);
            boss.Walls.Dissolve();
            boss.Summons.LayToRest();
            while (_drama.IsTalking || boss.Summons.IsLayingToRest || boss.Counter.Leaving > 0) yield return null;
            // 残った敵の魂が灯に入るのを待つ。
            for (float t = 0f; t < 3f && SoulSpawner.Instance != null && SoulSpawner.Instance.InFlight > 0; t += Time.deltaTime)
                yield return null;
            yield return new WaitForSeconds(0.4f);
            yield return _drama.View.FadeBlack(1f, 0.7f);
            if (_drama.IsSkipping) yield break; // 続きは、Tabの処理が進める
            yield return ShowRescue();
            Stop();
            _drama.BeginReturn();
        }

        // 灯に集めた魂を天へ送る一枚絵。戦いの曲は、最後の暗転と一緒に消える。
        private IEnumerator ShowRescue()
        {
            RescueStill still = _drama.View.ShowRescue();
            if (still == null)
            {
                yield return _drama.FadeOutBgm(0.7f);
                yield break;
            }
            StartCoroutine(still.Play()); // 絵の側も真っ暗から始まる
            _drama.View.SetBlack(0f);
            while (still.Clock < RescueStill.DarkenAt) yield return null;
            StartCoroutine(_drama.FadeOutBgm(RescueStill.DarkenSeconds));
            while (!still.IsOver) yield return null;
            _drama.View.SetBlack(1f);
        }

        // ダン、と崩れて子供が飛び出す。画面の上半分へ弧を描く。
        private void Burst(Vector2 head, Vector2 up, int count, bool group)
        {
            _drama.Crowd.Leap(head, _drama.Camera.Position, up, count, group);
            _drama.Boss.Effects.Chips(head + UnityEngine.Random.insideUnitCircle, 14);
            _drama.Boss.Effects.Puff(head, 8);
            EnemyAudio.Play(_burstSe);
            StartCoroutine(Fade(0.12f, t => _drama.Look.Tremble = Mathf.Lerp(0.16f, 0.05f, t)));
        }

        // シスターが落ちている途中でも、両者が画面に入るように合わせ続ける。
        private IEnumerator KeepBothInView(Vector2 head)
        {
            while (true)
            {
                Vector2 up = _drama.Gravity.UpDirection, right = _drama.Gravity.RightDirection;
                Vector2 way = head - _drama.Sister;
                float height = Mathf.Abs(Vector2.Dot(way, up)) * 0.5f + _margin.y;
                float width = Mathf.Abs(Vector2.Dot(way, right)) * 0.5f + _margin.x;
                _drama.Camera.Aim((head + _drama.Sister) * 0.5f,
                    Mathf.Clamp(Mathf.Max(height, width / Yamamoto.Player.CameraController.GameAspect), _sizes.x, _sizes.y));
                yield return null;
            }
        }

        // 灯をシスターの頭上へ運び、そのまま離れないようにする。
        private IEnumerator BringLamp(float seconds)
        {
            Transform lamp = _drama.Lamp.transform;
            Vector2 from = lamp.position;
            for (float t = 0f; ; t += Time.deltaTime / seconds)
            {
                Vector2 point = Vector2.Lerp(from, _drama.AboveSister, Mathf.SmoothStep(0f, 1f, t));
                lamp.position = new Vector3(point.x, point.y, lamp.position.z);
                yield return null;
            }
        }

        private IEnumerator Glow()
        {
            while (true)
            {
                _drama.Veil.Glow = _glow;
                yield return null;
            }
        }

        private static IEnumerator Fade(float seconds, Action<float> draw)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                draw(t / seconds);
                yield return null;
            }
            draw(1f);
        }
    }
}
