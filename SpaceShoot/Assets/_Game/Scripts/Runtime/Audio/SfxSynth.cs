using UnityEngine;

namespace GravityZero
{
    /// <summary>効果音の種類。</summary>
    public enum Sfx
    {
        Shot,
        Volley,
        LockOn,
        Explosion,
        Boost,
        Pickup,
        Comet,
        MissileLaunch,
        Damage,
        Beam,
        Alarm,
        Gravity,
        Blink,
        Maneuver,
    }

    /// <summary>
    /// 効果音をコードで合成する。元作(Web Audio API)の音作りをそのまま移植したもので、
    /// 音声ファイルを持たずに同じ質感を出す。
    /// </summary>
    public static class SfxSynth
    {
        public const int SampleRate = 44100;

        /// <summary>指定の効果音を合成した AudioClip を作る。</summary>
        public static AudioClip Create(Sfx kind)
        {
            switch (kind)
            {
                // 800Hz→100Hz へ落ちる短いこぶし
                case Sfx.Shot: return Sweep("sfx_shot", 0.10f, 800f, 100f, Wave.Square, 0.18f, 0.004f);
                // 一斉発射:1200→200Hz の長めのスイープ
                case Sfx.Volley: return Sweep("sfx_volley", 0.30f, 1200f, 200f, Wave.Saw, 0.22f, 0.005f);
                // ロックオン:A6 の短い電子音
                case Sfx.LockOn: return Sweep("sfx_lockon", 0.06f, 1760f, 1760f, Wave.Square, 0.12f, 0.002f);
                // 爆発:低音のノイズ+うねり
                case Sfx.Explosion: return Noise("sfx_explosion", 0.5f, 0.35f, 100f);
                case Sfx.Boost: return Noise("sfx_boost", 0.35f, 0.16f, 60f);
                case Sfx.Pickup: return Chime("sfx_pickup", 880f, 1320f);
                case Sfx.Comet: return Sweep("sfx_comet", 0.15f, 500f, 1600f, Wave.Sine, 0.2f, 0.004f);
                case Sfx.MissileLaunch: return Sweep("sfx_missile", 0.22f, 300f, 70f, Wave.Saw, 0.22f, 0.004f);
                case Sfx.Damage: return Sweep("sfx_damage", 0.3f, 90f, 35f, Wave.Square, 0.35f, 0.004f);
                case Sfx.Beam: return Beam("sfx_beam", 1.0f);
                case Sfx.Alarm: return Alarm("sfx_alarm");
                case Sfx.Gravity: return Sweep("sfx_gravity", 0.7f, 220f, 30f, Wave.Sine, 0.3f, 0.01f);
                case Sfx.Blink: return Sweep("sfx_blink", 0.2f, 1000f, 50f, Wave.Sine, 0.25f, 0.003f);
                case Sfx.Maneuver: return Sweep("sfx_maneuver", 0.45f, 240f, 900f, Wave.Sine, 0.24f, 0.01f);
                default: return Sweep("sfx_default", 0.1f, 440f, 220f, Wave.Sine, 0.2f, 0.005f);
            }
        }

        private enum Wave { Sine, Square, Saw }

        private static float Osc(Wave wave, float phase)
        {
            switch (wave)
            {
                case Wave.Square: return Mathf.Sin(phase) >= 0f ? 1f : -1f;
                case Wave.Saw: return Mathf.Repeat(phase / (Mathf.PI * 2f), 1f) * 2f - 1f;
                default: return Mathf.Sin(phase);
            }
        }

        /// <summary>指数的に周波数が変化する音。</summary>
        private static AudioClip Sweep(string name, float duration, float startHz, float endHz,
            Wave wave, float gain, float attack)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            var data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float hz = Mathf.Lerp(startHz, endHz, t);
                if (startHz > 0f && endHz > 0f) hz = startHz * Mathf.Pow(endHz / startHz, t);
                phase += hz * Mathf.PI * 2f / SampleRate;

                float env = Envelope(t, attack / Mathf.Max(0.0001f, duration));
                data[i] = Osc(wave, phase) * env * gain;
            }
            return Make(name, data);
        }

        /// <summary>低域を強調したノイズ(爆発・ブースト)。</summary>
        private static AudioClip Noise(string name, float duration, float gain, float rumbleHz)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            var data = new float[count];
            var rng = new System.Random(12345);
            float low = 0f;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (white - low) * 0.08f;                 // ローパスで重くする
                phase += rumbleHz * Mathf.PI * 2f / SampleRate;
                float body = Mathf.Sin(phase) * 0.6f;

                float env = Mathf.Pow(1f - t, 2.2f) * Mathf.Min(1f, t * 60f);
                data[i] = (low * 2.2f + body) * env * gain;
            }
            return Make(name, data);
        }

        /// <summary>2音の上昇アルペジオ(アイテム取得)。</summary>
        private static AudioClip Chime(string name, float hzA, float hzB)
        {
            const float duration = 0.28f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            var data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float hz = t < 0.45f ? hzA : hzB;
                float local = t < 0.45f ? t / 0.45f : (t - 0.45f) / 0.55f;
                float env = Mathf.Pow(1f - local, 2f) * Mathf.Min(1f, local * 40f);
                data[i] = Mathf.Sin(i * hz * Mathf.PI * 2f / SampleRate) * env * 0.22f;
            }
            return Make(name, data);
        }

        /// <summary>照射ビーム(ループ用のうなり)。</summary>
        private static AudioClip Beam(string name, float duration)
        {
            int count = Mathf.RoundToInt(duration * SampleRate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.Sin(i * 55f * Mathf.PI * 2f / SampleRate);
                float b = Mathf.Sin(i * 55f * 1.013f * Mathf.PI * 2f / SampleRate);
                data[i] = (a + b) * 0.12f;
            }
            return Make(name, data, loop: true);
        }

        /// <summary>ボス出現の警報。</summary>
        private static AudioClip Alarm(string name)
        {
            const float duration = 0.9f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                int step = Mathf.FloorToInt(t * 6f);
                float hz = step % 2 == 0 ? 220f : 165f;
                float local = Mathf.Repeat(t * 6f, 1f);
                float env = Mathf.Min(1f, local * 10f) * Mathf.Pow(1f - local, 1.5f);
                data[i] = (Mathf.Sin(i * hz * Mathf.PI * 2f / SampleRate) >= 0f ? 1f : -1f) * env * 0.16f;
            }
            return Make(name, data);
        }

        private static float Envelope(float t, float attack)
        {
            attack = Mathf.Clamp(attack, 0.0005f, 0.9f);
            float rise = Mathf.Min(1f, t / attack);
            float fall = Mathf.Pow(1f - Mathf.Clamp01((t - attack) / Mathf.Max(0.0001f, 1f - attack)), 1.8f);
            return rise * fall;
        }

        private static AudioClip Make(string name, float[] data, bool loop = false)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
