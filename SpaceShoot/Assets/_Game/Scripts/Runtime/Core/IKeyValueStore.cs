using System.Collections.Generic;
using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ハイスコアやキー設定の保存先。元作の localStorage に相当する。
    /// テストではメモリ実装に差し替える。
    /// </summary>
    public interface IKeyValueStore
    {
        string GetString(string key, string fallback);
        void SetString(string key, string value);
        bool HasKey(string key);
        void DeleteKey(string key);
    }

    /// <summary>PlayerPrefs を使う本番用の実装。</summary>
    public sealed class PlayerPrefsStore : IKeyValueStore
    {
        public static readonly PlayerPrefsStore Shared = new PlayerPrefsStore();

        public string GetString(string key, string fallback) => PlayerPrefs.GetString(key, fallback);

        public void SetString(string key, string value)
        {
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
        }

        public bool HasKey(string key) => PlayerPrefs.HasKey(key);

        public void DeleteKey(string key)
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>メモリ上のみに保持する実装(テスト用)。</summary>
    public sealed class MemoryStore : IKeyValueStore
    {
        private readonly Dictionary<string, string> _map = new Dictionary<string, string>();

        public string GetString(string key, string fallback)
            => _map.TryGetValue(key, out var v) ? v : fallback;

        public void SetString(string key, string value) => _map[key] = value;

        public bool HasKey(string key) => _map.ContainsKey(key);

        public void DeleteKey(string key) => _map.Remove(key);

        public void Clear() => _map.Clear();
    }
}
