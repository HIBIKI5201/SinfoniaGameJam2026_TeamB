using UnityEngine;
using UnityEngine.UI;
using Yamamoto.Dialogue;
using Yamamoto.Player;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 操作中のシスターの短い台詞。時間も操作も止めない。
    /// 優先順は「物語の会話 ＞ ライフ残り1 ＞ 初めての蔦」。低いほうは途中で消すか、出さずに終わる。
    /// </summary>
    [DefaultExecutionOrder(790)] // ポーズ（700）が決まった後、吹き出しの位置合わせ（800）の前
    public sealed class SisterVoice : MonoBehaviour
    {
        // 泣骸の反撃と吐瀉（14）、瘴気ビーム（16）、予兆の光（20）、敵の弾（60〜）より奥に描く。
        private const int SortingOrder = 13;
        private const float CommaPause = 0.04f, StopPause = 0.05f; // 戦いの途中なので、会話より間を詰める

        // 直前に言った台詞の番号。やり直した後も続けて同じものを選ばない。
        private static int _lastLine = -1;

        private SisterVoiceSettings _settings;
        private GameManager _game;
        private LifeManager _life;
        private PlayerLastStand _boost;
        private PlayerVineGrab _vine;
        private DialoguePlayer _dialogue;
        private DialoguePlayer _story; // 試練の会話。本編ではnull
        private DialogueScript _script;
        private int _shownLife;
        private bool _wounded;   // 残り1になり、超強化の発動を待っている
        private bool _vineHeard; // このプレイで、もう蔦の台詞を見せたか

        /// <summary>台詞を出している間か。</summary>
        public bool IsTalking => _dialogue.IsPlaying;

        /// <param name="story">試練の会話。渡すと蔦の台詞は試練側に任せ、ここではライフの台詞だけを出す。</param>
        public static SisterVoice Create(GameManager game, LifeManager life, PlayerShooter player,
            CanteraController lamp, CameraController view, DialoguePlayer story = null)
        {
            var voice = new GameObject("Sister Voice").AddComponent<SisterVoice>();
            voice._game = game;
            voice._life = life;
            voice._story = story;
            voice._boost = player.GetComponent<PlayerLastStand>();
            voice._settings = Resources.Load<SisterVoiceSettings>("SisterVoice");
            voice.Build(player.transform, lamp.transform, view.GetComponent<Camera>());
            voice._shownLife = life.Life;
            game.OnStateChanged += voice.OnStateChanged;
            if (story == null && player.TryGetComponent(out voice._vine)) voice._vine.Caught += voice.OnVineCaught;
            return voice;
        }

        private void Build(Transform sister, Transform lamp, Camera view)
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = view;
            canvas.planeDistance = (view.nearClipPlane + view.farClipPlane) * 0.5f;
            canvas.sortingOrder = SortingOrder;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f) / _settings.size;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            _dialogue = Instantiate(_settings.dialogue, transform, false);
            var bubble = _dialogue.GetComponent<DialogueBubble>();
            bubble.SetTarget(_settings.sister, sister);
            bubble.KeepClear(lamp, _settings.lampRadius);

            _dialogue.LineStarted += OnLineStarted;

            _script = ScriptableObject.CreateInstance<DialogueScript>();
            _script.automatic = true;
            _script.commaPause = CommaPause;
            _script.stopPause = StopPause;
            _script.lines = new[] { new DialogueLine { speaker = _settings.sister } };
        }

        // 始めたときとやり直したときは、始めのライフが1でも台詞を出さない。
        private void OnStateChanged(GameState state)
        {
            _shownLife = _life.Life;
            _wounded = false;
            _dialogue.Cancel();
        }

        // 物語の会話や演出の間か。
        private bool IsStory => _story != null ? _story.IsManual :
            BossEncounter.Current != null && BossEncounter.Current.InDrama;

        private void LateUpdate()
        {
            _dialogue.Paused = Time.timeScale <= 0f; // ポーズと場外復帰の間は隠して待つ
            int life = _life.Life;
            if (life != 1) _wounded = false;
            else if (_shownLife >= 2) _wounded = true;
            _shownLife = life;

            if (_game.CurrentState != GameState.Playing || IsStory)
            {
                _wounded = false;
                _dialogue.Cancel();
            }
            // 場外で減ったときは、復帰が済んで超強化が発動するまで待つ。
            else if (_wounded && _boost.Active)
            {
                _wounded = false;
                SayLifeLine();
            }
        }

        private void SayLifeLine()
        {
            int count = _settings.lifeLines.Length;
            int line = Random.Range(0, count);
            if (count > 1 && line == _lastLine) line = (line + Random.Range(1, count)) % count;
            _lastLine = line;
            if (_story != null) _story.Cancel(); // 試練の蔦の台詞や、短い助言
            Say(_settings.lifeLines[line], DialogueMotion.Shake, _settings.lifeSpeed, _settings.lifeHold);
        }

        // 1プレイに1回だけ。ほかの台詞と重なったら出さずに、次につかまったときにもう一度調べる。
        private void OnVineCaught()
        {
            if (_vineHeard || _wounded || IsTalking || IsStory || _game.CurrentState != GameState.Playing) return;
            Say(_settings.vineLine, DialogueMotion.None, _settings.vineSpeed, _settings.vineHold);
        }

        // 吹き出しが実際に出たときに、1回分を使ったことにする。
        private void OnLineStarted(DialogueLine line)
        {
            if (line.text == _settings.vineLine) _vineHeard = true;
        }

        private void Say(string text, DialogueMotion motion, float speed, float hold)
        {
            _dialogue.Cancel();
            var line = _script.lines[0];
            line.text = text;
            line.motion = motion;
            line.speed = speed;
            _script.holdSeconds = hold;
            _dialogue.Play(_script);
        }

        private void OnDestroy()
        {
            if (_game != null) _game.OnStateChanged -= OnStateChanged;
            if (_vine != null) _vine.Caught -= OnVineCaught;
            Destroy(_script);
        }
    }
}
