using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Yamamoto.Integration
{
    [CustomEditor(typeof(MockGameBootstrap))]
    public sealed class MockInspector : Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            var game = (MockGameBootstrap)target;
            if (Application.isPlaying && game.Ready)
            {
                EditorGUILayout.HelpBox(game.ReadStats(), MessageType.Info);
                using (new EditorGUI.DisabledScope(!game.CanTest))
                {
                    if (GUILayout.Button("次の契約まで進める")) game.SkipToContract();
                    if (GUILayout.Button("強制被弾（ライフを1減らす）")) game.Hit();
                    if (GUILayout.Button("無敵固定を切り替え")) game.ToggleProtection();
                }
                if (GUILayout.Button("マップ再生成（最初から）"))
                    SceneManager.LoadScene(game.gameObject.scene.name);
            }
            DrawDefaultInspector();
        }
    }
}
