using UnityEngine;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

// ビルドにもコンポーネントの型だけを残し、検証入力はEditorに限定する。
public class SatoGameFlowDebug : MonoBehaviour
{
#if UNITY_EDITOR
    [Header("進行テスト（Editorのみ）")]
    [SerializeField, Tooltip("U 魂+100 / I 60秒進める / C クリア / G ゲームオーバー / H 被弾")]
    private bool enableTestInput = true;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private GameTimer gameTimer;
    [SerializeField] private SoulManager soulManager;
    [SerializeField] private LifeManager lifeManager;

    private void Update()
    {
        if (!enableTestInput || Time.timeScale == 0f || gameManager.CurrentState != GameState.Playing) return;
        var keys = Keyboard.current;
        if (keys == null) return;

        if (keys.cKey.wasPressedThisFrame) { gameManager.EndGame(true); return; }
        if (keys.gKey.wasPressedThisFrame) { gameManager.EndGame(false); return; }
        if (keys.uKey.wasPressedThisFrame) soulManager.AddSoul(100);
        if (keys.iKey.wasPressedThisFrame) gameTimer.Advance(60f);
        if (keys.hKey.wasPressedThisFrame) lifeManager.TakeDamage();
    }
#endif
}
