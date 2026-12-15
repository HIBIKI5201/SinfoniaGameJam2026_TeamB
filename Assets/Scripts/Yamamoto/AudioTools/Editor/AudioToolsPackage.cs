using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Yamamoto.AudioTools.Editor
{
    /// <summary>
    ///     ゲーム固有の音源や設定を含めず、汎用ツールだけを書き出す。
    /// </summary>
    internal static class AudioToolsPackage
    {
        private static readonly string[] EXPORT_FILES =
        {
            "Data/AudioToolsGain.mixer",
            "Docs/Audition.png",
            "Docs/BgmTransition.png",
            "Docs/ChangeKind.png",
            "Docs/Compare.png",
            "Docs/CreateGroup.png",
            "Docs/DeleteGroup.png",
            "Docs/DuplicateGroup.png",
            "Docs/EditGroup.png",
            "Docs/Guide.md",
            "Docs/ManualStart.jpg",
            "Docs/RenameGroup.png",
            "Docs/SaveReview.png",
            "Docs/Start.png",
            "Editor/AudioCandidatePanel.cs",
            "Editor/AudioGroupDocument.cs",
            "Editor/AudioGroupDraft.cs",
            "Editor/AudioGroupInspector.cs",
            "Editor/AudioGroupReferences.cs",
            "Editor/AudioToolsManual.cs",
            "Editor/AudioToolsPackage.cs",
            "Editor/AudioToolsTransport.cs",
            "Editor/AudioToolsWindow.Audition.cs",
            "Editor/AudioToolsWindow.Create.cs",
            "Editor/AudioToolsWindow.Groups.cs",
            "Editor/AudioToolsWindow.Save.cs",
            "Editor/AudioToolsWindow.cs",
            "Editor/Yamamoto.AudioTools.Editor.asmdef",
            "Preview/AudioPreviewExample.cs",
            "Preview/SampleChase.asset",
            "Preview/SampleExplore.asset",
            "Preview/SampleInhale.asset",
            "Preview/Tone220.wav",
            "Preview/Tone440.wav",
            "Runtime/AudioGroup.cs",
            "Runtime/GroupAudioPlayer.cs",
            "Runtime/GroupAudioPlayer.prefab",
            "Runtime/GroupPlayback.cs",
            "Scenes/AudioPreview.unity",
            "Scenes/AudioPreviewNext.unity",
            "Yamamoto.AudioTools.asmdef",
        };

        /// <summary>
        ///     収録対象と参照を検査し、指定先へUnityパッケージを書き出す。
        /// </summary>
        [MenuItem("Tools/Yamamoto/BGM・SE 調整ツールを書き出す")]
        private static void Export()
        {
            string root = AudioGroupDocument.Root;
            if (string.IsNullOrEmpty(root))
            {
                Debug.LogError($"[{nameof(AudioToolsPackage)}] ツールのフォルダーが見つかりません。");
                return;
            }

            string[] paths = EXPORT_FILES.Select(path => root + "/" + path).ToArray();
            string[] missing = paths.Where(path => AssetDatabase.LoadMainAssetAtPath(path) == null).ToArray();
            if (missing.Length > 0)
            {
                Debug.LogError($"[{nameof(AudioToolsPackage)}] 収録するファイルが見つかりません。\n" +
                    string.Join("\n", missing));
                return;
            }

            string[] outside = AssetDatabase.GetDependencies(paths, true)
                .Where(path => (path.StartsWith("Assets/", StringComparison.Ordinal) ||
                    path.StartsWith("Packages/", StringComparison.Ordinal)) &&
                    !paths.Contains(path, StringComparer.Ordinal)).ToArray();
            if (outside.Length > 0)
            {
                Debug.LogError($"[{nameof(AudioToolsPackage)}] 収録対象外への参照があるため書き出せません。\n" +
                    string.Join("\n", outside));
                return;
            }

            string destination = EditorUtility.SaveFilePanel("BGM・SE 調整ツールを書き出す",
                "", "Yamamoto.AudioTools", "unitypackage");
            if (string.IsNullOrEmpty(destination)) return;

            // 依存ファイルを暗黙に追加すると、ゲーム固有素材が混入する。
            AssetDatabase.ExportPackage(paths, destination, ExportPackageOptions.Default);
            Debug.Log($"[{nameof(AudioToolsPackage)}] パッケージを書き出しました。 {destination}");
        }
    }
}
