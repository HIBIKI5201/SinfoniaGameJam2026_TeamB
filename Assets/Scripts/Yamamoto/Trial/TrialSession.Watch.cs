using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>操作・失敗・課題の達成を見張り、通知に変える部分。</summary>
    public sealed partial class TrialSession
    {
        private const float AfterTurnSeconds = 2f; // 回転後この秒数以内の場外は、回転が原因とみなす
        private const float CircleGapSeconds = 8f; // これより間が空いた回転は「続けて」に数えない

        private readonly HashSet<TrialAction> _done = new HashSet<TrialAction>();
        private readonly HashSet<TrialNoticeKind> _once = new HashSet<TrialNoticeKind>();
        private bool _hitEnemy, _bootsFired, _wrongRoute;
        private bool _eyeOpen, _eyeUsed, _closingEye;
        private float _idle, _turnedAt, _turnFrom;
        private int _turnSign, _turnSum, _eyeUnused;
        private bool _turnReserved;
        private TrialFailure _failure;

        private void Watch()
        {
            _movement.Jumped += OnJumped;
            _shooter.Fired += OnFired;
            _shooter.Damaged += OnHit;
            _shooter.SoulsShort += OnSoulsShort;
            _gravity.TurnStarted += OnTurnStarted;
            _gravity.TurnFinished += OnTurnFinished;
            _eye.OnDivineEyeStateChanged += OnEye;
            _eye.DirectionConfirmed += OnRoute;
            _gate.Refused += OnRefused;
            _recovery.Started += OnRecoveryStarted;
            _recovery.Finished += OnRecovered;
            _souls.OnSoulAcquired += OnSoulAcquired;
            _game.OnStateChanged += OnGameState;
            _contracts.Paid += OnRealContractPaid;
            EnemyData.Died += OnEnemyDied;
            _shooter.GetComponent<PlayerDamageController>().Damaged += OnDamaged;
            if (_movement.Vine != null) _movement.Vine.Caught += OnVine;
        }

        private void Unwatch()
        {
            EnemyData.Died -= OnEnemyDied;
            if (_game != null) _game.OnStateChanged -= OnGameState;
            if (_contracts != null) _contracts.Paid -= OnRealContractPaid;
            if (_souls != null) _souls.OnSoulAcquired -= OnSoulAcquired;
            if (_shooter == null) return;
            _movement.Jumped -= OnJumped;
            _shooter.Fired -= OnFired;
            _shooter.Damaged -= OnHit;
            _shooter.SoulsShort -= OnSoulsShort;
            _gravity.TurnStarted -= OnTurnStarted;
            _gravity.TurnFinished -= OnTurnFinished;
            _eye.OnDivineEyeStateChanged -= OnEye;
            _eye.DirectionConfirmed -= OnRoute;
            if (_gate != null) _gate.Refused -= OnRefused;
            _recovery.Started -= OnRecoveryStarted;
            _recovery.Finished -= OnRecovered;
            _shooter.GetComponent<PlayerDamageController>().Damaged -= OnDamaged;
            if (_movement.Vine != null) _movement.Vine.Caught -= OnVine;
        }

        private void ResetWatch()
        {
            _done.Clear();
            _once.Clear();
            _hitEnemy = _bootsFired = _wrongRoute = _eyeOpen = _turnReserved = false;
            _idle = 0f;
            _turnedAt = float.NegativeInfinity;
            _turnSum = _eyeUnused = 0;
            _failure = TrialFailure.OutOfArea;
        }

        // ---- 毎フレームの見張り ----

        private void Observe()
        {
            float dt = Time.deltaTime;
            Vector2 lamp = _lamp.transform.position;
            bool grounded = _movement.IsGrounded;

            if (grounded && _movement.HorizontalInput != 0f) Did(TrialAction.Move);
            // 神の目を閉じた瞬間には予約が消えているので、開いている間の状態を覚えておく。
            _eyeOpen = _eye.IsDivineEyeActive;
            if (_eyeOpen && (_eye.RoutePreview != Vector2.zero || _eye.PlannedTurns != 0)) _eyeUsed = true;

            if (_world.Inside(TrialZoneKind.Fall, Body))
            {
                // カンテラがない間は画面外の判定がないので、必ず練習地点へ戻す。
                if (HasLamp) _recovery.Request();
                else _recovery.RequestRewind();
                _failure = TrialFailure.Fall;
                return;
            }
            WatchZones(lamp, grounded);
            if (_bootsFired && grounded)
            {
                _bootsFired = false;
                if (Stage.task == TrialTask.LandAtGoal && !_world.Inside(TrialZoneKind.Goal, Body)) Notify(TrialNoticeKind.BootsMissed);
            }
            // 撃ったのと同じフレームで足すので、押したままの連射は途切れない。
            if (Stage.refillsAtZero && _souls.CurrentSoul <= 0) Refill(0);
            WatchDanger();
            WatchContract(dt);
            if (Cleared) return;
            if (IsAchieved(lamp, grounded))
            {
                Clear();
                return;
            }

            _idle += dt;
            if (Stage.stallSeconds <= 0f || _idle < Stage.stallSeconds) return;
            _idle = 0f;
            Notify(TrialNoticeKind.Stalled, Mathf.RoundToInt(Stage.stallSeconds));
        }

        private void WatchZones(Vector2 lamp, bool grounded)
        {
            foreach (var zone in _world.Zones)
            {
                if (zone.kind == TrialZoneKind.Checkpoint && grounded && !_passed.Contains(zone) && zone.Contains(Body))
                {
                    _passed.Add(zone);
                    SaveSnapshot(zone);
                    Notify(TrialNoticeKind.CheckpointReached, _passed.Count);
                    _idle = 0f;
                }
                else if (zone.kind == TrialZoneKind.LampStart && zone.Contains(Body) && !_once.Contains(TrialNoticeKind.LampStarted))
                {
                    _once.Add(TrialNoticeKind.LampStarted);
                    StartLamp();
                    _idle = 0f;
                }
                else if (zone.kind == TrialZoneKind.Pedestal && grounded && !_pedestal && !HasLamp && zone.Contains(Body))
                {
                    _pedestal = true;
                    Notify(TrialNoticeKind.PedestalReached);
                }
            }
            bool wrong = HasLamp && _world.Inside(TrialZoneKind.WrongRoute, lamp);
            if (wrong && !_wrongRoute) Notify(TrialNoticeKind.WrongRoute);
            _wrongRoute = wrong;
        }

        private void WatchDanger()
        {
            if (!Stage.warnsTurnDanger || !_eye.GravityReady) return;
            TurnDanger danger = Danger.Get(-1) | Danger.Get(1) | Danger.Get(2);
            if (danger != TurnDanger.None) Once(TrialNoticeKind.DangerSeen, (int)danger);
        }

        private bool IsAchieved(Vector2 lamp, bool grounded)
        {
            switch (Stage.task)
            {
                case TrialTask.BothAtGoal:
                    return _world.Inside(TrialZoneKind.Goal, Body) && _world.Inside(TrialZoneKind.Goal, lamp);
                case TrialTask.CollectSoul:
                    return _world.EnemiesDefeated && _spawner.InFlight == 0;
                case TrialTask.LandAtGoal:
                    return grounded && _world.Inside(TrialZoneKind.Goal, Body);
                case TrialTask.LampAtGoal:
                    return _world.Inside(TrialZoneKind.Goal, lamp);
                default:
                    return false; // 第1はGiveLamp、第7・第8は契約の成立で決まる
            }
        }

        private void WatchContract(float dt)
        {
            if (Stage.task != TrialTask.PracticeContract && Stage.task != TrialTask.RealContract) return;
            // 本編と同じ自然回復。ソウルが0でも1発は撃てるようになる。
            _souls.Recover(dt, _balance.recoveryLimit, _balance.recoveryPeriod);
            if (Stage.task != TrialTask.PracticeContract) return;

            switch (Contract.Step(dt))
            {
                case TrialContract.Change.Started:
                    Notify(TrialNoticeKind.CountdownStarted, Mathf.RoundToInt(Contract.Remaining * 1000f));
                    break;
                case TrialContract.Change.Stopped:
                    Notify(TrialNoticeKind.CountdownStopped, Contract.Need - Contract.Have);
                    break;
                case TrialContract.Change.Finished:
                    _souls.TryPayContract(Contract.Need, _balance.Current.carry);
                    Contract.Paid = true;
                    Notify(TrialNoticeKind.ContractPaid, _souls.CurrentSoul);
                    Clear();
                    return;
            }
            // 倒す敵も宝箱も残っていないのに足りないときだけ、敵を出し直す。
            if (Contract.Have >= Contract.Need || !_world.Exhausted || _spawner.InFlight > 0) return;
            int count = _world.Refill(Body);
            if (count > 0) Notify(TrialNoticeKind.EnemiesRefilled, count);
        }

        // ---- 出来事 ----

        private void Did(TrialAction action)
        {
            if (!Playing || !_done.Add(action)) return;
            _idle = 0f;
            Notify(TrialNoticeKind.ActionDone, (int)action);
        }

        private void Once(TrialNoticeKind kind, int value = 0)
        {
            if (Playing && _once.Add(kind)) Notify(kind, value);
        }

        private void OnJumped(bool grounded) => Did(TrialAction.Jump);
        private void OnRoute(Vector2 direction) => Did(TrialAction.Route);
        private void OnVine() => Once(TrialNoticeKind.VineCaught);
        private void OnHit(EnemyData enemy, float damage, bool killed, bool first) => _hitEnemy = true;
        private void OnDamaged(PlayerDamageInfo hit) => _combo.MissCombo();

        private void OnRefused(PlayerAbility ability)
        {
            if (Playing) Notify(TrialNoticeKind.AbilityLocked, (int)ability);
        }

        private void OnFired(SoulShot shot, bool recoil)
        {
            Did(shot.Rosary ? TrialAction.Rosary : TrialAction.Boots);
            if (!shot.Rosary) _bootsFired = true;
        }

        // 撃とうとした瞬間に足りなければ補充する。直後に射撃側がもう一度残高を調べるので、その1発から撃てる。
        private void OnSoulsShort(int cost)
        {
            if (Playing) Refill(cost);
        }

        private void Refill(int cost)
        {
            if (!Stage.IsPractice || Stage.task == TrialTask.PracticeContract || Stage.refillSouls <= 0) return;
            int amount = Mathf.Max(Stage.refillSouls, cost);
            Refilling = true;
            _souls.AddSoul(amount);
            Refilling = false;
            Notify(TrialNoticeKind.SoulsRefilled, _hitEnemy ? amount : -amount);
        }

        private void OnSoulAcquired(int amount) => Contract.MarkGathered();

        private void OnEnemyDied(EnemyData enemy)
        {
            if (!Playing || !_world.Owns(enemy)) return;
            _idle = 0f;
        }

        private void OnTurnStarted(int sign)
        {
            if (sign == 0) return; // 途中で塞がれた合図
            _turnSign = sign;
            _turnFrom = _gravity.Axes.RotationAngle;
            _turnReserved = _eyeOpen;
            _eyeOpen = false;
        }

        private void OnTurnFinished(bool success)
        {
            if (!success || !Playing) return;
            bool half = Mathf.Abs(Mathf.DeltaAngle(_turnFrom, _gravity.Axes.RotationAngle)) > 135f;
            int turns = _turnSign * (half ? 2 : 1);
            Did(half ? TrialAction.Turn180 : TrialAction.Turn90);
            if (_turnReserved) Did(TrialAction.ReservedTurn);
            if (Stage.noticeEarlyTurn) Once(TrialNoticeKind.EarlyTurn, turns);

            _turnSum = Time.time - _turnedAt > CircleGapSeconds ? turns : _turnSum + turns;
            _turnedAt = Time.time;
            if (Mathf.Abs(_turnSum) < 4) return;
            _turnSum = 0;
            Notify(TrialNoticeKind.FullCircle);
        }

        private void OnEye(bool open)
        {
            if (open)
            {
                _eyeUsed = !_eye.DirectionReady; // 進路を選べない待ち時間なら「選ばなかった」に数えない
                Did(TrialAction.DivineEye);
                return;
            }
            if (_closingEye || _recovery.HoldsLastStand || !Playing) return;
            _eyeUnused = _eyeUsed ? 0 : _eyeUnused + 1;
            if (_eyeUnused > 0) Notify(TrialNoticeKind.EyeUnused, _eyeUnused);
        }

        private void OnRecoveryStarted(bool lostLife)
        {
            if (_failure == TrialFailure.Fall) return;
            _failure = Time.time - _turnedAt <= AfterTurnSeconds ? TrialFailure.AfterTurn : TrialFailure.OutOfArea;
        }

        private void OnRecovered()
        {
            if (Playing) Notify(_recovery.Rewound ? TrialNoticeKind.Rewound : TrialNoticeKind.Recovered, (int)_failure);
            _failure = TrialFailure.OutOfArea;
            _bootsFired = false;
            _idle = 0f;
        }

        // ---- 第8 ----

        private void OnRealContractPaid(int count)
        {
            if (Stage == null || Stage.IsPractice) return;
            Contract.Paid = true;
            Notify(TrialNoticeKind.ContractPaid, _souls.CurrentSoul);
        }

        private void OnGameState(GameState state)
        {
            if (Stage == null || Stage.IsPractice) return;
            if (state == GameState.Clear || state == GameState.GameOver) Contract.Counting = false;
            if (state == GameState.Clear) Clear();
            if (state != GameState.GameOver) return;
            _world.SetPlaying(false);
            _lamp.SetScrollingEnabled(false);
            Notify(TrialNoticeKind.StageFailed, (int)ResultData.Reason);
        }
    }
}
