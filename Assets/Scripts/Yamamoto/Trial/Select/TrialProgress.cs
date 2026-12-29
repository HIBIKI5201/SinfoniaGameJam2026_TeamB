using System;
using UnityEngine;

namespace Yamamoto.Trial
{
    /// <summary>
    /// 試練の記録。どこまで着いたか、クリアしたか、小言を聞いたかを試練ごとに残す。
    /// ランキングや音量とは別の名前で保存するので、それらには触れない。
    /// </summary>
    public static class TrialProgress
    {
        public const int StageCount = 8;
        /// <summary>保存先の名前。検証で控えを取るときにも使う。</summary>
        public const string Key = "Cantera.Trial.v1";

        [Serializable]
        private class Data
        {
            public int Reached;
            public bool[] Cleared = new bool[StageCount];
            public bool[] Scolded = new bool[StageCount];
        }

        private static Data _data;

        /// <summary>選べる試練の番号の上限。まだ始めていなければ0。</summary>
        public static int Reached => Current.Reached;
        public static bool IsCleared(int stage) => Current.Cleared[stage - 1];
        public static bool IsScolded(int stage) => Current.Scolded[stage - 1];

        private static Data Current => _data ??= Load();

        // Domain Reload 無効でも、再生のたびに保存値から読み直す。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => _data = null;

        /// <summary>試練を始めた。</summary>
        public static void MarkStarted(int stage)
        {
            if (stage <= Current.Reached) return;
            Current.Reached = stage;
            Save();
        }

        /// <summary>試練をクリアした。次の試練も選べるようになる。</summary>
        public static void MarkCleared(int stage)
        {
            Current.Cleared[stage - 1] = true;
            Current.Reached = Mathf.Max(Current.Reached, Mathf.Min(stage + 1, StageCount));
            Save();
        }

        /// <summary>初回失敗の小言を聞いた。</summary>
        public static void MarkScolded(int stage)
        {
            if (Current.Scolded[stage - 1]) return;
            Current.Scolded[stage - 1] = true;
            Save();
        }

        // 未保存や壊れた記録は、最初からとして扱う。次に保存するまで元の値は消さない。
        private static Data Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new Data();
            try
            {
                var data = JsonUtility.FromJson<Data>(json);
                if (data != null && data.Reached >= 0 && data.Reached <= StageCount &&
                    data.Cleared?.Length == StageCount && data.Scolded?.Length == StageCount) return data;
            }
            catch (ArgumentException)
            {
                // 下の警告へ進む。
            }
            Debug.LogWarning("試練の記録を読めないため、最初から始めます。");
            return new Data();
        }

        private static void Save()
        {
            try
            {
                PlayerPrefs.SetString(Key, JsonUtility.ToJson(_data));
                PlayerPrefs.Save();
            }
            catch (PlayerPrefsException)
            {
                Debug.LogWarning("試練の記録を保存できませんでした。");
            }
        }
    }
}
