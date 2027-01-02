using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>
    /// 本編のボス戦に入ったことがあるか。全難易度で共通。入るまでは、画面にボスの存在を出さない。
    /// 試練、ランキング、音量とは別の名前で保存するので、それらには触れない。
    /// </summary>
    public static class BossDiscovery
    {
        /// <summary>保存先の名前。検証で控えを取るときにも使う。</summary>
        public const string Key = "Cantera.BossMet.v1";

        public static bool IsMet => PlayerPrefs.GetInt(Key, 0) != 0;

        /// <summary>本編のボス戦に入った。倒さなくても、撤退しても残る。</summary>
        public static void MarkMet()
        {
            if (IsMet) return;
            try
            {
                PlayerPrefs.SetInt(Key, 1);
                PlayerPrefs.Save(); // Web版でも、ここでブラウザーへの保存を頼む
            }
            catch (PlayerPrefsException)
            {
                Debug.LogWarning("ボス戦に入った記録を保存できませんでした。");
            }
        }
    }
}
