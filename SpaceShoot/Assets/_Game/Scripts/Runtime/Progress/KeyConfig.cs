using System;
using System.Collections.Generic;
using System.Text;

namespace GravityZero
{
    /// <summary>
    /// PCのキー割り当て。ヘルプ画面から変更でき、重複したキーは自動で入れ替える。
    /// キー名は Unity Input System の Key 列挙子名(例: "Space", "LeftShift")。
    /// </summary>
    public sealed class KeyConfig
    {
        private static readonly GameAction[] Actions =
        {
            GameAction.Fire, GameAction.Sub, GameAction.Lock,
            GameAction.Boost, GameAction.Blink, GameAction.ModeSwitch, GameAction.Help,
        };

        public static readonly IReadOnlyList<GameAction> AllActions = Actions;

        private readonly Dictionary<GameAction, string> _map = new Dictionary<GameAction, string>();

        public KeyConfig()
        {
            ResetToDefault();
        }

        public static string DefaultKey(GameAction action)
        {
            switch (action)
            {
                case GameAction.Fire: return "Space";
                case GameAction.Sub: return "R";
                case GameAction.Lock: return "F";
                case GameAction.Boost: return "E";
                case GameAction.Blink: return "Q";
                case GameAction.ModeSwitch: return "LeftShift";
                case GameAction.Help: return "H";
                default: return "None";
            }
        }

        /// <summary>ヘルプ画面に出す操作名(日本語)。</summary>
        public static string Label(GameAction action)
        {
            switch (action)
            {
                case GameAction.Fire: return "ショット";
                case GameAction.Sub: return "サブ武器";
                case GameAction.Lock: return "一斉ロックオン";
                case GameAction.Boost: return "ブースト";
                case GameAction.Blink: return "ゼロシフト(瞬間移動)";
                case GameAction.ModeSwitch: return "モード切替";
                case GameAction.Help: return "ヘルプ / 一時停止";
                default: return action.ToString();
            }
        }

        public void ResetToDefault()
        {
            _map.Clear();
            foreach (var a in Actions) _map[a] = DefaultKey(a);
        }

        public string Get(GameAction action)
            => _map.TryGetValue(action, out var k) ? k : DefaultKey(action);

        /// <summary>
        /// キーを割り当てる。ほかの操作が同じキーを使っていたら入れ替える。
        /// </summary>
        public void Assign(GameAction action, string key)
        {
            if (string.IsNullOrEmpty(key)) return;

            string previous = Get(action);
            foreach (var other in Actions)
            {
                if (other == action) continue;
                if (Get(other) == key)
                {
                    _map[other] = previous; // 重複したら交換する
                }
            }
            _map[action] = key;
        }

        /// <summary>"fire=Space,sub=R,..." 形式へ。</summary>
        public string Serialize()
        {
            var sb = new StringBuilder();
            foreach (var a in Actions)
            {
                if (sb.Length > 0) sb.Append(',');
                sb.Append(a).Append('=').Append(Get(a));
            }
            return sb.ToString();
        }

        public void Deserialize(string data)
        {
            ResetToDefault();
            if (string.IsNullOrEmpty(data)) return;

            foreach (var pair in data.Split(','))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2) continue;
                if (Enum.TryParse(kv[0], out GameAction action) && Array.IndexOf(Actions, action) >= 0)
                {
                    _map[action] = kv[1];
                }
            }
        }

        public void Save(IKeyValueStore store)
        {
            store?.SetString(Tuning.KeyStorageKeys, Serialize());
        }

        public void Load(IKeyValueStore store)
        {
            if (store == null) return;
            Deserialize(store.GetString(Tuning.KeyStorageKeys, ""));
        }

        /// <summary>表示用の短い名前。</summary>
        public static string DisplayName(string key)
        {
            if (string.IsNullOrEmpty(key)) return "---";
            switch (key)
            {
                case "Space": return "SPACE";
                case "LeftShift": return "SHIFT左";
                case "RightShift": return "SHIFT右";
                case "LeftCtrl": return "CTRL左";
                case "RightCtrl": return "CTRL右";
                case "LeftAlt": return "ALT左";
                case "RightAlt": return "ALT右";
                case "UpArrow": return "↑";
                case "DownArrow": return "↓";
                case "LeftArrow": return "←";
                case "RightArrow": return "→";
                case "Enter": return "ENTER";
                case "Tab": return "TAB";
                case "Backspace": return "BS";
                case "Escape": return "ESC";
                default: return key.ToUpperInvariant();
            }
        }
    }
}
