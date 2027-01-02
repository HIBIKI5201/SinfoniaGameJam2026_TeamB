using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>
    /// unityroomへ出すWeb版を作る。設定が決まりと違うときは、作らずに止まる。
    /// ビルド対象は自動では切り替えない。Windows用の作業フォルダーで誤って押しても、何も変わらない。
    /// </summary>
    public static class WebBuild
    {
        private const string OutputOption = "-webOutput";

        [MenuItem("Cantera/unityroom用のWeb版を作る")]
        private static void BuildFromMenu()
        {
            string output = EditorUtility.SaveFolderPanel("出力先（プロジェクトの外の空のフォルダー）", "", "");
            if (!string.IsNullOrEmpty(output)) Build(output);
        }

        /// <summary>コマンドから作るとき用。-executeMethod Yamamoto.Integration.WebBuild.BuildFromCommand -webOutput 出力先</summary>
        public static void BuildFromCommand()
        {
            var arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, OutputOption);
            if (index < 0 || index + 1 >= arguments.Length) throw new ArgumentException(OutputOption + " で出力先を指定してください。");
            Build(arguments[index + 1]);
        }

        private static void Build(string output)
        {
            var problems = FindProblems();
            if (problems.Count > 0) throw new InvalidOperationException("Web版を作れません。\n" + string.Join("\n", problems));

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.WebGL,
                options = BuildOptions.None // Development Buildにしない
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Web版のビルドに失敗しました：" + report.summary.result);

            foreach (string file in Directory.GetFiles(Path.Combine(output, "Build")))
                Debug.Log($"{Path.GetFileName(file)}  {new FileInfo(file).Length / 1048576f:0.0} MB");
        }

        private static List<string> FindProblems()
        {
            var problems = new List<string>();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                problems.Add("ビルド対象がWebではありません。");
            if (PlayerSettings.WebGL.compressionFormat != WebGLCompressionFormat.Gzip)
                problems.Add("Compression FormatをGzipにしてください。");
            if (PlayerSettings.WebGL.decompressionFallback)
                problems.Add("Decompression Fallbackをオフにしてください。");
            if (PlayerSettings.defaultWebScreenWidth != 960 || PlayerSettings.defaultWebScreenHeight != 540)
                problems.Add("画面の大きさを960×540にしてください。");
            CheckAudio(problems);
            return problems;
        }

        // WebAudioImportの設定が、実際に取り込んだ音源に効いているかを確かめる。
        private static void CheckAudio(List<string> problems)
        {
            int music = 0, effects = 0;
            foreach (string path in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip.loadType == AudioClipLoadType.CompressedInMemory) music++;
                else if (clip.loadType == AudioClipLoadType.DecompressOnLoad) effects++;
                else problems.Add("音源がWeb向けに取り込まれていません：" + path);
            }
            Debug.Log($"Web向けの音源：曲 {music}、効果音 {effects}");
        }
    }
}
