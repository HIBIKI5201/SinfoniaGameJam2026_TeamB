using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練のSceneを名前で読み込む。
    /// Unityの中で試遊するときは、ビルド設定に入れていないSceneへも進める。
    /// </summary>
    internal static class TrialSceneLoader
    {
        internal static bool CanLoad(string scene) =>
            Application.CanStreamedLevelBeLoaded(scene) || EditorPath(scene) != null;

        internal static void Load(string scene)
        {
#if UNITY_EDITOR
            if (!Application.CanStreamedLevelBeLoaded(scene) && EditorPath(scene) != null)
            {
                EditorSceneManager.LoadSceneInPlayMode(EditorPath(scene), new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene);
        }

        // Unityの中だけで使う。同じ名前のSceneの場所を探す。なければnull。
        private static string EditorPath(string scene)
        {
#if UNITY_EDITOR
            foreach (string id in AssetDatabase.FindAssets(scene + " t:Scene"))
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == scene) return path;
            }
#endif
            return null;
        }
    }
}
