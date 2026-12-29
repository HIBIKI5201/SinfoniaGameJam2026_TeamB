using UnityEngine;
using UnityEngine.UI;
using Yamamoto.Trial;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 試練を一度も始めていない人へ、最初の「ゲーム開始」で一度だけ出す案内。
    /// 画面は Resources/TrialAdvice.prefab。開閉と移動先はTitleManagerが決める。
    /// </summary>
    public sealed class TrialAdvice : MonoBehaviour
    {
        /// <summary>選択済みかどうかの保存先。</summary>
        public const string Key = "Cantera.TrialAdvice";

        [SerializeField, Tooltip("試練を受ける")] private Button _accept;
        [SerializeField, Tooltip("このまま始める")] private Button _skip;

        public Button Accept => _accept;
        public Button Skip => _skip;

        /// <summary>試練の記録がなく、まだどちらも選んでいなければtrue。</summary>
        public static bool IsNeeded => TrialProgress.Reached == 0 && PlayerPrefs.GetInt(Key, 0) == 0;

        /// <summary>どちらかを選んだ。次に起動したときも案内しない。</summary>
        public static void MarkAnswered()
        {
            PlayerPrefs.SetInt(Key, 1);
            PlayerPrefs.Save();
        }
    }
}
