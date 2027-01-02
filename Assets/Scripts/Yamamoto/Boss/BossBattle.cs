using System;
using System.Collections;
using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Boss
{
    /// <summary>
    /// どのボスにも共通の戦闘の進行。開始、被弾、部位破壊、形態、撃破、やり直しだけを受け持つ。
    /// 見た目や攻撃はボスごとの部品（例：NakigaraBoss）が、ここの通知を受け取って行う。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossBattle : MonoBehaviour
    {
        [SerializeField] private string _displayName;
        [SerializeField, Tooltip("HPが0になると撃破になる部位")] private BossPart _body;
        [SerializeField, Tooltip("本体とは別に壊せる部位。なくてもよい")] private BossPart[] _parts;
        [SerializeField, Tooltip("本体の残りHPがこの割合以下になると次の形態になる。大きい順に並べる")]
        private float[] _formRates = { 0.7f, 0.35f };
        [SerializeField, Tooltip("部位が1つ壊れるたびにも、形態を1つ分進めるか")] private bool _partsAdvanceForm;

        public string DisplayName => _displayName;
        public BossPart Body => _body;
        public BossPart[] Parts => _parts;
        public BossState State { get; private set; }
        /// <summary>今の形態。1から始まる。</summary>
        public int Form => FixedForm > 0 ? FixedForm : _form;
        /// <summary>検証用。1以上なら、残りHPに関係なく形態をこの番号に見せる。0なら通常どおり。</summary>
        internal int FixedForm { get; set; }
        /// <summary>攻撃の予兆を出しているか。どんな絵で見せるかはボスごとに決める。</summary>
        public bool Warning { get; private set; }
        /// <summary>戦っているプレイヤーの神の目。開始前はnull。</summary>
        public DivineEyeController Eye { get; private set; }

        public event Action<BossState> StateChanged;
        /// <summary>当たった部位と、実際に減ったHP。壊れた一撃でも、PartBroken より先に届く。</summary>
        public event Action<BossPart, float> Damaged;
        /// <summary>本体以外の部位が壊れたとき。やり直すまで、部位ごとに1回だけ届く。</summary>
        public event Action<BossPart> PartBroken;
        /// <summary>形態が進んだとき。引数は新しい形態。</summary>
        public event Action<int> FormChanged;
        /// <summary>本体のHPが0になったとき。やり直すまで1回だけ届く。</summary>
        public event Action Defeated;

        private int _form = 1;

        private void Awake()
        {
            Prepare(_body);
            foreach (var part in _parts) Prepare(part);
        }

        private void Prepare(BossPart part)
        {
            part.Prepare();
            part.Data.Damaged += () => OnDamaged(part);
            part.SetHittable(false); // 戦闘が始まるまでは当たらない
        }

        // 倒れた通知は EnemyData 全体で1つなので、自分の部位かどうかを確かめて使う。
        private void OnEnable() => EnemyData.Died += OnDied;
        private void OnDisable() => EnemyData.Died -= OnDied;

        /// <summary>
        /// 難易度に合わせて、本体と部位のHPに倍率を掛ける。形態は残りHPの割合で決まるので、変わる割合はそのまま。
        /// HPを満タンに戻すので、戦闘が始まる前に呼ぶ。
        /// </summary>
        public void SetHealthRate(float body, float parts)
        {
            _body.SetHealthRate(body);
            foreach (var part in _parts) part.SetHealthRate(parts);
        }

        /// <summary>戦闘を始める。待機中のときだけ成功する。</summary>
        public bool TryBegin(DivineEyeController eye)
        {
            if (State != BossState.Waiting) return false;
            Eye = eye;
            SetHittable(true);
            ChangeState(BossState.Fighting);
            return true;
        }

        /// <summary>撤退で戦いを中断する。HP・壊れた部位・形態はそのまま残し、もう弾は当たらない。</summary>
        public void Stop()
        {
            if (State != BossState.Fighting) return;
            Warning = false;
            SetHittable(false);
            ChangeState(BossState.Stopped);
        }

        /// <summary>攻撃の予兆を出す、または消す。戦闘中だけ出せる。</summary>
        public void SetWarning(bool on) => Warning = on && State == BossState.Fighting;

        /// <summary>HP、部位、形態をすべて元に戻して待機にする。もう一度 TryBegin で戦える。</summary>
        public void ResetBattle()
        {
            _body.Restore();
            foreach (var part in _parts) part.Restore();
            SetHittable(false);
            _form = 1;
            Warning = false;
            ChangeState(BossState.Waiting);
        }

        private void OnDamaged(BossPart part)
        {
            float loss = part.TakeLoss();
            if (part != _body) PassToBody(loss);
            Damaged?.Invoke(part, loss);
            if (State == BossState.Fighting) AdvanceForm();
        }

        private void OnDied(EnemyData enemy)
        {
            if (enemy == _body.Data)
            {
                float last = _body.TakeLoss();
                if (last > 0f) Damaged?.Invoke(_body, last); // 部位への攻撃で倒れたときは、部位の分だけを知らせる
                Defeat();
                return;
            }
            foreach (var part in _parts)
            {
                if (enemy != part.Data) continue;
                float loss = part.TakeLoss();
                PassToBody(loss);
                Damaged?.Invoke(part, loss);
                PartBroken?.Invoke(part);
                if (State == BossState.Fighting) AdvanceForm();
                return;
            }
        }

        // 部位が実際に失ったHPを、本体からも1回だけ引く。
        // 本体の Damaged は送らないので、抽選や被弾の反応は部位の分の1回だけになる。
        private void PassToBody(float loss)
        {
            if (loss <= 0f || _body.IsBroken) return;
            _body.Data.ChangeHealth(-loss);
            _body.TakeLoss(); // 次に本体へ当たったとき、この分をもう一度数えない
            if (_body.HP <= 0f) _body.Data.Death(1f); // 撃破は OnDied の1か所だけで決まる
        }

        private void AdvanceForm()
        {
            // 本体のHPと壊れた部位の、進んでいるほうに合わせる。一度進んだ形態は戻らない。
            int goal = 1;
            while (goal <= _formRates.Length && _body.HP <= _body.MaxHP * _formRates[goal - 1] + 0.01f) goal++; // ちょうどの割合を、小数の誤差で逃さない
            if (_partsAdvanceForm)
            {
                int broken = 0;
                foreach (var part in _parts)
                    if (part.IsBroken) broken++;
                goal = Mathf.Max(goal, Mathf.Min(1 + broken, _formRates.Length + 1));
            }
            // 1発で2段階分進んでも、1つずつ順番に知らせる。
            while (_form < goal)
            {
                _form++;
                FormChanged?.Invoke(_form);
            }
        }

        private void Defeat()
        {
            if (State != BossState.Fighting) return;
            Warning = false;
            _body.SetHittable(false);
            // 同じ物理更新の中で続けて当たった弾は、腕を壊せる。それが終わったら、残った腕にも当たらない。
            if (Time.inFixedTimeStep) StartCoroutine(CloseArms());
            else SetHittable(false);
            ChangeState(BossState.Defeated);
            Defeated?.Invoke();
        }

        private IEnumerator CloseArms()
        {
            yield return new WaitForFixedUpdate();
            if (State == BossState.Defeated) SetHittable(false);
        }

        private void SetHittable(bool hittable)
        {
            _body.SetHittable(hittable);
            foreach (var part in _parts) part.SetHittable(hittable);
        }

        private void ChangeState(BossState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
