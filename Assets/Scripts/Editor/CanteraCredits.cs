using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEngine;

namespace Yamamoto.Integration
{
    // 素材のある開発環境と共有環境で同じビルド先を使っても、古い書体を残さない。
    internal static class CanteraCredits
    {
        private static readonly string[] Notices =
            { "ThirdPartyNotices.txt", "UnityNotices.txt", "MusyngKite_Notice.txt" };

        [PostProcessBuild]
        private static void Copy(BuildTarget target, string executable)
        {
            if (target != BuildTarget.StandaloneWindows64) return;
            var source = Path.Combine(Application.dataPath, "AssetStoreTools/CanteraUI/Submission");
            var folder = Path.GetDirectoryName(executable);
            var fonts = Path.Combine(source, "Fonts");
            var output = Path.Combine(folder, "Fonts");
            if (string.Equals(Path.GetFullPath(output), Path.GetFullPath(fonts),
                System.StringComparison.OrdinalIgnoreCase)) return;

            Directory.CreateDirectory(output);
            // 契約書や出典は使用しない書体の分も原文のまま残す。
            if (Directory.Exists(fonts))
                foreach (string path in Directory.GetFiles(fonts, "*.txt"))
                    File.Copy(path, Path.Combine(output, Path.GetFileName(path)), true);

            // 派生書体は、原版に戻すためのIPAexと案内を揃えて配布する。
            bool ipa = File.Exists(Path.Combine(fonts, "IPA_Font_License_Agreement_v1.0.txt")) &&
                       File.Exists(Path.Combine(fonts, "ipaexm.ttf"));
            bool normal = ipa && File.Exists(Path.Combine(fonts, "UtsukushiFONT.otf")) &&
                          File.Exists(Path.Combine(fonts, "FontGuide.txt"));
            CopyFont(fonts, output, "ipaexm.ttf", ipa);
            CopyFont(fonts, output, "UtsukushiFONT.otf", normal);

            // ゲーム内のライセンス画面と同じ、ソフトウェア・Unity関連・楽器音源の著作権とライセンスの通知。
            foreach (string name in Notices) CopyNotice(name, folder, name);
            // エンジン本体の通知は、このビルドの方式（MonoかIL2CPP）に合うものだけを入れる。
            bool il2cpp = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) == ScriptingImplementation.IL2CPP;
            CopyNotice("UnityPlayerNotices-Windows-" + (il2cpp ? "IL2CPP" : "Mono") + ".txt", folder, "UnityPlayerNotices.txt");

            var credits = Path.Combine(source, "Credits.txt");
            var dest = Path.Combine(folder, "Credits.txt");
            if (File.Exists(credits)) File.Copy(credits, dest, true);
            if (normal) return;

            // 元のクレジットを省略せず、このビルドで有効な案内を先に示す。
            string note = (ipa ? "このビルドの本文にはIPAex明朝を使用します。" :
                "このビルドの本文にはゲーム内蔵のNoto Sans JPを使用します。") +
                " 書体の切り替えやWindowsへのインストールは不要です。\n" +
                "以下は提出版の資料です。このビルドに含まれない素材と、適用されない切り替え手順も記載しています。\n\n";
            if (File.Exists(credits)) File.WriteAllText(dest, note + File.ReadAllText(credits));
            var guide = Path.Combine(fonts, "FontGuide.txt");
            File.WriteAllText(Path.Combine(output, "FontGuide.txt"), note +
                (File.Exists(guide) ? File.ReadAllText(guide) : string.Empty));
        }

        private static void CopyNotice(string name, string folder, string outputName)
        {
            var notices = Path.Combine(Application.dataPath, "Resources", name);
            if (File.Exists(notices)) File.Copy(notices, Path.Combine(folder, outputName), true);
            else Debug.LogError("ライセンスの通知が見つかりません：" + notices);
        }

        private static void CopyFont(string source, string output, string name, bool include)
        {
            string dest = Path.Combine(output, name);
            if (include) File.Copy(Path.Combine(source, name), dest, true);
            // この処理で出力する2ファイルだけを対象とする。
            else if (File.Exists(dest)) File.Delete(dest);
        }
    }
}
