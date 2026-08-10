using System.Globalization;
using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// プレイヤーが変更できる設定。
    ///
    /// マウス感度・音量・画面効果の強さは、これまでコード上の定数でしか変えられなかった。
    /// 手元の環境や好みに合わせられるよう、保存できる設定として切り出している。
    /// </summary>
    public sealed class GameSettings
    {
        public float MouseSensitivity = Tuning.MouseSensitivity;
        public bool InvertMouseY;
        public float SfxVolume = 0.7f;
        public float BgmVolume = 0.35f;
        /// <summary>画面の揺れ・被弾フラッシュの強さ(0で無効)。</summary>
        public float ScreenShake = 1f;

        public const float MinSensitivity = 0.015f;
        public const float MaxSensitivity = 0.15f;
        public const float SensitivityStep = 0.005f;
        public const float VolumeStep = 0.1f;
        public const float ShakeStep = 0.25f;
        public const float MaxShake = 1.5f;

        public void ResetToDefault()
        {
            MouseSensitivity = Tuning.MouseSensitivity;
            InvertMouseY = false;
            SfxVolume = 0.7f;
            BgmVolume = 0.35f;
            ScreenShake = 1f;
        }

        /// <summary>値を有効な範囲へ収める。</summary>
        public void Clamp()
        {
            MouseSensitivity = Mathf.Clamp(MouseSensitivity, MinSensitivity, MaxSensitivity);
            SfxVolume = Mathf.Clamp01(SfxVolume);
            BgmVolume = Mathf.Clamp01(BgmVolume);
            ScreenShake = Mathf.Clamp(ScreenShake, 0f, MaxShake);
        }

        /// <summary>感度を1段階ずらす。</summary>
        public void StepSensitivity(int direction)
        {
            MouseSensitivity += SensitivityStep * direction;
            Clamp();
        }

        public void StepSfxVolume(int direction)
        {
            SfxVolume += VolumeStep * direction;
            Clamp();
        }

        public void StepBgmVolume(int direction)
        {
            BgmVolume += VolumeStep * direction;
            Clamp();
        }

        public void StepScreenShake(int direction)
        {
            ScreenShake += ShakeStep * direction;
            Clamp();
        }

        public string Serialize()
        {
            var c = CultureInfo.InvariantCulture;
            return string.Join(",",
                "sens=" + MouseSensitivity.ToString("0.####", c),
                "invert=" + (InvertMouseY ? "1" : "0"),
                "sfx=" + SfxVolume.ToString("0.##", c),
                "bgm=" + BgmVolume.ToString("0.##", c),
                "shake=" + ScreenShake.ToString("0.##", c));
        }

        public void Deserialize(string data)
        {
            ResetToDefault();
            if (string.IsNullOrEmpty(data)) return;

            foreach (var pair in data.Split(','))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2) continue;
                if (!float.TryParse(kv[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) continue;

                switch (kv[0])
                {
                    case "sens": MouseSensitivity = v; break;
                    case "invert": InvertMouseY = v > 0.5f; break;
                    case "sfx": SfxVolume = v; break;
                    case "bgm": BgmVolume = v; break;
                    case "shake": ScreenShake = v; break;
                }
            }
            Clamp();
        }

        public void Save(IKeyValueStore store) => store?.SetString(Tuning.KeyStorageSettings, Serialize());

        public void Load(IKeyValueStore store)
        {
            if (store == null) return;
            Deserialize(store.GetString(Tuning.KeyStorageSettings, ""));
        }
    }
}
