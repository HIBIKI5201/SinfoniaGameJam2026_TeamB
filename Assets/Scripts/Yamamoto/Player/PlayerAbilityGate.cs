using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Yamamoto.Player
{
    /// <summary>段階的に解禁する能力。移動とジャンプは常に使える。</summary>
    [Flags]
    public enum PlayerAbility
    {
        None = 0,
        Rosary = 1,
        Boots = 2,
        Gravity = 4,
        DivineEye = 8,
        Route = 16,
        ReserveTurn = 32,
        All = Rosary | Boots | Gravity | DivineEye | Route | ReserveTurn
    }

    /// <summary>
    /// 解禁していない能力の入力だけを取り除く。試練のときだけプレイヤーに付ける。
    /// 本編には付かないので、本編の操作はこれまでどおり全部使える。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMovementInput))]
    public sealed class PlayerAbilityGate : MonoBehaviour
    {
        public PlayerAbility Allowed { get; set; } = PlayerAbility.All;

        /// <summary>まだ使えない能力の操作をしたとき。</summary>
        public event Action<PlayerAbility> Refused;

        public bool Allows(PlayerAbility ability) => (Allowed & ability) == ability;

        /// <summary>使えない能力の入力を消す。聖靴はジャンプと同じキーなので、FilterBootsで別に扱う。</summary>
        internal PlayerCommands Filter(PlayerCommands input, bool eyeActive)
        {
            if (!Allows(PlayerAbility.Rosary))
            {
                if (input.RosaryPressed) Refuse(PlayerAbility.Rosary);
                input = input.WithoutRosary();
            }
            if (input.QuarterTurns != 0)
            {
                // 神の目の中のQ/Eは「予約」、通常時は「すぐ回す」。
                var needed = eyeActive ? PlayerAbility.ReserveTurn : PlayerAbility.Gravity;
                if (!Allows(needed))
                {
                    Refuse(needed);
                    input = input.WithoutTurn();
                }
            }
            if (input.ScreenDirection != Vector2.zero && !Allows(PlayerAbility.Route))
            {
                Refuse(PlayerAbility.Route);
                input = input.WithoutRoute();
            }
            // 神の目は入力を読む前に止めてあるので、ここでは押したことだけを知らせる。
            var mouse = Mouse.current;
            if (!Allows(PlayerAbility.DivineEye) && mouse != null && mouse.rightButton.wasPressedThisFrame)
                Refuse(PlayerAbility.DivineEye);
            return input;
        }

        /// <param name="usedAsJump">この押下がジャンプ（先行入力を含む）に使われたか。</param>
        internal PlayerCommands FilterBoots(PlayerCommands input, bool usedAsJump)
        {
            if (Allows(PlayerAbility.Boots)) return input;
            if (input.BootsPressed && !usedAsJump) Refuse(PlayerAbility.Boots);
            return input.WithoutBoots();
        }

        private void Refuse(PlayerAbility ability) => Refused?.Invoke(ability);

        private void OnEnable() => GetComponent<PlayerMovementInput>().Gate = this;
        private void OnDisable() => GetComponent<PlayerMovementInput>().Gate = null;
    }
}
