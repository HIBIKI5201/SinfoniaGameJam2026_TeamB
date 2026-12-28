using UnityEngine;
using Yamamoto.Integration;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace Yamamoto.Player
{
    /// <summary>1フレーム分の操作要求。何もない項目は0またはfalse。</summary>
    public readonly struct PlayerCommands
    {
        /// <summary>画面左が-1、右が+1。</summary>
        public float Horizontal { get; }
        /// <summary>このフレームで新しく押した左右。左が-1、右が+1。押しっぱなしは0。</summary>
        public int MovePressed { get; }
        public bool Jump { get; }
        /// <summary>空中での射撃要求。発射間隔と魂の消費は射撃側で判定する。</summary>
        public bool Shoot { get; }
        /// <summary>反時計回りが+1、時計回りが-1。単位は90度。</summary>
        public int QuarterTurns { get; }
        public bool ToggleEye { get; }
        /// <summary>神の目で指定した画面上の上下左右。未指定はゼロ。</summary>
        public Vector2 ScreenDirection { get; }

        public bool BootsPressed { get; }
        public bool BootsHeld { get; }
        public bool RosaryPressed { get; }
        public bool RosaryHeld { get; }
        public Vector2 Pointer { get; }

        /// <summary>蔦につかまっている間は両手がふさがるので、ロザリオの入力を除く。</summary>
        internal PlayerCommands WithoutRosary() =>
            new PlayerCommands(Horizontal, Jump, Shoot, QuarterTurns, ToggleEye, ScreenDirection,
                BootsPressed, BootsHeld, false, false, Pointer, MovePressed);

        internal PlayerCommands WithoutTurn() =>
            new PlayerCommands(Horizontal, Jump, Shoot, 0, ToggleEye, ScreenDirection,
                BootsPressed, BootsHeld, RosaryPressed, RosaryHeld, Pointer, MovePressed);

        internal PlayerCommands WithoutRoute() =>
            new PlayerCommands(Horizontal, Jump, Shoot, QuarterTurns, ToggleEye, Vector2.zero,
                BootsPressed, BootsHeld, RosaryPressed, RosaryHeld, Pointer, MovePressed);

        /// <summary>ジャンプの判定が済んだ後に、聖靴の射撃へ渡す分だけを除く。</summary>
        internal PlayerCommands WithoutBoots() =>
            new PlayerCommands(Horizontal, Jump, false, QuarterTurns, ToggleEye, ScreenDirection,
                false, false, RosaryPressed, RosaryHeld, Pointer, MovePressed);

        internal PlayerCommands WithBootsPress(bool pressed) =>
            new PlayerCommands(Horizontal, Jump, Shoot, QuarterTurns, ToggleEye, ScreenDirection,
                pressed, BootsHeld, RosaryPressed, RosaryHeld, Pointer, MovePressed);

        internal PlayerCommands(float horizontal = 0f, bool jump = false, bool shoot = false,
            int quarterTurns = 0, bool toggleEye = false, Vector2 screenDirection = default,
            bool bootsPressed = false, bool bootsHeld = false, bool rosaryPressed = false,
            bool rosaryHeld = false, Vector2 pointer = default, int movePressed = 0)
        {
            MovePressed = movePressed;
            BootsPressed = bootsPressed;
            BootsHeld = bootsHeld;
            RosaryPressed = rosaryPressed;
            RosaryHeld = rosaryHeld;
            Pointer = pointer;
            Horizontal = horizontal;
            Jump = jump;
            Shoot = shoot;
            QuarterTurns = quarterTurns;
            ToggleEye = toggleEye;
            ScreenDirection = screenDirection;
        }
    }

    /// <summary>InputObserverのMoveとキーボードの押下を、通常操作と神の目に振り分ける。</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInputHandler : MonoBehaviour
    {
        [SerializeField]
        private float _turnToReverseTime = 0.4f;

        private int _turnKey;
        private double _turnStarted;

        /// <summary>Player/MoveのIsPressingにだけ登録する。解放時の値は読まない。</summary>
        /// <param name="context">そのフレームのMoveのVector2値。</param>
        public void ObserveMove(InputEventContext context)
        {
            if (!isActiveAndEnabled) return;

            _moveX = context.Vector2Value.x;
            _moveFrame = Time.frameCount;
        }

        /// <summary>InputObserver.Updateの後、操作を配る側のLateUpdateから1回呼ぶ。</summary>
        /// <param name="grounded">現在の重力方向に接地しているか。</param>
        /// <param name="eyeActive">神の目を使用中か。右ボタンを離すまで予約を保つ。</param>
        /// <param name="rotating">重力を回転中か。</param>
        /// <returns>当フレームの要求。無効、二重読み取りの場合は要求なし。</returns>
        public PlayerCommands Read(bool grounded, bool eyeActive, bool rotating) => Read(grounded, eyeActive, rotating, true);

        internal PlayerCommands Read(bool grounded, bool eyeActive, bool rotating, bool canStart)
        {
            if (!isActiveAndEnabled || _readFrame == Time.frameCount)
                return default;

            _readFrame = Time.frameCount;
            var keyboard = Keyboard.current;
            if (keyboard == null || rotating) _turnKey = 0;
            var mouse = Mouse.current;
            Vector2 pointer = mouse != null ? mouse.position.ReadValue() : default;
            bool clicking = mouse != null && mouse.leftButton.isPressed;
            bool clicked = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (!clicking && !clicked) _blockMouse = false;
            bool rightClick = mouse != null && mouse.rightButton.wasPressedThisFrame;
            if ((clicked || rightClick) && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                if (clicked) _blockMouse = true;
                rightClick = false;
            }
            bool entering = !eyeActive && !rotating && canStart && rightClick;
            if (eyeActive || entering)
            {
                _turnKey = 0;
                bool leaving = eyeActive && (mouse == null || !mouse.rightButton.isPressed);
                if (keyboard == null) return new PlayerCommands(toggleEye: entering || leaving);
                // 神の目の中で押し始めたキーだけを解放まで遮断する。
                TrackKeys(keyboard);
                return new PlayerCommands(quarterTurns: TurnDirection(keyboard.qKey.wasPressedThisFrame, keyboard.eKey.wasPressedThisFrame), toggleEye: entering || leaving,
                    screenDirection: ReadDirection(keyboard));
            }
            if (keyboard == null)
                return new PlayerCommands(rosaryPressed: clicked && !_blockMouse,
                    rosaryHeld: clicking && !_blockMouse, pointer: pointer);

            var a = keyboard.aKey;
            var d = keyboard.dKey;
            var w = keyboard.wKey;
            if (!a.isPressed || a.wasReleasedThisFrame) _blockA = false;
            if (!d.isPressed || d.wasReleasedThisFrame) _blockD = false;
            var space = keyboard.spaceKey;
            if (!w.isPressed || w.wasReleasedThisFrame) _blockW = false;
            if (!space.isPressed || space.wasReleasedThisFrame) _blockSpace = false;
            bool down = (w.isPressed && !_blockW) || (space.isPressed && !_blockSpace);

            // 解放フレームにはIsPressingが来ない。前フレームの横入力は流用しない。
            float move = _moveFrame == Time.frameCount ? _moveX : 0f;
            bool left = move < 0f && a.isPressed && !_blockA;
            bool right = move > 0f && d.isPressed && !_blockD;
            // WとSpaceの組を一つのボタンとして扱う。片方を離すだけでは再発火しない。
            bool pressed = !_wasDown && ((!_blockW && w.wasPressedThisFrame) || (!_blockSpace && space.wasPressedThisFrame));
            bool held = down;
            _wasDown = down;

            return new PlayerCommands(
                horizontal: Axis(left, right),
                movePressed: Axis(!_blockA && a.wasPressedThisFrame, !_blockD && d.wasPressedThisFrame),
                jump: grounded && pressed,
                quarterTurns: rotating ? 0 : ReadTurn(keyboard),
                bootsPressed: pressed, bootsHeld: held, pointer: pointer,
                rosaryPressed: clicked && !_blockMouse, rosaryHeld: clicking && !_blockMouse,
                shoot: !grounded && (pressed || held));
        }

        // 通常時だけ短押しと長押しを区別。神の目では従来どおり押した瞬間に予約。
        private int ReadTurn(Keyboard keyboard)
        {
            var q = keyboard.qKey;
            var e = keyboard.eKey;
            if ((q.isPressed && e.isPressed) || (q.wasPressedThisFrame && e.wasPressedThisFrame))
            {
                _turnKey = 0;
                return 0;
            }

            if (q.wasPressedThisFrame || e.wasPressedThisFrame)
            {
                _turnKey = TurnDirection(q.wasPressedThisFrame, e.wasPressedThisFrame);
                _turnStarted = Time.timeAsDouble;
            }
            if (_turnKey == 0) return 0;

            bool held = q.isPressed || e.isPressed;
            bool reverse = (float)(Time.timeAsDouble - _turnStarted) >= _turnToReverseTime;
            if (held && !reverse) return 0;

            int step = _turnKey;
            _turnKey = 0;
            if (reverse) return step * 2;
            return q.wasReleasedThisFrame || e.wasReleasedThisFrame ? step : 0;
        }

        private static int TurnDirection(bool q, bool e)
        {
            int step = Axis(q, e);
            return GameOptions.InvertQE ? -step : step;
        }

        // 新しく押した方向だけを採用。完全に同じフレームなら A、D、W、S の順で優先。
        private static Vector2 ReadDirection(Keyboard k)
        {
            if (k.aKey.wasPressedThisFrame) return Vector2.left;
            if (k.dKey.wasPressedThisFrame) return Vector2.right;
            if (k.wKey.wasPressedThisFrame) return Vector2.up;
            if (k.sKey.wasPressedThisFrame) return Vector2.down;
            return Vector2.zero;
        }

        private int _readFrame = -1;
        private int _moveFrame = -1;
        private float _moveX;
        private bool _blockA;
        private bool _blockD;
        private bool _blockW, _blockSpace;
        private bool _wasDown;
        private bool _blockMouse;

        // ポーズ前からの長押しは継続し、停止中に始めた操作だけを解除まで抑止する。
        internal void TrackPause()
        {
            _turnKey = 0;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed) _blockMouse = false;
            else if (mouse.leftButton.wasPressedThisFrame) _blockMouse = true;

            var k = Keyboard.current;
            if (k != null) TrackKeys(k);
        }

        private void TrackKeys(Keyboard k)
        {
            _blockA = k.aKey.isPressed && (_blockA || k.aKey.wasPressedThisFrame);
            _blockD = k.dKey.isPressed && (_blockD || k.dKey.wasPressedThisFrame);
            _blockW = k.wKey.isPressed && (_blockW || k.wKey.wasPressedThisFrame);
            _blockSpace = k.spaceKey.isPressed && (_blockSpace || k.spaceKey.wasPressedThisFrame);
            _wasDown = (k.wKey.isPressed && !_blockW) || (k.spaceKey.isPressed && !_blockSpace);
        }

        /// <summary>今押している左ボタンを、一度離すまで射撃に使わない。</summary>
        internal void BlockRosary() => _blockMouse = Mouse.current != null && Mouse.current.leftButton.isPressed;

        /// <summary>場外復帰の直後。押しているA/Dはすぐ効かせ、ジャンプと射撃は押し直すまで止める。</summary>
        internal void ResumeAfterRecovery()
        {
            RequireRelease();
            _blockA = _blockD = false;
        }

        public void RequireRelease() => BlockHeldKeys(Keyboard.current);

        private void OnEnable()
        {
            // 同フレームでの再有効化でも、既に読んだ要求を再発行しない。
            _moveFrame = -1;
            BlockHeldKeys(Keyboard.current);
        }

        private void BlockHeldKeys(Keyboard keyboard)
        {
            _turnKey = 0;
            _blockA = keyboard != null && keyboard.aKey.isPressed;
            _blockD = keyboard != null && keyboard.dKey.isPressed;
            _blockW = keyboard != null && keyboard.wKey.isPressed;
            _blockSpace = keyboard != null && keyboard.spaceKey.isPressed;
            _wasDown = false;
            _blockMouse = Mouse.current != null && Mouse.current.leftButton.isPressed;
        }

        private static int Axis(bool negative, bool positive)
        {
            return (positive ? 1 : 0) - (negative ? 1 : 0);
        }
    }
}
