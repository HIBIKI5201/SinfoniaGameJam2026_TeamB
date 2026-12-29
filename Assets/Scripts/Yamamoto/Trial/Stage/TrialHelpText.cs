using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using Yamamoto.Player;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練の操作説明の文章。開くたびに、今の試練に合わせて並べ直す。
    /// 上から「課題」「この試練で使う操作」「ほかの操作」「まだ使えない操作」の順。
    /// 使えるかどうかは TrialStage の abilities で決まるので、ここに別の表は持たない。
    /// </summary>
    public sealed class TrialHelpText : MonoBehaviour
    {
        [SerializeField] private TrialSession _session;
        [SerializeField] private TMP_Text _text;

        /// <summary>操作1つ分の説明。</summary>
        private sealed class Operation
        {
            public readonly string Name, Keys;
            /// <summary>必要な能力。Noneなら始めから使える。</summary>
            public readonly PlayerAbility Ability;
            /// <summary>この操作を練習する試練の番号。</summary>
            public readonly int[] Stages;

            public Operation(string name, string keys, PlayerAbility ability, params int[] stages)
            {
                Name = name;
                Keys = keys;
                Ability = ability;
                Stages = stages;
            }
        }

        private static readonly Operation[] Operations =
        {
            new Operation("宝箱を開ける", "地面を歩いて触れる", PlayerAbility.None, 7, 8),
            new Operation("移動", "A ・ D", PlayerAbility.None, 1, 2, 8),
            new Operation("ジャンプ", "W または Space", PlayerAbility.None, 1, 2, 8),
            new Operation("射撃", "マウスで狙い、左クリック", PlayerAbility.Rosary, 3, 7, 8),
            new Operation("聖靴", "空中で W または Space を長押し", PlayerAbility.Boots, 4, 7, 8),
            new Operation("重力変更", "Q ・ E（長押しで180度）", PlayerAbility.Gravity, 5, 8),
            new Operation("神の目", "マウスの右ボタンを長押し", PlayerAbility.DivineEye, 6, 8),
            new Operation("灯の進路", "神の目の中で W ・ A ・ S ・ D", PlayerAbility.Route, 6, 8),
            new Operation("重力変更の予約", "神の目の中で Q ・ E", PlayerAbility.ReserveTurn, 6, 8)
        };

        // 操作説明の画面が表示されるたびに呼ばれる。
        private void OnEnable()
        {
            if (_session.Stage != null) _text.text = Write(_session.Stage);
        }

        private static string Write(TrialStage stage)
        {
            var now = new StringBuilder();
            var others = new StringBuilder();
            var locked = new List<string>();
            foreach (var operation in Operations)
            {
                bool usable = (stage.abilities & operation.Ability) == operation.Ability;
                if (!usable) locked.Add(operation.Name);
                else if (System.Array.IndexOf(operation.Stages, stage.number) >= 0) AddLine(now, operation.Name, operation.Keys);
                // 宝箱は第7で初めて出てくるので、それまでは載せない。
                else if (operation.Stages[0] != 7) AddLine(others, operation.Name, operation.Keys);
            }
            AddLine(others, "会話を進める", "クリック ・ Space など");
            AddLine(others, "会話を飛ばす", "Tab または右上のボタン");
            AddLine(others, "ポーズ", "Esc");

            string text = $"{Heading("課題")}　{Task(stage)}\n{Gap}{Heading("この試練で使う操作")}\n{now}{Gap}{Heading("ほかの操作")}\n{others}";
            // 名前だけを出し、使い方は解禁されてから見せる。
            if (locked.Count > 0) text += $"{Gap}<color=#9A9AA8>まだ使えない操作\n<indent=3%>{string.Join("、", locked)}</indent></color>";
            return text;
        }

        /// <summary>本編の操作説明。能力の制限がないので、全部の操作を並べる。</summary>
        public static string WriteAll(int contracts, int quota)
        {
            var lines = new StringBuilder();
            foreach (var operation in Operations) AddLine(lines, operation.Name, operation.Keys);
            AddLine(lines, "ポーズ", "Esc");
            return $"{Heading("目的")}　刻限ごとに{quota:#,0}ソウルを納め、契約を{contracts}回果たす\n{Gap}{Heading("操作")}\n{lines}";
        }

        private const string Gap = "<size=40%>\n</size>";

        private static string Heading(string title) => $"<color=#F2C879>{title}</color>";

        private static void AddLine(StringBuilder lines, string name, string keys) =>
            lines.Append("<indent=3%>").Append(name).Append("<pos=36%>").Append(keys).Append("</indent>\n");

        private static string Task(TrialStage stage)
        {
            switch (stage.number)
            {
                case 1: return "先に見える灯りを目指して進む";
                case 2: return "灯りの範囲から離れずに進む";
                case 3: return "敵をすべて倒し、魂を灯りへ導く";
                case 4: return "聖靴の反動で、高い足場に上がる";
                case 5: return "重力を変えながら、灯りを追って進む";
                case 6: return "神の目で道を選び、灯りを導く";
                case 7: return $"魂を回収し、所持{stage.quota}以上で刻限を迎える";
                default: return $"{stage.contractSeconds}秒後の刻限に、所持{stage.quota}以上で契約を果たす";
            }
        }
    }
}
