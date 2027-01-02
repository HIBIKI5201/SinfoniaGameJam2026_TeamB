using System;
using System.Collections;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Dialogue;
using Yamamoto.Emotion;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 泣骸の登場。最終契約の成立から、嘆きと名前の表示、戦闘開始の直前まで。
    /// 「何秒に何をするか」は Run に上から順に書いてある。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NakigaraIntro : MonoBehaviour
    {
        [Header("台詞")]
        [SerializeField, Tooltip("……待て。")] private DialogueScript _wait;
        [SerializeField, Tooltip("我が灯のもとを離れるでないぞ。")] private DialogueScript _stay;
        [SerializeField, Tooltip("こ、こんなに……！？")] private DialogueScript _surprise;
        [SerializeField, Tooltip("行くあても救いも無く……")] private DialogueScript _lost;
        [SerializeField, Tooltip("...あの方々の嘆きが……")] private DialogueScript _grief;
        [SerializeField, Tooltip("かの者らを救いまで導きましょう")] private DialogueScript _vow;
        [Header("群れ")]
        [SerializeField, Range(20, 100)] private int _children = 64;
        [SerializeField, Tooltip("歩かせる範囲。部屋の中心から見た位置。この中の床、壁、天井に立たせる")] private Rect _crowdArea = new Rect(-10f, -12f, 31f, 19f);
        [Header("カメラ")]
        [SerializeField, Min(1f)] private float _wideSize = 10f;
        [SerializeField, Tooltip("シスターと合体地点の中間から、さらにずらす距離")] private Vector2 _wideShift = new Vector2(3.15f, 3.75f);
        [SerializeField, Min(0f), Tooltip("完成したとき、映すものの外側に空ける距離")] private float _frameMargin = 0.35f;
        [Header("シスター")]
        [SerializeField, Min(0f), Tooltip("最後に踏み出す1歩の長さ。戦闘開始位置から逆算して立たせる")] private float _stepLength = 0.8f;
        [SerializeField, Range(0.1f, 1f), Tooltip("1歩の速さ。いっぱいに走る速さを1とする")] private float _stepInput = 0.45f;
        [SerializeField, Min(0f), Tooltip("驚いて跳ねる速さ")] private float _hopSpeed = 4.5f;
        [Header("音（空なら鳴らない）")]
        [SerializeField, Tooltip("最終契約の達成")] private AudioGroup _contractSe;
        [SerializeField, Tooltip("群れの足音。繰り返す")] private AudioGroup _stepsSe;
        [SerializeField, Tooltip("瘴気の渦。繰り返す")] private AudioGroup _vortexSe;
        [SerializeField, Tooltip("骨が噛み合う")] private AudioGroup _boneSe;
        [SerializeField, Tooltip("嘆き")] private AudioGroup _roarSe;

        /// <summary>始まってからの秒数。検証用。</summary>
        public float Clock { get; private set; }

        private BossDrama _drama;
        private bool _merging;

        internal void Play(BossDrama drama)
        {
            _drama = drama;
            Clock = 0f;
            _merging = false;
            StartCoroutine(Run());
        }

        internal void Stop()
        {
            StopAllCoroutines();
            _merging = false;
        }

        internal void StopLoops(GroupAudioPlayer audio)
        {
            if (_roarSe != null) audio.StopSe(_roarSe); // 嘆きの途中で飛ばしたとき
            if (_stepsSe != null) audio.StopLoopSe(_stepsSe);
            if (_vortexSe != null) audio.StopLoopSe(_vortexSe);
        }

        private void Update()
        {
            Clock += Time.deltaTime;
            if (_merging) _drama.Crowd.CollectSources(_drama.Veil.Sources);
        }

        // 始まりから second 秒になるまで待つ。
        private IEnumerator At(float second)
        {
            while (Clock < second) yield return null;
        }

        // seconds 秒かけて、0から1へ増える値を渡し続ける。待たずに次へ進む。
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

        private IEnumerator Run()
        {
            BossDramaCamera view = _drama.Camera;
            BossDramaVeil veil = _drama.Veil;
            NakigaraLook look = _drama.Look;
            BossStage stage = _drama.Stage;
            Vector2 start = stage.PlayerStart, wait = start + Vector2.left * _stepLength;

            // ---- 契約の成立から、瘴気に包まれるまで ----
            look.HideAll();
            _drama.Lamp.SetScrollingEnabled(false);
            EnemyAudio.Play(_contractSe);
            StartCoroutine(_drama.FadeOutBgm(0.9f));

            yield return At(1.3f);
            _drama.Say(_wait);
            yield return At(1.9f);
            StartCoroutine(FlyLamp(() => _drama.AboveSister, 1f));
            view.MoveTo(_drama.Sister + _drama.Gravity.UpDirection * _drama.BarrierHeight, _drama.NormalSize, 1f);
            yield return At(3f);
            _drama.Say(_stay);
            Over(0.6f, t => veil.Barrier = t);
            _drama.TellBarrier();
            yield return At(3.7f);
            Over(1.2f, t => veil.Cover = t);
            StartCoroutine(StandUp(1.5f, view));

            // ---- 外が見えない間に、双回廊の開始位置へ移す ----
            yield return At(5.5f);
            _drama.TellHidden();
            _drama.Body.simulated = true;
            _drama.Gravity.ResetGravity();
            _drama.Movement.PlaceAt(wait);
            _drama.TakeControl();
            _drama.Face(start);
            _drama.Lamp.Initialize(_drama.AboveSister, stage.LampDirection);
            view.FollowAngle();
            view.MoveTo(wait + Vector2.up * _drama.BarrierHeight, _drama.NormalSize, 0f);
            var area = new Rect(_crowdArea.position + (Vector2)stage.transform.position, _crowdArea.size);
            _drama.Crowd.Gather(_children, area, wait);
            if (_drama.Audio != null && _stepsSe != null) _drama.Audio.PlayLoopSe(_stepsSe, 0.8f);

            // ---- 瘴気が晴れ、群れに気づく ----
            yield return At(5.9f);
            Over(1.1f, t => veil.Cover = 1f - t);
            yield return At(6.7f);
            Over(0.5f, t => veil.Barrier = 1f - t);
            yield return At(7.4f);
            EmotionIcon.Show(EmotionKind.Exclamation, _drama.Body.transform, new Vector2(0f, 0.75f), 0.8f);
            _drama.Body.linearVelocity = Vector2.up * _hopSpeed;
            yield return At(7.5f);
            _drama.Say(_surprise);
            yield return At(8.1f);
            view.MoveTo((wait + stage.BossPoint) * 0.5f + _wideShift, _wideSize, 1.5f);

            yield return At(8.8f);
            _drama.Say(_lost); // 合体が始まる12秒ごろに消え、吹き出しが重ならない

            // ---- 足音が消え、一斉にこちらを向く。2体が縋り合う ----
            yield return At(9.8f);
            if (_drama.Audio != null && _stepsSe != null) _drama.Audio.StopLoopSe(_stepsSe);
            _drama.Crowd.Face(wait);
            yield return At(10.7f);
            _drama.Crowd.Hug(stage.BossPoint, 0.9f);
            yield return At(11.45f);
            _drama.Crowd.Shiver();

            // ---- 瘴気が渦になり、群れが飛び込んで体になる ----
            yield return At(12f);
            _merging = true;
            veil.VortexCenter = stage.BossPoint;
            Over(0.8f, t => veil.Vortex = t);
            if (_drama.Audio != null && _vortexSe != null) _drama.Audio.PlayLoopSe(_vortexSe, 0.5f);
            _drama.Crowd.Merge(stage.BossPoint, 3.4f);
            // 組み上がるのに合わせて、ボスを中心に寄っていく。
            view.MoveTo(stage.BossPoint, FrameSize(view), 4.9f);
            yield return At(12.9f);
            _drama.Boss.Pose.Drop = 0.25f; // 俯いたまま組み上がる
            _drama.Boss.Pose.Tilt = -7f;
            Over(1.5f, look.RevealHead);
            yield return At(14.5f);
            Over(0.5f, look.RevealJaw);
            yield return At(15f);
            Bite();
            yield return At(15.25f);
            Bite();
            yield return At(15.5f);
            Over(1.4f, look.RevealArms);
            yield return At(16.9f);
            Bite();

            // ---- 空の眼窩に瘴気がたまり、縁を越えて涙になる ----
            yield return At(17.1f);
            _merging = false;
            veil.Sources.Clear();
            look.Eyes.Fill(look.Eyes.FirstLevel, 1.6f);
            yield return At(18.7f);
            look.Eyes.Overflow();
            Over(1.2f, t => veil.Vortex = 1f - t);
            if (_drama.Audio != null && _vortexSe != null) _drama.Audio.StopLoopSe(_vortexSe, 1f);
            yield return At(19.1f);
            _drama.Say(_grief);

            // ---- 頭を上げて嘆く。曲と名前 ----
            yield return At(21.6f);
            _drama.Boss.Pose.IsIdle = false;
            _drama.Boss.Pose.Drop = 0f;
            _drama.Boss.Pose.Tilt = 6f;
            yield return At(21.95f);
            _drama.Boss.Pose.Jaw = 1f;
            EnemyAudio.Play(_roarSe);
            _drama.Boss.GetComponent<NakigaraShout>().Play(1.5f);
            _drama.Music.Play(0.3f);
            Over(1.5f, t => look.Tremble = 0.07f * (1f - t));
            Over(0.5f, _drama.View.SetTitle);
            yield return At(23.5f);
            _drama.Say(_vow);
            _drama.Boss.Pose.Jaw = _drama.Boss.Pose.Tilt = 0f;
            _drama.Boss.Pose.IsIdle = true;
            yield return At(24.1f);
            StartCoroutine(StepForward(start.x));
            yield return At(25.4f);
            Over(0.6f, t => _drama.View.SetTitle(1f - t));

            // ---- 灯とカメラを、いつもの場所へ戻す ----
            yield return At(26f);
            StartCoroutine(FlyLamp(() => stage.LampStart, 1.2f));
            view.MoveTo(stage.LampStart, _drama.NormalSize, 1.3f);
            yield return At(27.4f);
            _drama.EndIntro();
        }

        // ボスを中心に、頭と両腕とシスターと灯がちょうど収まる広さ。
        private float FrameSize(BossDramaCamera view)
        {
            Vector2 need = Vector2.zero;
            void Include(Vector2 point, Vector2 half)
            {
                Vector2 away = point - _drama.Stage.BossPoint;
                need = Vector2.Max(need, new Vector2(Mathf.Abs(away.x), Mathf.Abs(away.y)) + half);
            }
            NakigaraMotion motion = _drama.Boss.Motion;
            Include(motion.Position, motion.HalfSizeOf(NakigaraParts.Head));
            Include(motion.LeftArm.Position, motion.LeftArm.HalfSize);
            Include(motion.RightArm.Position, motion.RightArm.HalfSize);
            Include(_drama.Sister, new Vector2(0.4f, 0.6f));
            Include(_drama.AboveSister, Vector2.one * 0.6f);
            return Mathf.Max(need.y, need.x / view.Aspect) + _frameMargin;
        }

        // 骨が噛み合う音と、軽い振動。
        private void Bite()
        {
            EnemyAudio.Play(_boneSe);
            _drama.Boss.Effects.Chips(_drama.Stage.BossPoint, 8);
            Over(0.18f, t => _drama.Look.Tremble = 0.06f * (1f - t));
        }

        // 灯が弧を描いて飛ぶ。行き先が動いてもついていく。
        private IEnumerator FlyLamp(Func<Vector2> goal, float seconds)
        {
            Transform lamp = _drama.Lamp.transform;
            Vector2 from = lamp.position;
            Vector2 way = goal() - from;
            Vector2 bend = new Vector2(-way.y, way.x) * 0.3f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float rate = Mathf.SmoothStep(0f, 1f, t);
                Vector2 point = Vector2.Lerp(from, goal(), rate) + bend * (4f * rate * (1f - rate));
                lamp.position = new Vector3(point.x, point.y, lamp.position.z);
                yield return null;
            }
            Vector2 end = goal();
            lamp.position = new Vector3(end.x, end.y, lamp.position.z);
        }

        // バリアの中で浮き、ゆっくり正立する。画面のほうが先に正しい向きになるので、回るのが見える。
        private IEnumerator StandUp(float seconds, BossDramaCamera view)
        {
            Transform body = _drama.Body.transform, lamp = _drama.Lamp.transform;
            float from = body.eulerAngles.z;
            Vector2 center = _drama.Sister + _drama.Gravity.UpDirection * _drama.BarrierHeight;
            Vector2 sister = _drama.Sister, lampFrom = lamp.position;
            _drama.Body.linearVelocity = Vector2.zero;
            _drama.Body.simulated = false;
            view.TurnTo(0f, 0.5f);
            view.MoveTo(center, _drama.NormalSize, 0.5f);
            Vector2 lampGoal = center + Vector2.up * (Vector2.Distance(lampFrom, center));
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                float rate = Mathf.SmoothStep(0f, 1f, t);
                Vector2 point = Vector2.Lerp(sister, center + Vector2.down * _drama.BarrierHeight, rate);
                body.SetPositionAndRotation(new Vector3(point.x, point.y, body.position.z),
                    Quaternion.Euler(0f, 0f, Mathf.LerpAngle(from, 0f, rate)));
                Vector2 light = center + (Vector2)Vector3.Slerp(lampFrom - center, lampGoal - center, rate);
                lamp.position = new Vector3(light.x, light.y, lamp.position.z);
                yield return null;
            }
        }

        // 既存の歩行で1歩だけ進み、待機に戻る。戦闘開始位置で止まる。
        private IEnumerator StepForward(float goal)
        {
            _drama.Movement.SetMovementLocked(false);
            while (_drama.Sister.x < goal - StopDistance())
            {
                _drama.Movement.SetHorizontalInput(_stepInput);
                yield return null;
            }
            _drama.Movement.SetMovementLocked(true);
        }

        // 入力をやめてから、止まるまでに進む距離の見込み。
        private float StopDistance() => _drama.Body.linearVelocity.x * 0.04f;
    }
}
