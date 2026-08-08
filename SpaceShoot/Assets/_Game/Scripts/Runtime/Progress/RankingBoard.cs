using System;
using System.Collections.Generic;
using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ローカルのハイスコアとランキング(上位5件)。
    /// 通常モードとチャレンジモードでベストを別枠に保存する。
    /// </summary>
    public sealed class RankingBoard
    {
        private readonly IKeyValueStore _store;

        public RankingBoard(IKeyValueStore store)
        {
            _store = store ?? new MemoryStore();
        }

        private static string BestKey(GameMode mode)
            => mode == GameMode.Challenge ? Tuning.KeyStorageChallengeBest : Tuning.KeyStorageBest;

        public int GetBest(GameMode mode)
        {
            return ParseInt(_store.GetString(BestKey(mode), "0"), 0);
        }

        /// <summary>ベストを更新できたら true。</summary>
        public bool TrySetBest(GameMode mode, int score)
        {
            if (score <= 0) return false;
            int best = GetBest(mode);
            if (score <= best) return false;
            _store.SetString(BestKey(mode), score.ToString());
            return true;
        }

        /// <summary>ランキング(降順・最大5件)。</summary>
        public List<int> GetRanking()
        {
            var raw = _store.GetString(Tuning.KeyStorageRanking, "");
            var list = new List<int>();
            if (string.IsNullOrEmpty(raw)) return list;

            foreach (var part in raw.Split(','))
            {
                if (int.TryParse(part, out int v)) list.Add(v);
            }
            list.Sort((a, b) => b.CompareTo(a));
            if (list.Count > Tuning.RankingSize) list.RemoveRange(Tuning.RankingSize, list.Count - Tuning.RankingSize);
            return list;
        }

        /// <summary>スコアを追加し、更新後のランキングを返す(通常モードのみ記録する想定)。</summary>
        public List<int> SubmitScore(int score)
        {
            var list = GetRanking();
            list.Add(score);
            list.Sort((a, b) => b.CompareTo(a));
            if (list.Count > Tuning.RankingSize) list.RemoveRange(Tuning.RankingSize, list.Count - Tuning.RankingSize);
            _store.SetString(Tuning.KeyStorageRanking, string.Join(",", list.ConvertAll(v => v.ToString()).ToArray()));
            return list;
        }

        /// <summary>タイトルで選ぶ開始レベル(1 / 3 / 5)。</summary>
        public int GetStartLevel()
        {
            int v = ParseInt(_store.GetString(Tuning.KeyStorageStartLevel, "1"), 1);
            return IsValidStartLevel(v) ? v : 1;
        }

        public void SetStartLevel(int level)
        {
            if (!IsValidStartLevel(level)) level = 1;
            _store.SetString(Tuning.KeyStorageStartLevel, level.ToString());
        }

        public static readonly int[] StartLevelOptions = { 1, 3, 5 };

        public static bool IsValidStartLevel(int level) => Array.IndexOf(StartLevelOptions, level) >= 0;

        /// <summary>開始レベルを 1 → 3 → 5 → 1 と循環させる。</summary>
        public static int CycleStartLevel(int level)
        {
            int idx = Array.IndexOf(StartLevelOptions, level);
            if (idx < 0) return StartLevelOptions[0];
            return StartLevelOptions[(idx + 1) % StartLevelOptions.Length];
        }

        public void Clear()
        {
            _store.DeleteKey(Tuning.KeyStorageBest);
            _store.DeleteKey(Tuning.KeyStorageChallengeBest);
            _store.DeleteKey(Tuning.KeyStorageRanking);
        }

        private static int ParseInt(string s, int fallback)
            => int.TryParse(s, out int v) ? v : fallback;
    }
}
