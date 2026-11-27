using System;
using System.Collections.Generic;
using UnityEngine;

namespace GoapSandbox.Audio
{
    /// <summary>
    /// Procedural Cyberpunk SFX synthesizer using AudioClip.Create (no external assets, WebGL-friendly).
    /// </summary>
    public sealed class CyberpunkAudioSynth : MonoBehaviour
    {
        public static CyberpunkAudioSynth Instance { get; private set; }

        private const int SampleRate = 22050;

        private AudioSource _source;
        private AudioClip _laserClip;
        private AudioClip _dashClip;
        private AudioClip _empClip;
        private AudioClip _cloakOnClip;
        private AudioClip _cloakOffClip;
        private AudioClip _hackTickClip;
        private AudioClip _hackCompleteClip;
        private AudioClip _alertClip;
        private AudioClip _takedownClip;
        private AudioClip _extractionOpenClip;
        private AudioClip _victoryClip;
        private AudioClip _defeatClip;
        private AudioClip _pingClip;

        private float _nextHackTickTime;
        private float _nextAlertTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            _source = gameObject.GetComponent<AudioSource>();
            if (_source == null) _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0.45f;

            BuildClips();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void PlayLaser() => Play(_laserClip, 0.55f);
        public void PlayDash() => Play(_dashClip, 0.65f);
        public void PlayEmp() => Play(_empClip, 0.85f);
        public void PlayCloak(bool enabling) => Play(enabling ? _cloakOnClip : _cloakOffClip, 0.6f);
        public void PlayHackComplete() => Play(_hackCompleteClip, 0.8f);
        public void PlayTakedown() => Play(_takedownClip, 0.75f);
        public void PlayExtractionOpen() => Play(_extractionOpenClip, 0.85f);
        public void PlayVictory() => Play(_victoryClip, 0.9f);
        public void PlayDefeat() => Play(_defeatClip, 0.85f);
        public void PlayPing() => Play(_pingClip, 0.55f);

        public void PlayHackTick()
        {
            if (Time.unscaledTime < _nextHackTickTime) return;
            _nextHackTickTime = Time.unscaledTime + 0.35f;
            Play(_hackTickClip, 0.3f);
        }

        public void PlayAlert()
        {
            if (Time.unscaledTime < _nextAlertTime) return;
            _nextAlertTime = Time.unscaledTime + 0.6f;
            Play(_alertClip, 0.6f);
        }

        private void Play(AudioClip clip, float volumeScale)
        {
            if (_source != null && clip != null)
            {
                _source.PlayOneShot(clip, volumeScale);
            }
        }

        private void BuildClips()
        {
            _laserClip = CreateSweepClip("sfx_laser", 0.14f, 1180f, 240f, 0.45f, sawtooth: true);
            _dashClip = CreateSweepClip("sfx_dash", 0.18f, 280f, 920f, 0.4f, sawtooth: false);
            _empClip = CreateEmpClip("sfx_emp", 0.45f);
            _cloakOnClip = CreateSweepClip("sfx_cloak_on", 0.25f, 520f, 1100f, 0.32f, sawtooth: false);
            _cloakOffClip = CreateSweepClip("sfx_cloak_off", 0.22f, 900f, 360f, 0.32f, sawtooth: false);
            _hackTickClip = CreateSweepClip("sfx_hack_tick", 0.06f, 980f, 1080f, 0.28f, sawtooth: false);
            _hackCompleteClip = CreateArpeggioClip("sfx_hack_ok", new float[] { 587.3f, 880f, 1174.6f }, 0.08f, 0.45f);
            _alertClip = CreateArpeggioClip("sfx_alert", new float[] { 660f, 520f, 660f }, 0.09f, 0.45f);
            _takedownClip = CreateSweepClip("sfx_takedown", 0.18f, 220f, 65f, 0.6f, sawtooth: true);
            _extractionOpenClip = CreateArpeggioClip("sfx_extract_open", new float[] { 440f, 554.37f, 659.25f, 880f }, 0.09f, 0.5f);
            _victoryClip = CreateArpeggioClip("sfx_victory", new float[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f, 0.55f);
            _defeatClip = CreateArpeggioClip("sfx_defeat", new float[] { 392f, 311.13f, 261.63f, 196f }, 0.13f, 0.55f);
            _pingClip = CreateSweepClip("sfx_ping", 0.18f, 1320f, 1320f, 0.35f, sawtooth: false);
        }

        private static AudioClip CreateSweepClip(string name, float duration, float startFreq, float endFreq, float amp, bool sawtooth)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            double phase = 0.0;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += 2.0 * Math.PI * freq / SampleRate;
                float wave = sawtooth ? (float)(2.0 * ((phase / (2.0 * Math.PI)) % 1.0) - 1.0) : Mathf.Sin((float)phase);
                float env = (1f - t) * (1f - t);
                data[i] = wave * amp * env;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateEmpClip(string name, float duration)
        {
            int samples = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            System.Random rng = new System.Random(42);
            double phase = 0.0;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(420f, 55f, t);
                phase += 2.0 * Math.PI * freq / SampleRate;
                float bass = Mathf.Sin((float)phase);
                float crackle = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f * Mathf.Exp(-t * 6f);
                float env = Mathf.Exp(-t * 3.5f);
                data[i] = Mathf.Clamp((bass * 0.65f + crackle) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateArpeggioClip(string name, float[] freqs, float noteDur, float amp)
        {
            int noteSamples = Mathf.Max(64, Mathf.RoundToInt(SampleRate * noteDur));
            int totalSamples = noteSamples * freqs.Length;
            float[] data = new float[totalSamples];

            for (int n = 0; n < freqs.Length; n++)
            {
                double phase = 0.0;
                float freq = freqs[n];
                int offset = n * noteSamples;
                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / noteSamples;
                    phase += 2.0 * Math.PI * freq / SampleRate;
                    float env = Mathf.Sin(t * Mathf.PI);
                    data[offset + i] = Mathf.Sin((float)phase) * amp * env;
                }
            }

            AudioClip clip = AudioClip.Create(name, totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
