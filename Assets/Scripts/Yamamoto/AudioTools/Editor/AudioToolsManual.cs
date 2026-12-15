using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Yamamoto.AudioTools.Editor
{
    /// <summary>
    ///     ゲーム側のInspectorへの割り当てと、保存済みグループを使うコードを案内する。
    /// </summary>
    internal sealed class AudioToolsManual : EditorWindow
    {
        private AudioGroup _group;
        private AudioGroup[] _groups = Array.Empty<AudioGroup>();
        private string[] _choices = Array.Empty<string>();
        private Vector2 _scroll;
        private bool _showSample;
        private bool _showDetails;

        private const string PLAYER_PREFAB_GUID = "eb66ae1d59a4d5e42800c55709b7bd9b";
        private const string SAMPLE_SE_GUID = "a85351a4107f4f95ac45ce0109dcf136";
        private const string GUIDE_GUID = "38bf7da7763f6cc4a8a44a7e800b5ece";

        /// <summary>
        ///     編集セッションから独立した説明画面を、付属の確認音の手順から開く。
        /// </summary>
        internal static void Open()
        {
            AudioToolsManual window = GetWindow<AudioToolsManual>(true, "トリセツ");
            window.minSize = new Vector2(420f, 395f);
            window._group = AssetDatabase.LoadAssetAtPath<AudioGroup>(AssetDatabase.GUIDToAssetPath(SAMPLE_SE_GUID));
            window._scroll = Vector2.zero;
            window._showSample = false;
            window._showDetails = false;
            Rect desktop = EditorGUIUtility.GetMainWindowPosition();
            float width = Mathf.Min(640f, desktop.width);
            float height = Mathf.Min(530f, desktop.height);
            window.position = new Rect(desktop.center.x - width / 2, desktop.center.y - height / 2, width, height);
            window.Focus();
        }

        private void OnEnable() => RefreshGroups();

        private void OnProjectChange()
        {
            RefreshGroups();
            Repaint();
        }

        private void OnInspectorUpdate()
        {
            if (_showSample) Repaint();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            using (new EditorGUILayout.VerticalScope(new GUIStyle { padding = new RectOffset(14, 14, 9, 10) }))
            {
                bool bgm = _group != null && _group.Category == AudioGroup.Kind.Bgm;
                string slot = bgm ? "BGM" : "効果音";
                string field = bgm ? "_bgm" : "_se";
                GUILayout.Label(bgm ? "保存したBGMを流す" : slot + "を1回鳴らす", EditorStyles.boldLabel);
                DrawPlacement();
                DrawAssignment(slot, field);
                DrawCall(bgm, field);

                EditorGUILayout.Space(5);
                _showSample = EditorGUILayout.Foldout(_showSample, "専用SceneでSE・BGM切替を試す", true);
                if (_showSample) DrawSample();
                _showDetails = EditorGUILayout.Foldout(_showDetails, "出力・音量・停止・Scene遷移・独自asmdef", true);
                if (_showDetails) DrawDetails();
            }

            EditorGUILayout.EndScrollView();
        }

        /// <summary>
        ///     保存された設定だけを一覧にする。編集中の下書きには触れない。
        /// </summary>
        private void RefreshGroups()
        {
            _groups = AssetDatabase.FindAssets("t:AudioGroup", new[] { AudioGroupDocument.Data.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal)
                .Prepend(AssetDatabase.GUIDToAssetPath(SAMPLE_SE_GUID)).Distinct(StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<AudioGroup>).Where(group => group != null).ToArray();
            _choices = new[] { "保存済みグループを選択" }.Concat(_groups.Select(group => group.name)).ToArray();
        }

        /// <summary>
        ///     Sceneに置く再生部品のProject上の場所を示す。
        /// </summary>
        private static void DrawPlacement()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("① 再生部品を置く", EditorStyles.boldLabel);
                GUILayout.Label("音を指示するSceneのHierarchyに GroupAudioPlayer.prefab を1個置きます。BGM・SEは分離設定済みです。", EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("再生用PrefabをProjectで表示")) PingAsset(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(PLAYER_PREFAB_GUID)));
            }
        }

        /// <summary>
        ///     コードを貼る位置と、ドラッグ元からInspectorの欄への対応を示す。
        /// </summary>
        private void DrawAssignment(string slot, string field)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("② Inspectorに割り当てる", EditorStyles.boldLabel);
                int index = Array.IndexOf(_groups, _group) + 1;
                int next = EditorGUILayout.Popup("使うグループ", index, _choices);
                if (next != index)
                {
                    _group = next == 0 ? null : _groups[next - 1];
                    GUIUtility.ExitGUI();
                }

                string declarations = "[Header(\"再生部品\"), SerializeField] private GroupAudioPlayer _audioPlayer;\n" +
                    $"[Header(\"{slot}\"), SerializeField] private AudioGroup {field};";
                GUILayout.Label("自分のスクリプトの先頭に追加（using UnityEngine; も必要）", EditorStyles.miniLabel);
                GUILayout.Label("using Yamamoto.AudioTools;", EditorStyles.label);
                GUILayout.Label("MonoBehaviourクラス内の、メソッドの外に貼り付け", EditorStyles.miniLabel);
                GUILayout.Label(declarations, EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("フィールド宣言をコピー")) Copy(declarations);
                GUILayout.Label("コンパイル後、自分のコンポーネントのInspectorへドラッグ", EditorStyles.miniBoldLabel);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label("Hierarchy　 GroupAudioPlayer　→　再生部品 ／ Audio Player", EditorStyles.wordWrappedLabel);
                    GUILayout.Label($"Project　　 {(_group != null ? _group.name + ".asset" : "保存したグループAsset")}　→　{slot} ／ {ObjectNames.NicifyVariableName(field)}", EditorStyles.wordWrappedLabel);
                }

                using (new EditorGUI.DisabledScope(_group == null))
                {
                    if (GUILayout.Button("グループAssetをProjectで表示")) PingAsset(_group);
                }

                if (_group == null) EditorGUILayout.HelpBox("使うグループを選択してください。", MessageType.Info);
                else if (_group.Count == 0) EditorGUILayout.HelpBox("このグループには音源が登録されていません", MessageType.Warning);
            }
        }

        /// <summary>
        ///     選択した種類に合う呼び出しを、フィールド宣言と同じ変数名で渡す。
        /// </summary>
        private void DrawCall(bool bgm, string field)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("③ 音を鳴らす", EditorStyles.boldLabel);
                string when = bgm ? "ステージ開始など" : "効果音を鳴らす処理が成立した箇所";
                GUILayout.Label(when + "に貼り付けます。保存した音源・音量・再生方式が使われます。", EditorStyles.wordWrappedLabel);
                string call = bgm ? $"_audioPlayer.PlayBgm({field}, loop: true);" : $"_audioPlayer.PlaySe({field});";
                GUILayout.Label(call);
                if (GUILayout.Button("再生の1行をコピー")) Copy(call);
            }
        }

        /// <summary>
        ///     クリップボードへ表示中のコードをコピーする。
        /// </summary>
        private void Copy(string code)
        {
            EditorGUIUtility.systemCopyBuffer = code;
            ShowNotification(new GUIContent("コピーしました"));
        }

        /// <summary>
        ///     Inspectorの選択を保ちながらProject上でAssetを示す。
        /// </summary>
        private static void PingAsset(UnityEngine.Object asset)
        {
            if (asset == null) return;
            EditorUtility.FocusProjectWindow();
            EditorGUIUtility.PingObject(asset);
        }

        /// <summary>
        ///     調整画面を閉じている場合も、最後に表示した試聴音量を実演の最初の音から適用する
        /// </summary>
        internal static void PlaySample(GroupAudioPlayer player, Action play)
        {
            player.SetMonitorLevel(AudioToolsWindow.PreviewLevel);
            play();
        }

        /// <summary>
        ///     専用Sceneに割り当てたサンプルを通常の公開APIで操作する。
        /// </summary>
        private static void DrawSample()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("専用SceneもBGMとSEを分けて出力します。探索（220 Hz）を鳴らし、追跡（440 Hz）への切替を選びます。", EditorStyles.wordWrappedLabel);
                GroupAudioPlayer player = AudioToolsTransport.Player();
                if (player == null || !player.TryGetComponent(out AudioPreviewExample example))
                {
                    using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                    {
                        if (GUILayout.Button("専用Sceneで試聴開始")) AudioToolsWindow.BeginPreview();
                    }

                    if (EditorApplication.isPlaying) EditorGUILayout.HelpBox("現在のPlayを終了してから専用Sceneで試せます。", MessageType.Info);
                    return;
                }

                if (GUILayout.Button("確認音でSEを1回鳴らす")) PlaySample(player, example.PlayInhale);
                if (GUILayout.Button("探索BGMを再生（220 Hz）")) PlaySample(player, example.PlayExplore);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("即時切替")) PlaySample(player, example.SwitchToChase);
                    if (GUILayout.Button("順次フェード（2秒）")) PlaySample(player, example.FadeToChase);
                    if (GUILayout.Button("クロスフェード（2秒）")) PlaySample(player, example.CrossfadeToChase);
                }

                GUILayout.Label("現在の曲　" + (player.CurrentMusic != null ? player.CurrentMusic.name : "停止中"));
                if (GUILayout.Button("停止")) example.StopAudio();
            }
        }

        /// <summary>
        ///     出力設定やScene遷移、アセンブリ参照についてゲーム担当者を案内する
        /// </summary>
        private static void DrawDetails()
        {
            GUILayout.Label("すべてのSceneで同じ出力設定を使います。標準は Output = Master、Bgm Output = BGM、Se Output = SE です。", EditorStyles.wordWrappedLabel);
            GUILayout.Label("共通出力に戻すには、Playを終了し、Output は Master のまま Bgm Output と Se Output を両方とも空にします。", EditorStyles.wordWrappedLabel);
            GUILayout.Label("個別音量は音源ごとに保存します。試聴時の全体音量は試聴中のBGMとSEをまとめて調整します。Mixerでは種類ごとに調整できます。Master は補正用の +20 dB のままにします。", EditorStyles.wordWrappedLabel);
            GUILayout.Label("StopBgm() はBGMを即時停止。StopSe(group) は指定グループ、StopSe() は全SEを停止します。", EditorStyles.wordWrappedLabel);
            GUILayout.Label("BGMは次のSceneでも続きます。次のSceneから再生・切替を指示するときは、そのSceneに置いた再生部品を使います。直接PlayするSceneにもPrefabと開始処理、有効なAudioListenerを用意します。", EditorStyles.wordWrappedLabel);
            GUILayout.Label("独自asmdefでは呼び出し側のAssembly Definition Referencesに Yamamoto.AudioTools を追加します。", EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("詳しいAPI例をGuide.mdで開く"))
            {
                AssetDatabase.OpenAsset(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(GUIDE_GUID)));
            }
        }
    }
}
