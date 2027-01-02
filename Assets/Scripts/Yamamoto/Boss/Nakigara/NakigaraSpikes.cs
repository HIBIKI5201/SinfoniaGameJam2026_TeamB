using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.EnemySpawn;

namespace Yamamoto.Boss
{
    /// <summary>
    /// 出ている骨のトゲを全部まとめて受け持つ。投げた腕が壊れても、トゲは残る。
    /// 撃破では全部砕け、やり直しでは全部消える。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NakigaraBrain))]
    public sealed class NakigaraSpikes : MonoBehaviour
    {
        [SerializeField] private NakigaraSpike _prefab;
        [SerializeField, Min(1), Tooltip("刺さっていられる本数。超えると古い順に崩れる")] private int _limit = 9;
        [Header("SE（AudioGroup。空なら鳴らない）")]
        [SerializeField, Tooltip("石に刺さったとき")] private AudioGroup _stickSe;
        [SerializeField, Tooltip("ヒビが入ったとき")] private AudioGroup _crackSe;
        [SerializeField, Tooltip("砕けたとき")] private AudioGroup _shatterSe;

        public IReadOnlyList<NakigaraSpike> All => _spikes;

        private readonly List<NakigaraSpike> _spikes = new List<NakigaraSpike>(); // 古い順
        private NakigaraBrain _boss;

        private void Awake()
        {
            _boss = GetComponent<NakigaraBrain>();
            GetComponent<BossBattle>().StateChanged += state =>
            {
                if (state == BossState.Defeated) ShatterAll();
                else Clear();
            };
        }

        /// <summary>1本作る。Launch を呼ぶまでは、その場で現れるだけ。</summary>
        public NakigaraSpike Make(Vector2 center, Vector2 way)
        {
            NakigaraSpike spike = Instantiate(_prefab);
            spike.Prepare(_boss, center, way);
            _spikes.Add(spike);
            return spike;
        }

        private void Update()
        {
            // 消えたトゲは、腕の破壊などでボスが止まっている間でもすぐに片付ける。
            for (int i = _spikes.Count - 1; i >= 0; i--)
                if (_spikes[i].State == NakigaraSpike.Step.Gone) Remove(_spikes[i]);

            float dt = _boss.Delta;
            if (dt <= 0f) return;
            for (int i = _spikes.Count - 1; i >= 0; i--)
            {
                // 反撃で撃破すると、この途中で一覧が空になる。
                if (i >= _spikes.Count) continue;
                NakigaraSpike spike = _spikes[i];
                spike.Move(dt);
                if (spike.State == NakigaraSpike.Step.Gone) Remove(spike);
            }
        }

        private void Remove(NakigaraSpike spike)
        {
            if (_spikes.Remove(spike)) Destroy(spike.gameObject);
        }

        // 一覧からは、次の Update で外れる。
        private void ShatterAll()
        {
            foreach (var spike in _spikes) spike.Shatter();
        }

        private void Clear()
        {
            foreach (var spike in _spikes) Destroy(spike.gameObject);
            _spikes.Clear();
        }

        /// <summary>もう刺さっているトゲと場所が重なるか。</summary>
        internal bool IsTaken(NakigaraSpike spike)
        {
            foreach (var other in _spikes)
                if (other != spike && other.State == NakigaraSpike.Step.Stuck &&
                    NakigaraShape.Overlaps(other.Shape, spike.Shape)) return true;
            return false;
        }

        /// <summary>from から to への線の近くに、刺さっているトゲがあるか。壁を作る場所を選ぶのに使う。</summary>
        internal bool IsNear(Vector2 from, Vector2 to, float distance)
        {
            Vector2 line = to - from;
            foreach (var spike in _spikes)
            {
                float rate = Mathf.Clamp01(Vector2.Dot(spike.Center - from, line) / line.sqrMagnitude);
                if (spike.State == NakigaraSpike.Step.Stuck && Vector2.Distance(from + line * rate, spike.Center) < distance) return true;
            }
            return false;
        }

        internal void OnStuck(NakigaraSpike spike)
        {
            EnemyAudio.Play(_stickSe);
            // 一覧は作った順なので、同じ回の3本は、並びを刺さった順に直しておく。
            _spikes.Remove(spike);
            _spikes.Add(spike);
            int stuck = 0;
            foreach (var other in _spikes)
                if (other.State == NakigaraSpike.Step.Stuck) stuck++;
            if (stuck <= _limit) return;
            NakigaraSpike oldest = _spikes.Find(s => s.State == NakigaraSpike.Step.Stuck);
            oldest.Shatter(); // 一覧からは、次の Update で外れる
        }

        internal void OnCracked(NakigaraSpike spike)
        {
            _boss.Sound.Play(_crackSe);
            _boss.Effects.Puff(spike.Center, 6);
        }

        internal void OnShattered(NakigaraSpike spike)
        {
            EnemyAudio.Play(_shatterSe);
            _boss.Effects.Chips(spike.Center, 10);
        }

        /// <summary>通常視界の中で、ヒビのないまま刺さっている本数。</summary>
        public int CountInView()
        {
            int count = 0;
            foreach (var spike in _spikes)
                if (IsWholeInView(spike)) count++;
            return count;
        }

        // トゲの中心が通常視界に入っているか。神の目で広がった分は数えない。
        private bool IsWholeInView(NakigaraSpike spike) =>
            spike.State == NakigaraSpike.Step.Stuck && !spike.Cracked && _boss.IsInNormalView(spike.Center);

        /// <summary>通常視界の中のトゲ全部に、同時にヒビを入れる。</summary>
        public void CrackInView()
        {
            foreach (var spike in _spikes)
                if (IsWholeInView(spike)) spike.Crack();
        }

        /// <summary>形が触れているトゲにヒビを入れる。衝撃波が使う。</summary>
        public void CrackTouching(IReadOnlyList<Vector2> shape)
        {
            foreach (var spike in _spikes)
                if (spike.State == NakigaraSpike.Step.Stuck && NakigaraShape.Overlaps(spike.Shape, shape)) spike.Crack();
        }

        /// <summary>顎や拳が from から to へ動いた間に、直接叩いた刺さっているトゲを砕く。1本ごとに、叩いた部位が傷つく。</summary>
        public void Smash(BossPart part, Vector2 from, Vector2 to, float radius)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / (radius * 0.5f)));
            for (int i = _spikes.Count - 1; i >= 0; i--)
            {
                if (i >= _spikes.Count) continue;
                NakigaraSpike spike = _spikes[i];
                if (spike.State != NakigaraSpike.Step.Stuck) continue;
                for (int step = 0; step <= steps; step++)
                {
                    if (!NakigaraShape.Touches(spike.Shape, Vector2.Lerp(from, to, step / (float)steps), radius)) continue;
                    spike.Shatter();
                    _boss.Counter.Strike(part, spike.Center);
                    break;
                }
            }
        }
    }
}
