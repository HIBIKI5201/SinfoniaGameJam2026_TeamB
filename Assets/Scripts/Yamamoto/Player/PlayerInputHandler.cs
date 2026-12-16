using UnityEngine;
using UnityEngine.InputSystem;

namespace Yamamoto.Player
{
    /// <summary>1フレーム分の操作要求。何もない項目は0またはfalse。</summary>
    public readonly struct PlayerCommands
    {
        /// <summary>画面左が-1、右が+1。</summary>
        public float Horizontal { get; }
        public bool Jump { get; }
        /// <summary>空中での射撃要求。発射間隔と魂の消費は射撃側で判定する。</summary>
        public bool Shoot { get; }
        /// <summary>反時計回りが+1、時計回りが-1。単位は90度。</summary>
        public int QuarterTurns { get; }
        public bool ToggleEye { get; }
        /// <summary>神の目で指定した画面上の上下左右。未指定はゼロ。</summary>
        public Vector2 ScreenDirection { get; }

        internal PlayerCommands(float horizontal = 0f, bool jump = false, bool shoot = false,
            int quarterTurns = 0, bool toggleEye = false, Vector2 screenDirection = default)
        {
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
        /// <param name="eyeActive">神の目を使用中か。方向の受付に成功したら呼び出し側で即解除する。</param>
        /// <param name="rotating">重力を回転中か。</param>
        /// <returns>当フレームの要求。無効、二重読み取り、キーボードなしの場合は要求なし。</returns>
        public PlayerCommands Read(bool grounded, bool eyeActive, bool rotating)
        {
            if (!isActiveAndEnabled || _readFrame == Time.frameCount)
                return default;

            _readFrame = Time.frameCount;
            var keyboard = Keyboard.current;
            if (keyboard == null) return default;

            var a = keyboard.aKey;
            var d = keyboard.dKey;
            var w = keyboard.wKey;
            var s = keyboard.sKey;

            // Fを優先する。切替と方向指定、通常操作を同じフレームに実行しない。
            bool toggle = !rotating && keyboard.fKey.wasPressedThisFrame;
            if (eyeActive || toggle)
            {
                BlockHeldKeys(keyboard);
                if (toggle) return new PlayerCommands(toggleEye: true);

                // 反対方向を含め、同時に2方向以上を新しく押したら再指定を待つ。
                int count = 0;
                Vector2 direction = Vector2.zero;
                if (a.wasPressedThisFrame) { count++; direction = Vector2.left; }
                if (d.wasPressedThisFrame) { count++; direction = Vector2.right; }
                if (w.wasPressedThisFrame) { count++; direction = Vector2.up; }
                if (s.wasPressedThisFrame) { count++; direction = Vector2.down; }
                return count == 1 ? new PlayerCommands(screenDirection: direction) : default;
            }

            if (!a.isPressed || a.wasReleasedThisFrame) _blockA = false;
            if (!d.isPressed || d.wasReleasedThisFrame) _blockD = false;
            if (!w.isPressed || w.wasReleasedThisFrame) _blockW = false;

            // 解放フレームにはIsPressingが来ない。前フレームの横入力は流用しない。
            float move = _moveFrame == Time.frameCount ? _moveX : 0f;
            bool left = move < 0f && a.isPressed && !_blockA;
            bool right = move > 0f && d.isPressed && !_blockD;
            bool pressed = !_blockW && w.wasPressedThisFrame;
            bool held = !_blockW && w.isPressed;
            return new PlayerCommands(
                horizontal: Axis(left, right),
                jump: grounded && pressed,
                shoot: !grounded && (pressed || held),
                quarterTurns: rotating ? 0 : Axis(keyboard.eKey.wasPressedThisFrame, keyboard.qKey.wasPressedThisFrame));
        }

        private int _readFrame = -1;
        private int _moveFrame = -1;
        private float _moveX;
        private bool _blockA;
        private bool _blockD;
        private bool _blockW;

        private void OnEnable()
        {
            // 同フレームでの再有効化でも、既に読んだ要求を再発行しない。
            _moveFrame = -1;
            BlockHeldKeys(Keyboard.current);
        }

        private void BlockHeldKeys(Keyboard keyboard)
        {
            _blockA = keyboard != null && keyboard.aKey.isPressed;
            _blockD = keyboard != null && keyboard.dKey.isPressed;
            _blockW = keyboard != null && keyboard.wKey.isPressed;
        }

        private static int Axis(bool negative, bool positive)
        {
            return (positive ? 1 : 0) - (negative ? 1 : 0);
        }
    }
}
