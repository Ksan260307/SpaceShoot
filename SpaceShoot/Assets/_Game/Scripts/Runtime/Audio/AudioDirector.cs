using System.Collections.Generic;
using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 効果音とBGMの再生。効果音は合成したクリップを AudioSource のプールで鳴らす。
    /// 同じ音が同時に鳴りすぎないよう、種類ごとに最短間隔で間引く(元作と同じ配慮)。
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        private readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
        private readonly Dictionary<Sfx, float> _lastPlayed = new Dictionary<Sfx, float>();
        private readonly List<AudioSource> _voices = new List<AudioSource>();

        private AudioSource _bgm;
        private AudioSource _beam;
        private int _voiceCursor;

        public bool Muted { get; set; }
        public float SfxVolume { get; set; } = 0.7f;

        private float _bgmVolume = 0.35f;
        private float _duck = 1f;

        /// <summary>BGMの音量。</summary>
        public float BgmVolume
        {
            get => _bgmVolume;
            set
            {
                _bgmVolume = Mathf.Clamp01(value);
                ApplyBgmVolume();
            }
        }

        /// <summary>
        /// ポーズ中などに音量を下げる。UIの操作音が埋もれないようにするため。
        /// </summary>
        public void SetDucked(bool ducked)
        {
            _duck = ducked ? 0.3f : 1f;
            ApplyBgmVolume();
        }

        private void ApplyBgmVolume()
        {
            if (_bgm != null) _bgm.volume = _bgmVolume * _duck;
        }

        /// <summary>同じ効果音を鳴らす最短間隔(秒)。</summary>
        private static float MinInterval(Sfx kind)
        {
            switch (kind)
            {
                case Sfx.Shot: return 0.04f;
                case Sfx.Explosion: return 0.05f;
                case Sfx.LockOn: return 0.05f;
                case Sfx.Boost: return 0.25f;
                default: return 0.02f;
            }
        }

        public void Initialize(AudioClip bgmClip, int voiceCount = 12)
        {
            foreach (Sfx kind in System.Enum.GetValues(typeof(Sfx)))
            {
                _clips[kind] = SfxSynth.Create(kind);
            }

            for (int i = 0; i < voiceCount; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _voices.Add(src);
            }

            _beam = gameObject.AddComponent<AudioSource>();
            _beam.playOnAwake = false;
            _beam.loop = true;
            _beam.clip = _clips[Sfx.Beam];
            _beam.volume = 0.5f;

            _bgm = gameObject.AddComponent<AudioSource>();
            _bgm.playOnAwake = false;
            _bgm.loop = true;
            _bgm.clip = bgmClip;
            ApplyBgmVolume();
        }

        public void Play(Sfx kind, float volumeScale = 1f)
        {
            if (Muted || _voices.Count == 0) return;
            if (!_clips.TryGetValue(kind, out var clip) || clip == null) return;

            float now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(kind, out float last) && now - last < MinInterval(kind)) return;
            _lastPlayed[kind] = now;

            var src = _voices[_voiceCursor];
            _voiceCursor = (_voiceCursor + 1) % _voices.Count;
            src.clip = clip;
            src.volume = Mathf.Clamp01(SfxVolume * volumeScale * _duck);
            src.pitch = 1f;
            src.Play();
        }

        public void StartBeam()
        {
            if (Muted || _beam == null || _beam.isPlaying) return;
            _beam.Play();
        }

        public void StopBeam()
        {
            if (_beam != null && _beam.isPlaying) _beam.Stop();
        }

        public void StartBgm()
        {
            if (_bgm == null || _bgm.clip == null || _bgm.isPlaying) return;
            _bgm.Play();
        }

        public void StopBgm()
        {
            if (_bgm != null && _bgm.isPlaying) _bgm.Stop();
        }

        public bool IsBgmPlaying => _bgm != null && _bgm.isPlaying;
        public bool IsBeamPlaying => _beam != null && _beam.isPlaying;
    }
}
