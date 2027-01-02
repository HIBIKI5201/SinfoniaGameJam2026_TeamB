using System.Collections.Generic;
using UnityEngine;
using Yamamoto.AudioTools;
using Yamamoto.Integration;

namespace Yamamoto.EnemySpawn
{
    /// <summary>
    /// 敵の行動に合わせて SE を鳴らす共通部品。AudioTools で作った SE 用グループを登録するだけでよい。
    /// 音量・選曲・同時に鳴る数・最短間隔はグループ側で決める。ここでは「いつ鳴らすか」だけを決める。
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(EnemyVisual))]
    public sealed class EnemyAudio : MonoBehaviour
    {
        // 折り返しなどで一瞬止まっても、音が頭から鳴り直さない長さ。
        private const float LoopFade = 0.1f;

        [Header("SE用の AudioGroup（ない行動は空のままでよい）")]
        [SerializeField] private AudioGroup _move;
        [SerializeField, Tooltip("オン: 移動している間ずっと鳴らす。オフ: 動き始めに1回だけ鳴らす")]
        private bool _loopMove = true;
        [SerializeField, Tooltip("オン: 移動の音は、画面に映っている敵だけが鳴らす")]
        private bool _moveOnScreenOnly = true;
        [SerializeField] private AudioGroup _attack;
        [SerializeField] private AudioGroup _hit;
        [SerializeField] private AudioGroup _death;

        // 同じ移動ループを使っている敵。最後の1体が止まったらループも止める。
        private static readonly Dictionary<AudioGroup, HashSet<EnemyAudio>> LoopUsers =
            new Dictionary<AudioGroup, HashSet<EnemyAudio>>();
        private static GroupAudioPlayer _player;
        private static Random.State _random;

        private EnemyData _data;
        private EnemyVisual _visual;
        private AudioGroup _looping;
        private bool _wasMoving;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetShared()
        {
            LoopUsers.Clear();
            _player = null;
            _random = Random.state;
        }

        private void Awake()
        {
            _data = GetComponent<EnemyData>();
            _visual = GetComponent<EnemyVisual>();
            _data.Damaged += OnDamaged;
            _visual.Attacked += OnAttacked;
            EnemyData.Died += OnDied;
        }

        private void OnDestroy()
        {
            _data.Damaged -= OnDamaged;
            _visual.Attacked -= OnAttacked;
            EnemyData.Died -= OnDied;
        }

        private void OnDisable()
        {
            StopLoop();
            _wasMoving = false;
        }

        private void OnAttacked() => Play(_attack);
        private void OnDamaged() => Play(_hit);

        // 本体は先に非表示になるが、通知は届く。1体につき1回だけ鳴る。
        private void OnDied(EnemyData enemy)
        {
            if (enemy == _data) Play(_death);
        }

        private void Update()
        {
            bool moving = _move && _visual.IsMoving && CanPlay && (!_moveOnScreenOnly || _visual.IsOnScreen);
            if (moving && _loopMove) KeepLoop();
            else StopLoop();
            if (moving && !_loopMove && !_wasMoving) Play(_move);
            _wasMoving = moving;
        }

        private static bool CanPlay => Time.timeScale > 0f && GameAudioController.AllowsEnemySe;

        internal static void Play(AudioGroup group) => Request(group, false);

        /// <summary>長い音を鳴らし始める。止めるときは EndLoop を呼ぶ。鳴らせたらtrue。</summary>
        internal static bool StartLoop(AudioGroup group) => Request(group, true);

        /// <summary>StartLoop の音を、fade 秒で小さくして止める。</summary>
        internal static void EndLoop(AudioGroup group, float fade)
        {
            if (_player) _player.StopLoopSe(group, fade);
        }

        /// <summary>この音を、鳴り方に関係なくすぐに止める。</summary>
        internal static void Stop(AudioGroup group)
        {
            if (_player) _player.StopSe(group);
        }

        private static bool Request(AudioGroup group, bool loop)
        {
            if (!group || !CanPlay || !FindPlayer()) return false;
            // 音の抽選で、弾の拡散やマップ生成の乱数を進めない。
            var gameplay = Random.state;
            Random.state = _random;
            bool played = loop ? _player.PlayLoopSe(group) : _player.PlaySe(group);
            _random = Random.state;
            Random.state = gameplay;
            return played;
        }

        private void KeepLoop()
        {
            if (!FindPlayer()) return;
            if (_looping != _move)
            {
                StopLoop();
                _looping = _move;
                if (!LoopUsers.TryGetValue(_looping, out var users)) LoopUsers[_looping] = users = new HashSet<EnemyAudio>();
                users.Add(this);
            }
            // 鳴っていれば何も起きない。他の処理が全ループを止めた後でも、ここで鳴り直す。
            _player.PlayLoopSe(_looping, LoopFade);
        }

        private void StopLoop()
        {
            if (!_looping) return;
            var group = _looping;
            _looping = null;
            var users = LoopUsers[group];
            users.Remove(this);
            if (users.Count == 0 && _player) _player.StopLoopSe(group, LoopFade);
        }

        // 再生口はシーンに1つある GameAudio を使う。シーンが変わると消えるので、そのとき探し直す。
        private static bool FindPlayer()
        {
            if (!_player) _player = FindFirstObjectByType<GroupAudioPlayer>();
            return _player;
        }
    }
}
