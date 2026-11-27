using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GoapSandbox.VFX
{
    /// <summary>
    /// Configures URP Post-Processing (ACES Tonemapping, Bloom, Vignette, Chromatic Aberration),
    /// camera trauma shake, and pooled-material Cyberpunk shockwaves & spark bursts.
    /// </summary>
    public sealed class CyberpunkVFXManager : MonoBehaviour
    {
        public static CyberpunkVFXManager Instance { get; private set; }

        private sealed class ActiveShockwave
        {
            public LineRenderer Line;
            public Color BaseColor;
            public float MaxRadius;
            public float Duration;
            public float Elapsed;
        }

        private readonly List<ActiveShockwave> _shockwaves = new List<ActiveShockwave>();
        private Bloom _bloom;
        private ChromaticAberration _chromatic;
        private float _chromaticPulse;
        private float _cameraTrauma;
        private bool _cameraShakeEnabled = true;
        private Material _sharedVfxMaterial;
        private Volume _globalVolume;
        private VolumeProfile _volumeProfile;

        private const float BaseChromatic = 0.05f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _sharedVfxMaterial = new Material(Shader.Find("Sprites/Default"));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_sharedVfxMaterial != null) Destroy(_sharedVfxMaterial);
            if (_volumeProfile != null) Destroy(_volumeProfile);
        }

        public void SetupPostProcessing(Camera cam)
        {
            if (cam == null) return;

            if (cam.TryGetComponent<UniversalAdditionalCameraData>(out UniversalAdditionalCameraData camData))
            {
                camData.renderPostProcessing = true;
                camData.volumeLayerMask |= 1;
            }

            if (_globalVolume != null) return;

            GameObject volObj = new GameObject("CyberpunkGlobalVolume");
            volObj.transform.SetParent(transform, false);
            volObj.layer = 0;

            _globalVolume = volObj.AddComponent<Volume>();
            _globalVolume.isGlobal = true;
            _globalVolume.weight = 1f;
            _globalVolume.priority = 10f;

            _volumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _globalVolume.profile = _volumeProfile;

            Tonemapping tonemap = _volumeProfile.Add<Tonemapping>(true);
            tonemap.mode.overrideState = true;
            tonemap.mode.value = TonemappingMode.ACES;

            _bloom = _volumeProfile.Add<Bloom>(true);
            _bloom.threshold.overrideState = true;
            _bloom.threshold.value = 0.85f;
            _bloom.intensity.overrideState = true;
            _bloom.intensity.value = 1.15f;
            _bloom.scatter.overrideState = true;
            _bloom.scatter.value = 0.65f;

            Vignette vignette = _volumeProfile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.26f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.42f;

            _chromatic = _volumeProfile.Add<ChromaticAberration>(true);
            _chromatic.intensity.overrideState = true;
            _chromatic.intensity.value = BaseChromatic;
        }

        public void ApplySettings(int bloomPreset, bool cameraShakeEnabled)
        {
            _cameraShakeEnabled = cameraShakeEnabled;
            if (!cameraShakeEnabled) _cameraTrauma = 0f;

            if (_bloom != null)
            {
                _bloom.intensity.value = bloomPreset == 0 ? 0f : (bloomPreset == 2 ? 2.0f : 1.15f);
            }
        }

        public void TriggerChromaticPulse(float peakIntensity = 0.45f)
        {
            _chromaticPulse = Mathf.Max(_chromaticPulse, peakIntensity);
        }

        public void TriggerCameraShake(float trauma)
        {
            if (!_cameraShakeEnabled) return;
            _cameraTrauma = Mathf.Clamp01(_cameraTrauma + trauma);
        }

        public Vector3 SampleCameraShakeOffset(float deltaTime)
        {
            if (!_cameraShakeEnabled || _cameraTrauma <= 0.001f) return Vector3.zero;

            float shake = _cameraTrauma * _cameraTrauma * 0.45f;
            _cameraTrauma = Mathf.Max(0f, _cameraTrauma - deltaTime * 1.9f);

            float t = Time.unscaledTime * 32f;
            float ox = (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 2f * shake;
            float oz = (Mathf.PerlinNoise(0.73f, t) - 0.5f) * 2f * shake;
            return new Vector3(ox, 0f, oz);
        }

        public void SpawnShockwave(Vector3 origin, Color color, float maxRadius, float duration = 0.65f)
        {
            const int segments = 36;
            GameObject ringObj = new GameObject("CyberShockwave");
            ringObj.transform.position = new Vector3(origin.x, 0.15f, origin.z);

            LineRenderer lr = ringObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = 0.14f;
            lr.endWidth = 0.14f;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = _sharedVfxMaterial;
            lr.startColor = color;
            lr.endColor = color;

            UpdateRingPoints(lr, 0.4f);

            _shockwaves.Add(new ActiveShockwave
            {
                Line = lr,
                BaseColor = color,
                MaxRadius = maxRadius,
                Duration = Mathf.Max(0.1f, duration),
                Elapsed = 0f
            });
        }

        public void SpawnSparks(Vector3 position, Color color, int count = 14)
        {
            GameObject psObj = new GameObject("CyberSparks");
            psObj.transform.position = position;

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.4f;
            main.startLifetime = 0.35f;
            main.startSpeed = 4.8f;
            main.startSize = 0.14f;
            main.startColor = color;
            main.gravityModifier = 0.6f;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;

            ParticleSystemRenderer psRenderer = psObj.GetComponent<ParticleSystemRenderer>();
            psRenderer.sharedMaterial = _sharedVfxMaterial;
            psRenderer.shadowCastingMode = ShadowCastingMode.Off;
            psRenderer.receiveShadows = false;

            ps.Emit(count);
            Destroy(psObj, 0.65f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_chromatic != null)
            {
                if (_chromaticPulse > BaseChromatic)
                {
                    _chromaticPulse = Mathf.MoveTowards(_chromaticPulse, BaseChromatic, dt * 1.4f);
                    _chromatic.intensity.value = _chromaticPulse;
                }
                else
                {
                    _chromatic.intensity.value = BaseChromatic;
                }
            }

            for (int i = _shockwaves.Count - 1; i >= 0; i--)
            {
                ActiveShockwave sw = _shockwaves[i];
                if (sw.Line == null)
                {
                    _shockwaves.RemoveAt(i);
                    continue;
                }

                sw.Elapsed += dt;
                float t = Mathf.Clamp01(sw.Elapsed / sw.Duration);
                float radius = Mathf.Lerp(0.4f, sw.MaxRadius, 1f - (1f - t) * (1f - t));
                UpdateRingPoints(sw.Line, radius);

                Color c = sw.BaseColor;
                c.a = Mathf.Lerp(0.9f, 0f, t);
                sw.Line.startColor = c;
                sw.Line.endColor = c;
                sw.Line.startWidth = Mathf.Lerp(0.18f, 0.04f, t);
                sw.Line.endWidth = sw.Line.startWidth;

                if (t >= 1f)
                {
                    Destroy(sw.Line.gameObject);
                    _shockwaves.RemoveAt(i);
                }
            }
        }

        private static void UpdateRingPoints(LineRenderer lr, float radius)
        {
            int count = lr.positionCount;
            float step = Mathf.PI * 2f / count;
            for (int i = 0; i < count; i++)
            {
                float a = i * step;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
        }
    }
}
