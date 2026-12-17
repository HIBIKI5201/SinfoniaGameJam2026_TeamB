using UnityEngine;
using UnityEngine.SceneManagement;

public class TitleManager : MonoBehaviour
{
    private bool isGameStarting = false;

    public void StartGame()
    {
        // すでに開始処理中なら何もしない
        if (isGameStarting) return;

        isGameStarting = true;

        // ノーマル本編へ移動
        SceneManager.LoadScene("GameScene");
    }
}
