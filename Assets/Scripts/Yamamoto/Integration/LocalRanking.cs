using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yamamoto.Integration
{
    /// <summary>全難易度共通。登録順は同順位の並び順として保持する。</summary>
    public static class LocalRanking
    {
        // 前の版の記録は読むだけにして、書き換えない。前の版で遊び直しても壊れないようにするため。
        private const string Key = "Cantera.Ranking.v2", OldKey = "Cantera.Ranking.v1";
        private const int Limit = 5;

        [Serializable]
        public class Entry
        {
            public int Score;
            public Difficulty Difficulty;
            public bool IsClear;
            /// <summary>ボスを討伐したか。</summary>
            public bool IsBossSlain;
        }

        // ボス戦がなかった頃の形式。
        [Serializable]
        private class OldEntry
        {
            public int Score;
            public Difficulty Difficulty;
            public bool IsClear;
        }

        [Serializable]
        private class OldBoard
        {
            public List<OldEntry> Entries;
        }

        [Serializable]
        private class Board
        {
            public List<Entry> Entries;
        }

        private static bool Valid(Entry entry) =>
            entry != null && entry.Score >= 0 && entry.Score <= ScoreManager.MaxScore &&
            (uint)entry.Difficulty <= (uint)Difficulty.Hard;

        private static bool Higher(Entry a, Entry b)
        {
            if (a.Score != b.Score) return a.Score > b.Score;
            if (a.IsBossSlain != b.IsBossSlain) return a.IsBossSlain;
            if (a.IsClear != b.IsClear) return a.IsClear;
            return a.Difficulty > b.Difficulty;
        }

        /// <summary>未登録・破損時は空欄を返し、次回の正式な記録で復旧する。</summary>
        public static List<Entry> Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            string oldJson = PlayerPrefs.GetString(OldKey, "");
            if (string.IsNullOrEmpty(json) && string.IsNullOrEmpty(oldJson)) return new List<Entry>();
            try
            {
                var entries = string.IsNullOrEmpty(json) ? ReadOld(oldJson) : Read(json);
                if (entries == null || entries.Count > Limit) return new List<Entry>();
                for (int i = 0; i < entries.Count; i++)
                {
                    if (!Valid(entries[i]) || (i > 0 && Higher(entries[i], entries[i - 1])))
                        return new List<Entry>();
                }
                return entries;
            }
            catch (ArgumentException)
            {
                return new List<Entry>();
            }
        }

        // 欠落項目を0点・EASYとして読み込まないよう、保存形式も照合する。合わなければnull。
        private static List<Entry> Read(string json)
        {
            var board = JsonUtility.FromJson<Board>(json);
            return JsonUtility.ToJson(board) == json ? board.Entries : null;
        }

        // 前の版の記録を引き継ぐ。ボスの討伐はまだなかったので、印は付かない。
        private static List<Entry> ReadOld(string json)
        {
            var board = JsonUtility.FromJson<OldBoard>(json);
            if (board?.Entries == null || JsonUtility.ToJson(board) != json) return null;
            var entries = new List<Entry>();
            foreach (var old in board.Entries)
                entries.Add(new Entry { Score = old.Score, Difficulty = old.Difficulty, IsClear = old.IsClear });
            return entries;
        }

        /// <summary>1～5位を返す。圏外は0。同点での順位変動は自己最高更新に含めない。</summary>
        public static int Register(int score, Difficulty difficulty, bool isClear, bool isBossSlain, out bool isNewRecord)
        {
            isNewRecord = false;
            var record = new Entry { Score = score, Difficulty = difficulty, IsClear = isClear, IsBossSlain = isBossSlain };
            if (!Valid(record)) return 0;

            var entries = Load();
            bool best = entries.Count == 0 || score > entries[0].Score;
            int index = 0;
            while (index < entries.Count && !Higher(record, entries[index])) index++;
            if (index == Limit) return 0;

            entries.Insert(index, record);
            if (entries.Count > Limit) entries.RemoveAt(Limit);
            try
            {
                PlayerPrefs.SetString(Key, JsonUtility.ToJson(new Board { Entries = entries }));
                PlayerPrefs.Save();
            }
            catch (PlayerPrefsException)
            {
                Debug.LogWarning("スコアランキングを保存できませんでした。");
                return 0;
            }
            isNewRecord = best;
            return index + 1;
        }
    }
}
