using System.Collections.Generic;
using UnityEngine;
using Yamamoto.Integration;

namespace Yamamoto.Trial
{
    /// <summary>1ステージ分の敵・宝箱・目印を覚え、開始時や練習地点の状態に戻す。</summary>
    internal sealed class TrialWorld
    {
        private sealed class Enemy
        {
            public EnemyData data;
            public Vector3 origin;
            public EnemyMovement.GravityDirectionName gravity;
            public EnemyData.EnemyState state;
            public float speed;
            public bool flip;
        }

        internal readonly Transform Root;
        internal readonly TrialZone[] Zones;
        private readonly List<Enemy> _enemies = new List<Enemy>();
        private readonly Chest[] _chests;
        private readonly GameBalanceSettings _balance;

        internal TrialWorld(Transform root, GameBalanceSettings balance)
        {
            Root = root;
            _balance = balance;
            Zones = root.GetComponentsInChildren<TrialZone>();
            _chests = root.GetComponentsInChildren<Chest>();
            foreach (var data in root.GetComponentsInChildren<EnemyData>())
                _enemies.Add(new Enemy
                {
                    data = data,
                    origin = data.transform.localPosition,
                    gravity = data.GetComponent<EnemyMovement>().GravityDirectionNameProp,
                    state = data.CurrentEnemyState,
                    speed = data.CurrentSpeed,
                    flip = data.GetComponent<SpriteRenderer>().flipX
                });
        }

        internal bool Owns(EnemyData enemy) => _enemies.Exists(e => e.data == enemy);
        internal TrialZone Find(TrialZoneKind kind) => System.Array.Find(Zones, z => z.kind == kind);

        /// <summary>指定した種類の目印のどれかに入っているか。</summary>
        internal bool Inside(TrialZoneKind kind, Vector2 point) =>
            System.Array.Exists(Zones, z => z.kind == kind && z.Contains(point));

        /// <summary>回収できるものが残っていないか。</summary>
        internal bool Exhausted => !_enemies.Exists(e => !e.data.IsDead) && !System.Array.Exists(_chests, c => !c.IsOpened);

        /// <summary>敵を全員倒したか。敵のいない地形ではfalse。</summary>
        internal bool EnemiesDefeated => _enemies.Count > 0 && _enemies.TrueForAll(e => e.data.IsDead);

        /// <summary>今の撃破と開封を記録する。</summary>
        internal (bool[] dead, bool[] opened) Save() =>
            (_enemies.ConvertAll(e => e.data.IsDead).ToArray(), System.Array.ConvertAll(_chests, c => c.IsOpened));

        /// <summary>記録したときの状態へ戻す。敵は元の位置から始める。nullなら全員・全部を戻す。</summary>
        internal void Restore(bool[] dead, bool[] opened, ComboManager combo)
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                _enemies[i].data.Combo = combo;
                if (dead != null && dead[i]) continue; // 倒した敵は倒したまま。巻き戻しで生き返る敵だけを戻す
                Revive(_enemies[i], _enemies[i].data.transform.parent.TransformPoint(_enemies[i].origin), _enemies[i].gravity);
            }
            for (int i = 0; i < _chests.Length; i++)
            {
                _chests[i].Combo = combo;
                _chests[i].ConfigureReward(_balance.Current.chestReward, _balance.chestDrops);
                if (opened == null || !opened[i]) _chests[i].Initialized();
            }
            DiscardSouls();
        }

        /// <summary>倒した敵を補充する。補充位置があればそこへ、なければ元の位置へ出す。</summary>
        /// <returns>出した数。プレイヤーに近すぎる場所しかなければ0。</returns>
        internal int Refill(Vector2 player)
        {
            var points = System.Array.FindAll(Zones, z => z.kind == TrialZoneKind.EnemyRefill);
            int count = 0;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var enemy = _enemies[i];
                if (!enemy.data.IsDead) continue;
                Vector2 point = enemy.data.transform.parent.TransformPoint(enemy.origin);
                var gravity = enemy.gravity;
                if (points.Length > 0)
                {
                    var zone = points[i % points.Length];
                    point = zone.transform.position + zone.transform.up;
                    gravity = GravityName(zone.Quarter);
                }
                if (Vector2.Distance(player, point) < _balance.safeRadius) continue;
                Revive(enemy, point, gravity);
                SetPlaying(enemy, true);
                count++;
            }
            return count;
        }

        internal void SetPlaying(bool playing)
        {
            foreach (var enemy in _enemies)
                if (!enemy.data.IsDead) SetPlaying(enemy, playing);
            foreach (var chest in _chests) chest.GetComponent<Collider2D>().enabled = playing;
        }

        private static void SetPlaying(Enemy enemy, bool playing)
        {
            enemy.data.GetComponent<EnemyMovement>().enabled = playing;
            foreach (var body in enemy.data.GetComponentsInChildren<Rigidbody2D>()) body.simulated = playing;
        }

        private void Revive(Enemy enemy, Vector2 point, EnemyMovement.GravityDirectionName gravity)
        {
            var data = enemy.data;
            data.transform.position = new Vector3(point.x, point.y, data.transform.position.z);
            data.EnemyInitialized();
            data.SetCurrentSpeed(enemy.speed);
            data.SetCurrentState(enemy.state);
            data.ConfigureReward(_balance.Current.enemyReward, _balance.enemyDrops);
            data.GetComponent<SpriteRenderer>().flipX = enemy.flip;
            data.GetComponent<EnemyMovement>().SetGravityEnum(gravity);
            data.gameObject.SetActive(true);
            var body = data.GetComponent<Rigidbody2D>();
            body.position = point;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
        }

        // 飛んでいる途中の魂は、戻した後の所持数に混ざらないように消す。
        private static void DiscardSouls()
        {
            foreach (var soul in Object.FindObjectsByType<Soul>(FindObjectsSortMode.None))
                soul.gameObject.SetActive(false);
        }

        private static EnemyMovement.GravityDirectionName GravityName(int quarter)
        {
            switch (quarter)
            {
                case 1: return EnemyMovement.GravityDirectionName.Right;
                case 2: return EnemyMovement.GravityDirectionName.Up;
                case 3: return EnemyMovement.GravityDirectionName.Left;
                default: return EnemyMovement.GravityDirectionName.Down;
            }
        }
    }
}
